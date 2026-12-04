using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Tools > Yut Duel > Look 2D   (12/4: make the 2D drawing sit in the scene; every step can be reverted)
//   1 Apply 2D Look              darker, calmer jade background with the window behind the character
//                                nearly off; character 1.3x and a little closer with the Yut/Character
//                                Sprite shader; old saved-results box moved under the coins; HUD frames
//                                made solid.
//   2 Revert 2D Look             puts every value above back exactly as it was before step 1.
//   3 Build Background From Layers  places PNG layers from Assets/YutLook/Background (painted background)
//   4 Remove Background Layers   deletes them and shows the jade backdrop again.
// Painting guide: ArtGuides/Background_Guide_3840x2160.png in the project folder.
public static class YutLook2DSetup
{
    const string Menu = "Tools/Yut Duel/Look 2D/";
    const string Generated = "Assets/YutLook/Generated";
    const string ShaderName = "Yut/Character Sprite";
    const string CharacterMat = Generated + "/YutCharacter2D.mat";
    const string LayerFolder = "Assets/YutLook/Background";
    // 1.3x bigger, 0.1 m closer and 0.25 m lower: face and torso grow, the head stays below the turn plate
    // (about 15% from the top) and the extra height disappears behind the table.
    const float CharacterScale = 1.3f, CharacterCloser = .1f, CharacterLower = .25f;

    static YutLook2DRig Rig(bool create)
    {
        foreach (var r in Object.FindObjectsByType<YutLook2DRig>(FindObjectsInactive.Include, FindObjectsSortMode.None)) return r;
        if (!create) return null;
        var go = new GameObject("Yut_Look2D");
        Undo.RegisterCreatedObjectUndo(go, "Create Look 2D rig");
        return Undo.AddComponent<YutLook2DRig>(go);
    }
    static bool CanEdit()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode first."); return false; }
        if (!Shader.Find(ShaderName)) { Debug.LogError("Shader '" + ShaderName + "' not found (Assets/YutLook/Shaders)."); return false; }
        return true;
    }

    // ---------------- 1 Apply ----------------
    [MenuItem(Menu + "1 Apply 2D Look")]
    public static void Apply()
    {
        if (!CanEdit()) return;
        var rig = Rig(true);
        if (rig.applied) { Debug.Log("2D look is already applied. Use 2 Revert first to re-apply from scratch.", rig); return; }
        Undo.RecordObject(rig, "Apply 2D look");

        // Background: windows below the character's brightness, less saturated, centre window almost off.
        var jade = YutJadeLookSetup.FindRigForTools();
        if (jade)
        {
            var b = rig.jadeBefore;
            b.wallColor = jade.wallColor; b.wainscotColor = jade.wainscotColor; b.latticeColor = jade.latticeColor;
            b.glowColor = jade.glowColor; b.glowIntensity = jade.glowIntensity; b.centerWindowGlow = jade.centerWindowGlow;
            b.bloomIntensity = jade.bloomIntensity; b.exposure = jade.exposure; b.saturation = jade.saturation;
            Undo.RecordObject(jade, "Calmer background");
            jade.wallColor = new Color(.04f, .13f, .12f);
            jade.wainscotColor = new Color(.025f, .085f, .08f);
            jade.latticeColor = new Color(.02f, .055f, .05f);
            jade.glowColor = new Color(.27f, .45f, .42f);
            jade.glowIntensity = 1.0f;
            jade.centerWindowGlow = .12f;
            jade.bloomIntensity = .3f;
            jade.exposure = -.05f;
            jade.saturation = 0f;
            YutJadeLookSetup.ApplyRig(jade);
        }
        else Debug.LogWarning("No jade backdrop found (Tools > Yut Duel > Jade Look). Background step skipped.");

        // Character: bigger, a little closer, scene-aware shader.
        var character = FindCharacter();
        if (!character) { YutCharacterSetup.Place(); character = FindCharacter(); }
        if (character)
        {
            var c = rig.characterBefore;
            c.renderer = character; c.localPosition = character.transform.localPosition;
            c.localScale = character.transform.localScale; c.material = character.sharedMaterial;
            Undo.RecordObject(character.transform, "Character size");
            character.transform.localScale = c.localScale * CharacterScale;
            character.transform.position += Vector3.back * CharacterCloser + Vector3.down * CharacterLower;
            Undo.RecordObject(character, "Character shader");
            character.sharedMaterial = CharacterMaterial();
        }
        else Debug.LogWarning("Opponent2D not found; character step skipped.");

        // HUD: move the old saved-results box below the coins, make frames solid.
        var hud = Object.FindFirstObjectByType<YutDraftHud>(FindObjectsInactive.Include);
        if (hud)
        {
            rig.hudBankMovedBefore = hud.moveResultBankBelow;
            Undo.RecordObject(hud, "Move result box");
            hud.moveResultBankBelow = true;
            foreach (var name in new[] { "CandleTally", "CoinCounter" })
            {
                var frame = hud.transform.Find(name);
                if (!frame || !frame.TryGetComponent(out Image image)) continue;
                rig.framesBefore.Add(new YutLook2DRig.ImageState { image = image, color = image.color });
                Undo.RecordObject(image, "Solid frame");
                image.color = new Color(.78f, .78f, .78f, 1f);
                // A solid dark card behind the hand-drawn frame so the lattice no longer shows through.
                var back = new GameObject("Solid Backing (Look 2D)", typeof(RectTransform), typeof(Image));
                Undo.RegisterCreatedObjectUndo(back, "Solid backing");
                var rect = (RectTransform)back.transform;
                rect.SetParent(frame, false); rect.SetAsFirstSibling();
                rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
                rect.offsetMin = new Vector2(10, 10); rect.offsetMax = new Vector2(-10, -10);
                var bg = back.GetComponent<Image>(); bg.color = new Color(.06f, .07f, .07f, .94f); bg.raycastTarget = false;
                rig.createdObjects.Add(back);
            }
            EditorUtility.SetDirty(hud);
        }

        rig.applied = true;
        EditorUtility.SetDirty(rig);
        EditorSceneManager.MarkSceneDirty(rig.gameObject.scene);
        Debug.Log("2D look applied. Tweak the material Assets/YutLook/Generated/YutCharacter2D.mat live in Play mode. 2 Revert undoes everything. Save the scene.", rig);
    }

    // ---------------- 2 Revert ----------------
    [MenuItem(Menu + "2 Revert 2D Look")]
    public static void Revert()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode first."); return; }
        var rig = Rig(false);
        if (!rig || !rig.applied) { Debug.Log("2D look is not applied; nothing to revert."); return; }
        Undo.RecordObject(rig, "Revert 2D look");

        var jade = YutJadeLookSetup.FindRigForTools();
        if (jade)
        {
            var b = rig.jadeBefore;
            Undo.RecordObject(jade, "Restore background");
            jade.wallColor = b.wallColor; jade.wainscotColor = b.wainscotColor; jade.latticeColor = b.latticeColor;
            jade.glowColor = b.glowColor; jade.glowIntensity = b.glowIntensity; jade.centerWindowGlow = b.centerWindowGlow;
            jade.bloomIntensity = b.bloomIntensity; jade.exposure = b.exposure; jade.saturation = b.saturation;
            YutJadeLookSetup.ApplyRig(jade);
        }
        var c = rig.characterBefore;
        if (c.renderer)
        {
            Undo.RecordObject(c.renderer.transform, "Restore character");
            c.renderer.transform.localPosition = c.localPosition; c.renderer.transform.localScale = c.localScale;
            Undo.RecordObject(c.renderer, "Restore material");
            c.renderer.sharedMaterial = c.material;
        }
        var hud = Object.FindFirstObjectByType<YutDraftHud>(FindObjectsInactive.Include);
        if (hud) { Undo.RecordObject(hud, "Restore result box"); hud.moveResultBankBelow = rig.hudBankMovedBefore; EditorUtility.SetDirty(hud); }
        foreach (var f in rig.framesBefore) if (f.image) { Undo.RecordObject(f.image, "Restore frame"); f.image.color = f.color; }
        foreach (var g in rig.createdObjects) if (g) Undo.DestroyObjectImmediate(g);
        rig.framesBefore.Clear(); rig.createdObjects.Clear();
        rig.characterBefore = new YutLook2DRig.CharacterState();
        rig.applied = false;
        EditorUtility.SetDirty(rig);
        EditorSceneManager.MarkSceneDirty(rig.gameObject.scene);
        Debug.Log("2D look reverted to the previous state. Save the scene.", rig);
    }

    // ---------------- 3 / 4 Painted background layers ----------------
    // Put full-canvas PNGs (3840x2160 recommended, same canvas for every layer) in Assets/YutLook/Background.
    // File name order = depth: the first file is farthest. A name containing "glow" is drawn brighter
    // (Bloom picks it up). Files starting with "_" are ignored.
    [MenuItem(Menu + "3 Build Background From Layers")]
    public static void BuildLayers()
    {
        if (!CanEdit()) return;
        if (!AssetDatabase.IsValidFolder(LayerFolder)) { Directory.CreateDirectory(LayerFolder); AssetDatabase.Refresh(); }
        var files = new List<string>();
        foreach (var path in Directory.GetFiles(LayerFolder, "*.png"))
            if (!Path.GetFileName(path).StartsWith("_")) files.Add(path.Replace('\\', '/'));
        files.Sort(System.StringComparer.OrdinalIgnoreCase);
        if (files.Count == 0) { Debug.LogWarning("No PNG layers in " + LayerFolder + ". See ArtGuides/Background_Guide_3840x2160.png."); return; }

        var rig = Rig(true);
        Undo.RecordObject(rig, "Build background layers");
        if (rig.backgroundLayers) Undo.DestroyObjectImmediate(rig.backgroundLayers.gameObject);

        GetDefaultView(out Vector3 camPos, out Quaternion camRot, out float fov, out float aspect);
        var root = new GameObject("Painted Background (Look 2D)").transform;
        Undo.RegisterCreatedObjectUndo(root.gameObject, "Background layers");
        root.SetParent(rig.transform, false);
        rig.backgroundLayers = root;

        const float far = 3.6f, step = .25f, overscan = 1.12f; // distance from the table centre plane (z) in metres
        for (int i = 0; i < files.Count; i++)
        {
            var sprite = ImportLayer(files[i]);
            if (!sprite) continue;
            float z = Mathf.Max(2.3f, far - step * i); // always behind the character (z ~1.3)
            float distance = Vector3.Dot(new Vector3(0, 0, z) - camPos, camRot * Vector3.forward);
            float height = 2f * distance * Mathf.Tan(fov * .5f * Mathf.Deg2Rad) * overscan;
            float width = height * aspect;
            var go = new GameObject(Path.GetFileNameWithoutExtension(files[i]));
            go.transform.SetParent(root, false);
            Vector3 centre = camPos + camRot * Vector3.forward * distance;
            go.transform.SetPositionAndRotation(centre, camRot);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            Vector2 size = sprite.bounds.size;
            go.transform.localScale = new Vector3(width / Mathf.Max(.001f, size.x), height / Mathf.Max(.001f, size.y), 1f);
            sr.sharedMaterial = LayerMaterial(files[i].ToLowerInvariant().Contains("glow"));
            sr.sortingOrder = -100 + i;
        }

        // Hide the procedural jade wall while painted layers exist (remembered for step 4).
        var jade = YutJadeLookSetup.FindRigForTools();
        if (jade && jade.backdrop)
        {
            rig.backdropActiveBefore = jade.backdrop.gameObject.activeSelf;
            Undo.RecordObject(jade.backdrop.gameObject, "Hide jade backdrop");
            jade.backdrop.gameObject.SetActive(false);
        }
        EditorUtility.SetDirty(rig);
        EditorSceneManager.MarkSceneDirty(rig.gameObject.scene);
        Selection.activeObject = root.gameObject;
        Debug.Log($"{files.Count} background layer(s) placed to fill the default view. Save the scene.", root);
    }

    [MenuItem(Menu + "4 Remove Background Layers")]
    public static void RemoveLayers()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode first."); return; }
        var rig = Rig(false);
        if (!rig || !rig.backgroundLayers) { Debug.Log("No painted background layers to remove."); return; }
        Undo.RecordObject(rig, "Remove background layers");
        Undo.DestroyObjectImmediate(rig.backgroundLayers.gameObject);
        rig.backgroundLayers = null;
        var jade = YutJadeLookSetup.FindRigForTools();
        if (jade && jade.backdrop) { Undo.RecordObject(jade.backdrop.gameObject, "Show jade backdrop"); jade.backdrop.gameObject.SetActive(rig.backdropActiveBefore); }
        EditorUtility.SetDirty(rig);
        EditorSceneManager.MarkSceneDirty(rig.gameObject.scene);
        Debug.Log("Painted background removed; jade backdrop restored.", rig);
    }

    // ---------------- helpers ----------------
    static SpriteRenderer FindCharacter()
    {
        var root = GameObject.Find("OpponentRoot");
        var t = root ? root.transform.Find("Opponent2D") : null;
        return t ? t.GetComponent<SpriteRenderer>() : null;
    }
    static void EnsureFolder()
    {
        if (!AssetDatabase.IsValidFolder("Assets/YutLook")) AssetDatabase.CreateFolder("Assets", "YutLook");
        if (!AssetDatabase.IsValidFolder(Generated)) AssetDatabase.CreateFolder("Assets/YutLook", "Generated");
    }
    static Material CharacterMaterial()
    {
        EnsureFolder();
        var m = AssetDatabase.LoadAssetAtPath<Material>(CharacterMat);
        if (m) return m;
        m = new Material(Shader.Find(ShaderName)) { name = "YutCharacter2D" };
        AssetDatabase.CreateAsset(m, CharacterMat);
        AssetDatabase.SaveAssets();
        return m;
    }
    static Material LayerMaterial(bool glow)
    {
        EnsureFolder();
        string path = Generated + (glow ? "/YutBackgroundGlow.mat" : "/YutBackground.mat");
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m) return m;
        m = new Material(Shader.Find(ShaderName)) { name = Path.GetFileNameWithoutExtension(path) };
        m.SetFloat("_RimStrength", 0f); m.SetFloat("_FadeAmount", 0f);
        m.SetFloat("_TintAmount", 0f); m.SetFloat("_Saturation", 1f);
        m.SetFloat("_WhitePoint", 1f); m.SetFloat("_Brightness", glow ? 1.8f : 1f);
        AssetDatabase.CreateAsset(m, path);
        AssetDatabase.SaveAssets();
        return m;
    }
    static Sprite ImportLayer(string path)
    {
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) return null;
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.maxTextureSize = 4096;
        importer.spritePixelsPerUnit = 1000f;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
    // CM_Default pose and lens (read without a compile-time Cinemachine dependency); falls back to the 12/4 values.
    static void GetDefaultView(out Vector3 pos, out Quaternion rot, out float fov, out float aspect)
    {
        pos = new Vector3(0f, 1.5f, -2.2f); rot = Quaternion.Euler(6f, 0f, 0f); fov = 45f; aspect = 16f / 9f;
        var cm = GameObject.Find("CM_Default");
        if (!cm) return;
        pos = cm.transform.position; rot = cm.transform.rotation;
        var component = cm.GetComponent("CinemachineCamera");
        var lensField = component ? component.GetType().GetField("Lens") : null;
        var lens = lensField != null ? lensField.GetValue(component) : null;
        var fovField = lens != null ? lens.GetType().GetField("FieldOfView") : null;
        if (fovField != null) fov = (float)fovField.GetValue(lens);
    }
}
