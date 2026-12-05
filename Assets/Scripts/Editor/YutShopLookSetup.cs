using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Tools > Yut Duel > Shop > 1 Apply Painted Shop / 2 Revert Painted Shop   (12/5)
// Shop_BackDrop2D gets the painted maroon bookcase (Assets/YutLook/Shop/ShopBackdrop.png, unlit) and
// CounterTop (the stall) gets the same painted wood as the table (Assets/YutLook/Shop/CounterWood.png) on
// Yut/Toon Prop, so the lit top and the darker front edge read apart; URP Unlit if that shader is missing.
// The renderers' previous materials are remembered as tags on the new materials, so 2 restores them.
// 3 Use 2D Counter + Level Camera (12/6): hides the 3D CounterTop mesh (its collider stays), stands a
//   painted counter (Counter2D.png, drawn in perspective for this camera) on the counter's back edge,
//   and levels CM_Shop to pitch 0. 4 Revert 2D Counter + Camera puts the mesh and the old angle back.
public static class YutShopLookSetup
{
    const string Menu = "Tools/Yut Duel/Shop/";
    const string Folder = "Assets/YutLook/Shop";
    const string Tex = Folder + "/ShopBackdrop.png";
    const string BackMat = Folder + "/YutShopBackdrop.mat";
    const string CounterMat = Folder + "/YutShopCounter.mat";
    const string CounterTex = Folder + "/CounterWood.png";
    const string Tag = "YutPrevMaterial";
    const string Counter2DTex = Folder + "/Counter2D.png";
    const string Counter2DMat = Folder + "/YutShopCounter2D.mat";
    const string CamTag = "YutPrevShopCamRot";
    const string QuadName = "Counter2D";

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

    [MenuItem(Menu + "3 Use 2D Counter + Level Camera")]
    public static void Apply2D()
    {
        if (!CanEdit(out var backdrop, out var counter)) return;
        if (!counter) { Debug.LogWarning("ShopStage/CounterTop not found."); return; }
        var stage = counter.transform.parent;
        if (stage.Find(QuadName)) { Debug.Log("2D counter is already on.", stage); return; }
        var cam = GameObject.Find("CM_Shop");
        if (!cam) { Debug.LogWarning("CM_Shop not found; camera angle left as is."); }

        var importer = AssetImporter.GetAtPath(Counter2DTex) as TextureImporter;
        if (!importer) { Debug.LogError("Missing " + Counter2DTex); return; }
        if (importer.wrapMode != TextureWrapMode.Clamp || importer.maxTextureSize != 4096 || importer.npotScale != TextureImporterNPOTScale.None)
        {
            importer.wrapMode = TextureWrapMode.Clamp; importer.maxTextureSize = 4096;
            importer.npotScale = TextureImporterNPOTScale.None; importer.mipmapEnabled = true; importer.SaveAndReimport();
        }
        var mat = GetOrCreate(Counter2DMat, Shader.Find("Universal Render Pipeline/Unlit"));
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Counter2DTex));
        mat.SetColor("_BaseColor", Color.white);

        // Painted for: counter top at local y 0.88, back edge at local z +0.8, camera 3.2 m from it.
        var b = counter.bounds;                                   // world bounds of the 3D counter
        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Object.DestroyImmediate(quad.GetComponent<Collider>());
        quad.name = QuadName;
        Undo.RegisterCreatedObjectUndo(quad, "2D counter");
        quad.transform.SetParent(stage, false);
        const float top = .88f, bottom = .02f, width = 5.4f;
        quad.transform.position = new Vector3(b.center.x, stage.position.y + (top + bottom) * .5f, b.max.z - .005f);
        quad.transform.rotation = Quaternion.identity;
        quad.transform.localScale = new Vector3(width, top - bottom, 1f);
        var qr = quad.GetComponent<MeshRenderer>();
        qr.sharedMaterial = mat;
        qr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        qr.receiveShadows = false;

        Undo.RecordObject(counter, "2D counter");
        counter.enabled = false;                                   // collider stays

        if (cam)
        {
            var q = cam.transform.rotation;
            Undo.RecordObject(mat, "2D counter");
            mat.SetOverrideTag(CamTag, string.Join(",", q.x.ToString("R", System.Globalization.CultureInfo.InvariantCulture), q.y.ToString("R", System.Globalization.CultureInfo.InvariantCulture), q.z.ToString("R", System.Globalization.CultureInfo.InvariantCulture), q.w.ToString("R", System.Globalization.CultureInfo.InvariantCulture)));
            Undo.RecordObject(cam.transform, "Level shop camera");
            var e = cam.transform.eulerAngles;
            cam.transform.rotation = Quaternion.Euler(0f, e.y, e.z);
        }
        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(stage.gameObject.scene);
        Debug.Log("2D counter on, shop camera levelled to 0 deg. Save the scene. Undo with 4 Revert 2D Counter + Camera.", quad);
    }

    [MenuItem(Menu + "4 Revert 2D Counter + Camera")]
    public static void Revert2D()
    {
        if (!CanEdit(out var backdrop, out var counter)) return;
        if (!counter) { Debug.LogWarning("ShopStage/CounterTop not found."); return; }
        var stage = counter.transform.parent;
        var quad = stage.Find(QuadName);
        var mat = AssetDatabase.LoadAssetAtPath<Material>(Counter2DMat);
        if (quad) Undo.DestroyObjectImmediate(quad.gameObject);
        Undo.RecordObject(counter, "Revert 2D counter");
        counter.enabled = true;
        var cam = GameObject.Find("CM_Shop");
        string saved = mat ? mat.GetTag(CamTag, false, "") : "";
        var v = saved.Split(',');
        if (cam && v.Length == 4)
        {
            Undo.RecordObject(cam.transform, "Restore shop camera");
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            cam.transform.rotation = new Quaternion(float.Parse(v[0], inv), float.Parse(v[1], inv), float.Parse(v[2], inv), float.Parse(v[3], inv));
            mat.SetOverrideTag(CamTag, "");
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();
        }
        EditorSceneManager.MarkSceneDirty(stage.gameObject.scene);
        Debug.Log("3D counter and previous shop camera angle restored. Save the scene.", counter);
    }
}
