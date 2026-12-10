using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Tools > Yut Duel > Shop > 16 Apply Item Art   (12/10)
// For each item id (0-10, see YutMarketSettings) looks for Assets/YutLook/Items2D/itemNN_*.png
// (NN = two-digit id, e.g. item03_carrot.png), builds a small 2D prefab (sprite turned toward the
// camera, bottom-centre pivot, ~11 cm on its longest side) and puts it into every market settings
// asset as that item's visual. Ids without a picture keep their placeholder. Drop new pictures in with
// the same naming and run it again.
public static class YutItemArtSetup
{
    const string Folder = "Assets/YutLook/Items2D";
    const string PlainMat = "Assets/YutLook/Generated/YutCharacterPlain.mat";
    const float Size = .11f;

    [MenuItem("Tools/Yut Duel/Shop/16 Apply Item Art")]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode first."); return; }
        var prefabs = new GameObject[YutMarketSettings.ItemCount];
        int found = 0;
        for (int id = 0; id < prefabs.Length; id++)
        {
            var files = Directory.GetFiles(Folder, $"item{id:00}_*.png");
            if (files.Length == 0) continue;
            string path = files[0].Replace('\\', '/');
            var sprite = LoadSprite(path);
            if (!sprite) continue;
            var root = new GameObject(Path.GetFileNameWithoutExtension(path) + "_2D", typeof(YutBillboard));
            var child = new GameObject("Sprite", typeof(SpriteRenderer));
            child.transform.SetParent(root.transform, false);
            var sr = child.GetComponent<SpriteRenderer>();
            sr.sprite = sprite;
            var mat = AssetDatabase.LoadAssetAtPath<Material>(PlainMat);
            if (mat) sr.sharedMaterial = mat;
            sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sr.receiveShadows = false;
            prefabs[id] = PrefabUtility.SaveAsPrefabAsset(root, $"{Folder}/{root.name}.prefab");
            Object.DestroyImmediate(root);
            found++;
        }
        int assets = 0;
        foreach (var guid in AssetDatabase.FindAssets("t:YutMarketSettings"))
        {
            var settings = AssetDatabase.LoadAssetAtPath<YutMarketSettings>(AssetDatabase.GUIDToAssetPath(guid));
            if (!settings) continue;
            if (settings.items == null || settings.items.Length != YutMarketSettings.ItemCount) YutNewItemsSetup.Apply();
            Undo.RecordObject(settings, "Item art");
            for (int id = 0; id < prefabs.Length; id++)
                if (prefabs[id]) settings.items[id].visualPrefab = prefabs[id];
            EditorUtility.SetDirty(settings);
            assets++;
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"Item art: {found} picture(s) applied to {assets} market settings asset(s). Others keep placeholders.");
    }

    static Sprite LoadSprite(string path)
    {
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (!importer) return null;
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = true;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        var s = new TextureImporterSettings();
        importer.ReadTextureSettings(s);
        s.spriteAlignment = (int)SpriteAlignment.BottomCenter;
        importer.SetTextureSettings(s);
        importer.SaveAndReimport();
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (!sprite) return null;
        float ppu = Mathf.Max(sprite.rect.width, sprite.rect.height) / Size;
        if (Mathf.Abs(importer.spritePixelsPerUnit - ppu) > .5f)
        {
            importer.spritePixelsPerUnit = ppu;
            importer.SaveAndReimport();
            sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
        return sprite;
    }
}
