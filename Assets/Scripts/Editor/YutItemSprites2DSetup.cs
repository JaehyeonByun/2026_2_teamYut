using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Tools > Yut Duel > Shop > 13 Items 2D On   (12/10)
// Puts painted 2D versions of the six goods (Assets/YutLook/Items2D/item*.png) into every
// YutMarketSettings asset, as small sprites that turn toward the camera (YutBillboard), and makes the
// goods on the shop counter smaller (YutShopSlot.fitHeight -> ShopItemSize).
// Back to the 3D props: Shop > 11 Items On. No props at all: Shop > 12 Items Off.
public static class YutItemSprites2DSetup
{
    const string Menu = "Tools/Yut Duel/Shop/";
    const string Folder = "Assets/YutLook/Items2D";
    const string PlainMat = "Assets/YutLook/Generated/YutCharacterPlain.mat";
    const float ItemHeight = .10f;      // metres on the table tray
    const float ShopItemSize = .7f;     // share of the counter placeholder's height (was 1.1)
    static readonly string[] Files = { "item0_inkstick", "item1_knot", "item2_waxbead", "item3_seal", "item4_jade", "item5_soulwick" };

    [MenuItem(Menu + "13 Items 2D On")]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode first."); return; }
        var mat = PlainMaterial();
        var prefabs = new GameObject[6];
        for (int i = 0; i < 6; i++)
        {
            var sprite = LoadSprite($"{Folder}/{Files[i]}.png");
            if (!sprite) { Debug.LogWarning($"Missing {Folder}/{Files[i]}.png"); return; }
            var root = new GameObject(Files[i] + "_2D", typeof(YutBillboard));
            var child = new GameObject("Sprite", typeof(SpriteRenderer));
            child.transform.SetParent(root.transform, false);
            var sr = child.GetComponent<SpriteRenderer>();
            sr.sprite = sprite;
            if (mat) sr.sharedMaterial = mat;
            sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sr.receiveShadows = false;
            prefabs[i] = PrefabUtility.SaveAsPrefabAsset(root, $"{Folder}/{Files[i]}_2D.prefab");
            Object.DestroyImmediate(root);
        }
        int assigned = 0;
        foreach (var guid in AssetDatabase.FindAssets("t:YutMarketSettings"))
        {
            var settings = AssetDatabase.LoadAssetAtPath<YutMarketSettings>(AssetDatabase.GUIDToAssetPath(guid));
            if (!settings) continue;
            var so = new SerializedObject(settings);
            var items = so.FindProperty("items");
            if (items.arraySize != 6) { Debug.LogWarning("These props are for the old 6-item set; the market now has " + items.arraySize + " items. Skipped."); continue; }
            for (int i = 0; i < 6 && i < items.arraySize; i++)
                items.GetArrayElementAtIndex(i).FindPropertyRelative("visualPrefab").objectReferenceValue = prefabs[i];
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(settings);
            assigned++;
        }
        int slots = 0;
        foreach (var slot in Object.FindObjectsByType<YutShopSlot>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Undo.RecordObject(slot, "Smaller shop items");
            slot.fitHeight = ShopItemSize;
            EditorUtility.SetDirty(slot);
            slots++;
        }
        AssetDatabase.SaveAssets();
        if (slots > 0) EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log($"2D items on ({assigned} market settings), {slots} shop slot(s) set to {ShopItemSize:0.##} size. Save the scene. 3D props again: Shop > 11 Items On.");
    }

    static Sprite LoadSprite(string path)
    {
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (!importer) return null;
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = true;          // small on screen: mipmaps keep the ink line clean
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteAlignment = (int)SpriteAlignment.BottomCenter;
        importer.SetTextureSettings(settings);
        importer.SaveAndReimport();
        // height in pixels -> pixels per unit so every item stands ItemHeight tall
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (sprite && Mathf.Abs(sprite.rect.height / importer.spritePixelsPerUnit - ItemHeight) > .001f)
        {
            importer.spritePixelsPerUnit = sprite.rect.height / ItemHeight;
            importer.SaveAndReimport();
            sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
        return sprite;
    }
    static Material PlainMaterial()
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(PlainMat);
        if (m) return m;
        var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
        if (!shader) return null;
        if (!AssetDatabase.IsValidFolder("Assets/YutLook/Generated")) AssetDatabase.CreateFolder("Assets/YutLook", "Generated");
        m = new Material(shader) { name = "YutCharacterPlain" };
        AssetDatabase.CreateAsset(m, PlainMat);
        return m;
    }
}
