using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Tools > Yut Duel > UI
//   1 Create Draft UI Prefabs   imports Assets/YutUI/Sprites as sprites and saves
//                               Assets/YutUI/Prefabs/YutDraftHUD.prefab (+ one prefab per element)
//   2 Add Draft UI To Scene     places YutDraftHUD in the open scene (once)
// The prefabs are temporary art; replace sprites or edit the prefab freely.
public static class YutDraftUiSetup
{
    const string Menu = "Tools/Yut Duel/UI/";
    const string Sprites = "Assets/YutUI/Sprites/";
    const string Prefabs = "Assets/YutUI/Prefabs";
    const string HudPath = Prefabs + "/YutDraftHUD.prefab";

    [MenuItem(Menu + "1 Create Draft UI Prefabs")]
    public static void Create()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode first."); return; }
        var font = YutFontSettings.ResolveSource();
        if (!font) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var body = Sprite("ui_bubble_body", new Vector4(70, 60, 70, 60));
        var tail = Sprite("ui_bubble_tail", Vector4.zero);
        var plate = Sprite("ui_turn_plate", new Vector4(44, 40, 44, 40));
        var frame = Sprite("ui_tally_frame", new Vector4(40, 40, 40, 40));
        var lit = Sprite("ui_candle_lit", Vector4.zero);
        var outSprite = Sprite("ui_candle_out", Vector4.zero);
        if (!body || !tail || !plate || !frame || !lit || !outSprite) { Debug.LogError("Draft UI sprites missing in " + Sprites); return; }
        if (!AssetDatabase.IsValidFolder(Prefabs)) AssetDatabase.CreateFolder("Assets/YutUI", "Prefabs");

        var root = new GameObject("YutDraftHUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        var canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 60;
        var scaler = root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = .5f;
        var hud = root.AddComponent<YutDraftHud>();
        hud.litSprite = lit; hud.outSprite = outSprite;

        // Top centre: "(누구) 차례 | X턴"
        var turn = Node("TurnPlate", root.transform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -22), new Vector2(560, 96));
        Img(turn, plate, true);
        hud.turnLabel = Label(Node("Label", turn, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, true), font, 40, new Color(.93f, .89f, .82f));
        hud.turnLabel.text = "나 차례  |  1턴";

        // Top right: speech bubble with a tail pointing at the character (left).
        var bubble = Node("SpeechBubble", root.transform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-50, -120), new Vector2(640, 300));
        var tailRect = Node("Tail", bubble, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(-110, -34), new Vector2(140, 140));
        Img(tailRect, tail, false);
        var bodyRect = Node("Body", bubble, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, true);
        Img(bodyRect, body, true);
        tailRect.SetAsLastSibling(); // tail's paper edge covers the body outline where they join
        hud.bubbleText = Label(Node("Text", bubble, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, true, new Vector4(56, 40, 56, 40)), font, 38, new Color(.10f, .08f, .07f));
        hud.bubbleText.text = "(대사)";
        hud.bubbleRoot = bubble.gameObject;

        // Top left: four candles in a frame (lit / crossed out).
        var tally = Node("CandleTally", root.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -22), new Vector2(520, 170));
        Img(tally, frame, true);
        hud.candles = new Image[4];
        for (int i = 0; i < 4; i++)
        {
            var c = Node("Candle_" + (i + 1), tally, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(40 + i * 120, 0), new Vector2(90, 150));
            c.pivot = new Vector2(0, .5f);
            hud.candles[i] = Img(c, i < 2 ? lit : outSprite, false);
        }

        // One prefab per element (reusable separately) and the whole HUD.
        foreach (var part in new[] { turn, bubble, tally })
        {
            var copy = Object.Instantiate(part.gameObject);
            copy.name = part.name;
            PrefabUtility.SaveAsPrefabAsset(copy, $"{Prefabs}/{part.name}.prefab");
            Object.DestroyImmediate(copy);
        }
        PrefabUtility.SaveAsPrefabAsset(root, HudPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(HudPath);
        Debug.Log("Draft UI prefabs saved in " + Prefabs + ". Use 2 Add Draft UI To Scene, then save the scene.");
    }

    [MenuItem(Menu + "2 Add Draft UI To Scene")]
    public static void AddToScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode first."); return; }
        if (Object.FindFirstObjectByType<YutDraftHud>(FindObjectsInactive.Include)) { Debug.Log("YutDraftHUD is already in the scene."); return; }
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HudPath);
        if (!prefab) { Create(); prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HudPath); }
        if (!prefab) return;
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        Undo.RegisterCreatedObjectUndo(instance, "Add draft UI");
        EditorSceneManager.MarkSceneDirty(instance.scene);
        Selection.activeGameObject = instance;
        Debug.Log("Draft UI added. The turn plate and bubble update automatically during play. Save the scene.", instance);
    }

    static Sprite Sprite(string name, Vector4 border)
    {
        string path = Sprites + name + ".png";
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) return null;
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.spriteBorder = border; // left, bottom, right, top (pixels) for 9-slicing
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
    static RectTransform Node(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size,
        bool stretch = false, Vector4 padding = default)
    {
        var r = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        r.SetParent(parent, false);
        r.anchorMin = anchorMin; r.anchorMax = anchorMax; r.pivot = new Vector2((anchorMin.x + anchorMax.x) / 2, (anchorMin.y + anchorMax.y) / 2);
        if (stretch) { r.offsetMin = new Vector2(padding.x, padding.y); r.offsetMax = new Vector2(-padding.z, -padding.w); }
        else { r.anchoredPosition = pos; r.sizeDelta = size; }
        return r;
    }
    static Image Img(RectTransform r, Sprite s, bool sliced)
    {
        var img = r.gameObject.AddComponent<Image>();
        img.sprite = s; img.type = sliced ? Image.Type.Sliced : Image.Type.Simple; img.preserveAspect = !sliced;
        img.raycastTarget = false; // never block board clicks
        return img;
    }
    static Text Label(RectTransform r, Font font, int size, Color color)
    {
        var t = r.gameObject.AddComponent<Text>();
        t.font = font; t.fontSize = size; t.color = color; t.alignment = TextAnchor.MiddleCenter;
        t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
        t.resizeTextForBestFit = true; t.resizeTextMinSize = 18; t.resizeTextMaxSize = size;
        t.raycastTarget = false;
        return t;
    }
}
