using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Tools > Yut Duel > Look 3D > Room 3D > 1 Build 3D Room / 2 Remove 3D Room   (12/8)
// Rebuilds the hanok wall behind the opponent in 3D, the way the reference game builds its shelves:
// dark painted-wood pillars, lintel, window frames and lattice bars in front of glowing jade paper
// (bloom), inked with black edge strips (YutInkEdges) and the toon outline. Same layout as the 2D
// background: two windows, four pillars, a plain dark door behind the character.
// Building hides the 2D painted background and the jade backdrop; removing shows them again.
// 3 Center Window On-Off (12/8): swaps the dark door behind the character for a lattice window too
//   (dimmer paper, so she still reads against it).
public static class YutRoom3DSetup
{
    const string Menu = "Tools/Yut Duel/Look 3D/Room 3D/";
    const string RootName = "Room3D (Look 3D)";
    const string Folder = "Assets/YutLook/Room3D";

    [MenuItem(Menu + "1 Build 3D Room")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode first."); return; }
        if (GameObject.Find(RootName)) { Debug.Log("3D room already built. Use 2 Remove 3D Room first."); return; }
        Folder_();
        var woodV = Toon("Room_WoodV", "WoodGrainV.png", Color.white);
        var woodH = Toon("Room_WoodH", "WoodGrainH.png", Color.white);
        var woodDark = Toon("Room_WoodDark", "WoodGrainH.png", new Color(.7f, .66f, .66f));
        var plaster = Toon("Room_Plaster", null, new Color(.16f, .22f, .21f));
        var door = Toon("Room_Door", null, new Color(.12f, .17f, .17f));
        var bars = Toon("Room_Lattice", null, new Color(.11f, .08f, .08f));
        var paper = Glow("Room_Paper", new Color(.28f, .58f, .52f) * 1.5f);   // just under the Bloom threshold; raise to glow more

        var root = new GameObject(RootName, typeof(YutRoom3DState));
        Undo.RegisterCreatedObjectUndo(root, "3D room");
        var state = root.GetComponent<YutRoom3DState>();

        // Hide the 2D background and the jade backdrop (remembered for Remove).
        var painted = GameObject.Find("Painted Background (Look 2D)");
        if (painted) Hide(painted, state);
        foreach (var rig in Object.FindObjectsByType<YutJadeLookRig>(FindObjectsSortMode.None))
            if (rig.backdrop && rig.backdrop.gameObject.activeSelf) Hide(rig.backdrop.gameObject, state);

        var t = root.transform;
        const float W = 11f, zWall = 3.35f, zFront = 3.08f;
        Box(t, "Wall", new Vector3(0, 1.6f, zWall), new Vector3(W, 4.6f, .1f), plaster, true);
        Box(t, "Lintel", new Vector3(0, 2.74f, zFront), new Vector3(W, .26f, .22f), woodH, true);
        Box(t, "LintelRail", new Vector3(0, 2.55f, zFront + .02f), new Vector3(W, .07f, .16f), woodDark, true);
        Box(t, "Wainscot", new Vector3(0, .5f, zWall - .06f), new Vector3(W, .8f, .08f), woodDark, true);
        Box(t, "WainscotRail", new Vector3(0, .92f, zWall - .1f), new Vector3(W, .06f, .1f), woodH, true);

        foreach (float x in new[] { -3.7f, -1.15f, 1.15f, 3.7f })
        {
            Box(t, "Pillar", new Vector3(x, 1.3f, zFront), new Vector3(.22f, 3.2f, .22f), woodV, true);
            Box(t, "PillarCap", new Vector3(x, 2.5f, zFront), new Vector3(.32f, .12f, .3f), woodDark, true);
        }
        // Door behind the character: dark and plain so she reads against it.
        Box(t, "Door", new Vector3(0, 1.75f, zWall - .07f), new Vector3(2.08f, 1.6f, .04f), door, false);
        foreach (float x in new[] { -.52f, 0f, .52f })
            Box(t, "DoorStile", new Vector3(x, 1.75f, zWall - .1f), new Vector3(.05f, 1.6f, .04f), woodDark, true);
        Box(t, "DoorHead", new Vector3(0, 2.57f, zWall - .1f), new Vector3(2.1f, .06f, .05f), woodDark, true);

        foreach (int s in new[] { -1, 1 })
            Window(t, s < 0 ? "WindowLeft" : "WindowRight", s * 2.425f, 2.0f, paper, bars, woodH, woodV, 1.2f);

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
        Debug.Log("3D room built (2D background hidden). Save the scene. Undo with 2 Remove 3D Room.", root);
    }

    [MenuItem(Menu + "3 Center Window On-Off")]
    public static void ToggleCenterWindow()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode first."); return; }
        var root = GameObject.Find(RootName);
        if (!root) { Debug.LogWarning("Build the 3D room first (1 Build 3D Room)."); return; }
        var t = root.transform;
        var existing = t.Find("WindowCenter");
        bool on = existing == null;
        if (!on)
        {
            foreach (var mf in existing.GetComponentsInChildren<MeshFilter>(true))
            {
                string p = mf.sharedMesh ? AssetDatabase.GetAssetPath(mf.sharedMesh) : "";
                if (p.StartsWith(YutInkEdges.Folder)) AssetDatabase.DeleteAsset(p);
            }
            Undo.DestroyObjectImmediate(existing.gameObject);
        }
        else
        {
            Folder_();
            var paperDim = Glow("Room_PaperDim", new Color(.28f, .58f, .52f) * 1.05f);
            var bars = Toon("Room_Lattice", null, new Color(.11f, .08f, .08f));
            var woodH = Toon("Room_WoodH", "WoodGrainH.png", Color.white);
            var woodV = Toon("Room_WoodV", "WoodGrainV.png", Color.white);
            Window(t, "WindowCenter", 0f, 1.9f, paperDim, bars, woodH, woodV, .6f);
            Undo.RegisterCreatedObjectUndo(t.Find("WindowCenter").gameObject, "Center window");
        }
        foreach (Transform c in t)                       // the door pieces show only without the window
            if (c.name.StartsWith("Door")) { Undo.RecordObject(c.gameObject, "Center window"); c.gameObject.SetActive(!on); }
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(root.scene);
        Debug.Log("Center lattice window " + (on ? "on" : "off (door back)") + ". Save the scene.", root);
    }

    [MenuItem(Menu + "2 Remove 3D Room")]
    public static void Remove()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode first."); return; }
        var root = GameObject.Find(RootName);
        if (!root) { Debug.Log("No 3D room in the open scene."); return; }
        var state = root.GetComponent<YutRoom3DState>();
        if (state)
            foreach (var g in state.hidden)
                if (g) { Undo.RecordObject(g, "Show background"); g.SetActive(true); }
        foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
        {
            string p = mf.sharedMesh ? AssetDatabase.GetAssetPath(mf.sharedMesh) : "";
            if (p.StartsWith(YutInkEdges.Folder)) AssetDatabase.DeleteAsset(p);
        }
        var scene = root.scene;
        Undo.DestroyObjectImmediate(root);
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("3D room removed; 2D background shown again. Save the scene.");
    }

    // ---------------- helpers ----------------
    // A lattice window: glowing paper at the back, wooden frame, grid of bars, a light spilling out.
    static void Window(Transform parent, string name, float cx, float w, Material paper, Material bars,
        Material woodH, Material woodV, float lightIntensity)
    {
        const float zWall = 3.35f, y0 = .98f, y1 = 2.32f;
        float cy = (y0 + y1) * .5f, h = y1 - y0;
        var win = new GameObject(name).transform;
        win.SetParent(parent, false);
        Box(win, "Paper", new Vector3(cx, cy, zWall - .08f), new Vector3(w - .08f, h - .08f, .02f), paper, false);
        float zf = zWall - .16f;
        Box(win, "FrameTop", new Vector3(cx, y1, zf), new Vector3(w + .1f, .1f, .12f), woodH, true);
        Box(win, "FrameBottom", new Vector3(cx, y0, zf), new Vector3(w + .1f, .1f, .12f), woodH, true);
        Box(win, "FrameL", new Vector3(cx - w * .5f, cy, zf), new Vector3(.1f, h, .12f), woodV, true);
        Box(win, "FrameR", new Vector3(cx + w * .5f, cy, zf), new Vector3(.1f, h, .12f), woodV, true);
        const float cell = .155f;
        for (float x = cx - w * .5f + cell; x < cx + w * .5f - .05f; x += cell)
            Box(win, "BarV", new Vector3(x, cy, zf + .02f), new Vector3(.03f, h, .035f), bars, false);
        for (float y = y0 + cell; y < y1 - .05f; y += cell)
            Box(win, "BarH", new Vector3(cx, y, zf + .02f), new Vector3(w, .03f, .035f), bars, false);
        var lg = new GameObject("WindowLight", typeof(Light));
        lg.transform.SetParent(win, false);
        lg.transform.position = new Vector3(cx, cy, zWall - .45f);
        var l = lg.GetComponent<Light>();
        l.type = LightType.Point; l.color = new Color(.45f, 1f, .85f); l.intensity = lightIntensity; l.range = 2.4f;
        l.shadows = LightShadows.None;
    }
    static void Hide(GameObject g, YutRoom3DState state)
    {
        Undo.RecordObject(g, "Hide background"); g.SetActive(false); state.hidden.Add(g);
    }
    static void Box(Transform parent, string name, Vector3 pos, Vector3 size, Material mat, bool ink)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = pos; go.transform.localScale = size;
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        if (ink) YutInkEdges.Build(r, .012f, 38f);
    }
    static void Folder_()
    {
        if (!AssetDatabase.IsValidFolder("Assets/YutLook")) AssetDatabase.CreateFolder("Assets", "YutLook");
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/YutLook", "Room3D");
    }
    static Material Toon(string name, string tex, Color color)
    {
        string path = Folder + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m) return m;
        var shader = Shader.Find("Yut/Toon Prop");
        bool toon = shader;
        if (!toon) shader = Shader.Find("Universal Render Pipeline/Lit");
        m = new Material(shader) { name = name };
        if (tex != null) m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "/" + tex));
        m.SetColor("_BaseColor", color);
        if (toon)
        {
            m.SetFloat("_DetailFlatten", 0f);
            m.SetFloat("_OutlineWidth", 1.4f);
            m.SetColor("_OutlineColor", new Color(.07f, .045f, .045f));
            m.SetFloat("_AmbientWeight", .5f);
            m.SetFloat("_LightColorInfluence", .55f);
        }
        AssetDatabase.CreateAsset(m, path);
        return m;
    }
    static Material Glow(string name, Color hdr)
    {
        string path = Folder + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = name };
        m.SetColor("_BaseColor", hdr);                 // above 1 = glows with the scene Bloom
        AssetDatabase.CreateAsset(m, path);
        return m;
    }
}
