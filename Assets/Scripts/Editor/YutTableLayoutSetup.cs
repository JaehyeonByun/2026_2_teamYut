using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Tools > Yut Duel > Table > Create Item Tray (4 + 4 slots)
// Places slot anchors per the 12/4 table layout (table top y = 0.825, player at -Z):
//   player items: 2x2 grid front-left of the board, opponent items: mirrored at back-right.
// Positions stay inside what CM_Default sees (front edge of the view is about z = -0.96).
// Existing anchors are never moved; delete YutItemTray to rebuild.
public static class YutTableLayoutSetup
{
    const float TableTop = .825f;
    static readonly Vector2[] PlayerSlots = { new Vector2(-.72f, -.50f), new Vector2(-.94f, -.50f), new Vector2(-.72f, -.72f), new Vector2(-.94f, -.72f) };

    [MenuItem("Tools/Yut Duel/Table/Create Item Tray (4 + 4 slots)")]
    public static void CreateTray()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode first."); return; }
        var existing = Object.FindFirstObjectByType<YutItemTray>(FindObjectsInactive.Include);
        if (existing) { Selection.activeGameObject = existing.gameObject; Debug.Log("YutItemTray already exists. Move its slot anchors in the Scene view.", existing); return; }
        var root = new GameObject("YutItemTray");
        Undo.RegisterCreatedObjectUndo(root, "Create item tray");
        var tray = root.AddComponent<YutItemTray>();
        tray.playerSlots = new Transform[4];
        tray.opponentSlots = new Transform[4];
        for (int i = 0; i < 4; i++)
        {
            tray.playerSlots[i] = Anchor(root.transform, "PlayerItem_" + (i + 1), new Vector3(PlayerSlots[i].x, TableTop, PlayerSlots[i].y));
            tray.opponentSlots[i] = Anchor(root.transform, "OpponentItem_" + (i + 1), new Vector3(-PlayerSlots[i].x, TableTop, -PlayerSlots[i].y));
        }
        EditorUtility.SetDirty(tray);
        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
        Debug.Log("Item tray created: 4 player slots front-left, 4 opponent slots back-right. If ThrowTray or TwinCandles overlap, move them per the layout. Save the scene.", root);
    }
    static Transform Anchor(Transform parent, string name, Vector3 worldPos)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.position = worldPos;
        return t;
    }
}
