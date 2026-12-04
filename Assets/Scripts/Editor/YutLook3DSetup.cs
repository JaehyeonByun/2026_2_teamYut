using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// Tools > Yut Duel > Look 3D   (12/4 trial: make the table props look painted, like the 2D art)
//   1 Apply Toon Props        switches the materials of the table, yut board, soul scale, yut sticks and
//                             candles to the Yut/Toon Prop shader (flat teal/warm bands, blurred texture
//                             detail, ink outline). Each .mat file is copied byte-for-byte first.
//   2 Revert Toon Props       copies those saved files back, so the materials are exactly as before.
//   3 Outlines On-Off         hides / shows the ink outline on all converted materials.
//   4 Select Toon Materials   selects the converted materials so you can tune them in the Inspector.
// Backups live outside Assets in YutLookBackup/Look3D (ignored by git). Revert works across sessions.
// Only the material files change; scene objects, prefabs and scripts are untouched.
public static class YutLook3DSetup
{
    const string Menu = "Tools/Yut Duel/Look 3D/";
    const string ShaderName = "Yut/Toon Prop";
    const string OutlineTag = "YutOutlineWidth";

    struct Preset
    {
        public string path, label;
        public float flatten, outline, cornerFix, spec, ambient, saturation;
        public Preset(string path, string label, float flatten, float outline, float cornerFix = 0f,
            float spec = 0f, float ambient = .35f, float saturation = .9f)
        {
            this.path = path; this.label = label; this.flatten = flatten; this.outline = outline;
            this.cornerFix = cornerFix; this.spec = spec; this.ambient = ambient; this.saturation = saturation;
        }
    }

    // The scene uses these materials on the unpacked table props (checked in YutDuel_Visual.unity).
    static readonly Preset[] Presets =
    {
        new Preset("Assets/Models_3D/RoughWoodTable/Generated/RoughWood.mat",          "Desk",  .55f, 1.8f, .3f),
        new Preset("Assets/Models_3D/WoodenYutBoard/Generated/EngravedWood.mat",       "Yut board",  .25f, 1.4f, .2f),
        new Preset("Assets/Models_3D/SoulScale/Generated/SoulScale_Bronze.mat",        "Soul scale",  .2f,  1.4f, 0f, .45f, .35f, 1f),
        new Preset("Assets/Models_3D/YutLowPoly/Generated/Wood.mat",                   "Yut sticks",    .45f, 1.2f, .3f),
        new Preset("Assets/Models_3D/YutLowPoly/Generated/Wood_BackDo.mat",            "Yut sticks",    .45f, 1.2f, .3f),
        new Preset("Assets/Models_3D/ToonTwinCandles/Generated/Wax.mat",               "Candles",  0f,   1.2f, 0f, 0f, .45f),
        new Preset("Assets/Models_3D/ToonTwinCandles/Generated/Trim.mat",              "Candles",  0f,   1.2f, 0f, .3f),
        new Preset("Assets/Models_3D/ToonTwinCandles/Generated/Metal.mat",             "Candles",  0f,   1.2f, 0f, .3f),
        new Preset("Assets/Models_3D/ToonTwinCandles/Generated/Wick.mat",              "Candles",  0f,   0f),
        new Preset("Assets/Models_3D/StylizedCandleHolder/Generated/Candle_StylizedLit.mat", "Candles", .3f, 1.2f, 0f, 0f, .45f),
    };

    static string BackupDir
    {
        get
        {
            string root = Directory.GetParent(Application.dataPath).FullName;
            return Path.Combine(root, "YutLookBackup", "Look3D");
        }
    }
    static string BackupFile(string guid) => Path.Combine(BackupDir, guid + ".mat.bak");
    static string FullPath(string assetPath) =>
        Path.Combine(Directory.GetParent(Application.dataPath).FullName, assetPath.Replace('/', Path.DirectorySeparatorChar));

    static bool CanEdit(bool needShader)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode first."); return false; }
        if (needShader && !Shader.Find(ShaderName)) { Debug.LogError("Shader '" + ShaderName + "' not found (Assets/YutLook/Shaders/YutToonProp.shader). Check the Console for shader errors."); return false; }
        return true;
    }

    // ---------------- 1 Apply ----------------
    [MenuItem(Menu + "1 Apply Toon Props")]
    public static void Apply()
    {
        if (!CanEdit(true)) return;
        var shader = Shader.Find(ShaderName);
        AssetDatabase.SaveAssets();                     // back up what is really on disk
        Directory.CreateDirectory(BackupDir);
        string ignore = Path.Combine(Directory.GetParent(BackupDir).FullName, ".gitignore");
        if (!File.Exists(ignore)) File.WriteAllText(ignore, "*\n");

        int done = 0, skipped = 0;
        var log = new List<string>();
        foreach (var p in Presets)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(p.path);
            if (!mat) { log.Add("  - missing: " + p.path); continue; }
            string guid = AssetDatabase.AssetPathToGUID(p.path);
            if (File.Exists(BackupFile(guid))) { skipped++; continue; }   // already converted

            File.Copy(FullPath(p.path), BackupFile(guid), false);

            bool hadEmission = mat.HasProperty("_EmissionColor") && mat.IsKeywordEnabled("_EMISSION");
            mat.shader = shader;
            if (!hadEmission) mat.SetColor("_EmissionColor", Color.black);
            mat.SetFloat("_DetailFlatten", p.flatten);
            mat.SetFloat("_OutlineWidth", p.outline);
            mat.SetFloat("_OutlineCenterBlend", p.cornerFix);
            mat.SetFloat("_SpecStrength", p.spec);
            mat.SetFloat("_SpecThreshold", p.spec > 0 ? .45f : .5f);
            mat.SetFloat("_AmbientWeight", p.ambient);
            mat.SetFloat("_Saturation", p.saturation);
            mat.SetOverrideTag(OutlineTag, "");
            EditorUtility.SetDirty(mat);
            done++;
            log.Add("  - " + p.label + ": " + mat.name);
        }
        AssetDatabase.SaveAssets();
        SceneView.RepaintAll();
        Debug.Log("Look 3D applied to " + done + " material(s)" + (skipped > 0 ? ", " + skipped + " already applied" : "") +
                  ".\n" + string.Join("\n", log) + "\nTune them with 4 Select Toon Materials. Undo everything with 2 Revert Toon Props.");
    }

    // ---------------- 2 Revert ----------------
    [MenuItem(Menu + "2 Revert Toon Props")]
    public static void Revert()
    {
        if (!CanEdit(false)) return;
        if (!Directory.Exists(BackupDir)) { Debug.Log("Nothing to revert: Look 3D is not applied."); return; }
        AssetDatabase.SaveAssets();                     // flush in-memory edits so the file copy wins
        int restored = 0;
        foreach (string bak in Directory.GetFiles(BackupDir, "*.mat.bak"))
        {
            string guid = Path.GetFileName(bak).Replace(".mat.bak", "");
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (string.IsNullOrEmpty(path)) { Debug.LogWarning("Material for backup " + bak + " no longer exists; backup kept."); continue; }
            File.Copy(bak, FullPath(path), true);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            File.Delete(bak);
            restored++;
        }
        AssetDatabase.Refresh();
        SceneView.RepaintAll();
        Debug.Log("Look 3D reverted: " + restored + " material(s) restored exactly as before.");
    }

    // ---------------- 3 Outlines ----------------
    [MenuItem(Menu + "3 Outlines On-Off")]
    public static void ToggleOutlines()
    {
        if (!CanEdit(false)) return;
        var mats = Converted();
        if (mats.Count == 0) { Debug.Log("Apply Look 3D first."); return; }
        bool anyOn = false;
        foreach (var m in mats) if (m.GetFloat("_OutlineWidth") > 0) anyOn = true;
        foreach (var m in mats)
        {
            if (anyOn)
            {
                float w = m.GetFloat("_OutlineWidth");
                if (w > 0) m.SetOverrideTag(OutlineTag, w.ToString(System.Globalization.CultureInfo.InvariantCulture));
                m.SetFloat("_OutlineWidth", 0);
            }
            else
            {
                string saved = m.GetTag(OutlineTag, false, "");
                if (float.TryParse(saved, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float w))
                    m.SetFloat("_OutlineWidth", w);
                m.SetOverrideTag(OutlineTag, "");
            }
            EditorUtility.SetDirty(m);
        }
        AssetDatabase.SaveAssets();
        SceneView.RepaintAll();
        Debug.Log(anyOn ? "Ink outlines off." : "Ink outlines on.");
    }

    // ---------------- 4 Select ----------------
    [MenuItem(Menu + "4 Select Toon Materials")]
    public static void SelectMaterials()
    {
        var mats = Converted();
        if (mats.Count == 0) { Debug.Log("Apply Look 3D first."); return; }
        Selection.objects = mats.ToArray();
        EditorGUIUtility.PingObject(mats[0]);
    }

    static List<Material> Converted()
    {
        var list = new List<Material>();
        foreach (var p in Presets)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(p.path);
            if (m && m.shader && m.shader.name == ShaderName) list.Add(m);
        }
        return list;
    }
}
