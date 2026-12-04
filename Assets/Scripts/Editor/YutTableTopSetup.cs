using System.Globalization;
using UnityEditor;
using UnityEngine;

// Tools > Yut Duel > Look 3D > painted textures for the table and the yut board   (12/4)
//   5 Use Painted Table Top      RoughWood.mat gets Assets/YutLook/Table/TablePainted_Atlas.png
//   6 Restore Table Texture      puts the previous texture back
//   7 Table Unlit On-Off         shows the table texture exactly as painted (no lighting or shadows)
//   8 Use Painted Yut Board      EngravedWood.mat gets Assets/YutLook/Board/YutBoard_Painted.png and its
//                                engraving normal map is switched off (the lines are painted now)
//   9 Restore Yut Board Texture  puts the previous texture and normal map back
//  10 Yut Board Unlit On-Off     same as 7 for the board
// The previous texture, normal map, blur value and shader are remembered inside each material as tags,
// so every restore is exact. Running 7/10 again puts the previous shader back (Lit, or Yut/Toon Prop).
public static class YutTableTopSetup
{
    const string Menu = "Tools/Yut Duel/Look 3D/";
    const string UnlitShader = "Universal Render Pipeline/Unlit";

    class Target
    {
        public string label, mat, tex, tagTex, tagFlatten, tagShader, tagBump;
        public bool clearNormal;
    }
    static readonly Target Table = new Target
    {
        label = "Table", mat = "Assets/Models_3D/RoughWoodTable/Generated/RoughWood.mat",
        tex = "Assets/YutLook/Table/TablePainted_Atlas.png",
        tagTex = "YutTableOrigTex", tagFlatten = "YutTableOrigFlatten", tagShader = "YutTableOrigShader",
        tagBump = "YutTableOrigBump", clearNormal = false,
    };
    static readonly Target Board = new Target
    {
        label = "Yut board", mat = "Assets/Models_3D/WoodenYutBoard/Generated/EngravedWood.mat",
        tex = "Assets/YutLook/Board/YutBoard_Painted.png",
        tagTex = "YutBoardOrigTex", tagFlatten = "YutBoardOrigFlatten", tagShader = "YutBoardOrigShader",
        tagBump = "YutBoardOrigBump", clearNormal = true,
    };

    [MenuItem(Menu + "5 Use Painted Table Top")] public static void ApplyTable() => Apply(Table);
    [MenuItem(Menu + "6 Restore Table Texture")] public static void RestoreTable() => Restore(Table);
    [MenuItem(Menu + "7 Table Unlit On-Off")] public static void UnlitTable() => ToggleUnlit(Table);
    [MenuItem(Menu + "8 Use Painted Yut Board")] public static void ApplyBoard() => Apply(Board);
    [MenuItem(Menu + "9 Restore Yut Board Texture")] public static void RestoreBoard() => Restore(Board);
    [MenuItem(Menu + "10 Yut Board Unlit On-Off")] public static void UnlitBoard() => ToggleUnlit(Board);

    static bool CanEdit()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode first."); return false; }
        return true;
    }
    static Material Load(Target t)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(t.mat);
        if (!mat) Debug.LogError(t.label + " material not found: " + t.mat);
        return mat;
    }
    static string PathOf(Texture tex) => tex ? AssetDatabase.GetAssetPath(tex) : "none";
    static Texture LoadOld(string path, string what)
    {
        if (path == "none" || path == "") return null;
        var tex = AssetDatabase.LoadAssetAtPath<Texture>(path);
        if (!tex) Debug.LogWarning("Previous " + what + " missing at " + path + "; left empty.");
        return tex;
    }
    static void Save(Material mat)
    {
        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssets();
        SceneView.RepaintAll();
    }

    static void Apply(Target t)
    {
        if (!CanEdit()) return;
        var mat = Load(t); if (!mat) return;
        if (mat.GetTag(t.tagTex, false, "") != "") { Debug.Log(t.label + ": painted texture is already on. Restore it first.", mat); return; }

        var importer = AssetImporter.GetAtPath(t.tex) as TextureImporter;
        if (!importer) { Debug.LogError("Painted texture not found: " + t.tex); return; }
        if (importer.wrapMode != TextureWrapMode.Clamp || importer.maxTextureSize != 2048 || !importer.mipmapEnabled)
        {
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 2048;
            importer.mipmapEnabled = true;
            importer.anisoLevel = 4;
            importer.SaveAndReimport();
        }
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(t.tex);

        Undo.RecordObject(mat, "Painted " + t.label);
        mat.SetOverrideTag(t.tagTex, PathOf(mat.GetTexture("_BaseMap")));
        mat.SetTexture("_BaseMap", tex);
        if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
        if (t.clearNormal && mat.HasProperty("_BumpMap"))
        {
            mat.SetOverrideTag(t.tagBump, PathOf(mat.GetTexture("_BumpMap")));
            mat.SetTexture("_BumpMap", null);
        }
        // With the Look 3D toon shader, don't blur the painting: it is already flat colour.
        if (mat.HasProperty("_DetailFlatten"))
        {
            mat.SetOverrideTag(t.tagFlatten, mat.GetFloat("_DetailFlatten").ToString(CultureInfo.InvariantCulture));
            mat.SetFloat("_DetailFlatten", 0f);
        }
        Save(mat);
        Debug.Log(t.label + ": painted texture applied to " + mat.name + ".", mat);
    }

    static void Restore(Target t)
    {
        if (!CanEdit()) return;
        var mat = Load(t); if (!mat) return;
        string oldPath = mat.GetTag(t.tagTex, false, "");
        if (oldPath == "") { Debug.Log(t.label + ": painted texture is not on.", mat); return; }

        Undo.RecordObject(mat, "Restore " + t.label);
        var old = LoadOld(oldPath, "texture");
        mat.SetTexture("_BaseMap", old);
        if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", old);
        string bump = mat.GetTag(t.tagBump, false, "");
        if (bump != "" && mat.HasProperty("_BumpMap")) mat.SetTexture("_BumpMap", LoadOld(bump, "normal map"));
        string flatten = mat.GetTag(t.tagFlatten, false, "");
        if (flatten != "" && mat.HasProperty("_DetailFlatten") &&
            float.TryParse(flatten, NumberStyles.Float, CultureInfo.InvariantCulture, out float f))
            mat.SetFloat("_DetailFlatten", f);
        mat.SetOverrideTag(t.tagTex, "");
        mat.SetOverrideTag(t.tagBump, "");
        mat.SetOverrideTag(t.tagFlatten, "");
        Save(mat);
        Debug.Log(t.label + ": texture restored.", mat);
    }

    static void ToggleUnlit(Target t)
    {
        if (!CanEdit()) return;
        var mat = Load(t); if (!mat) return;
        string before = mat.GetTag(t.tagShader, false, "");
        Undo.RecordObject(mat, t.label + " unlit");
        if (before == "")
        {
            var unlit = Shader.Find(UnlitShader);
            if (!unlit) { Debug.LogError("Shader '" + UnlitShader + "' not found."); return; }
            // Textures and colour carry over: Unlit uses the same _BaseMap / _BaseColor names.
            mat.SetOverrideTag(t.tagShader, mat.shader.name);
            mat.shader = unlit;
            Debug.Log(t.label + " is now Unlit: the painting shows as drawn. Run it again to switch back.", mat);
        }
        else
        {
            var back = Shader.Find(before);
            if (!back) { Debug.LogError("Previous shader '" + before + "' not found; " + t.label + " left Unlit."); return; }
            mat.shader = back;
            mat.SetOverrideTag(t.tagShader, "");
            Debug.Log(t.label + " shader restored to " + before + ".", mat);
        }
        Save(mat);
    }
}
