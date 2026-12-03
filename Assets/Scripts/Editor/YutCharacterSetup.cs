using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Tools > Yut Duel > Character > Place Temporary Opponent 2D
// Puts the temporary opponent drawing (Assets/YutUI/Characters/opponent_temp.png) behind the table:
//  - a SpriteRenderer "Opponent2D" under OpponentRoot, feet hidden by the table, head about where the
//    front-view draft puts it (top ~2.0 m), facing the default camera;
//  - wires OpponentReactionController (renderer + idle sprite) and YutTurnManager.opponentReaction;
//  - hides the old grey quad "Opponent(임시)".
// Running it again only refreshes the sprite; your later moves/scales of Opponent2D are kept.
public static class YutCharacterSetup
{
    const string ArtPath = "Assets/YutUI/Characters/opponent_temp.png";
    const float DrawnHeight = 1.45f;           // metres from the bottom of the drawing to the top
    static readonly Vector3 Feet = new Vector3(0f, .55f, 1.4f); // bottom centre; below y≈0.79 is behind the table

    [MenuItem("Tools/Yut Duel/Character/Place Temporary Opponent 2D")]
    public static void Place()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode first."); return; }
        var importer = AssetImporter.GetAtPath(ArtPath) as TextureImporter;
        if (importer == null) { Debug.LogError("Missing " + ArtPath); return; }
        importer.GetSourceTextureWidthAndHeight(out int width, out int height);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.spritePixelsPerUnit = Mathf.Max(1f, height / DrawnHeight);
        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteAlignment = (int)SpriteAlignment.BottomCenter;
        importer.SetTextureSettings(settings);
        importer.SaveAndReimport();
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(ArtPath);
        if (!sprite) { Debug.LogError("Could not import " + ArtPath + " as a sprite."); return; }

        var rootObject = GameObject.Find("OpponentRoot");
        var parent = rootObject ? rootObject.transform : null;
        var existing = parent ? parent.Find("Opponent2D") : null;
        SpriteRenderer renderer;
        if (existing)
        {
            renderer = existing.GetComponent<SpriteRenderer>();
            Undo.RecordObject(renderer, "Refresh opponent sprite");
            renderer.sprite = sprite;
        }
        else
        {
            var go = new GameObject("Opponent2D");
            Undo.RegisterCreatedObjectUndo(go, "Place opponent 2D");
            if (parent) go.transform.SetParent(parent, false);
            go.transform.position = Feet;
            go.transform.rotation = Quaternion.identity; // faces CM_Default, which looks along +Z
            renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        var reaction = rootObject ? rootObject.GetComponent<OpponentReactionController>() : null;
        if (reaction)
        {
            var so = new SerializedObject(reaction);
            so.FindProperty("characterRenderer").objectReferenceValue = renderer;
            so.FindProperty("idleSprite").objectReferenceValue = sprite;
            so.ApplyModifiedProperties();
            var manager = Object.FindFirstObjectByType<YutTurnManager>();
            if (manager)
            {
                var m = new SerializedObject(manager);
                var field = m.FindProperty("opponentReaction");
                if (field != null && field.objectReferenceValue == null) { field.objectReferenceValue = reaction; m.ApplyModifiedProperties(); }
            }
        }

        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t.name == "Opponent(임시)" && t.gameObject.activeSelf)
            { Undo.RecordObject(t.gameObject, "Hide placeholder"); t.gameObject.SetActive(false); }

        EditorSceneManager.MarkSceneDirty(renderer.gameObject.scene);
        Selection.activeGameObject = renderer.gameObject;
        Debug.Log("Temporary opponent placed. Move or scale Opponent2D freely; swap the PNG to update the art. Save the scene.", renderer);
    }
}
