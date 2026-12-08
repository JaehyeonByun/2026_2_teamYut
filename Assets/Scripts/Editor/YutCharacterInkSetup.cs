using System.Globalization;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Tools > Yut Duel > Look 2D > 8 Character Ink Outline + Bigger On-Off   (12/7)
// Fix for the opponent looking pasted on:
//   - outer ink line: a neutral Yut/Character Sprite material (no tint, rim, fade or hard light, so the
//     drawing keeps its own colours) with the silhouette line thickened (Outer ink width, texels);
//   - bigger: scaled x1.4 around the waist sash, so the table edge stays at the waist and the head
//     rises toward the top fifth of the screen.
// Running it again restores the previous material, scale and position (kept as a tag on the material).
// The background layers were repainted with thinner, softer lines at the same time.
public static class YutCharacterInkSetup
{
    const string MenuPath = "Tools/Yut Duel/Look 2D/8 Character Ink Outline + Bigger On-Off";
    const string MatPath = "Assets/YutLook/Generated/YutCharacterInk.mat";
    const string ShaderName = "Yut/Character Sprite";
    const string Tag = "YutInkPrevious";
    const float Scale = 1.4f;
    const float SashFromBottom = .362f;     // waist sash height in the sprite (0 = hem, 1 = top of hair)

    [MenuItem(MenuPath)]
    public static void Toggle()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode first."); return; }
        var root = GameObject.Find("OpponentRoot");
        var t = root ? root.transform.Find("Opponent2D") : null;
        var sr = t ? t.GetComponent<SpriteRenderer>() : null;
        if (!sr) { Debug.LogWarning("Opponent2D not found under OpponentRoot."); return; }
        var shader = Shader.Find(ShaderName);
        if (!shader) { Debug.LogError("Shader '" + ShaderName + "' not found."); return; }
        var mat = GetMaterial(shader);
        if (!mat.HasProperty("_InkAmount")) { Debug.LogError("The character shader has no outer ink yet. Check the Console for shader errors."); return; }
        var inv = CultureInfo.InvariantCulture;

        if (sr.sharedMaterial != mat)
        {
            Undo.RecordObject(mat, "Character ink");
            Undo.RecordObject(sr, "Character ink");
            Undo.RecordObject(t, "Character ink");
            Vector3 s = t.localScale, p = t.localPosition;
            mat.SetOverrideTag(Tag, string.Join("|",
                sr.sharedMaterial ? AssetDatabase.GetAssetPath(sr.sharedMaterial) : "",
                V(s, inv), V(p, inv)));
            EditorUtility.SetDirty(mat);

            float sashBefore = sr.bounds.min.y + sr.bounds.size.y * SashFromBottom;
            sr.sharedMaterial = mat;
            t.localScale = s * Scale;
            float sashAfter = sr.bounds.min.y + sr.bounds.size.y * SashFromBottom;
            t.position += Vector3.up * (sashBefore - sashAfter);
            Debug.Log("Character: outer ink line on, x" + Scale + " around the waist. Save the scene. Run again to undo.", sr);
        }
        else
        {
            var v = mat.GetTag(Tag, false, "").Split('|');
            if (v.Length != 3) { Debug.LogWarning("No saved state to restore."); return; }
            Undo.RecordObject(sr, "Character ink off");
            Undo.RecordObject(t, "Character ink off");
            var prev = v[0] != "" ? AssetDatabase.LoadAssetAtPath<Material>(v[0]) : null;
            sr.sharedMaterial = prev;
            t.localScale = P(v[1], inv);
            t.localPosition = P(v[2], inv);
            mat.SetOverrideTag(Tag, "");
            EditorUtility.SetDirty(mat);
            Debug.Log("Character material, scale and position restored. Save the scene.", sr);
        }
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(sr.gameObject.scene);
    }

    static Material GetMaterial(Shader shader)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
        if (!m)
        {
            if (!AssetDatabase.IsValidFolder("Assets/YutLook")) AssetDatabase.CreateFolder("Assets", "YutLook");
            if (!AssetDatabase.IsValidFolder("Assets/YutLook/Generated")) AssetDatabase.CreateFolder("Assets/YutLook", "Generated");
            m = new Material(shader) { name = "YutCharacterInk" };
            AssetDatabase.CreateAsset(m, MatPath);
        }
        if (m.shader != shader) m.shader = shader;
        // Neutral: the drawing's own colours; only the outer line is added.
        m.SetFloat("_Saturation", 1f); m.SetFloat("_TintAmount", 0f);
        m.SetFloat("_WhitePoint", 1f); m.SetFloat("_Brightness", 1f);
        m.SetFloat("_RimStrength", 0f); m.SetFloat("_FadeAmount", 0f); m.SetFloat("_HardLightAmount", 0f);
        if (m.GetFloat("_InkAmount") <= 0f) m.SetFloat("_InkAmount", 1f);
        return m;
    }
    static string V(Vector3 v, CultureInfo inv) =>
        v.x.ToString("R", inv) + "," + v.y.ToString("R", inv) + "," + v.z.ToString("R", inv);
    static Vector3 P(string s, CultureInfo inv)
    {
        var a = s.Split(',');
        return new Vector3(float.Parse(a[0], inv), float.Parse(a[1], inv), float.Parse(a[2], inv));
    }
}
