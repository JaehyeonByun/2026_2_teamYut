using UnityEngine;
using Unity.Cinemachine;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Requires Cinemachine 3.x. Attach to an empty CameraManager GameObject.
public class CameraDirector : MonoBehaviour
{
    [SerializeField] private CinemachineBrain brain;
    [SerializeField] private CinemachineCamera defaultCamera;
    [SerializeField] private CinemachineCamera boardCamera;
    [SerializeField] private CinemachineCamera throwCamera;
    [SerializeField] private bool enableDebugKeyboard = true;

    [SerializeField] private CinemachineCamera scaleCamera;
    [Tooltip("Optional. If empty, Default Camera is used for opponent reactions.")]
    [SerializeField] private CinemachineCamera opponentCamera;
    public enum PlayerView { Board, Scale, Front, Throw }
    private System.Func<bool> playerViewGuard;
    private CinemachineCamera activeTarget;
    public bool HasThrowCamera => ready && throwCamera!=null && throwCamera.isActiveAndEnabled;
    public bool IsBlending => brain==null || brain.IsBlending || (activeTarget!=null && brain.ActiveVirtualCamera!=activeTarget);
    public bool IsThrowViewReady => ready && isActiveAndEnabled && throwCamera!=null && throwCamera.isActiveAndEnabled
        && !brain.IsBlending && activeTarget==throwCamera && brain.ActiveVirtualCamera==throwCamera;
    public void BindPlayerViewGuard(System.Func<bool> guard) { playerViewGuard=guard; }
    public bool CanChoosePlayerView => ready && isActiveAndEnabled && !scaleFocus && !throwFocus && !IsBlending
        && playerViewGuard!=null && playerViewGuard();
    private CinemachineCamera CameraFor(PlayerView view)
    {
        switch(view) {case PlayerView.Board:return boardCamera;case PlayerView.Scale:return scaleCamera;
            case PlayerView.Front:return defaultCamera;default:return throwCamera;}
    }
    public bool IsPlayerViewAvailable(PlayerView view) { var c=CameraFor(view);return c!=null && c.isActiveAndEnabled; }
    public bool IsSelectedPlayerView(PlayerView view) {return activeTarget==CameraFor(view);}
    public bool TryChoosePlayerView(PlayerView view)
    {
        if(!CanChoosePlayerView || !IsPlayerViewAvailable(view))return false;
        Activate(CameraFor(view));return true;
    }
    private bool throwFocus;
    private bool scaleFocus;
    // Includes both manual inspection and automatic damage focus; never during a blend.
    public bool IsScaleViewReady => ready && isActiveAndEnabled && brain!=null
        && scaleCamera!=null && scaleCamera.isActiveAndEnabled
        && activeTarget==scaleCamera && !brain.IsBlending && brain.ActiveVirtualCamera==scaleCamera;
    public bool HasScaleCamera => ready && scaleCamera != null && scaleCamera.isActiveAndEnabled;
    private bool showingBoard;
    private bool ready;

    private void Awake()
    {
        ready = brain != null && defaultCamera != null && boardCamera != null
            && defaultCamera != boardCamera
            && (throwCamera == null || (throwCamera != defaultCamera && throwCamera != boardCamera))
            && (scaleCamera == null || (scaleCamera != defaultCamera && scaleCamera != boardCamera && scaleCamera != throwCamera))
            && (opponentCamera == null || (opponentCamera != boardCamera && opponentCamera != throwCamera && opponentCamera != scaleCamera));

        if (!ready)
        {
            Debug.LogError("CameraDirector: assign Brain and two different Cinemachine cameras.", this);
            enabled = false;
            return;
        }

        ApplyFixedThrowPose();
        ShowDefault();
    }

#if UNITY_EDITOR
    // 12/8: outside Play mode the Game view shows the default (front) camera.
    private void OnValidate()
    {
        if (Application.isPlaying || defaultCamera == null) return;
        foreach (var c in new[] { boardCamera, throwCamera, scaleCamera, opponentCamera, shopCamera })
            if (c != null && c != defaultCamera) c.Priority = 10;
        defaultCamera.Priority = 20;
    }
#endif

    private void Update()
    {
        if (!enableDebugKeyboard) return;

#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
            ToggleView();
#elif ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.Space))
            ToggleView();
#endif
    }

    // Also callable from a UI Button On Click event.
    public void ToggleView()
    {
        if (!CanChoosePlayerView) return;
        TryChoosePlayerView(showingBoard?PlayerView.Front:PlayerView.Board);
    }

    [SerializeField] private CinemachineCamera shopCamera;
    public bool HasShopCamera => ready && shopCamera && shopCamera.isActiveAndEnabled;
    public bool IsShopViewReady => HasShopCamera && !IsBlending && activeTarget == shopCamera;
    // 12/10: for the throw hands and the grain overlay.
    public bool ShopActive => shopCamera != null && activeTarget == shopCamera;
    public Transform ThrowCameraTransform => throwCamera != null ? throwCamera.transform : null;
    public bool ThrowSelected => throwCamera != null && activeTarget == throwCamera;
    public void ShowShop()
    {
        if (ready && !throwFocus && !scaleFocus)
            Activate(shopCamera && shopCamera.isActiveAndEnabled ? shopCamera : defaultCamera);
    }
    public void ShowDefault() { if (ready && !scaleFocus && !throwFocus) Activate(defaultCamera); }
    public void ShowBoard() { if (ready && !scaleFocus && !throwFocus) Activate(boardCamera); }
    public void ShowThrow() { if (ready && !scaleFocus && !throwFocus) Activate(throwCamera != null ? throwCamera : boardCamera); }
    // Preserve the existing manager API. Board/flight bounds no longer change the shot.
    public void PrepareThrowView(Bounds envelope, Vector3 playerSide)
    {
        if (ready) ApplyFixedThrowPose();
    }
    private void ApplyFixedThrowPose()
    {
        if (throwCamera == null) return;
        Transform pose = throwCamera.transform;
        // Inspector Transform values are local to the parent (world values if unparented).
        pose.localPosition = new Vector3(0f, 1.9f, -1.45f);
        pose.localRotation = Quaternion.Euler(40f, 0f, 0f);
        pose.localScale = Vector3.one;
        throwCamera.ForceCameraPosition(pose.position, pose.rotation);
    }
    public void BeginThrowFocus()
    {
        if (!ready || scaleFocus) return;
        throwFocus = true;
        Activate(throwCamera != null ? throwCamera : boardCamera);
    }
    public void BeginBoardThrowFocus()
    {
        if (!ready || scaleFocus) return;
        throwFocus=true;
        Activate(boardCamera);
    }
    public void BeginOpponentReactionFocus()
    {
        if (!ready || scaleFocus) return;
        throwFocus=true;
        Activate(opponentCamera != null && opponentCamera.isActiveAndEnabled ? opponentCamera : defaultCamera);
    }
    public void EndThrowFocus() { throwFocus = false; }
    public void BeginScaleFocus()
    {
        if (!HasScaleCamera) return;
        scaleFocus = true;
        Activate(scaleCamera);
    }
    public void EndScaleFocus() { scaleFocus = false; }
    // ---- 12/10: fade transitions (shop move, intro, ending) -------------------------------
    [Header("Fade transitions (12/10)")]
    [Tooltip("Seconds: pull back + fade to black, then push in + fade from black.")]
    [SerializeField, Min(0f)] private float transitionFadeOut = .55f;
    [SerializeField, Min(0f)] private float transitionFadeIn = .75f;
    [Tooltip("Metres the current camera backs away while the screen goes black.")]
    [SerializeField, Min(0f)] private float pullBackDistance = .45f;
    [SerializeField, Min(0f)] private float pullBackFov = 6f;
    [Tooltip("The next camera starts this far behind its pose and moves in while the screen clears.")]
    [SerializeField, Min(0f)] private float pushInDistance = .55f;
    [SerializeField, Min(0f)] private float pushInFov = 6f;
    private CinemachineCamera movedCamera;
    private Vector3 movedPosition;
    private float movedFov;
    private bool cutActive;
    private CinemachineBlendDefinition savedBlend;
    private CinemachineBlenderSettings savedCustomBlends;

    // Black out while backing away, cut (no fly-through over unbuilt parts of the map), push in.
    // whileBlack runs at full black: change cameras or close UI there.
    public System.Collections.IEnumerator FadeTransition(System.Action whileBlack)
    {
        var from = activeTarget;
        float startAlpha = YutScreenFader.Alpha;
        BeginMove(from);
        for (float t = 0f; t < transitionFadeOut; t += Time.unscaledDeltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / transitionFadeOut);
            YutScreenFader.Set(Mathf.Lerp(startAlpha, 1f, k));
            Offset(-pullBackDistance * k, pullBackFov * k);
            yield return null;
        }
        YutScreenFader.Set(1f);
        RestoreMove();
        yield return CutWhileBlack(whileBlack);
        BeginMove(activeTarget);
        Offset(-pushInDistance, pushInFov);
        yield return null;
        for (float t = 0f; t < transitionFadeIn; t += Time.unscaledDeltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / transitionFadeIn);
            YutScreenFader.Set(1f - k);
            Offset(-pushInDistance * (1f - k), pushInFov * (1f - k));
            yield return null;
        }
        YutScreenFader.Set(0f);
        RestoreMove();
    }
    // Switch cameras with a Cut instead of the brain's blend, for the next two frames only.
    public System.Collections.IEnumerator CutWhileBlack(System.Action change)
    {
        if (brain != null && !cutActive)
        {
            savedBlend = brain.DefaultBlend;
            savedCustomBlends = brain.CustomBlends;
            cutActive = true;
            brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f);
            brain.CustomBlends = null;
        }
        change?.Invoke();
        yield return null;
        yield return null;
        RestoreBlend();
    }
    // Called on match reset: undo anything an interrupted transition left behind.
    public void CancelTransitions() { RestoreMove(); RestoreBlend(); }
    private void RestoreBlend()
    {
        if (!cutActive || brain == null) return;
        brain.DefaultBlend = savedBlend;
        brain.CustomBlends = savedCustomBlends;
        cutActive = false;
    }
    private void BeginMove(CinemachineCamera cam)
    {
        RestoreMove();
        if (cam == null || cam == throwCamera) return;   // the throw camera keeps its fixed pose
        movedCamera = cam;
        movedPosition = cam.transform.position;
        movedFov = cam.Lens.FieldOfView;
    }
    private void Offset(float forwardMetres, float extraFov)
    {
        if (movedCamera == null) return;
        movedCamera.transform.position = movedPosition + movedCamera.transform.forward * forwardMetres;
        var lens = movedCamera.Lens; lens.FieldOfView = Mathf.Clamp(movedFov + extraFov, 1f, 179f); movedCamera.Lens = lens;
    }
    private void RestoreMove()
    {
        if (movedCamera == null) return;
        movedCamera.transform.position = movedPosition;
        var lens = movedCamera.Lens; lens.FieldOfView = movedFov; movedCamera.Lens = lens;
        movedCamera = null;
    }

    private void Activate(CinemachineCamera target)
    {
        activeTarget=target;
        if (target == throwCamera) ApplyFixedThrowPose();
        defaultCamera.Priority = target == defaultCamera ? 20 : 10;
        boardCamera.Priority = target == boardCamera ? 20 : 10;
        if (throwCamera != null) throwCamera.Priority = target == throwCamera ? 20 : 10;
        if (scaleCamera != null) scaleCamera.Priority = target == scaleCamera ? 20 : 10;
        if (opponentCamera != null) opponentCamera.Priority = target == opponentCamera ? 20 : 10;
        if (shopCamera) shopCamera.Priority = target == shopCamera ? 20 : 10;
        showingBoard = target == boardCamera;
    }
}
