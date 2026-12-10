using UnityEditor;
using UnityEngine;

// Tools > Yut Duel > Shop > 11 Items On / 12 Items Off   (12/10)
// 11: builds the six shop goods as small toon props (Yut/Toon Prop + outline), saves them as prefabs in
//     Assets/YutLook/Items and puts them into every YutMarketSettings asset (items[i].visualPrefab).
//     The shop counter and the table tray then show these instead of grey placeholders.
//     Sizes are real-world (about 10 cm tall, origin at the bottom); the shop slot fits them to its placeholder.
// 12: clears those prefab references again (placeholders come back). Prefabs stay in the folder.
public static class YutItemPropsSetup
{
    const string Menu = "Tools/Yut Duel/Shop/";
    const string Folder = "Assets/YutLook/Items";

    [MenuItem(Menu + "11 Items On")]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode first."); return; }
        if (!AssetDatabase.IsValidFolder("Assets/YutLook")) AssetDatabase.CreateFolder("Assets", "YutLook");
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/YutLook", "Items");
        var prefabs = new GameObject[6];
        prefabs[0] = Save(InkStick(), "Item0_InkStick");
        prefabs[1] = Save(Knot(), "Item1_KnotCord");
        prefabs[2] = Save(WaxBead(), "Item2_WaxBead");
        prefabs[3] = Save(Seal(), "Item3_RedSeal");
        prefabs[4] = Save(Jade(), "Item4_InkJade");
        prefabs[5] = Save(Wick(), "Item5_SoulWick");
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
        AssetDatabase.SaveAssets();
        Debug.Log($"Six item props saved in {Folder} and assigned to {assigned} market settings asset(s). Undo with 12 Items Off.");
    }

    [MenuItem(Menu + "12 Items Off")]
    public static void Revert()
    {
        foreach (var guid in AssetDatabase.FindAssets("t:YutMarketSettings"))
        {
            var settings = AssetDatabase.LoadAssetAtPath<YutMarketSettings>(AssetDatabase.GUIDToAssetPath(guid));
            if (!settings) continue;
            var so = new SerializedObject(settings);
            var items = so.FindProperty("items");
            for (int i = 0; i < items.arraySize; i++)
            {
                var p = items.GetArrayElementAtIndex(i).FindPropertyRelative("visualPrefab");
                if (p.objectReferenceValue && AssetDatabase.GetAssetPath(p.objectReferenceValue).StartsWith(Folder)) p.objectReferenceValue = null;
            }
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(settings);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("Item props removed from the market settings (placeholders again). Prefabs kept in " + Folder + ".");
    }

    // ---------- the six goods (metres; origin at the bottom centre) ----------
    static GameObject InkStick()   // 숯먹: black ink stick with a gold band and a paper label
    {
        var root = new GameObject("InkStick");
        Part(root, PrimitiveType.Cube, new Vector3(0, .052f, 0), new Vector3(.032f, .104f, .02f), Vector3.zero, Toon("Ink", new Color(.11f, .10f, .11f)));
        Part(root, PrimitiveType.Cube, new Vector3(0, .078f, 0), new Vector3(.034f, .01f, .022f), Vector3.zero, Toon("Gold", new Color(.80f, .60f, .28f)));
        Part(root, PrimitiveType.Cube, new Vector3(0, .042f, -.0105f), new Vector3(.018f, .038f, .002f), Vector3.zero, Toon("Paper", new Color(.93f, .88f, .76f)));
        root.transform.rotation = Quaternion.Euler(0, 0, -8f);
        return root;
    }
    static GameObject Knot()       // 매듭끈: diamond knot with four loops and a tassel
    {
        var root = new GameObject("KnotCord");
        var red = Toon("Crimson", new Color(.62f, .15f, .17f));
        var ochre = Toon("Ochre", new Color(.86f, .62f, .30f));
        Part(root, PrimitiveType.Cylinder, new Vector3(0, .108f, 0), new Vector3(.006f, .012f, .006f), Vector3.zero, red);
        Part(root, PrimitiveType.Cube, new Vector3(0, .082f, 0), new Vector3(.032f, .032f, .016f), new Vector3(0, 0, 45), red);
        foreach (var o in new[] { new Vector2(.025f, 0), new Vector2(-.025f, 0), new Vector2(0, .025f), new Vector2(0, -.025f) })
            Part(root, PrimitiveType.Sphere, new Vector3(o.x, .082f + o.y, 0), Vector3.one * .016f, Vector3.zero, red);
        Part(root, PrimitiveType.Cylinder, new Vector3(0, .05f, 0), new Vector3(.014f, .006f, .014f), Vector3.zero, ochre);
        Part(root, PrimitiveType.Cylinder, new Vector3(0, .024f, 0), new Vector3(.024f, .02f, .024f), Vector3.zero, ochre);
        return root;
    }
    static GameObject WaxBead()    // 밀랍 구슬: honey wax bead on a little dish
    {
        var root = new GameObject("WaxBead");
        Part(root, PrimitiveType.Cylinder, new Vector3(0, .003f, 0), new Vector3(.072f, .003f, .072f), Vector3.zero, Toon("DarkWood", new Color(.24f, .12f, .10f)));
        Part(root, PrimitiveType.Sphere, new Vector3(0, .037f, 0), Vector3.one * .062f, Vector3.zero, Toon("Wax", new Color(.94f, .76f, .40f), .55f));
        Part(root, PrimitiveType.Cylinder, new Vector3(0, .068f, 0), new Vector3(.009f, .002f, .009f), Vector3.zero, Toon("Ink", new Color(.11f, .10f, .11f)));
        return root;
    }
    static GameObject Seal()       // 붉은 인장: square red seal with a round knob
    {
        var root = new GameObject("RedSeal");
        var red = Toon("Vermilion", new Color(.70f, .16f, .14f));
        Part(root, PrimitiveType.Cube, new Vector3(0, .0175f, 0), new Vector3(.058f, .035f, .058f), Vector3.zero, red);
        Part(root, PrimitiveType.Cylinder, new Vector3(0, .043f, 0), new Vector3(.03f, .008f, .03f), Vector3.zero, red);
        Part(root, PrimitiveType.Sphere, new Vector3(0, .066f, 0), Vector3.one * .036f, Vector3.zero, red);
        Part(root, PrimitiveType.Cube, new Vector3(0, .0175f, -.0292f), new Vector3(.03f, .02f, .002f), Vector3.zero, Toon("Gold", new Color(.80f, .60f, .28f)));
        return root;
    }
    static GameObject Jade()       // 먹빛 옥: dark comma-shaped jade (gogok) on a red cord
    {
        var root = new GameObject("InkJade");
        var jade = Toon("DarkJade", new Color(.10f, .24f, .21f), .7f);
        Part(root, PrimitiveType.Sphere, new Vector3(0, .062f, 0), new Vector3(.05f, .05f, .036f), Vector3.zero, jade);
        Part(root, PrimitiveType.Capsule, new Vector3(.016f, .032f, 0), new Vector3(.028f, .026f, .026f), new Vector3(0, 0, 30), jade);
        Part(root, PrimitiveType.Sphere, new Vector3(.026f, .012f, 0), Vector3.one * .022f, Vector3.zero, jade);
        Part(root, PrimitiveType.Cylinder, new Vector3(0, .096f, 0), new Vector3(.005f, .012f, .005f), Vector3.zero, Toon("Crimson", new Color(.62f, .15f, .17f)));
        return root;
    }
    static GameObject Wick()       // 혼불 심지: candle stub with a soul flame
    {
        var root = new GameObject("SoulWick");
        Part(root, PrimitiveType.Cylinder, new Vector3(0, .003f, 0), new Vector3(.062f, .003f, .062f), Vector3.zero, Toon("DarkWood", new Color(.24f, .12f, .10f)));
        Part(root, PrimitiveType.Cylinder, new Vector3(0, .031f, 0), new Vector3(.038f, .025f, .038f), Vector3.zero, Toon("Candle", new Color(.94f, .90f, .80f)));
        Part(root, PrimitiveType.Cylinder, new Vector3(0, .062f, 0), new Vector3(.004f, .007f, .004f), Vector3.zero, Toon("Ink", new Color(.11f, .10f, .11f)));
        var outer = Part(root, PrimitiveType.Sphere, new Vector3(0, .085f, 0), new Vector3(.024f, .042f, .024f), Vector3.zero, Unlit("FlameOuter", new Color(1f, .55f, .22f)));
        Part(root, PrimitiveType.Sphere, new Vector3(0, .081f, 0), new Vector3(.012f, .022f, .012f), Vector3.zero, Unlit("FlameInner", new Color(1f, .92f, .62f)));
        outer.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return root;
    }

    // ---------- helpers ----------
    static GameObject Part(GameObject root, PrimitiveType type, Vector3 pos, Vector3 size, Vector3 euler, Material mat)
    {
        var g = GameObject.CreatePrimitive(type);
        Object.DestroyImmediate(g.GetComponent<Collider>());
        g.transform.SetParent(root.transform, false);
        g.transform.localPosition = pos;
        g.transform.localRotation = Quaternion.Euler(euler);
        // Plain scale. Note: Unity's cylinder/capsule are 2 units tall, so their Y value is half the height.
        g.transform.localScale = size;
        g.GetComponent<Renderer>().sharedMaterial = mat;
        return g;
    }
    static Material Toon(string name, Color color, float spec = .25f)
    {
        string path = $"{Folder}/Item_{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m) return m;
        var shader = Shader.Find("Yut/Toon Prop");
        bool toon = shader;
        m = new Material(toon ? shader : Shader.Find("Universal Render Pipeline/Lit")) { name = "Item_" + name };
        m.SetColor("_BaseColor", color);
        if (toon)
        {
            m.SetColor("_ShadowTint", new Color(.62f, .54f, .56f));
            m.SetColor("_LitTint", Color.white);
            m.SetFloat("_LightColorInfluence", 0f);
            m.SetFloat("_AmbientWeight", .6f);
            m.SetFloat("_DetailFlatten", 0f);
            m.SetFloat("_OutlineWidth", 1.2f);
            m.SetColor("_OutlineColor", new Color(.08f, .035f, .04f));
            if (m.HasProperty("_SpecStrength")) m.SetFloat("_SpecStrength", spec);
        }
        AssetDatabase.CreateAsset(m, path);
        return m;
    }
    static Material Unlit(string name, Color color)
    {
        string path = $"{Folder}/Item_{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "Item_" + name };
        m.SetColor("_BaseColor", color);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }
    static GameObject Save(GameObject root, string name)
    {
        string path = $"{Folder}/{name}.prefab";
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }
}
