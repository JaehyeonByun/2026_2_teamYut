using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Tools > Yut Duel > Look 2D > 7 Edge Darkness On-Off   (12/5)
// A black feathered frame around the screen (darkness creeping in from the edges).
// It is a screen overlay canvas drawn BELOW every other overlay canvas (sorting order -100), so the
// HUD stays on top while the 3D scene, character and backgrounds are darkened at the edges.
// Strength: the Image's colour alpha on EdgeDarknessCanvas/EdgeDarkness (default 0.9).
// Running the menu again removes the object.
public static class YutEdgeDarknessSetup
{
    const string MenuPath = "Tools/Yut Duel/Look 2D/7 Edge Darkness On-Off";
    const string Tex = "Assets/YutLook/Generated/EdgeDarkness.png";
    const string RootName = "EdgeDarknessCanvas";

    [MenuItem(MenuPath)]
    public static void Toggle()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode first."); return; }
        var existing = GameObject.Find(RootName);
        if (existing)
        {
            var scene = existing.scene;
            Undo.DestroyObjectImmediate(existing);
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log("Edge darkness removed. Save the scene.");
            return;
        }

        var importer = AssetImporter.GetAtPath(Tex) as TextureImporter;
        if (!importer) { Debug.LogError("Missing " + Tex); return; }
        if (importer.textureType != TextureImporterType.Sprite || importer.mipmapEnabled)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
        }
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Tex);

        var root = new GameObject(RootName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        Undo.RegisterCreatedObjectUndo(root, "Edge darkness");
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = -100;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);

        var img = new GameObject("EdgeDarkness", typeof(RectTransform), typeof(Image));
        img.transform.SetParent(root.transform, false);
        var rt = (RectTransform)img.transform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        var image = img.GetComponent<Image>();
        image.sprite = sprite;
        image.color = new Color(1, 1, 1, .9f);
        image.raycastTarget = false;                 // never blocks clicks

        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = img;
        Debug.Log("Edge darkness added. Adjust strength with the Image colour alpha. Save the scene.", img);
    }
}
