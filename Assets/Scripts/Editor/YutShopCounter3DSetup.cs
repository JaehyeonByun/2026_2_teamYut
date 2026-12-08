using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Tools > Yut Duel > Shop > 7 3D Counter With Ink / 8 Back To 2D Counter   (12/9)
// 7: removes the painted 2D counter, shows the 3D CounterTop again in the shelves' maroon toon wood
//    with the reference-style ink edge strips. The shop camera stays level (0 deg).
// 8: removes the ink strips, gives CounterTop its previous material back and puts the 2D counter back.
public static class YutShopCounter3DSetup
{
    const string Menu = "Tools/Yut Duel/Shop/";
    const string MatPath = "Assets/YutLook/Shop3D/Shop_Counter.mat";
    const string Tag = "YutPrevMaterial";

    [MenuItem(Menu + "7 3D Counter With Ink")]
    public static void Apply()
    {
        if (!Find(out var stage, out var counter)) return;
        var quad = stage.Find("Counter2D");
        if (quad) Undo.DestroyObjectImmediate(quad.gameObject);
        Undo.RecordObject(counter, "3D counter");
        counter.enabled = true;

        var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
        if (!mat)
        {
            if (!AssetDatabase.IsValidFolder("Assets/YutLook/Shop3D")) AssetDatabase.CreateFolder("Assets/YutLook", "Shop3D");
            var shader = Shader.Find("Yut/Toon Prop");
            bool toon = shader;
            mat = new Material(toon ? shader : Shader.Find("Universal Render Pipeline/Lit")) { name = "Shop_Counter" };
            mat.SetColor("_BaseColor", new Color(.5f, .19f, .22f));
            if (toon)
            {
                mat.SetColor("_ShadowTint", new Color(.62f, .52f, .55f));
                mat.SetColor("_LitTint", Color.white);
                mat.SetFloat("_LightColorInfluence", 0f);
                mat.SetFloat("_AmbientWeight", .6f);
                mat.SetFloat("_DetailFlatten", 0f);
                mat.SetFloat("_OutlineWidth", 1.4f);
                mat.SetColor("_OutlineColor", new Color(.08f, .035f, .04f));
            }
            AssetDatabase.CreateAsset(mat, MatPath);
        }
        if (counter.sharedMaterial != mat)
        {
            mat.SetOverrideTag(Tag, counter.sharedMaterial ? AssetDatabase.GetAssetPath(counter.sharedMaterial) : "");
            EditorUtility.SetDirty(mat);
            counter.sharedMaterial = mat;
        }
        var old = counter.transform.Find(YutInkEdges.ChildName);
        if (old) Undo.DestroyObjectImmediate(old.gameObject);
        YutInkEdges.Build((MeshRenderer)counter, .01f, 38f);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(stage.gameObject.scene);
        Debug.Log("3D counter with ink edges on (camera stays level). Save the scene. Undo with 8 Back To 2D Counter.", counter);
    }

    [MenuItem(Menu + "8 Back To 2D Counter")]
    public static void Revert()
    {
        if (!Find(out var stage, out var counter)) return;
        var ink = counter.transform.Find(YutInkEdges.ChildName);
        if (ink)
        {
            var mf = ink.GetComponent<MeshFilter>();
            string p = mf && mf.sharedMesh ? AssetDatabase.GetAssetPath(mf.sharedMesh) : "";
            Undo.DestroyObjectImmediate(ink.gameObject);
            if (p.StartsWith(YutInkEdges.Folder)) AssetDatabase.DeleteAsset(p);
        }
        var mat = counter.sharedMaterial;
        if (mat && AssetDatabase.GetAssetPath(mat) == MatPath)
        {
            var prev = AssetDatabase.LoadAssetAtPath<Material>(mat.GetTag(Tag, false, ""));
            Undo.RecordObject(counter, "2D counter");
            if (prev) counter.sharedMaterial = prev;
        }
        YutShopLookSetup.Apply2D();                    // hides the mesh again and stands the painted counter
    }

    static bool Find(out Transform stage, out Renderer counter)
    {
        stage = null; counter = null;
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode first."); return false; }
        var s = GameObject.Find("ShopStage");
        var c = s ? s.transform.Find("CounterTop") : null;
        counter = c ? c.GetComponent<MeshRenderer>() : null;
        if (!counter) { Debug.LogWarning("ShopStage/CounterTop not found."); return false; }
        stage = s.transform;
        return true;
    }
}
