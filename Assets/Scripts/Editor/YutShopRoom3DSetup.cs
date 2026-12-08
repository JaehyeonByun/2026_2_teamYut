using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Tools > Yut Duel > Shop > 5 Build 3D Shelves / 6 Remove 3D Shelves   (12/9)
// The shop's back wall as 3D: a maroon wooden cabinet traced from the 12/9 concept picture (stepped
// crown, three shelf sections, two drawers, a tall door on the right, plinth and legs, plank wall
// behind), with no goods on the shelves and no counter (the 2D counter stays). Toon shader + the
// reference-style ink edge strips. Built under ShopStage; the 2D backdrop (Shop_BackDrop2D) is switched
// off and comes back on Remove. Sized for the levelled shop camera (pitch 0, FOV 45, 1.45 m high).
public static class YutShopRoom3DSetup
{
    const string Menu = "Tools/Yut Duel/Shop/";
    const string RootName = "ShopShelves3D";
    const string Folder = "Assets/YutLook/Shop3D";
    // Concept picture (1672 x 941 px) -> stage-local metres at the cabinet front (3.3 m from the camera).
    const float K = .002715f, CX = 836f, TopY = 2.817f;
    const float ZFront = .9f, ZBack = 1.3f, ZWall = 1.45f, Ink = .008f;

    static Material wood, woodLight, recess, wallMat, metal;

    [MenuItem(Menu + "5 Build 3D Shelves")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode first."); return; }
        var stage = GameObject.Find("ShopStage");
        if (!stage) { Debug.LogWarning("ShopStage not found."); return; }
        if (stage.transform.Find(RootName)) { Debug.Log("3D shelves already built. Use 6 Remove 3D Shelves first."); return; }
        if (!AssetDatabase.IsValidFolder("Assets/YutLook")) AssetDatabase.CreateFolder("Assets", "YutLook");
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/YutLook", "Shop3D");
        wood = Toon("Shop_Wood", new Color(.43f, .15f, .18f));
        woodLight = Toon("Shop_WoodLight", new Color(.56f, .21f, .24f));
        recess = Toon("Shop_Recess", new Color(.19f, .075f, .095f));
        wallMat = Toon("Shop_Wall", new Color(.32f, .115f, .145f));
        metal = Toon("Shop_Metal", new Color(.09f, .07f, .07f));

        var root = new GameObject(RootName, typeof(YutRoom3DState));
        Undo.RegisterCreatedObjectUndo(root, "3D shelves");
        var t = root.transform;
        t.SetParent(stage.transform, false);
        var state = root.GetComponent<YutRoom3DState>();
        var back = stage.transform.Find("Shop_BackDrop2D");
        if (back && back.gameObject.activeSelf)
        { Undo.RecordObject(back.gameObject, "Hide 2D backdrop"); back.gameObject.SetActive(false); state.hidden.Add(back.gameObject); }

        // Plank wall behind the cabinet.
        for (int i = 0; i < 18; i++)
        {
            float x0 = -3.3f + i * .37f;
            Piece(t, "WallPlank", new Vector3(x0 + .18f, 1.6f, ZWall + .03f), new Vector3(.36f, 3.4f, .05f), wallMat, true);
        }
        // Crown (stepped top).
        Rect(t, "CrownBeam", 40, 100, 1635, 148, ZFront - .05f, .5f, wood);
        Rect(t, "CrownStepL", 180, 75, 535, 100, ZFront - .03f, .47f, wood);
        Rect(t, "CrownStepR", 1135, 75, 1495, 100, ZFront - .03f, .47f, wood);
        Rect(t, "CrownStepC", 535, 45, 1135, 100, ZFront - .03f, .47f, wood);
        Rect(t, "CrownTop", 680, 15, 990, 45, ZFront - .02f, .45f, wood);
        Rect(t, "CapOuterL", 25, 100, 180, 112, ZFront - .07f, .53f, woodLight);
        Rect(t, "CapOuterR", 1495, 100, 1648, 112, ZFront - .07f, .53f, woodLight);
        Rect(t, "CapL", 170, 68, 545, 78, ZFront - .05f, .5f, woodLight);
        Rect(t, "CapR", 1125, 68, 1505, 78, ZFront - .05f, .5f, woodLight);
        Rect(t, "CapC", 525, 38, 1145, 48, ZFront - .05f, .5f, woodLight);
        Rect(t, "CapTop", 672, 8, 998, 18, ZFront - .04f, .48f, woodLight);
        Rect(t, "CrownMark", 775, 52, 895, 70, ZFront - .045f, .02f, recess);
        // Posts and the dark recesses behind the shelves.
        Rect(t, "PostL", 55, 145, 92, 680, ZFront, .45f, wood);
        Rect(t, "PostLM", 545, 145, 578, 680, ZFront, .45f, wood);
        Rect(t, "PostRM", 1118, 145, 1150, 680, ZFront, .45f, wood);
        Rect(t, "PostR", 1445, 145, 1477, 632, ZFront, .45f, wood);
        Rect(t, "PostFarR", 1588, 145, 1622, 680, ZFront, .45f, wood);
        Rect(t, "RecessL", 92, 145, 545, 580, ZBack, .04f, recess, false);
        Rect(t, "RecessC", 578, 110, 1118, 600, ZBack, .04f, recess, false);
        Rect(t, "RecessR", 1150, 145, 1445, 600, ZBack, .04f, recess, false);
        // Shelves (front edge a touch lighter, like the concept).
        Rect(t, "ShelfL1", 92, 280, 545, 302, ZFront + .02f, .38f, woodLight);
        Rect(t, "DividerL", 230, 302, 262, 545, ZFront + .03f, .37f, wood);
        Rect(t, "ShelfLSmall", 262, 475, 545, 505, ZFront + .02f, .38f, woodLight);
        Rect(t, "ShelfLBottom", 92, 540, 545, 578, ZFront + .02f, .38f, woodLight);
        Rect(t, "ShelfC1", 578, 258, 1118, 295, ZFront + .02f, .38f, woodLight);
        Rect(t, "BaseC", 578, 590, 1118, 660, ZFront + .01f, .4f, wood);
        Rect(t, "ShelfR1", 1150, 288, 1445, 322, ZFront + .02f, .38f, woodLight);
        Rect(t, "ShelfR2", 1150, 438, 1445, 470, ZFront + .02f, .38f, woodLight);
        Rect(t, "ShelfR3", 1150, 598, 1445, 632, ZFront + .02f, .38f, woodLight);
        // Drawers with ring pulls, the tall right door, plinth and legs.
        Rect(t, "DrawerL", 98, 580, 338, 655, ZFront - .01f, .4f, wood);
        Rect(t, "DrawerR", 348, 580, 570, 655, ZFront - .01f, .4f, wood);
        Rect(t, "PullL", 205, 598, 235, 640, ZFront - .03f, .02f, metal, false);
        Rect(t, "PullR", 445, 598, 475, 640, ZFront - .03f, .02f, metal, false);
        Rect(t, "Door", 1477, 150, 1588, 632, ZFront, .42f, wood);
        Rect(t, "DoorPanel", 1492, 172, 1573, 610, ZFront - .015f, .02f, woodLight);
        Rect(t, "Plinth", 50, 655, 1625, 685, ZFront - .02f, .5f, wood);
        foreach (var (a, b) in new[] { (58, 105), (560, 607), (1118, 1165), (1570, 1617) })
            Rect(t, "Leg", a, 685, b, 715, ZFront, .4f, wood);

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(stage.scene);
        Debug.Log("3D shelves built in the shop (2D backdrop off). Save the scene. Undo with 6 Remove 3D Shelves.", root);
    }

    [MenuItem(Menu + "6 Remove 3D Shelves")]
    public static void Remove()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode first."); return; }
        var stage = GameObject.Find("ShopStage");
        var root = stage ? stage.transform.Find(RootName) : null;
        if (!root) { Debug.Log("No 3D shelves in the shop."); return; }
        var state = root.GetComponent<YutRoom3DState>();
        if (state) foreach (var g in state.hidden) if (g) { Undo.RecordObject(g, "Show 2D backdrop"); g.SetActive(true); }
        foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
        {
            string p = mf.sharedMesh ? AssetDatabase.GetAssetPath(mf.sharedMesh) : "";
            if (p.StartsWith(YutInkEdges.Folder)) AssetDatabase.DeleteAsset(p);
        }
        var scene = root.gameObject.scene;
        Undo.DestroyObjectImmediate(root.gameObject);
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("3D shelves removed; 2D backdrop back on. Save the scene.");
    }

    // Box from a pixel rectangle of the concept picture; zFront = its front face, depth backwards.
    static void Rect(Transform t, string name, float px0, float py0, float px1, float py1, float zFront, float depth, Material m, bool ink = true)
    {
        float x0 = (px0 - CX) * K, x1 = (px1 - CX) * K, y0 = TopY - py1 * K, y1 = TopY - py0 * K;
        Piece(t, name, new Vector3((x0 + x1) * .5f, (y0 + y1) * .5f, zFront + depth * .5f), new Vector3(x1 - x0, y1 - y0, depth), m, ink);
    }
    static void Piece(Transform parent, string name, Vector3 localPos, Vector3 size, Material mat, bool ink)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos; go.transform.localScale = size;
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        if (ink) YutInkEdges.Build(r, Ink, 38f);
    }
    static Material Toon(string name, Color c)
    {
        string path = Folder + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m) return m;
        var shader = Shader.Find("Yut/Toon Prop");
        bool toon = shader;
        m = new Material(toon ? shader : Shader.Find("Universal Render Pipeline/Lit")) { name = name };
        m.SetColor("_BaseColor", c);
        if (toon)
        {
            // Warm maroon shadows (not the table's teal), lit faces as painted, black outline.
            m.SetColor("_ShadowTint", new Color(.62f, .52f, .55f));
            m.SetColor("_LitTint", Color.white);
            m.SetFloat("_LightColorInfluence", 0f);
            m.SetFloat("_AmbientWeight", .6f);
            m.SetFloat("_DetailFlatten", 0f);
            m.SetFloat("_OutlineWidth", 1.2f);
            m.SetColor("_OutlineColor", new Color(.08f, .035f, .04f));
        }
        AssetDatabase.CreateAsset(m, path);
        return m;
    }
}
