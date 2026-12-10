using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Tools > Yut Duel > UI > 3 Renewal On / 4 Renewal Off   (12/10)
// 3: sets the import settings of Assets/YutUI/Resources/YutUiRenewal/*.png (sprites, 9-slice borders)
//    and adds a "YutUiSkin" object to the open scene. The skin restyles the HUD, Roll button, view
//    buttons and shop dialogue at runtime; nothing else in the scene or prefabs is changed.
// 4: removes the YutUiSkin object (old look back). Save the scene after either.
public static class YutUiRenewalSetup
{
    const string Menu = "Tools/Yut Duel/UI/";
    const string Folder = "Assets/YutUI/Resources/YutUiRenewal/";
    static readonly (string name, int border)[] Sprites =
    {
        ("ui2_paper_panel", 44), ("ui2_lacquer_panel", 44), ("ui2_paper_tab", 36),
        ("ui2_seal_button", 0), ("ui2_bottom_gradient", 0)
    };

    [MenuItem(Menu + "3 Renewal On")]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode first."); return; }
        foreach (var (name, border) in Sprites)
        {
            var importer = AssetImporter.GetAtPath(Folder + name + ".png") as TextureImporter;
            if (!importer) { Debug.LogWarning("Missing " + Folder + name + ".png"); continue; }
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.spriteBorder = new Vector4(border, border, border, border);
            importer.SaveAndReimport();
        }
        var skin = Object.FindFirstObjectByType<YutUiSkin>(FindObjectsInactive.Include);
        if (!skin)
        {
            var go = new GameObject("YutUiSkin");
            Undo.RegisterCreatedObjectUndo(go, "UI renewal");
            skin = go.AddComponent<YutUiSkin>();
        }
        EditorSceneManager.MarkSceneDirty(skin.gameObject.scene);
        Selection.activeGameObject = skin.gameObject;
        Debug.Log("UI renewal on (YutUiSkin added). Colours and Roll button size are on its Inspector. Save the scene. Undo with 4 Renewal Off.", skin);
    }

    [MenuItem(Menu + "4 Renewal Off")]
    public static void Revert()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode first."); return; }
        var skin = Object.FindFirstObjectByType<YutUiSkin>(FindObjectsInactive.Include);
        if (!skin) { Debug.Log("UI renewal is already off."); return; }
        var scene = skin.gameObject.scene;
        if (skin.gameObject.name == "YutUiSkin" && skin.gameObject.GetComponents<Component>().Length == 2) Undo.DestroyObjectImmediate(skin.gameObject);
        else Undo.DestroyObjectImmediate(skin);
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("UI renewal off (old look). Save the scene.");
    }
}
