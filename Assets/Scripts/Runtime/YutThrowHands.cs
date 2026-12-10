using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// 12/10 test: first-person throwing hands (the user's hand drawing, coloured; Resources/YutThrowHands).
// On the player's turn, when the camera tilts down to the throw view, the arms rise from the bottom of
// the screen with the camera (like seeing your own arms when you look down) and wait holding the yut
// (3D sticks cloned from the throw presenter, between the palms). Clicking the screen plays the throw
// frames and fires the normal Roll at the release frame. Hidden on the opponent's turn and in the shop.
public sealed class YutThrowHands : MonoBehaviour
{
    [Tooltip("Hand picture height as a share of the screen height.")]
    [Range(.3f, 1.8f)] public float heightShare = 1.06f;   // picture is 1024 square, the arms fill its lower 60%
    [Tooltip("Seconds to drop away when the throw view ends.")]
    [Min(.05f)] public float dropSeconds = .3f;
    [Tooltip("Camera angle (degrees) away from the throw camera at which the arms are fully down.")]
    [Min(1f)] public float followAngle = 22f;
    [Tooltip("Held yut: height on screen (share of the screen height) and where its centre sits.")]
    [Range(.05f, .5f)] public float heldHeight = .22f;
    [Range(0f, 1f)] public float heldViewportY = .37f;

    YutTurnManager owner; CameraDirector director; Camera cam; YutThrowPresenter presenter;
    readonly Texture2D[] frames = new Texture2D[6];
    RawImage image; RectTransform rect;
    float shown;               // 0 = below the screen, 1 = up
    bool throwing, released;
    float throwClock;
    Transform holder; readonly Transform[] held = new Transform[4];
    Vector3 stickAxis = Vector3.forward; float stickLength = .12f;

    public bool Initialize(YutTurnManager manager, CameraDirector cameraDirector, Camera renderCamera, YutThrowPresenter throwPresenter)
    {
        owner = manager; director = cameraDirector; cam = renderCamera; presenter = throwPresenter;
        for (int i = 0; i < 6; i++) frames[i] = Resources.Load<Texture2D>("YutThrowHands/hands_" + (i + 1));
        if (!frames[0]) { Debug.LogWarning("Throw hands: Resources/YutThrowHands/hands_1..6 missing."); enabled = false; return false; }
        BuildUi();
        BuildHeldSticks();
        return true;
    }

    void BuildUi()
    {
        var root = new GameObject("ThrowHands (runtime)", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        root.transform.SetParent(transform, false);
        var canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 40;
        var scaler = root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 1f;
        var go = new GameObject("Hands", typeof(RectTransform), typeof(RawImage));
        go.transform.SetParent(root.transform, false);
        rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, 0f); rect.pivot = new Vector2(.5f, 0f);
        float h = 1080f * heightShare, w = h * frames[0].width / Mathf.Max(1f, frames[0].height);
        rect.sizeDelta = new Vector2(w, h);
        image = go.GetComponent<RawImage>();
        image.texture = frames[0]; image.raycastTarget = false; image.enabled = false;
    }

    void BuildHeldSticks()
    {
        if (!presenter || presenter.Sticks == null || !cam) return;
        holder = new GameObject("HeldYut (runtime)").transform;
        holder.SetParent(transform, false);
        for (int i = 0; i < 4 && i < presenter.Sticks.Length; i++)
        {
            var src = presenter.Sticks[i];
            if (!src) continue;
            var copy = Instantiate(src.gameObject, holder);
            copy.name = "HeldStick" + i;
            foreach (var rb in copy.GetComponentsInChildren<Rigidbody>(true)) { rb.isKinematic = true; rb.detectCollisions = false; Destroy(rb); }
            foreach (var c in copy.GetComponentsInChildren<Collider>(true)) Destroy(c);
            foreach (var mb in copy.GetComponentsInChildren<MonoBehaviour>(true)) Destroy(mb);
            if (i == 0)
            {
                var mf = copy.GetComponentInChildren<MeshFilter>();
                if (mf && mf.sharedMesh)
                {
                    var s = Vector3.Scale(mf.sharedMesh.bounds.size, mf.transform.lossyScale);
                    stickAxis = s.x >= s.y && s.x >= s.z ? Vector3.right : s.y >= s.z ? Vector3.up : Vector3.forward;
                    stickLength = Mathf.Max(s.x, Mathf.Max(s.y, s.z));
                }
            }
            copy.transform.localScale = src.lossyScale;
            held[i] = copy.transform;
        }
        holder.gameObject.SetActive(false);
    }

    void Update()
    {
        if (!owner || !director || !rect) return;
        bool mine = owner.PlayerTurnActive && !director.ShopActive;
        bool waiting = owner.WaitingForPlayerRoll;
        float camWeight = CameraWeight();
        // Only when the throw camera is the chosen one: blends between board and front views can sweep
        // through the throw angle and must not pop the arms up.
        bool want = mine && (throwing || (waiting && director.ThrowSelected));
        // Rise with the camera tilt; drop on its own when the throw view is over.
        float target = want ? camWeight : 0f;
        shown = target >= shown ? Mathf.MoveTowards(shown, target, Time.unscaledDeltaTime * 6f)
                                : Mathf.MoveTowards(shown, target, Time.unscaledDeltaTime / dropSeconds);
        float e = shown * shown * (3f - 2f * shown);
        rect.anchoredPosition = new Vector2(0f, Mathf.Lerp(-rect.sizeDelta.y - 10f, -24f, e));
        image.enabled = shown > .002f;

        if (throwing) PlayThrow();
        else
        {
            image.texture = frames[0];   // wait still on the first frame
            if (want && waiting && shown > .95f && Clicked() && owner.CanThrowFromCurrentView)
            { throwing = true; released = false; throwClock = 0f; }
        }
        if (shown <= .002f && !throwing) released = false;
        UpdateHeld(e, want && !released);
    }

    void PlayThrow()
    {
        throwClock += Time.unscaledDeltaTime;
        int f = throwClock < .14f ? 2 : throwClock < .24f ? 3 : throwClock < .38f ? 4 : 5;   // frames 3-6
        if (frames[f]) image.texture = frames[f];
        if (!released && throwClock >= .2f)
        {
            released = true;
            owner.PlayerRoll();   // the normal Roll: same checks, same throw presentation
        }
        if (throwClock >= .8f) throwing = false;   // stays on the open hands while they drop away
    }

    void UpdateHeld(float e, bool visible)
    {
        if (!holder) return;
        bool on = visible && e > .01f;
        if (holder.gameObject.activeSelf != on) holder.gameObject.SetActive(on);
        if (!on || !cam) return;
        float tan = Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad);
        float dist = stickLength / Mathf.Max(.01f, 2f * tan * heldHeight);
        float vy = Mathf.Lerp(-.35f, heldViewportY, e);
        holder.position = cam.ViewportToWorldPoint(new Vector3(.5f, vy, dist));
        holder.rotation = cam.transform.rotation;
        var up = Quaternion.FromToRotation(stickAxis, Vector3.up);
        float spacing = stickLength * .16f;
        for (int i = 0; i < held.Length; i++)
        {
            if (!held[i]) continue;
            float k = i - 1.5f;
            held[i].localPosition = new Vector3(k * spacing, -Mathf.Abs(k) * spacing * .2f, Mathf.Abs(k) * .002f);
            held[i].localRotation = Quaternion.Euler(0f, 0f, -k * 5f) * up;
        }
    }

    float CameraWeight()
    {
        var t = director.ThrowCameraTransform;
        if (!t || !cam) return 0f;
        float angle = Quaternion.Angle(cam.transform.rotation, t.rotation);
        return 1f - Mathf.Clamp01(angle / followAngle);
    }

    static bool Clicked()
    {
        if (EventSystem.current && EventSystem.current.IsPointerOverGameObject()) return false;
#if ENABLE_INPUT_SYSTEM
        return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetMouseButtonDown(0);
#else
        return false;
#endif
    }

    void OnDisable()
    {
        throwing = false; shown = 0f;
        if (image) image.enabled = false;
        if (holder) holder.gameObject.SetActive(false);
    }
}
