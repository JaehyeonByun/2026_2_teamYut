using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

// Tools > Yut Duel > Look 2D > Blend Test   (12/8: trying every idea for mixing the 2D opponent with
// the 3D room, including the ones that may not suit the style). Each item switches on and off on its own.
//   1 Character Scene Light + Normal   the opponent takes colour/strength from the real scene lights;
//                                      an auto-made pillow normal map bends the light round her shape
//   2 Shadows                          a dark copy of her on the wall behind + a soft shadow on the table
//   3 Paper Grain                      paper fibres + flickering film grain over the whole screen (under the HUD)
//   4 Background Blur                  blurs the painted background layers (depth-of-field look)
//   5 Chromatic Aberration             colour fringing + a little lens distortion at the screen edges
public static class YutBlendTestSetup
{
    const string Menu = "Tools/Yut Duel/Look 2D/Blend Test/";
    const string Gen = "Assets/YutLook/Generated";
    const string NormalTex = "Assets/YutUI/Characters/opponent_temp_normal.png";
    const string LitMat = Gen + "/YutCharacterLit.mat";
    const string ShadowMat = Gen + "/YutShadowSprite.mat";
    const string ContactTex = Gen + "/ContactShadow.png";
    const string GrainTex = Gen + "/PaperGrain.png";
    const string ProfilePath = Gen + "/YutBlendTest_Profile.asset";
    const string PrevTag = "YutLitPrevMat";
    const string WallShadow = "Opponent2D_WallShadow", ContactShadow = "Opponent2D_ContactShadow";
    const string GrainName = "YutPaperGrainCanvas", VolumeName = "YutBlendTestVolume";

    // ---------------- 1 ----------------
    [MenuItem(Menu + "1 Character Scene Light + Normal On-Off")]
    public static void ToggleLight()
    {
        if (!Ready(out var sr)) return;
        var shader = Shader.Find("Yut/Character Sprite");
        if (!shader) { Debug.LogError("Yut/Character Sprite shader not found."); return; }
        var mat = sr.sharedMaterial;
        bool usesShader = mat && mat.shader == shader;
        if (usesShader && mat.HasProperty("_LightAmount") && mat.GetFloat("_LightAmount") > 0f)
        {
            Undo.RecordObject(mat, "Scene light off"); Undo.RecordObject(sr, "Scene light off");
            string prev = mat.GetTag(PrevTag, false, "");
            mat.SetFloat("_LightAmount", 0f); mat.SetOverrideTag(PrevTag, "");
            if (prev != "") { var p = AssetDatabase.LoadAssetAtPath<Material>(prev); if (p) sr.sharedMaterial = p; }
            Done(mat, sr, "Scene light off.");
            return;
        }
        if (!usesShader)
        {
            // Plain unlit or another material: switch to a neutral copy of the character shader.
            var lit = AssetDatabase.LoadAssetAtPath<Material>(LitMat);
            if (!lit) { lit = new Material(shader) { name = "YutCharacterLit" }; AssetDatabase.CreateAsset(lit, LitMat); }
            lit.SetFloat("_Saturation", 1f); lit.SetFloat("_TintAmount", 0f); lit.SetFloat("_WhitePoint", 1f);
            lit.SetFloat("_Brightness", 1f); lit.SetFloat("_RimStrength", 0f); lit.SetFloat("_FadeAmount", 0f);
            lit.SetFloat("_HardLightAmount", 0f); lit.SetFloat("_InkAmount", 1f);
            Undo.RecordObject(lit, "Scene light"); Undo.RecordObject(sr, "Scene light");
            lit.SetOverrideTag(PrevTag, mat ? AssetDatabase.GetAssetPath(mat) : "");
            sr.sharedMaterial = lit; mat = lit;
        }
        if (!mat.HasProperty("_LightAmount")) { Debug.LogError("Character shader has no scene light yet. Check the Console for shader errors."); return; }
        var ni = AssetImporter.GetAtPath(NormalTex) as TextureImporter;
        if (ni && ni.textureType != TextureImporterType.NormalMap) { ni.textureType = TextureImporterType.NormalMap; ni.SaveAndReimport(); }
        Undo.RecordObject(mat, "Scene light");
        mat.SetTexture("_NormalMap", AssetDatabase.LoadAssetAtPath<Texture2D>(NormalTex));
        mat.SetFloat("_LightAmount", 1f);
        if (mat.GetFloat("_LightScale") <= 0f) mat.SetFloat("_LightScale", 1f);
        Done(mat, sr, "Scene light on (tune Scene light: ambient floor / strength and Normal map strength on " + mat.name + ").");
    }

    // ---------------- 2 ----------------
    [MenuItem(Menu + "2 Shadows On-Off")]
    public static void ToggleShadows()
    {
        if (!Ready(out var sr)) return;
        var parent = sr.transform.parent;
        var wall = parent ? parent.Find(WallShadow) : null;
        var contact = GameObject.Find(ContactShadow);
        if (wall || contact)
        {
            if (wall) Undo.DestroyObjectImmediate(wall.gameObject);
            if (contact) Undo.DestroyObjectImmediate(contact);
            Dirty(sr, "Shadows removed.");
            return;
        }
        var mat = ShadowMaterial();
        // Dark copy on the wall: further back, a little right and down (light from the front-left candles).
        var w = new GameObject(WallShadow, typeof(SpriteRenderer), typeof(YutSpriteShadow));
        Undo.RegisterCreatedObjectUndo(w, "Shadows");
        w.transform.SetParent(parent, false);
        w.transform.localScale = sr.transform.localScale;
        w.transform.rotation = sr.transform.rotation;
        w.transform.position = sr.transform.position + new Vector3(.09f, -.04f, .6f);
        var wr = w.GetComponent<SpriteRenderer>();
        wr.sprite = sr.sprite; wr.sharedMaterial = mat; wr.color = new Color(0, 0, 0, .35f);
        wr.sortingOrder = sr.sortingOrder - 1;
        w.GetComponent<YutSpriteShadow>().source = sr;

        // Soft shadow lying on the table along its back edge, under her.
        var ci = AssetImporter.GetAtPath(ContactTex) as TextureImporter;
        if (ci && (ci.textureType != TextureImporterType.Sprite || ci.spritePixelsPerUnit != 512))
        {
            ci.textureType = TextureImporterType.Sprite; ci.spriteImportMode = SpriteImportMode.Single;
            ci.spritePixelsPerUnit = 512; ci.alphaIsTransparency = true; ci.mipmapEnabled = false; ci.SaveAndReimport();
        }
        float topY = .827f, backZ = 1.05f;
        var table = FindTable();
        if (table) { topY = table.bounds.max.y + .002f; backZ = table.bounds.max.z - .15f; }
        var c = new GameObject(ContactShadow, typeof(SpriteRenderer));
        Undo.RegisterCreatedObjectUndo(c, "Shadows");
        c.transform.position = new Vector3(sr.bounds.center.x, topY, backZ);
        c.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        float width = Mathf.Max(.4f, sr.bounds.size.x * .9f);
        c.transform.localScale = new Vector3(width, .35f / .375f, 1f);   // sprite is 1 x 0.375 units
        var cr = c.GetComponent<SpriteRenderer>();
        cr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(ContactTex); cr.sharedMaterial = mat;
        cr.color = new Color(0, 0, 0, .55f);
        Dirty(sr, "Shadows on: " + WallShadow + " (move/alpha freely) and " + ContactShadow + " on the table.");
    }

    // ---------------- 3 ----------------
    [MenuItem(Menu + "3 Paper Grain On-Off")]
    public static void ToggleGrain()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode first."); return; }
        var existing = GameObject.Find(GrainName);
        if (existing) { var s = existing.scene; Undo.DestroyObjectImmediate(existing); EditorSceneManager.MarkSceneDirty(s); Debug.Log("Paper grain removed. Save the scene."); return; }
        var gi = AssetImporter.GetAtPath(GrainTex) as TextureImporter;
        if (gi && (gi.wrapMode != TextureWrapMode.Repeat || gi.mipmapEnabled))
        { gi.wrapMode = TextureWrapMode.Repeat; gi.mipmapEnabled = false; gi.alphaIsTransparency = true; gi.SaveAndReimport(); }
        var root = new GameObject(GrainName, typeof(RectTransform), typeof(Canvas));
        Undo.RegisterCreatedObjectUndo(root, "Paper grain");
        var canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = -99;                     // above the edge darkness (-100), below every HUD canvas
        var img = new GameObject("Grain", typeof(RectTransform), typeof(RawImage), typeof(YutGrainJitter));
        img.transform.SetParent(root.transform, false);
        var rt = (RectTransform)img.transform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        var raw = img.GetComponent<RawImage>(); raw.texture = AssetDatabase.LoadAssetAtPath<Texture2D>(GrainTex); raw.raycastTarget = false;
        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = img;
        Debug.Log("Paper grain on. Strength: RawImage colour alpha; size: Tile Pixels. Save the scene.", img);
    }

    // ---------------- 4 ----------------
    [MenuItem(Menu + "4 Background Blur On-Off")]
    public static void ToggleBlur()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode first."); return; }
        int n = 0; bool on = false;
        foreach (var path in new[] { Gen + "/YutBackground.mat", Gen + "/YutBackgroundGlow.mat" })
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m || !m.HasProperty("_BlurRadius")) continue;
            Undo.RecordObject(m, "Background blur");
            on = m.GetFloat("_BlurRadius") <= 0f;
            m.SetFloat("_BlurRadius", on ? 5f : 0f);
            EditorUtility.SetDirty(m); n++;
        }
        AssetDatabase.SaveAssets(); SceneView.RepaintAll();
        Debug.Log(n == 0 ? "No background layer material found (run Look 2D > 3 Build Background From Layers first)."
            : "Background blur " + (on ? "on (Blur radius 5 on YutBackground)." : "off."));
    }

    // ---------------- 5 ----------------
    [MenuItem(Menu + "5 Chromatic Aberration On-Off")]
    public static void ToggleAberration()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode first."); return; }
        var existing = GameObject.Find(VolumeName);
        if (existing) { var s = existing.scene; Undo.DestroyObjectImmediate(existing); EditorSceneManager.MarkSceneDirty(s); Debug.Log("Chromatic aberration removed. Save the scene."); return; }
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
        if (!profile)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, ProfilePath);
            var ca = profile.Add<ChromaticAberration>(true); ca.intensity.Override(.3f);
            var ld = profile.Add<LensDistortion>(true); ld.intensity.Override(-.08f);
            foreach (var c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
            AssetDatabase.SaveAssets();
        }
        var go = new GameObject(VolumeName, typeof(Volume));
        Undo.RegisterCreatedObjectUndo(go, "Chromatic aberration");
        var v = go.GetComponent<Volume>(); v.isGlobal = true; v.priority = 50; v.sharedProfile = profile;
        EditorSceneManager.MarkSceneDirty(go.scene);
        Selection.activeObject = profile;
        Debug.Log("Chromatic aberration + slight lens distortion on (edit them on YutBlendTest_Profile). Save the scene.", go);
    }

    // ---------------- helpers ----------------
    static bool Ready(out SpriteRenderer sr)
    {
        sr = null;
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode first."); return false; }
        var root = GameObject.Find("OpponentRoot");
        var t = root ? root.transform.Find("Opponent2D") : null;
        sr = t ? t.GetComponent<SpriteRenderer>() : null;
        if (!sr) Debug.LogWarning("Opponent2D not found under OpponentRoot.");
        return sr;
    }
    static Material ShadowMaterial()
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(ShadowMat);
        if (m) return m;
        var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
        m = new Material(shader) { name = "YutShadowSprite" };
        AssetDatabase.CreateAsset(m, ShadowMat);
        return m;
    }
    static Renderer FindTable()
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Models_3D/RoughWoodTable/Generated/RoughWood.mat");
        if (!mat) return null;
        foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            if (r.sharedMaterial == mat) return r;
        return null;
    }
    static void Done(Material m, SpriteRenderer sr, string msg)
    {
        EditorUtility.SetDirty(m); AssetDatabase.SaveAssets(); Dirty(sr, msg);
    }
    static void Dirty(SpriteRenderer sr, string msg)
    {
        EditorSceneManager.MarkSceneDirty(sr.gameObject.scene); SceneView.RepaintAll();
        Debug.Log(msg + " Save the scene.", sr);
    }
}
