using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Tools > Yut Duel > Jade Look
//   1 Apply Jade Look       creates the backlit lattice wall, rim light, volume and scene settings (once)
//   2 Reapply From Rig      after editing colours on the Yut_Jade_Look object
//   3 Restore Previous Look puts fog, ambient, camera and lights back and hides the jade objects
//   4 Use Softer Preset     writes the calmer 12/4 values into the rig and reapplies
// Everything is Undo-able. Your own placed objects are never moved or deleted; the backdrop is a
// normal scene object you can move, scale or delete yourself.
public static class YutJadeLookSetup
{
    private const string Menu = "Tools/Yut Duel/Jade Look/";
    private const string Folder = "Assets/YutLook/Generated";

    // Used by YutLook2DSetup: reapply the jade rig after changing its values.
    public static YutJadeLookRig FindRigForTools() => FindRig();
    public static void ApplyRig(YutJadeLookRig rig) { if (rig != null && CanEdit()) Apply(rig); }

    private static YutJadeLookRig FindRig()
    {
        foreach (var r in Object.FindObjectsByType<YutJadeLookRig>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (r.gameObject.scene == SceneManager.GetActiveScene()) return r;
        return null;
    }
    private static bool CanEdit()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode first."); return false; }
        if (PrefabStageUtility.GetCurrentPrefabStage() != null) { Debug.LogWarning("Return to the game scene, not Prefab Mode."); return false; }
        if (Shader.Find("Universal Render Pipeline/Unlit") == null) { Debug.LogError("URP Unlit shader not found. This tool needs URP."); return false; }
        return true;
    }

    [MenuItem(Menu + "1 Apply Jade Look")]
    public static void ApplyMenu()
    {
        if (!CanEdit()) return;
        var rig = FindRig();
        if (rig == null)
        {
            var root = new GameObject("Yut_Jade_Look");
            Undo.RegisterCreatedObjectUndo(root, "Create jade look");
            rig = Undo.AddComponent<YutJadeLookRig>(root);
        }
        Undo.RecordObject(rig.gameObject, "Show jade look");
        rig.gameObject.SetActive(true);
        Apply(rig);
        Selection.activeGameObject = rig.gameObject;
        Debug.Log("Jade look applied. Move 'Jade_Backdrop' behind the character if needed, tweak colours on Yut_Jade_Look, then 2 Reapply. Save the scene.", rig);
    }

    [MenuItem(Menu + "2 Reapply From Rig")]
    public static void ReapplyMenu()
    {
        if (!CanEdit()) return;
        var rig = FindRig();
        if (rig == null) { Debug.LogWarning("Run 1 Apply Jade Look first."); return; }
        Apply(rig);
    }

    [MenuItem(Menu + "4 Use Softer Preset")]
    public static void SofterMenu()
    {
        if (!CanEdit()) return;
        var rig = FindRig();
        if (rig == null) { ApplyMenu(); return; }
        var fresh = new GameObject("tmp").AddComponent<YutJadeLookRig>();
        Undo.RecordObject(rig, "Softer jade preset");
        rig.wallColor = fresh.wallColor; rig.wainscotColor = fresh.wainscotColor; rig.woodColor = fresh.woodColor;
        rig.latticeColor = fresh.latticeColor; rig.glowColor = fresh.glowColor; rig.glowIntensity = fresh.glowIntensity;
        rig.centerWindowGlow = fresh.centerWindowGlow; rig.rimColor = fresh.rimColor; rig.rimIntensity = fresh.rimIntensity;
        rig.fillColor = fresh.fillColor; rig.fillIntensity = fresh.fillIntensity; rig.fogColor = fresh.fogColor;
        rig.ambientSky = fresh.ambientSky; rig.ambientEquator = fresh.ambientEquator; rig.ambientGround = fresh.ambientGround;
        rig.cameraBackground = fresh.cameraBackground; rig.bloomIntensity = fresh.bloomIntensity; rig.bloomThreshold = fresh.bloomThreshold;
        rig.exposure = fresh.exposure; rig.saturation = fresh.saturation; rig.contrast = fresh.contrast; rig.vignette = fresh.vignette;
        Object.DestroyImmediate(fresh.gameObject);
        rig.gameObject.SetActive(true);
        Apply(rig);
        Debug.Log("Softer jade preset applied. Save the scene.", rig);
    }

    [MenuItem(Menu + "3 Restore Previous Look")]
    public static void RestoreMenu()
    {
        if (!CanEdit()) return;
        var rig = FindRig();
        if (rig == null || !rig.hasBackup) { Debug.LogWarning("Nothing to restore."); return; }
        Undo.RecordObject(rig, "Restore look");
        RenderSettings.fog = rig.oldFog; RenderSettings.fogMode = rig.oldFogMode; RenderSettings.fogColor = rig.oldFogColor;
        RenderSettings.fogStartDistance = rig.oldFogStart; RenderSettings.fogEndDistance = rig.oldFogEnd; RenderSettings.fogDensity = rig.oldFogDensity;
        RenderSettings.ambientMode = rig.oldAmbientMode; RenderSettings.ambientLight = rig.oldAmbientLight;
        RenderSettings.ambientSkyColor = rig.oldAmbientSky; RenderSettings.ambientEquatorColor = rig.oldAmbientEquator; RenderSettings.ambientGroundColor = rig.oldAmbientGround;
        RenderSettings.ambientIntensity = rig.oldAmbientIntensity; RenderSettings.reflectionIntensity = rig.oldReflectionIntensity;
        foreach (var s in rig.savedLights) if (s.light) { Undo.RecordObject(s.light, "Restore light"); s.light.color = s.color; s.light.intensity = s.intensity; EditorUtility.SetDirty(s.light); }
        foreach (var s in rig.savedCameras)
            if (s.camera)
            {
                Undo.RecordObject(s.camera, "Restore camera"); s.camera.clearFlags = s.clearFlags; s.camera.backgroundColor = s.background;
                var data = s.camera.GetUniversalAdditionalCameraData();
                if (data) { Undo.RecordObject(data, "Restore post"); data.renderPostProcessing = s.postProcessing; EditorUtility.SetDirty(data); }
                EditorUtility.SetDirty(s.camera);
            }
        foreach (var s in rig.savedObjects) if (s.target) { Undo.RecordObject(s.target, "Restore object"); s.target.SetActive(s.active); }
        rig.savedLights.Clear(); rig.savedCameras.Clear(); rig.savedObjects.Clear(); rig.hasBackup = false;
        Undo.RecordObject(rig.gameObject, "Hide jade look");
        rig.gameObject.SetActive(false);
        EditorUtility.SetDirty(rig);
        EditorSceneManager.MarkSceneDirty(rig.gameObject.scene);
        Debug.Log("Previous look restored. The jade objects are hidden (not deleted); 1 Apply shows them again.", rig);
    }

    private static void Backup(YutJadeLookRig r)
    {
        if (r.hasBackup) return;
        r.oldFog = RenderSettings.fog; r.oldFogMode = RenderSettings.fogMode; r.oldFogColor = RenderSettings.fogColor;
        r.oldFogStart = RenderSettings.fogStartDistance; r.oldFogEnd = RenderSettings.fogEndDistance; r.oldFogDensity = RenderSettings.fogDensity;
        r.oldAmbientMode = RenderSettings.ambientMode; r.oldAmbientLight = RenderSettings.ambientLight;
        r.oldAmbientSky = RenderSettings.ambientSkyColor; r.oldAmbientEquator = RenderSettings.ambientEquatorColor; r.oldAmbientGround = RenderSettings.ambientGroundColor;
        r.oldAmbientIntensity = RenderSettings.ambientIntensity; r.oldReflectionIntensity = RenderSettings.reflectionIntensity;
        r.hasBackup = true;
    }

    private static void Apply(YutJadeLookRig r)
    {
        Undo.RecordObject(r, "Apply jade look");
        Backup(r);
        EnsureMaterials(r);
        if (r.backdrop == null) r.backdrop = BuildBackdrop(r);
        if (r.rimLight == null) r.rimLight = BuildRim(r);
        if (r.volume == null) r.volume = BuildVolume(r);

        SetColor(r.wallMaterial, r.wallColor); SetColor(r.wainscotMaterial, r.wainscotColor);
        SetColor(r.woodMaterial, r.woodColor); SetColor(r.latticeMaterial, r.latticeColor);
        SetColor(r.glowMaterial, r.glowColor * r.glowIntensity);
        // Behind the 2D character: dimmer, below bloom threshold, so the drawing's outline stays clean.
        SetColor(r.centerGlowMaterial, r.glowColor * Mathf.Max(.15f, r.glowIntensity * r.centerWindowGlow));
        var center = r.backdrop ? r.backdrop.Find("Window_Center/Glow") : null;
        if (center && center.TryGetComponent(out MeshRenderer centerRenderer) && centerRenderer.sharedMaterial != r.centerGlowMaterial)
        { Undo.RecordObject(centerRenderer, "Center glow"); centerRenderer.sharedMaterial = r.centerGlowMaterial; }

        Undo.RecordObject(r.rimLight, "Rim light");
        r.rimLight.color = r.rimColor; r.rimLight.intensity = r.rimIntensity; r.rimLight.range = r.rimRange;
        EditorUtility.SetDirty(r.rimLight);

        // Recolour the old cold-blue fill and hide the grey mist from the horror rig (saved for Restore).
        foreach (var horror in Object.FindObjectsByType<YutHorrorEnvironmentRig>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (horror.gameObject.scene != r.gameObject.scene) continue;
            if (horror.coolFill)
            {
                SaveLight(r, horror.coolFill);
                Undo.RecordObject(horror.coolFill, "Jade fill");
                horror.coolFill.color = r.fillColor; horror.coolFill.intensity = r.fillIntensity;
                EditorUtility.SetDirty(horror.coolFill);
            }
            foreach (var mist in new[] { horror.leftMist, horror.rightMist })
                if (mist) { SaveObject(r, mist.gameObject); Undo.RecordObject(mist.gameObject, "Hide mist"); mist.gameObject.SetActive(false); }
        }

        RenderSettings.fog = r.fog; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = r.fogColor;
        RenderSettings.fogStartDistance = r.fogStart; RenderSettings.fogEndDistance = Mathf.Max(r.fogStart + .1f, r.fogEnd);
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = r.ambientSky; RenderSettings.ambientEquatorColor = r.ambientEquator; RenderSettings.ambientGroundColor = r.ambientGround;
        RenderSettings.ambientIntensity = 1f; RenderSettings.reflectionIntensity = .3f;

        // Every scene camera with URP data gets post processing (the brain camera renders all views).
        foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (cam.gameObject.scene != r.gameObject.scene || cam.targetTexture != null) continue;
            SaveCamera(r, cam);
            Undo.RecordObject(cam, "Jade camera");
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = r.cameraBackground;
            var data = cam.GetUniversalAdditionalCameraData();
            if (data) { Undo.RecordObject(data, "Enable post"); data.renderPostProcessing = true; EditorUtility.SetDirty(data); }
            EditorUtility.SetDirty(cam);
        }

        var profile = r.volume.sharedProfile;
        if (profile != null)
        {
            Undo.RecordObject(profile, "Jade volume");
            if (profile.TryGet(out Bloom bloom)) { bloom.intensity.Override(r.bloomIntensity); bloom.threshold.Override(r.bloomThreshold); bloom.scatter.Override(.7f); bloom.tint.Override(new Color(.85f, 1f, .95f)); EditorUtility.SetDirty(bloom); }
            if (profile.TryGet(out Tonemapping tone)) { tone.mode.Override(TonemappingMode.Neutral); EditorUtility.SetDirty(tone); }
            if (profile.TryGet(out ColorAdjustments adjust)) { adjust.postExposure.Override(r.exposure); adjust.saturation.Override(r.saturation); adjust.contrast.Override(r.contrast); EditorUtility.SetDirty(adjust); }
            if (profile.TryGet(out Vignette vig)) { vig.intensity.Override(r.vignette); vig.smoothness.Override(.45f); vig.color.Override(new Color(.01f, .07f, .06f)); EditorUtility.SetDirty(vig); }
            EditorUtility.SetDirty(profile);
        }
        EditorUtility.SetDirty(r);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(r.gameObject.scene);
    }

    private static void SaveLight(YutJadeLookRig r, Light l)
    { if (!r.savedLights.Exists(s => s.light == l)) r.savedLights.Add(new YutJadeLookRig.LightState { light = l, color = l.color, intensity = l.intensity }); }
    private static void SaveObject(YutJadeLookRig r, GameObject g)
    { if (!r.savedObjects.Exists(s => s.target == g)) r.savedObjects.Add(new YutJadeLookRig.ObjectState { target = g, active = g.activeSelf }); }
    private static void SaveCamera(YutJadeLookRig r, Camera c)
    {
        if (r.savedCameras.Exists(s => s.camera == c)) return;
        var data = c.GetUniversalAdditionalCameraData();
        r.savedCameras.Add(new YutJadeLookRig.CameraState { camera = c, clearFlags = c.clearFlags, background = c.backgroundColor, postProcessing = data && data.renderPostProcessing });
    }

    // ---------- materials ----------
    private static void EnsureMaterials(YutJadeLookRig r)
    {
        if (!AssetDatabase.IsValidFolder("Assets/YutLook")) AssetDatabase.CreateFolder("Assets", "YutLook");
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/YutLook", "Generated");
        r.wallMaterial = r.wallMaterial ? r.wallMaterial : MakeMaterial("Jade_Wall");
        r.wainscotMaterial = r.wainscotMaterial ? r.wainscotMaterial : MakeMaterial("Jade_Wainscot");
        r.woodMaterial = r.woodMaterial ? r.woodMaterial : MakeMaterial("Jade_Wood");
        r.latticeMaterial = r.latticeMaterial ? r.latticeMaterial : MakeMaterial("Jade_Lattice");
        r.glowMaterial = r.glowMaterial ? r.glowMaterial : MakeMaterial("Jade_Glow");
        r.centerGlowMaterial = r.centerGlowMaterial ? r.centerGlowMaterial : MakeMaterial("Jade_Glow_Center");
    }
    private static Material MakeMaterial(string name)
    {
        var path = Folder + "/" + name + ".mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing) return existing;
        var m = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = name };
        AssetDatabase.CreateAsset(m, path);
        return m;
    }
    private static void SetColor(Material m, Color c)
    {
        if (!m) return;
        Undo.RecordObject(m, "Jade colour");
        m.SetColor("_BaseColor", c);
        EditorUtility.SetDirty(m);
    }

    // ---------- backdrop: dense jade wall with three backlit lattice windows (띠살 창) ----------
    private static Transform BuildBackdrop(YutJadeLookRig r)
    {
        Vector3 center = new Vector3(0f, 1.55f, 2.7f);
        var opponent = GameObject.Find("OpponentRoot");
        if (opponent) center = new Vector3(opponent.transform.position.x, 1.55f, opponent.transform.position.z + 1.6f);
        var root = new GameObject("Jade_Backdrop").transform;
        Undo.RegisterCreatedObjectUndo(root.gameObject, "Create backdrop");
        root.SetParent(r.transform, false);
        root.position = center;
        root.rotation = Quaternion.identity; // faces the default camera looking down +Z

        Block("Wall", root, new Vector3(0, 0, .06f), new Vector3(9.5f, 4.6f, .04f), r.wallMaterial);
        Block("Wainscot", root, new Vector3(0, -1.55f, .03f), new Vector3(9.5f, 1.5f, .04f), r.wainscotMaterial);
        Block("Beam_Top", root, new Vector3(0, 1.45f, 0f), new Vector3(9.5f, .14f, .08f), r.woodMaterial);
        Block("Beam_Low", root, new Vector3(0, -.8f, 0f), new Vector3(9.5f, .1f, .08f), r.woodMaterial);
        foreach (float x in new[] { -3.45f, -1.3f, 1.3f, 3.45f })
            Block("Pillar", root, new Vector3(x, 0, -.01f), new Vector3(.18f, 4.6f, .12f), r.woodMaterial);
        Window("Window_Center", root, new Vector3(0, .32f, 0), 2.1f, 2.1f, r);
        Window("Window_Left", root, new Vector3(-2.38f, .32f, 0), 1.55f, 2.0f, r);
        Window("Window_Right", root, new Vector3(2.38f, .32f, 0), 1.55f, 2.0f, r);
        return root;
    }
    private static void Window(string name, Transform parent, Vector3 pos, float w, float h, YutJadeLookRig r)
    {
        var win = new GameObject(name).transform; win.SetParent(parent, false); win.localPosition = pos;
        Block("Glow", win, new Vector3(0, 0, .02f), new Vector3(w, h, .01f), r.glowMaterial);
        float frame = .07f, z = -.005f;
        Block("Frame_T", win, new Vector3(0, h / 2, z), new Vector3(w + frame * 2, frame, .05f), r.woodMaterial);
        Block("Frame_B", win, new Vector3(0, -h / 2, z), new Vector3(w + frame * 2, frame, .05f), r.woodMaterial);
        Block("Frame_L", win, new Vector3(-w / 2, 0, z), new Vector3(frame, h, .05f), r.woodMaterial);
        Block("Frame_R", win, new Vector3(w / 2, 0, z), new Vector3(frame, h, .05f), r.woodMaterial);
        // 띠살: dense vertical bars, with three bands of tight horizontal bars.
        const float bar = .018f, step = .1f;
        int verticals = Mathf.Max(2, Mathf.RoundToInt(w / step));
        for (int i = 1; i < verticals; i++)
            Block("V", win, new Vector3(-w / 2 + i * w / verticals, 0, 0), new Vector3(bar, h, .02f), r.latticeMaterial);
        foreach (float band in new[] { .32f, 0f, -.32f })
            for (int k = -1; k <= 1; k++)
                Block("H", win, new Vector3(0, band * h + k * .045f, -.004f), new Vector3(w, bar, .02f), r.latticeMaterial);
    }
    private static void Block(string name, Transform parent, Vector3 pos, Vector3 size, Material m)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = name; g.transform.SetParent(parent, false);
        g.transform.localPosition = pos; g.transform.localScale = size;
        Object.DestroyImmediate(g.GetComponent<Collider>());
        var mr = g.GetComponent<MeshRenderer>();
        mr.sharedMaterial = m; mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
    }

    private static Light BuildRim(YutJadeLookRig r)
    {
        var g = new GameObject("Jade_Rim_Light");
        Undo.RegisterCreatedObjectUndo(g, "Create rim light");
        g.transform.SetParent(r.transform, false);
        var opponent = GameObject.Find("OpponentRoot");
        Vector3 p = opponent ? opponent.transform.position : new Vector3(0, 1f, 1.1f);
        g.transform.position = p + new Vector3(0, 1.1f, .9f);
        var l = g.AddComponent<Light>();
        l.type = LightType.Point; l.shadows = LightShadows.None; l.lightmapBakeType = LightmapBakeType.Realtime;
        return l;
    }

    private static Volume BuildVolume(YutJadeLookRig r)
    {
        var g = new GameObject("Jade_Look_Volume");
        Undo.RegisterCreatedObjectUndo(g, "Create volume");
        g.transform.SetParent(r.transform, false);
        var v = g.AddComponent<Volume>();
        v.isGlobal = true; v.priority = 10f; v.weight = 1f;
        var path = Folder + "/Jade_Look_Profile.asset";
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            AssetDatabase.AddObjectToAsset(profile.Add<Bloom>(true), profile);
            AssetDatabase.AddObjectToAsset(profile.Add<Tonemapping>(true), profile);
            AssetDatabase.AddObjectToAsset(profile.Add<ColorAdjustments>(true), profile);
            AssetDatabase.AddObjectToAsset(profile.Add<Vignette>(true), profile);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
        }
        v.sharedProfile = profile;
        return v;
    }
}
