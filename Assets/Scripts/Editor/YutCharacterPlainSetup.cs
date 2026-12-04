using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Tools > Yut Duel > Look 2D > 6 Character Plain Unlit On-Off   (12/4 test)
// Shows the opponent drawing exactly as painted: no split tone, white point, rim, bottom fade or hard
// light; just URP's plain unlit sprite material. Running it again puts the previous material back.
// The previous material's path is kept as a tag on Assets/YutLook/Generated/YutCharacterPlain.mat.
public static class YutCharacterPlainSetup
{
    const string MenuPath = "Tools/Yut Duel/Look 2D/6 Character Plain Unlit On-Off";
    const string PlainMat = "Assets/YutLook/Generated/YutCharacterPlain.mat";
    const string UnlitSprite = "Universal Render Pipeline/2D/Sprite-Unlit-Default";
    const string Tag = "YutPrevMaterial";

    [MenuItem(MenuPath)]
    public static void Toggle()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode first."); return; }
        var root = GameObject.Find("OpponentRoot");
        var t = root ? root.transform.Find("Opponent2D") : null;
        var sr = t ? t.GetComponent<SpriteRenderer>() : null;
        if (!sr) { Debug.LogWarning("Opponent2D not found under OpponentRoot."); return; }

        var plain = PlainMaterial();
        if (!plain) return;
        Undo.RecordObject(sr, "Character plain unlit");
        if (sr.sharedMaterial != plain)
        {
            Undo.RecordObject(plain, "Remember character material");
            plain.SetOverrideTag(Tag, sr.sharedMaterial ? AssetDatabase.GetAssetPath(sr.sharedMaterial) : "");
            EditorUtility.SetDirty(plain);
            sr.sharedMaterial = plain;
            Debug.Log("Character: plain unlit (no effects). Run again to switch back. Save the scene.", sr);
        }
        else
        {
            string prev = plain.GetTag(Tag, false, "");
            var mat = prev != "" ? AssetDatabase.LoadAssetAtPath<Material>(prev) : null;
            if (!mat) { Debug.LogWarning("Previous character material not found (" + prev + "). Left on plain unlit.", sr); return; }
            sr.sharedMaterial = mat;
            Debug.Log("Character material restored: " + mat.name + ". Save the scene.", sr);
        }
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(sr.gameObject.scene);
    }

    static Material PlainMaterial()
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(PlainMat);
        if (m) return m;
        var shader = Shader.Find(UnlitSprite);
        if (!shader) { Debug.LogError("Shader '" + UnlitSprite + "' not found."); return null; }
        if (!AssetDatabase.IsValidFolder("Assets/YutLook")) AssetDatabase.CreateFolder("Assets", "YutLook");
        if (!AssetDatabase.IsValidFolder("Assets/YutLook/Generated")) AssetDatabase.CreateFolder("Assets/YutLook", "Generated");
        m = new Material(shader) { name = "YutCharacterPlain" };
        AssetDatabase.CreateAsset(m, PlainMat);
        AssetDatabase.SaveAssets();
        return m;
    }
}
