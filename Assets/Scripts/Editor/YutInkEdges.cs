using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// "Black plane" ink lines (12/8, from the reference game): thin black strips laid flat on the faces
// along every hard edge of a mesh, slightly tapered and uneven like a brush line. Together with the
// toon shader's outline they make 3D props read like inked drawings.
// Tools > Yut Duel > Look 3D > Ink Edges > 1 Add To Props / 2 Remove From Props
//   Props = the table, yut board, soul scale, yut sticks and candles (the Look 3D materials).
// Each strip mesh is saved under Assets/YutLook/InkEdges and parented to its prop (moves with it).
public static class YutInkEdges
{
    const string Menu = "Tools/Yut Duel/Look 3D/Ink Edges/";
    public const string Folder = "Assets/YutLook/InkEdges";
    public const string ChildName = "InkEdges";
    const string MatPath = Folder + "/YutInkEdge.mat";

    static readonly (string path, float width)[] Props =
    {
        ("Assets/Models_3D/RoughWoodTable/Generated/RoughWood.mat", .012f),
        ("Assets/Models_3D/WoodenYutBoard/Generated/EngravedWood.mat", .006f),
        ("Assets/Models_3D/SoulScale/Generated/SoulScale_Bronze.mat", .006f),
        ("Assets/Models_3D/YutLowPoly/Generated/Wood.mat", .004f),
        ("Assets/Models_3D/YutLowPoly/Generated/Wood_BackDo.mat", .004f),
        ("Assets/Models_3D/ToonTwinCandles/Generated/Wax.mat", .005f),
        ("Assets/Models_3D/ToonTwinCandles/Generated/Trim.mat", .005f),
        ("Assets/Models_3D/ToonTwinCandles/Generated/Metal.mat", .005f),
        ("Assets/Models_3D/StylizedCandleHolder/Generated/Candle_StylizedLit.mat", .005f),
    };

    [MenuItem(Menu + "1 Add To Props")]
    public static void AddToProps()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode first."); return; }
        var widths = new Dictionary<Material, float>();
        foreach (var p in Props) { var m = AssetDatabase.LoadAssetAtPath<Material>(p.path); if (m) widths[m] = p.width; }
        int n = 0;
        foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (r.name == ChildName || !r.sharedMaterial || !widths.TryGetValue(r.sharedMaterial, out float w)) continue;
            if (r.transform.Find(ChildName)) continue;
            if (Build(r, w, 38f)) n++;
        }
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("Ink edges added to " + n + " prop(s). Save the scene. Width per prop: YutInkEdges.Props.");
    }

    [MenuItem(Menu + "2 Remove From Props")]
    public static void RemoveFromProps()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode first."); return; }
        int n = 0;
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t == null || t.name != ChildName || !t.GetComponent<MeshFilter>()) continue;
            if (t.GetComponentInParent<YutRoom3DState>(true)) continue;   // the 3D room manages its own
            var mesh = t.GetComponent<MeshFilter>().sharedMesh;
            Undo.DestroyObjectImmediate(t.gameObject);
            string p = mesh ? AssetDatabase.GetAssetPath(mesh) : "";
            if (p.StartsWith(Folder)) AssetDatabase.DeleteAsset(p);
            n++;
        }
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("Removed " + n + " ink edge object(s). Save the scene.");
    }

    public static Material InkMaterial()
    {
        EnsureFolder();
        var m = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
        if (m) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "YutInkEdge" };
        m.SetColor("_BaseColor", new Color(.07f, .045f, .045f));
        if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);          // both sides
        AssetDatabase.CreateAsset(m, MatPath);
        return m;
    }

    static void EnsureFolder()
    {
        if (!AssetDatabase.IsValidFolder("Assets/YutLook")) AssetDatabase.CreateFolder("Assets", "YutLook");
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/YutLook", "InkEdges");
    }

    static float Hash(int i) { uint x = (uint)i * 2654435761u; x ^= x >> 13; x *= 1274126177u; return (x & 0xFFFF) / 65535f; }

    // Builds the strip mesh for one renderer. widthWorld = strip width in metres, angle = minimum
    // angle between two faces for their shared edge to count as a hard edge.
    public static bool Build(MeshRenderer r, float widthWorld, float angle)
    {
        var mf = r.GetComponent<MeshFilter>();
        var src = mf ? mf.sharedMesh : null;
        if (!src) return false;
        var tr = r.transform;
        var verts = src.vertices;
        var wv = new Vector3[verts.Length];
        for (int i = 0; i < verts.Length; i++) wv[i] = tr.TransformPoint(verts[i]);

        // Weld by position so split normals/UV seams do not hide hard edges.
        var weld = new Dictionary<Vector3Int, int>();
        var id = new int[wv.Length];
        var pos = new List<Vector3>();
        for (int i = 0; i < wv.Length; i++)
        {
            var k = Vector3Int.RoundToInt(wv[i] * 10000f);
            if (!weld.TryGetValue(k, out int w)) { w = pos.Count; weld[k] = w; pos.Add(wv[i]); }
            id[i] = w;
        }
        var tris = new List<int>();
        for (int s = 0; s < src.subMeshCount; s++)
            if (src.GetTopology(s) == MeshTopology.Triangles) tris.AddRange(src.GetTriangles(s));
        int faces = tris.Count / 3;
        var fn = new Vector3[faces]; var fc = new Vector3[faces];
        var edges = new Dictionary<long, List<int>>();
        for (int f = 0; f < faces; f++)
        {
            int a = id[tris[f * 3]], b = id[tris[f * 3 + 1]], c = id[tris[f * 3 + 2]];
            if (a == b || b == c || a == c) { fn[f] = Vector3.zero; continue; }
            fn[f] = Vector3.Cross(pos[b] - pos[a], pos[c] - pos[a]).normalized;
            fc[f] = (pos[a] + pos[b] + pos[c]) / 3f;
            AddEdge(edges, a, b, f); AddEdge(edges, b, c, f); AddEdge(edges, c, a, f);
        }

        var ov = new List<Vector3>(); var oi = new List<int>();
        foreach (var e in edges)
        {
            var fl = e.Value;
            bool hard = fl.Count == 1 || (fl.Count == 2 && Vector3.Angle(fn[fl[0]], fn[fl[1]]) >= angle);
            if (!hard || fl.Count > 2) continue;
            int ia = (int)(e.Key >> 32), ib = (int)(e.Key & 0xffffffff);
            Vector3 A = pos[ia], B = pos[ib], dir = (B - A);
            float len = dir.magnitude; if (len < 1e-5f) continue; dir /= len;
            foreach (int f in fl)
            {
                if (fn[f] == Vector3.zero) continue;
                Vector3 inward = Vector3.Cross(fn[f], dir).normalized;
                Vector3 mid = (A + B) * .5f;
                if (Vector3.Dot(inward, fc[f] - mid) < 0) inward = -inward;
                // Keep the strip inside thin faces: at most 45% of the face's height above this edge.
                float h = Vector3.Dot(fc[f] - mid, inward) * 3f;
                float wMax = Mathf.Max(.0005f, h * .45f);
                float wa = Mathf.Min(wMax, widthWorld * (.7f + .6f * Hash(ia)));
                float wb = Mathf.Min(wMax, widthWorld * (.7f + .6f * Hash(ib)));
                Vector3 lift = fn[f] * .0007f;
                int bi = ov.Count;
                ov.Add(tr.InverseTransformPoint(A + lift));
                ov.Add(tr.InverseTransformPoint(B + lift));
                ov.Add(tr.InverseTransformPoint(B + inward * wb + lift));
                ov.Add(tr.InverseTransformPoint(A + inward * wa + lift));
                oi.Add(bi); oi.Add(bi + 1); oi.Add(bi + 2); oi.Add(bi); oi.Add(bi + 2); oi.Add(bi + 3);
            }
        }
        if (ov.Count == 0) return false;

        EnsureFolder();
        var mesh = new Mesh { name = r.name + "_InkEdges" };
        if (ov.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(ov); mesh.SetTriangles(oi, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
        string path = AssetDatabase.GenerateUniqueAssetPath(Folder + "/" + Sanitize(r.name) + "_InkEdges.asset");
        AssetDatabase.CreateAsset(mesh, path);

        var go = new GameObject(ChildName, typeof(MeshFilter), typeof(MeshRenderer));
        Undo.RegisterCreatedObjectUndo(go, "Ink edges");
        go.transform.SetParent(tr, false);
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = InkMaterial();
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        return true;
    }

    static void AddEdge(Dictionary<long, List<int>> edges, int a, int b, int f)
    {
        long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
        if (!edges.TryGetValue(key, out var l)) edges[key] = l = new List<int>(2);
        l.Add(f);
    }
    static string Sanitize(string s)
    {
        foreach (char c in System.IO.Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
        return s.Replace(' ', '_');
    }
}
