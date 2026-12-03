using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Tools > Yut Duel > UI
//   1 Create Draft UI Prefabs   imports Assets/YutUI/Sprites as sprites and saves (overwrites)
//                               Assets/YutUI/Prefabs/YutDraftHUD.prefab (screen: turn plate, throw candles)
//                               Assets/YutUI/Prefabs/SpeechBubbleWorld.prefab (world space, beside the character)
//   2 Add Draft UI To Scene     places whichever of the two is missing in the open scene
// The prefabs are temporary art; replace sprites or edit the prefab freely.
public static class YutDraftUiSetup
{
    const string Menu = "Tools/Yut Duel/UI/";
    const string Sprites = "Assets/YutUI/Sprites/";
    const string Prefabs = "Assets/YutUI/Prefabs";
    const string HudPath = Prefabs + "/YutDraftHUD.prefab";
    const string BubblePath = Prefabs + "/SpeechBubbleWorld.prefab";
    // Bubble size in the world: 640 x 300 UI units * 0.0025 = 1.6 m x 0.75 m.
    const float BubbleScale = .0025f;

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
        var unlit = Sprite("ui_candle_unlit", Vector4.zero);
        var locked = Sprite("ui_candle_out", Vector4.zero);
        var coin = Sprite("ui_coin", Vector4.zero);
        if (!body || !tail || !plate || !frame || !lit || !unlit || !locked || !coin) { Debug.LogError("Draft UI sprites missing in " + Sprites); return; }
        if (!AssetDatabase.IsValidFolder(Prefabs)) AssetDatabase.CreateFolder("Assets/YutUI", "Prefabs");

        var root = new GameObject("YutDraftHUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        var canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 60;
        var scaler = root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = .5f;
        var hud = root.AddComponent<YutDraftHud>();
        hud.litSprite = lit; hud.unlitSprite = unlit; hud.lockedSprite = locked;

        // Top centre: "(누구) 차례 | X턴"
        var turn = Node("TurnPlate", root.transform, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -22), new Vector2(560, 96));
        Img(turn, plate, true);
        hud.turnLabel = Label(Node("Label", turn, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, true), font, 40, new Color(.93f, .89f, .82f));
        hud.turnLabel.text = "나 차례  |  1턴";

        // Top left: one candle per throw. Unlocked = unlit until thrown, locked = X (future shop unlock).
        var tally = Node("CandleTally", root.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -22), new Vector2(520, 190));
        Img(tally, frame, true);
        hud.candles = new Image[4];
        hud.candleResults = new Text[4];
        for (int i = 0; i < 4; i++)
        {
            var c = Node("Candle_" + (i + 1), tally, new Vector2(0, 1), new Vector2(0, 1), new Vector2(40 + i * 120, -14), new Vector2(90, 124));
            c.pivot = new Vector2(0, 1);
            hud.candles[i] = Img(c, i < hud.unlockedCandles ? unlit : locked, false);
            var label = Node("Result", c, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, -24), new Vector2(110, 40));
            hud.candleResults[i] = Label(label, font, 30, new Color(.96f, .90f, .78f));
            hud.candleResults[i].text = "";
        }

        // Under the candles: coin icon on the left, count on the right.
        var coins = Node("CoinCounter", root.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -224), new Vector2(240, 84));
        Img(coins, frame, true);
        var icon = Node("CoinIcon", coins, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(14, 0), new Vector2(70, 70));
        icon.pivot = new Vector2(0, .5f);
        Img(icon, coin, false);
        hud.coinText = Label(Node("Count", coins, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, true, new Vector4(96, 8, 16, 8)), font, 40, new Color(.98f, .90f, .66f));
        hud.coinText.alignment = TextAnchor.MiddleLeft;
        hud.coinText.text = "x 0";

        // One prefab per element (reusable separately) and the whole HUD.
        foreach (var part in new[] { turn, tally, coins })
        {
            var copy = Object.Instantiate(part.gameObject);
            copy.name = part.name;
            PrefabUtility.SaveAsPrefabAsset(copy, $"{Prefabs}/{part.name}.prefab");
            Object.DestroyImmediate(copy);
        }
        PrefabUtility.SaveAsPrefabAsset(root, HudPath);
        Object.DestroyImmediate(root);

        // World-space speech bubble (a separate root: an overlay canvas cannot hold a world-space one).
        var bubbleRoot = new GameObject("SpeechBubbleWorld", typeof(RectTransform), typeof(Canvas));
        var bubbleRect = (RectTransform)bubbleRoot.transform;
        bubbleRect.sizeDelta = new Vector2(640, 300);
        bubbleRect.localScale = Vector3.one * BubbleScale;
        bubbleRoot.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        var speech = bubbleRoot.AddComponent<YutSpeechBubble>();
        var content = Node("Content", bubbleRoot.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, true);
        var bodyRect = Node("Body", content, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, true);
        Img(bodyRect, body, true);
        var tailRect = Node("Tail", content, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(-110, -34), new Vector2(140, 140));
        Img(tailRect, tail, false); // after Body: its paper edge covers the outline where they join
        speech.text = Label(Node("Text", content, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, true, new Vector4(56, 40, 56, 40)), font, 38, new Color(.10f, .08f, .07f));
        speech.text.text = "(대사)";
        speech.content = content.gameObject;
        PrefabUtility.SaveAsPrefabAsset(bubbleRoot, BubblePath);
        Object.DestroyImmediate(bubbleRoot);
        AssetDatabase.SaveAssets();
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(HudPath);
        Debug.Log("Draft UI prefabs saved in " + Prefabs + ". Use 2 Add Draft UI To Scene, then save the scene.");
    }

    [MenuItem(Menu + "2 Add Draft UI To Scene")]
    public static void AddToScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode first."); return; }
        if (!AssetDatabase.LoadAssetAtPath<GameObject>(HudPath) || !AssetDatabase.LoadAssetAtPath<GameObject>(BubblePath)) Create();
        GameObject added = null;
        if (!Object.FindFirstObjectByType<YutDraftHud>(FindObjectsInactive.Include))
            added = Place(HudPath, null);
        if (!Object.FindFirstObjectByType<YutSpeechBubble>(FindObjectsInactive.Include))
        {
            // Beside the character's head, facing the default camera (which looks along +Z).
            var opponent = GameObject.Find("OpponentRoot");
            Vector3 head = opponent ? opponent.transform.position + new Vector3(0f, 1.05f, .2f) : new Vector3(0f, 2.05f, 1.3f);
            added = Place(BubblePath, head + new Vector3(1.05f, 0f, 0f));
        }
        if (!added) { Debug.Log("Draft UI and speech bubble are already in the scene."); return; }
        Selection.activeGameObject = added;
        Debug.Log("Draft UI placed. Move SpeechBubbleWorld in the Scene view if it overlaps the character. Save the scene.", added);
    }
    static GameObject Place(string path, Vector3? position)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (!prefab) return null;
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        if (position.HasValue) { instance.transform.position = position.Value; instance.transform.rotation = Quaternion.identity; }
        Undo.RegisterCreatedObjectUndo(instance, "Add draft UI");
        EditorSceneManager.MarkSceneDirty(instance.scene);
        return instance;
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
