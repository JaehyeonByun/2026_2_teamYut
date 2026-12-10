using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.Rendering.Universal;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// 12/10 test: first-person throwing hands (the user's hand drawing, coloured; Resources/YutThrowHands).
// On the player's turn, when the camera tilts down to the throw view, the arms rise from the bottom of
// the screen with the camera (like seeing your own arms when you look down) and wait holding the yut
// (3D sticks cloned from the throw presenter, between the palms). Clicking the screen plays the throw
// frames and fires the normal Roll at the release frame. Hidden on the opponent's turn and in the shop.
[DefaultExecutionOrder(10000)]   // after the Cinemachine brain, so the held-yut camera matches this frame
public sealed class YutThrowHands : MonoBehaviour
{
    [Tooltip("Hand picture height as a share of the screen height.")]
    [Range(.3f, 1.8f)] public float heightShare = 1.06f;   // picture is 1024 square, the arms fill its lower 60%
    [Tooltip("Seconds to drop away when the throw view ends.")]
    [Min(.05f)] public float dropSeconds = .3f;
    [Tooltip("Camera angle (degrees) away from the throw camera at which the arms are fully down.")]
    [Min(1f)] public float followAngle = 22f;
    [Tooltip("Held yut: height on screen (share of the screen height) and where its centre sits.")]
    [Range(.05f, .6f)] public float heldHeight = .3f;
    [Range(0f, 1f)] public float heldViewportY = .32f;   // 12/11: up between the palms/fingers of the new hand art
    [Tooltip("12/11: gap between the four sticks as a share of a stick's length.")]
    [Range(.05f, .5f)] public float heldSpacing = .2f;
    [Tooltip("12/11: seconds the yut takes to fly off after the release before it disappears.")]
    [Min(.02f)] public float flySeconds = .16f;
    [Tooltip("12/11: how far (reference pixels, 1080p) each hand moves outward during the throw.")]
    [Min(0f)] public float throwSpread = 130f;

    YutTurnManager owner; CameraDirector director; Camera cam; YutThrowPresenter presenter;
    readonly Texture2D[] frames = new Texture2D[6];
    RawImage image, imageRight; RectTransform rect, leftRect, rightRect;   // 12/11: each hand is its own half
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
        if (holder) BuildHeldView(canvasRoot);
        return true;
    }

    void BuildUi()
    {
        var root = new GameObject("ThrowHands (runtime)", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        root.transform.SetParent(transform, false);
        canvasRoot = root.transform;
        var canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 40;
        var scaler = root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 1f;
        var go = new GameObject("Hands", typeof(RectTransform));
        go.transform.SetParent(root.transform, false);
        rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, 0f); rect.pivot = new Vector2(.5f, 0f);
        float h = 1080f * heightShare, w = h * frames[0].width / Mathf.Max(1f, frames[0].height);
        rect.sizeDelta = new Vector2(w, h);
        // The picture is split down the middle so the two hands can move apart while throwing.
        image = Half("Left", 0f, out leftRect);
        imageRight = Half("Right", .5f, out rightRect);
    }
    RawImage Half(string name, float u, out RectTransform r)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(RawImage));
        go.transform.SetParent(rect, false);
        r = (RectTransform)go.transform;
        r.anchorMin = new Vector2(u, 0f); r.anchorMax = new Vector2(u + .5f, 1f);
        r.offsetMin = r.offsetMax = Vector2.zero;
        var img = go.GetComponent<RawImage>();
        img.texture = frames[0]; img.uvRect = new Rect(u, 0f, .5f, 1f);
        img.raycastTarget = false; img.enabled = false;
        return img;
    }
    void SetFrame(Texture2D t) { if (!t) return; image.texture = t; imageRight.texture = t; }
    void SetSpread(float px)
    {
        leftRect.anchoredPosition = new Vector2(-px, 0f);
        rightRect.anchoredPosition = new Vector2(px, 0f);
    }

    // 12/11: the throw sticks are usually inactive until a throw starts, so cloning them gave hidden
    // copies. The held yut is now built fresh from each stick's mesh and materials, always active.
    void BuildHeldSticks()
    {
        if (!presenter || presenter.Sticks == null || !cam) return;
        holder = new GameObject("HeldYut (runtime)").transform;
        holder.SetParent(transform, false);
        for (int i = 0; i < 4 && i < presenter.Sticks.Length; i++)
        {
            var src = presenter.Sticks[i];
            if (!src) continue;
            var stick = new GameObject("HeldStick" + i).transform;
            stick.SetParent(holder, false);
            Vector3 size = Vector3.zero;
            foreach (var mr in src.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (YutBurnVisual.IsProxy(mr) || mr.gameObject.name.Contains("(runtime)")) continue;
                // 12/11: skip the old test meshes that are switched off under the stick (Body, FlatMark).
                if (!mr.enabled || !ActiveUnder(mr.transform, src)) continue;
                var mf = mr.GetComponent<MeshFilter>();
                if (!mf || !mf.sharedMesh) continue;
                var part = new GameObject(mr.gameObject.name, typeof(MeshFilter), typeof(MeshRenderer));
                part.layer = HeldLayer;
                part.transform.SetParent(stick, false);
                // Keep the mesh's pose and scale relative to the stick root.
                part.transform.localPosition = src.InverseTransformPoint(mr.transform.position);
                part.transform.localRotation = Quaternion.Inverse(src.rotation) * mr.transform.rotation;
                part.transform.localScale = mr.transform.lossyScale;
                part.GetComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                var r = part.GetComponent<MeshRenderer>();
                r.sharedMaterials = mr.sharedMaterials;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                if (size == Vector3.zero) size = Vector3.Scale(mf.sharedMesh.bounds.size, mr.transform.lossyScale);
            }
            if (i == 0 && size != Vector3.zero)
            {
                stickAxis = size.x >= size.y && size.x >= size.z ? Vector3.right : size.y >= size.z ? Vector3.up : Vector3.forward;
                stickLength = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
            }
            held[i] = stick;
        }
        holder.gameObject.SetActive(false);
    }
    static bool ActiveUnder(Transform t, Transform root)
    {
        for (; t && t != root; t = t.parent) if (!t.gameObject.activeSelf) return false;
        return true;
    }
    // 12/11: an overlay canvas always draws over 3D, which hid the held yut behind the palms. The hands
    // canvas is now drawn by a small URP overlay camera stacked on the main camera, together with the
    // held yut (own layer): the yut sits nearer than the hand picture, so it shows in front of the hands,
    // while both still draw over the scene.
    int heldLayer = -1;
    int HeldLayer
    {
        get
        {
            if (heldLayer >= 0) return heldLayer;
            heldLayer = 31;
            for (int l = 31; l >= 8; l--) if (string.IsNullOrEmpty(LayerMask.LayerToName(l))) { heldLayer = l; break; }
            return heldLayer;
        }
    }
    Camera heldCam; Transform canvasRoot;
    [Tooltip("12/11: distance of the hand picture from the camera (the held yut must be nearer).")]
    [Min(.05f)] public float handPlaneDistance = 1.2f;
    void BuildHeldView(Transform root)
    {
        if (!cam || !root) return;
        var mainData = cam.GetComponent<UniversalAdditionalCameraData>();
        if (!mainData || mainData.renderType != CameraRenderType.Base) return;   // keep the plain overlay
        cam.cullingMask &= ~(1 << HeldLayer);
        var go = new GameObject("HandsCamera (runtime)");
        go.transform.SetParent(transform, false);
        heldCam = go.AddComponent<Camera>();
        heldCam.cullingMask = 1 << HeldLayer;
        heldCam.clearFlags = CameraClearFlags.Nothing;
        var data = go.AddComponent<UniversalAdditionalCameraData>();
        data.renderType = CameraRenderType.Overlay;
        data.renderPostProcessing = false; data.renderShadows = false;
        mainData.cameraStack.Add(heldCam);
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = HeldLayer;
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = heldCam;
        canvas.planeDistance = handPlaneDistance;
        BuildThumbs(canvas);
        SyncHeldView();
    }
    // 12/11: the two thumbs of the waiting pose (cut from hands_1, Resources/YutThrowHands/thumbs_1) are
    // drawn once more on a canvas nearer than the held yut, so the thumbs lie over the sticks.
    [Tooltip("12/11: distance of the thumb layer (must be nearer than the held yut).")]
    [Min(.02f)] public float thumbPlaneDistance = .15f;
    RawImage thumbImage; RectTransform thumbRect;
    void BuildThumbs(Canvas handsCanvas)
    {
        var tex = Resources.Load<Texture2D>("YutThrowHands/thumbs_1");
        if (!tex || !heldCam) return;
        var root = new GameObject("ThrowThumbs (runtime)", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        root.transform.SetParent(transform, false);
        root.layer = HeldLayer;
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = heldCam; canvas.planeDistance = thumbPlaneDistance;
        var src = handsCanvas.GetComponent<CanvasScaler>(); var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = src.uiScaleMode; scaler.referenceResolution = src.referenceResolution; scaler.matchWidthOrHeight = src.matchWidthOrHeight;
        var go = new GameObject("Thumbs", typeof(RectTransform), typeof(RawImage));
        go.layer = HeldLayer;
        go.transform.SetParent(root.transform, false);
        thumbRect = (RectTransform)go.transform;
        thumbRect.anchorMin = rect.anchorMin; thumbRect.anchorMax = rect.anchorMax; thumbRect.pivot = rect.pivot; thumbRect.sizeDelta = rect.sizeDelta;
        thumbImage = go.GetComponent<RawImage>();
        thumbImage.texture = tex; thumbImage.raycastTarget = false; thumbImage.enabled = false;
    }
    void SyncHeldView()
    {
        if (!heldCam || !cam) return;
        heldCam.transform.SetPositionAndRotation(cam.transform.position, cam.transform.rotation);
        heldCam.fieldOfView = cam.fieldOfView;
        heldCam.nearClipPlane = .01f; heldCam.farClipPlane = handPlaneDistance + 1f;
    }
    void OnDestroy()
    {
        if (heldCam && cam && cam.TryGetComponent(out UniversalAdditionalCameraData d)) d.cameraStack.Remove(heldCam);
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
        image.enabled = imageRight.enabled = shown > .002f;
        if (thumbImage)
        {
            thumbRect.anchoredPosition = rect.anchoredPosition;
            thumbImage.enabled = image.enabled && !throwing && holder && holder.gameObject.activeSelf;   // waiting pose only
        }

        if (throwing) PlayThrow();
        else
        {
            SetFrame(frames[0]);   // wait still on the first frame
            SetSpread(0f);
            if (want && waiting && shown > .95f && Clicked() && owner.CanThrowFromCurrentView)
            { throwing = true; released = false; throwClock = 0f; }
        }
        if (shown <= .002f && !throwing) released = false;
        // 12/11: the held yut is gone the moment the throw motion starts (no rise or fly-off).
        heldE = e; heldVisible = want && !throwing && !released;
    }
    float heldE; bool heldVisible;
    void LateUpdate()
    {
        SyncHeldView();
        UpdateHeld(heldE, heldVisible);
    }
    float releasedAt;

    void PlayThrow()
    {
        throwClock += Time.unscaledDeltaTime;
        // 12/11 art: 1 hold, 2 tighten, 3 hands up (release), 4-6 opening. Release at frame 3 -> 4.
        int f = throwClock < .07f ? 1 : throwClock < .14f ? 2 : throwClock < .24f ? 3 : throwClock < .38f ? 4 : 5;
        SetFrame(frames[f]);
        // 12/11: the hands drift apart as they swing up and open (eased, most of it by the release).
        float k = Mathf.Clamp01(throwClock / .4f);
        SetSpread(throwSpread * (1f - (1f - k) * (1f - k)));
        if (!released && throwClock >= .2f)
        {
            released = true; releasedAt = throwClock;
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
        // 12/11: the yut rises with the hands while swinging up, then flies up and away at the release.
        if (throwing)
        {
            float swing = Mathf.Clamp01(throwClock / .2f);
            vy += .08f * swing * swing;
            if (released)
            {
                float t = Mathf.Clamp01((throwClock - releasedAt) / flySeconds);
                vy += .3f * t;
                dist *= 1f + 2.5f * t;
            }
        }
        holder.position = cam.ViewportToWorldPoint(new Vector3(.5f, vy, dist));
        holder.rotation = cam.transform.rotation;
        var up = Quaternion.FromToRotation(stickAxis, Vector3.up);
        float spacing = stickLength * heldSpacing;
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
        if (imageRight) imageRight.enabled = false;
        if (thumbImage) thumbImage.enabled = false;
        if (holder) holder.gameObject.SetActive(false);
    }
}
