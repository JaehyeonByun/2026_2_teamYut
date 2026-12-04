using System.Globalization;
using UnityEditor;
using UnityEngine;

// Tools > Yut Duel > Look 2D > 5 Character Blue Hard Light On-Off   (12/4)
// Colour only: lays a cool blue over the opponent drawing with a Hard Light blend so she sits in the
// teal room, and removes the teal rim outline. The warm highlight tint is turned down so it does not
// fight the blue. Running it again restores the previous values (kept as tags in the material).
// Tune afterwards on the material: Hard light colour / Hard light amount.
public static class YutCharacterToneSetup
{
    const string MenuPath = "Tools/Yut Duel/Look 2D/5 Character Blue Hard Light On-Off";
    const string ShaderName = "Yut/Character Sprite";
    const string Tag = "YutCharToneBefore";              // "rim;hardAmount;tintAmount"
    static readonly Color Blue = new Color(.36f, .52f, .62f, 1f);
    const float Amount = .45f, TintAmount = .3f;

    [MenuItem(MenuPath)]
    public static void Toggle()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode first."); return; }
        var mat = FindMaterial();
        if (!mat) return;
        if (!mat.HasProperty("_HardLightAmount")) { Debug.LogError("The Yut/Character Sprite shader has no Hard Light yet. Check the Console for shader errors."); return; }

        var inv = CultureInfo.InvariantCulture;
        string before = mat.GetTag(Tag, false, "");
        Undo.RecordObject(mat, "Character tone");
        if (before == "")
        {
            mat.SetOverrideTag(Tag, string.Join(";",
                mat.GetFloat("_RimStrength").ToString(inv),
                mat.GetFloat("_HardLightAmount").ToString(inv),
                mat.GetFloat("_TintAmount").ToString(inv)));
            mat.SetFloat("_RimStrength", 0f);
            mat.SetColor("_HardLightColor", Blue);
            mat.SetFloat("_HardLightAmount", Amount);
            mat.SetFloat("_TintAmount", TintAmount);
            Debug.Log("Character: blue hard light on, teal rim off. Run the menu again to undo.", mat);
        }
        else
        {
            var v = before.Split(';');
            if (v.Length == 3)
            {
                mat.SetFloat("_RimStrength", float.Parse(v[0], inv));
                mat.SetFloat("_HardLightAmount", float.Parse(v[1], inv));
                mat.SetFloat("_TintAmount", float.Parse(v[2], inv));
            }
            mat.SetOverrideTag(Tag, "");
            Debug.Log("Character colour restored.", mat);
        }
        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssets();
        SceneView.RepaintAll();
    }

    static Material FindMaterial()
    {
        var root = GameObject.Find("OpponentRoot");
        var t = root ? root.transform.Find("Opponent2D") : null;
        var sr = t ? t.GetComponent<SpriteRenderer>() : null;
        if (!sr) { Debug.LogWarning("Opponent2D not found under OpponentRoot."); return null; }
        var mat = sr.sharedMaterial;
        if (!mat || !mat.shader || mat.shader.name != ShaderName)
        {
            Debug.LogWarning("The character is not using the Yut/Character Sprite material. Run Look 2D > 1 Apply 2D Look first.", sr);
            return null;
        }
        if (!AssetDatabase.Contains(mat)) { Debug.LogWarning("Character material is not an asset; changes would not be saved.", sr); return null; }
        return mat;
    }
}
