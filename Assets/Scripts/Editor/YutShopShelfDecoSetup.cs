using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Tools > Yut Duel > Shop > 17 Shelf Decoration On / 18 Shelf Decoration Off   (12/10)
// Stands the 2D item pictures (Assets/YutLook/Items2D/itemNN_*.png) on the shelves of the 3D shop cabinet
// (ShopShelves3D, from Shop > 5) as decoration: flat sprites facing the shop camera, a little tilted,
// slightly dimmed so they sit back behind the counter goods. Parented to ShopShelves3D/ShelfDeco.
public static class YutShopShelfDecoSetup
{
    const string Menu = "Tools/Yut Duel/Shop/";
    const string Folder = "Assets/YutLook/Items2D";
    const string PlainMat = "Assets/YutLook/Generated/YutCharacterPlain.mat";
    const string DecoName = "ShelfDeco";
    // Same mapping as YutShopRoom3DSetup (concept pixels -> stage-local metres).
    const float K = .002715f, CX = 836f, TopY = 2.817f, Z = .9f + .02f + .09f;
    static float X(float px) => (px - CX) * K;
    static float Y(float py) => TopY - py * K;
    // (x px, shelf top py, height m)
    static readonly (float px, float py, float h)[] Spots =
    {
        (160, 280, .24f), (308, 280, .20f), (455, 280, .22f),        // left top shelf
        (160, 540, .22f),                                            // left, under the divider
        (330, 475, .19f), (470, 475, .17f),                          // left small shelf
        (690, 258, .24f), (848, 258, .20f), (1010, 258, .22f),      // centre shelf
        (720, 590, .20f), (980, 590, .22f),                          // centre base
        (1230, 288, .20f), (1375, 288, .22f),                        // right shelves
        (1220, 438, .22f), (1380, 438, .19f),
        (1300, 598, .20f),
    };

    [MenuItem(Menu + "17 Shelf Decoration On")]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode first."); return; }
        var stage = GameObject.Find("ShopStage");
        var shelves = stage ? stage.transform.Find("ShopShelves3D") : null;
        if (!shelves) { Debug.LogWarning("ShopStage/ShopShelves3D not found (build it with Shop > 5 Build 3D Shelves)."); return; }
        Remove(shelves);
        var sprites = new List<Sprite>();
        foreach (var f in Directory.GetFiles(Folder, "item??_*.png"))   // the 11 shop goods (itemNN_name.png)
        {
            var s = EnsureSprite(f.Replace('\\', '/'));
            if (s) sprites.Add(s);
        }
        if (sprites.Count == 0) { Debug.LogWarning("No pictures in " + Folder); return; }
        var rng = new System.Random(1210);
        for (int i = sprites.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (sprites[i], sprites[j]) = (sprites[j], sprites[i]); }
        var root = new GameObject(DecoName);
        Undo.RegisterCreatedObjectUndo(root, "Shelf decoration");
        root.transform.SetParent(shelves, false);
        var mat = AssetDatabase.LoadAssetAtPath<Material>(PlainMat);
        for (int i = 0; i < Spots.Length; i++)
        {
            var sp = sprites[i % sprites.Count];
            var go = new GameObject("Deco_" + sp.name, typeof(SpriteRenderer));
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = new Vector3(X(Spots[i].px), Y(Spots[i].py) + .002f, Z + (float)(rng.NextDouble() * .06 - .03));
            go.transform.localRotation = Quaternion.Euler(0, 0, (float)(rng.NextDouble() * 10 - 5));
            float k = Spots[i].h / Mathf.Max(.001f, sp.bounds.size.y);
            go.transform.localScale = Vector3.one * k;
            var sr = go.GetComponent<SpriteRenderer>();
            sr.sprite = sp;
            if (mat) sr.sharedMaterial = mat;
            sr.color = new Color(.86f, .82f, .82f);
            sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sr.receiveShadows = false;
        }
        EditorSceneManager.MarkSceneDirty(stage.scene);
        Selection.activeGameObject = root;
        Debug.Log($"Shelf decoration: {Spots.Length} pictures on the shop shelves. Save the scene. Remove with 18 Shelf Decoration Off.", root);
    }

    [MenuItem(Menu + "18 Shelf Decoration Off")]
    public static void Revert()
    {
        var stage = GameObject.Find("ShopStage");
        var shelves = stage ? stage.transform.Find("ShopShelves3D") : null;
        if (!shelves || !Remove(shelves)) { Debug.Log("No shelf decoration."); return; }
        EditorSceneManager.MarkSceneDirty(stage.scene);
        Debug.Log("Shelf decoration removed. Save the scene.");
    }
    static bool Remove(Transform shelves)
    {
        var d = shelves.Find(DecoName);
        if (!d) return false;
        Undo.DestroyObjectImmediate(d.gameObject);
        return true;
    }
    // Imports a picture as a bottom-centred sprite if it is not one yet (keeps any size already set).
    static Sprite EnsureSprite(string path)
    {
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (!importer) return null;
        if (importer.textureType != TextureImporterType.Sprite)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true;
            var s = new TextureImporterSettings();
            importer.ReadTextureSettings(s);
            s.spriteAlignment = (int)SpriteAlignment.BottomCenter;
            importer.SetTextureSettings(s);
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
}
