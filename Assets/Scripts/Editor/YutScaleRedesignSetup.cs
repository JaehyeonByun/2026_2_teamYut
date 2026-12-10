using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Tools > Yut Duel > Look 3D > Scale > 1 Redesign On / 2 Redesign Off   (12/10)
// A new look for the soul scale that keeps every working part: the rig bones (Root / Beam / Hang_L /
// Hang_R), SoulScaleRigController, the flame anchors and the soul flames are untouched. Only the old
// skinned mesh is hidden; new toon parts are parented to the same bones, so they tilt, sway and react
// to hits exactly like before.
//   Root  : octagonal lacquer pedestal in steps, red lacquer pillar with gold bands, gold flame jewel on top
//   Beam  : red lacquer crossbar whose ends lift like hanok eaves, gold cloud caps, gold medallion at the pivot
//   Hang  : gold hook, three red cords with a knot, a shallow brass bowl (the flame sits in it)
// Every part gets the ink edge strips. Run it with the scale level (not tilted), outside Play mode.
// 2 Redesign Off deletes the new parts and shows the old mesh again.
public static class YutScaleRedesignSetup
{
    const string Menu = "Tools/Yut Duel/Look 3D/Scale/";
    const string Folder = "Assets/YutLook/Scale";
    const string Prefix = "ScaleSkin_";
    const float Ink = .0035f;

    struct Frame { public Vector3 o, x, y, z; public float s; public Quaternion rot; }

    [MenuItem(Menu + "1 Redesign On")]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode first."); return; }
        if (!Find(out var rig, out var smr, out var root, out var beam, out var hl, out var hr, out var al, out var ar)) return;
        RemoveParts(rig.transform);
        YutScaleInkSetup.Revert();                      // ink strips of the old mesh
        Undo.RecordObject(smr, "Scale redesign");
        smr.enabled = false;

        var t = rig.transform;
        var f = new Frame { o = t.position, x = t.right, y = t.up, z = t.forward, s = t.lossyScale.x, rot = t.rotation };
        float beamY = Vector3.Dot(beam.position - f.o, f.y) / f.s;
        float span = Mathf.Abs(Vector3.Dot(hl.position - hr.position, f.x)) / f.s * .5f;
        float hangY = Vector3.Dot(hl.position - f.o, f.y) / f.s;
        float plateY = al ? Vector3.Dot(al.position - f.o, f.y) / f.s : hangY - .58f;

        if (!AssetDatabase.IsValidFolder("Assets/YutLook")) AssetDatabase.CreateFolder("Assets", "YutLook");
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/YutLook", "Scale");
        var lacquer = Toon("Lacquer", new Color(.47f, .12f, .13f), .2f);
        var black = Toon("BlackLacquer", new Color(.13f, .08f, .08f), .25f);
        var gold = Toon("Gold", new Color(.86f, .64f, .30f), .55f);
        var brass = Toon("Brass", new Color(.80f, .60f, .30f), .45f);
        var cord = Toon("Cord", new Color(.66f, .15f, .15f), 0f);

        // ---- Root: pedestal, pillar, jewel ----
        var parts = new List<MeshRenderer>();
        parts.Add(Lathe(root, f, Vector3.zero, "Pedestal", 8, black, new[] {
            new Vector2(0,0), new Vector2(.30f,0), new Vector2(.30f,.05f), new Vector2(.25f,.06f), new Vector2(.25f,.10f),
            new Vector2(.19f,.11f), new Vector2(.19f,.16f), new Vector2(.11f,.17f), new Vector2(0,.17f) }));
        parts.Add(Lathe(root, f, new Vector3(0, .055f, 0), "PedestalTrim", 8, gold, Ring(.305f, .012f)));
        parts.Add(Lathe(root, f, new Vector3(0, .17f, 0), "Pillar", 8, lacquer, new[] {
            new Vector2(0,0), new Vector2(.06f,0), new Vector2(.045f,.04f), new Vector2(.04f, beamY - .26f),
            new Vector2(.05f, beamY - .22f), new Vector2(.05f, beamY - .18f - .04f + .04f), new Vector2(0, beamY - .18f) }));
        foreach (float y in new[] { .32f, beamY - .42f })
            parts.Add(Lathe(root, f, new Vector3(0, y, 0), "PillarBand", 8, gold, Ring(.05f, .018f)));
        // yoke holding the pivot (stays still; the beam swings inside it)
        parts.Add(Box(root, f, new Vector3(0, beamY - .11f, 0), new Vector3(.16f, .03f, .09f), Quaternion.identity, "Yoke", lacquer));
        parts.Add(Box(root, f, new Vector3(0, beamY - .03f, -.055f), new Vector3(.03f, .16f, .02f), Quaternion.identity, "YokeFront", lacquer));
        parts.Add(Box(root, f, new Vector3(0, beamY - .03f, .055f), new Vector3(.03f, .16f, .02f), Quaternion.identity, "YokeBack", lacquer));
        parts.Add(Box(root, f, new Vector3(0, beamY + .06f, 0), new Vector3(.04f, .02f, .13f), Quaternion.identity, "YokeTop", lacquer));
        parts.Add(Lathe(root, f, new Vector3(0, beamY + .07f, 0), "Jewel", 8, gold, new[] {
            new Vector2(0,0), new Vector2(.05f,.0f), new Vector2(.035f,.03f), new Vector2(.06f,.07f), new Vector2(.06f,.10f),
            new Vector2(.04f,.14f), new Vector2(.015f,.18f), new Vector2(0,.21f) }));

        // ---- Beam: crossbar with lifted ends, cloud caps, medallion ----
        float mid = span * .62f, endLen = span - mid + .08f;
        parts.Add(Box(beam, f, new Vector3(0, beamY, 0), new Vector3(mid * 2f, .045f, .05f), Quaternion.identity, "Bar", lacquer));
        foreach (int side in new[] { -1, 1 })
        {
            var tilt = Quaternion.AngleAxis(side * 7f, Vector3.forward);
            Vector3 c = new Vector3(side * mid, beamY, 0) + tilt * new Vector3(side * endLen * .5f, 0, 0);
            parts.Add(Box(beam, f, c, new Vector3(endLen, .04f, .046f), tilt, "BarEnd", lacquer));
            Vector3 tip = new Vector3(side * mid, beamY, 0) + tilt * new Vector3(side * endLen, 0, 0);
            parts.Add(Lathe(beam, f, tip, "CloudCap", 8, gold, new[] {
                new Vector2(0,-.03f), new Vector2(.03f,-.03f), new Vector2(.04f,0), new Vector2(.03f,.035f), new Vector2(.012f,.05f), new Vector2(0,.05f) }));
            parts.Add(Box(beam, f, new Vector3(side * mid, beamY, 0), new Vector3(.02f, .055f, .056f), Quaternion.identity, "BarBand", gold));
        }
        parts.Add(Lathe(beam, f, new Vector3(0, beamY, 0), "Medallion", 12, gold,
            new[] { new Vector2(0,-.03f), new Vector2(.075f,-.03f), new Vector2(.085f,-.02f), new Vector2(.085f,.02f), new Vector2(.075f,.03f), new Vector2(0,.03f) },
            Quaternion.AngleAxis(90f, Vector3.right)));
        parts.Add(Lathe(beam, f, new Vector3(0, beamY, 0), "MedallionCore", 12, lacquer,
            new[] { new Vector2(0,-.036f), new Vector2(.035f,-.036f), new Vector2(.035f,.036f), new Vector2(0,.036f) },
            Quaternion.AngleAxis(90f, Vector3.right)));

        // ---- Hangers: hook, cords with knot, brass bowl ----
        foreach (var (bone, anchor) in new[] { (hl, al), (hr, ar) })
        {
            float hx = Vector3.Dot(bone.position - f.o, f.x) / f.s;
            float bowlTop = plateY + .06f, rimR = .19f;
            parts.Add(Lathe(bone, f, new Vector3(hx, hangY - .03f, 0), "Hook", 8, gold, Ring(.016f, .07f)));   // reaches up into the bar
            Vector3 knot = new Vector3(hx, hangY - .09f, 0);
            parts.Add(Lathe(bone, f, knot - new Vector3(0, .02f, 0), "Knot", 8, cord, new[] {
                new Vector2(0,0), new Vector2(.022f,.005f), new Vector2(.028f,.02f), new Vector2(.022f,.035f), new Vector2(0,.04f) }));
            parts.Add(Cyl(bone, f, new Vector3(hx, hangY - .03f, 0), knot, .007f, "CordTop", cord));
            for (int k = 0; k < 3; k++)
            {
                float a = (k * 120f + 90f) * Mathf.Deg2Rad;
                Vector3 rim = new Vector3(hx + Mathf.Cos(a) * rimR * .92f, bowlTop, Mathf.Sin(a) * rimR * .92f);
                parts.Add(Cyl(bone, f, knot - new Vector3(0, .02f, 0), rim, .005f, "Cord", cord));
            }
            parts.Add(Lathe(bone, f, new Vector3(hx, plateY - .015f, 0), "Bowl", 16, brass, new[] {
                new Vector2(0,0), new Vector2(.07f,0), new Vector2(.075f,.012f), new Vector2(.11f,.016f), new Vector2(.165f,.035f),
                new Vector2(rimR,.07f), new Vector2(rimR + .012f,.078f), new Vector2(rimR - .004f,.082f), new Vector2(.16f,.05f), new Vector2(.10f,.03f), new Vector2(0,.026f) }));
        }

        foreach (var r in parts) if (r) YutInkEdges.Build(r, Ink, 38f);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(rig.gameObject.scene);
        Selection.activeGameObject = rig.gameObject;
        Debug.Log($"Soul scale redesign on: {parts.Count} parts on the rig bones, old mesh hidden. Save the scene. Undo with 2 Redesign Off.", rig);
    }

    [MenuItem(Menu + "2 Redesign Off")]
    public static void Revert()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode first."); return; }
        if (!Find(out var rig, out var smr, out _, out _, out _, out _, out _, out _)) return;
        int n = RemoveParts(rig.transform);
        Undo.RecordObject(smr, "Scale redesign off");
        smr.enabled = true;
        EditorSceneManager.MarkSceneDirty(rig.gameObject.scene);
        Debug.Log($"Soul scale redesign off ({n} parts removed), old mesh shown. Run Ink Edges > 3 Add To Soul Scale for its ink lines. Save the scene.");
    }

    static bool Find(out SoulScaleAsset.SoulScaleRigController rig, out SkinnedMeshRenderer smr, out Transform root, out Transform beam,
        out Transform hl, out Transform hr, out Transform al, out Transform ar)
    {
        rig = Object.FindFirstObjectByType<SoulScaleAsset.SoulScaleRigController>(FindObjectsInactive.Include);
        smr = null; root = beam = hl = hr = al = ar = null;
        if (!rig) { Debug.LogWarning("No SoulScaleRigController in the open scene."); return false; }
        smr = rig.GetComponentInChildren<SkinnedMeshRenderer>(true);
        foreach (var t in rig.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "Root") root = t; else if (t.name == "Beam") beam = t;
            else if (t.name == "Hang_L") hl = t; else if (t.name == "Hang_R") hr = t;
            else if (t.name == "FlameAnchor_L") al = t; else if (t.name == "FlameAnchor_R") ar = t;
        }
        if (!smr || !root || !beam || !hl || !hr) { Debug.LogWarning("Soul scale bones (Root/Beam/Hang_L/Hang_R) or its mesh not found."); return false; }
        return true;
    }
    static int RemoveParts(Transform rig)
    {
        int n = 0;
        foreach (var t in rig.GetComponentsInChildren<Transform>(true))
        {
            if (!t || !t.name.StartsWith(Prefix)) continue;
            foreach (var mf in t.GetComponentsInChildren<MeshFilter>(true))
            {
                string p = mf.sharedMesh ? AssetDatabase.GetAssetPath(mf.sharedMesh) : "";
                if (p.StartsWith(Folder + "/Mesh_") || p.StartsWith(YutInkEdges.Folder)) AssetDatabase.DeleteAsset(p);
            }
            Undo.DestroyObjectImmediate(t.gameObject);
            n++;
        }
        return n;
    }

    // ---------- geometry (model units, scale frame: x = beam axis, y = up, z = depth) ----------
    static Vector2[] Ring(float r, float h) => new[] { new Vector2(0, 0), new Vector2(r, 0), new Vector2(r, h), new Vector2(0, h) };

    static GameObject Place(Transform parent, Frame f, Vector3 pos, Quaternion localRot, string name)
    {
        var go = new GameObject(Prefix + name);
        Undo.RegisterCreatedObjectUndo(go, "Scale redesign");
        go.transform.SetPositionAndRotation(f.o + (f.x * pos.x + f.y * pos.y + f.z * pos.z) * f.s, f.rot * localRot);
        go.transform.SetParent(parent, true);
        return go;
    }
    static MeshRenderer Finish(GameObject go, Mesh mesh, Material mat)
    {
        string path = AssetDatabase.GenerateUniqueAssetPath($"{Folder}/Mesh_{go.name.Substring(Prefix.Length)}.asset");
        AssetDatabase.CreateAsset(mesh, path);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        return r;
    }
    // Revolves a (radius, height) profile around the part's up axis. Faceted (flat normals) for the toon look.
    static MeshRenderer Lathe(Transform parent, Frame f, Vector3 pos, string name, int seg, Material mat, Vector2[] prof, Quaternion? rot = null)
    {
        var go = Place(parent, f, pos, rot ?? Quaternion.identity, name);
        var v = new List<Vector3>(); var tri = new List<int>();
        float s = f.s;
        for (int i = 0; i < prof.Length - 1; i++)
            for (int k = 0; k < seg; k++)
            {
                float a0 = k * Mathf.PI * 2f / seg + Mathf.PI / seg, a1 = (k + 1) * Mathf.PI * 2f / seg + Mathf.PI / seg;
                Vector3 P(Vector2 p, float a) => new Vector3(Mathf.Cos(a) * p.x, p.y, Mathf.Sin(a) * p.x) * s;
                var q = new[] { P(prof[i], a0), P(prof[i], a1), P(prof[i + 1], a1), P(prof[i + 1], a0) };
                int b = v.Count; v.AddRange(q);
                tri.AddRange(new[] { b, b + 2, b + 1, b, b + 3, b + 2 });
            }
        var m = new Mesh { name = name };
        m.SetVertices(v); m.SetTriangles(tri, 0);
        Weld(m);
        return Finish(go, m, mat);
    }
    static MeshRenderer Box(Transform parent, Frame f, Vector3 pos, Vector3 size, Quaternion rot, string name, Material mat)
    {
        var go = Place(parent, f, pos, rot, name);
        var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
        var src = tmp.GetComponent<MeshFilter>().sharedMesh;
        var v = src.vertices;
        for (int i = 0; i < v.Length; i++) v[i] = Vector3.Scale(v[i], size * f.s);
        var m = new Mesh { name = name };
        m.vertices = v; m.triangles = src.triangles; m.normals = src.normals; m.RecalculateBounds();
        Object.DestroyImmediate(tmp);
        return Finish(go, m, mat);
    }
    // Thin 6-sided rod from a to b (model units).
    static MeshRenderer Cyl(Transform parent, Frame f, Vector3 a, Vector3 b, float r, string name, Material mat)
    {
        var dir = b - a;
        var rot = Quaternion.FromToRotation(Vector3.up, dir.normalized);
        return Lathe(parent, f, a, name, 6, mat, new[] { new Vector2(0, 0), new Vector2(r, 0), new Vector2(r, dir.magnitude), new Vector2(0, dir.magnitude) }, rot);
    }
    // Flat-shaded triangles; normals per face so the toon bands read as facets.
    static void Weld(Mesh m)
    {
        var v = m.vertices; var t = m.triangles;
        var nv = new Vector3[t.Length]; var nn = new Vector3[t.Length]; var nt = new int[t.Length];
        for (int i = 0; i < t.Length; i += 3)
        {
            Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]];
            var n = Vector3.Cross(b - a, c - a);
            n = n.sqrMagnitude > 1e-12f ? n.normalized : Vector3.up;
            nv[i] = a; nv[i + 1] = b; nv[i + 2] = c; nn[i] = nn[i + 1] = nn[i + 2] = n;
            nt[i] = i; nt[i + 1] = i + 1; nt[i + 2] = i + 2;
        }
        m.Clear(); m.vertices = nv; m.normals = nn; m.triangles = nt; m.RecalculateBounds();
    }
    static Material Toon(string name, Color color, float spec)
    {
        string path = $"{Folder}/Scale_{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m) return m;
        var shader = Shader.Find("Yut/Toon Prop");
        bool toon = shader;
        m = new Material(toon ? shader : Shader.Find("Universal Render Pipeline/Lit")) { name = "Scale_" + name };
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
            m.SetFloat("_SpecStrength", spec);
        }
        AssetDatabase.CreateAsset(m, path);
        return m;
    }
}
