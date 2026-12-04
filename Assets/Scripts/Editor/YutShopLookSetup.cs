using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Tools > Yut Duel > Shop > 1 Apply Painted Shop / 2 Revert Painted Shop   (12/5)
// Shop_BackDrop2D gets the painted maroon bookcase (Assets/YutLook/Shop/ShopBackdrop.png, unlit) and
// CounterTop (the stall) gets the same painted wood as the table (Assets/YutLook/Shop/CounterWood.png) on
// Yut/Toon Prop, so the lit top and the darker front edge read apart; URP Unlit if that shader is missing.
// The renderers' previous materials are remembered as tags on the new materials, so 2 restores them.
public static class YutShopLookSetup
{
    const string Menu = "Tools/Yut Duel/Shop/";
    const string Folder = "Assets/YutLook/Shop";
    const string Tex = Folder + "/ShopBackdrop.png";
    const string BackMat = Folder + "/YutShopBackdrop.mat";
    const string CounterMat = Folder + "/YutShopCounter.mat";
    const string CounterTex = Folder + "/CounterWood.png";
    const string Tag = "YutPrevMaterial";

    [MenuItem(Menu + "1 Apply Painted Shop")]
    public static void Apply()
    {
        if (!CanEdit(out var backdrop, out var counter)) return;
        var importer = AssetImporter.GetAtPath(Tex) as TextureImporter;
        if (!importer) { Debug.LogError("Painted shop texture not found: " + Tex); return; }
        if (importer.wrapMode != TextureWrapMode.Clamp || importer.maxTextureSize != 4096)
        {
            importer.wrapMode = TextureWrapMode.Clamp; importer.maxTextureSize = 4096;
            importer.mipmapEnabled = true; importer.SaveAndReimport();
        }
        var unlit = Shader.Find("Universal Render Pipeline/Unlit");
        var back = GetOrCreate(BackMat, unlit);
        back.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Tex));
        back.SetColor("_BaseColor", Color.white);
        Swap(backdrop, back);

        if (counter)
        {
            var ci = AssetImporter.GetAtPath(CounterTex) as TextureImporter;
            if (ci && (ci.wrapMode != TextureWrapMode.Clamp || ci.maxTextureSize != 4096))
            {
                ci.wrapMode = TextureWrapMode.Clamp; ci.maxTextureSize = 4096;
                ci.mipmapEnabled = true; ci.anisoLevel = 4; ci.SaveAndReimport();
            }
            var toon = Shader.Find("Yut/Toon Prop");
            var c = GetOrCreate(CounterMat, toon ? toon : unlit);
            c.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(CounterTex));
            c.SetColor("_BaseColor", Color.white);
            if (toon)
            {
                // Painting already carries its light; the shader only darkens faces turned away (the front edge).
                c.SetColor("_ShadowTint", new Color(.62f, .55f, .55f));
                c.SetColor("_LitTint", Color.white);
                c.SetFloat("_MidLevel", .75f);
                c.SetFloat("_LightColorInfluence", 0f);
                c.SetFloat("_AmbientWeight", .15f);
                c.SetFloat("_Saturation", 1f);
                c.SetColor("_OutlineColor", new Color(.10f, .07f, .08f));
                c.SetFloat("_OutlineWidth", 1.8f);
                c.SetFloat("_DetailFlatten", 0f);
            }
            Swap(counter, c);
        }
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(backdrop.gameObject.scene);
        Debug.Log("Painted shop applied (backdrop" + (counter ? " + counter" : "") + "). Save the scene. Undo with 2 Revert Painted Shop.", backdrop);
    }

    [MenuItem(Menu + "2 Revert Painted Shop")]
    public static void Revert()
    {
        if (!CanEdit(out var backdrop, out var counter)) return;
        int n = Restore(backdrop) + Restore(counter);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(backdrop.gameObject.scene);
        Debug.Log(n > 0 ? "Shop restored (" + n + " renderer(s)). Save the scene." : "Painted shop is not applied.", backdrop);
    }

    static bool CanEdit(out Renderer backdrop, out Renderer counter)
    {
        backdrop = counter = null;
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode first."); return false; }
        var stage = GameObject.Find("ShopStage");
        if (!stage) { Debug.LogWarning("ShopStage not found in the open scene."); return false; }
        var b = stage.transform.Find("Shop_BackDrop2D");
        var c = stage.transform.Find("CounterTop");
        backdrop = b ? b.GetComponent<Renderer>() : null;
        counter = c ? c.GetComponent<Renderer>() : null;
        if (!backdrop) { Debug.LogWarning("ShopStage/Shop_BackDrop2D not found."); return false; }
        return true;
    }

    static Material GetOrCreate(string path, Shader shader)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m) { if (shader && m.shader != shader) m.shader = shader; return m; }
        if (!AssetDatabase.IsValidFolder("Assets/YutLook")) AssetDatabase.CreateFolder("Assets", "YutLook");
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/YutLook", "Shop");
        m = new Material(shader);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static void Swap(Renderer r, Material m)
    {
        if (r.sharedMaterial == m) return;
        Undo.RecordObject(r, "Painted shop");
        m.SetOverrideTag(Tag, r.sharedMaterial ? AssetDatabase.GetAssetPath(r.sharedMaterial) : "");
        EditorUtility.SetDirty(m);
        r.sharedMaterial = m;
    }

    static int Restore(Renderer r)
    {
        if (!r || !r.sharedMaterial) return 0;
        var m = r.sharedMaterial;
        string path = AssetDatabase.GetAssetPath(m);
        if (path != BackMat && path != CounterMat) return 0;
        string prev = m.GetTag(Tag, false, "");
        var old = prev != "" ? AssetDatabase.LoadAssetAtPath<Material>(prev) : null;
        if (!old) { Debug.LogWarning("Previous material for " + r.name + " not found (" + prev + ").", r); return 0; }
        Undo.RecordObject(r, "Revert painted shop");
        r.sharedMaterial = old;
        return 1;
    }
}
