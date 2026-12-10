using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Tools > Yut Duel > Look 3D > Ink Edges > 3 Add To Soul Scale / 4 Remove From Soul Scale   (12/10)
// The soul scale is a skinned (rigged) mesh, so "1 Add To Props" skipped it. This bakes the scale in
// its rest pose, splits it by bone (every vertex follows exactly one bone: Root / Beam / Hang_L / Hang_R),
// lays the same black ink strips along the hard edges and parents each strip mesh to its bone, so the
// lines tilt with the beam and the hanging plates. Run it with the scale level (not tilted).
// The toon outline of SoulScale_Bronze (Look 3D) stays as it is.
public static class YutScaleInkSetup
{
    const string Menu = "Tools/Yut Duel/Look 3D/Ink Edges/";
    const string BronzePath = "Assets/Models_3D/SoulScale/Generated/SoulScale_Bronze.mat";
    const float Width = .005f;   // metres in the world (the scale stands about 0.7 m tall)
    const float Angle = 38f;     // faces meeting at this angle or more get a line

    [MenuItem(Menu + "3 Add To Soul Scale")]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode first."); return; }
        int built = 0, renderers = 0;
        foreach (var smr in Targets())
        {
            if (!smr.enabled) continue;   // hidden by the scale redesign (Look 3D > Scale)
            renderers++;
            RemoveFrom(smr);
            var mesh = smr.sharedMesh;
            var bones = smr.bones;
            if (!mesh || bones == null || bones.Length == 0) continue;
            var baked = new Mesh();
            smr.BakeMesh(baked, true);
            var toWorld = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
            var bv = baked.vertices;
            var wv = new Vector3[bv.Length];
            for (int i = 0; i < bv.Length; i++) wv[i] = toWorld.MultiplyPoint3x4(bv[i]);
            Object.DestroyImmediate(baked);

            var weights = mesh.boneWeights;
            var groups = new Dictionary<int, List<int>>();
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                if (mesh.GetTopology(s) != MeshTopology.Triangles) continue;
                var t = mesh.GetTriangles(s);
                for (int i = 0; i < t.Length; i += 3)
                {
                    int bone = weights.Length > t[i] ? Dominant(weights[t[i]]) : 0;
                    if (!groups.TryGetValue(bone, out var list)) groups[bone] = list = new List<int>();
                    list.Add(t[i]); list.Add(t[i + 1]); list.Add(t[i + 2]);
                }
            }
            foreach (var g in groups)
            {
                var parent = g.Key >= 0 && g.Key < bones.Length && bones[g.Key] ? bones[g.Key] : smr.transform;
                if (BuildStrips(wv, g.Value, parent, smr.name + "_" + parent.name)) built++;
            }
        }
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        if (renderers == 0) Debug.LogWarning("Soul scale not found (a SkinnedMeshRenderer using SoulScale_Bronze).");
        else Debug.Log($"Ink edges added to the soul scale: {built} strip mesh(es) on its bones. Save the scene. Remove with 4 Remove From Soul Scale.");
    }

    [MenuItem(Menu + "4 Remove From Soul Scale")]
    public static void Revert()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode first."); return; }
        int n = 0;
        foreach (var smr in Targets()) n += RemoveFrom(smr);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log($"Removed {n} soul scale ink edge object(s). Save the scene.");
    }

    static IEnumerable<SkinnedMeshRenderer> Targets()
    {
        var bronze = AssetDatabase.LoadAssetAtPath<Material>(BronzePath);
        foreach (var smr in Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            bool match = smr.name.Contains("SoulScale");
            foreach (var m in smr.sharedMaterials) if (m && m == bronze) match = true;
            if (match) yield return smr;
        }
    }
    static int RemoveFrom(SkinnedMeshRenderer smr)
    {
        int n = 0;
        var roots = new List<Transform>();
        if (smr.bones != null) foreach (var b in smr.bones) if (b) roots.Add(b);
        roots.Add(smr.transform);
        var seen = new HashSet<Transform>();
        foreach (var root in roots)
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                // Only strips sitting directly on a bone (this script's); redesign parts keep their own.
                if (!t || t.name != YutInkEdges.ChildName || !roots.Contains(t.parent) || !seen.Add(t) || !t.GetComponent<MeshFilter>()) continue;
                var mf = t.GetComponent<MeshFilter>();
                string p = mf.sharedMesh ? AssetDatabase.GetAssetPath(mf.sharedMesh) : "";
                Undo.DestroyObjectImmediate(t.gameObject);
                if (p.StartsWith(YutInkEdges.Folder)) AssetDatabase.DeleteAsset(p);
                n++;
            }
        return n;
    }
    static int Dominant(BoneWeight w)
    {
        int i = w.boneIndex0; float best = w.weight0;
        if (w.weight1 > best) { best = w.weight1; i = w.boneIndex1; }
        if (w.weight2 > best) { best = w.weight2; i = w.boneIndex2; }
        if (w.weight3 > best) { i = w.boneIndex3; }
        return i;
    }

    static float Hash(int i) { uint x = (uint)i * 2654435761u; x ^= x >> 13; x *= 1274126177u; return (x & 0xFFFF) / 65535f; }

    // Same strip rule as YutInkEdges.Build, from world-space triangles; the mesh is stored in parent space.
    static bool BuildStrips(Vector3[] wv, List<int> tris, Transform parent, string name)
    {
        var weld = new Dictionary<Vector3Int, int>();
        var pos = new List<Vector3>();
        var id = new Dictionary<int, int>();
        foreach (int v in tris)
        {
            if (id.ContainsKey(v)) continue;
            var k = Vector3Int.RoundToInt(wv[v] * 10000f);
            if (!weld.TryGetValue(k, out int w)) { w = pos.Count; weld[k] = w; pos.Add(wv[v]); }
            id[v] = w;
        }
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
            bool hard = fl.Count == 1 || (fl.Count == 2 && Vector3.Angle(fn[fl[0]], fn[fl[1]]) >= Angle);
            if (!hard || fl.Count > 2) continue;
            int ia = (int)(e.Key >> 32), ib = (int)(e.Key & 0xffffffff);
            Vector3 A = pos[ia], B = pos[ib], dir = B - A;
            float len = dir.magnitude; if (len < 1e-5f) continue; dir /= len;
            foreach (int f in fl)
            {
                if (fn[f] == Vector3.zero) continue;
                Vector3 inward = Vector3.Cross(fn[f], dir).normalized;
                Vector3 mid = (A + B) * .5f;
                if (Vector3.Dot(inward, fc[f] - mid) < 0) inward = -inward;
                float h = Vector3.Dot(fc[f] - mid, inward) * 3f;
                float wMax = Mathf.Max(.0004f, h * .45f);
                float wa = Mathf.Min(wMax, Width * (.7f + .6f * Hash(ia)));
                float wb = Mathf.Min(wMax, Width * (.7f + .6f * Hash(ib)));
                Vector3 lift = fn[f] * .0006f;
                int bi = ov.Count;
                ov.Add(parent.InverseTransformPoint(A + lift));
                ov.Add(parent.InverseTransformPoint(B + lift));
                ov.Add(parent.InverseTransformPoint(B + inward * wb + lift));
                ov.Add(parent.InverseTransformPoint(A + inward * wa + lift));
                oi.Add(bi); oi.Add(bi + 1); oi.Add(bi + 2); oi.Add(bi); oi.Add(bi + 2); oi.Add(bi + 3);
            }
        }
        if (ov.Count == 0) return false;

        var ink = YutInkEdges.InkMaterial();   // also makes sure the folder exists
        var strip = new Mesh { name = name + "_InkEdges" };
        if (ov.Count > 65000) strip.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        strip.SetVertices(ov); strip.SetTriangles(oi, 0); strip.RecalculateNormals(); strip.RecalculateBounds();
        string safe = name;
        foreach (char ch in System.IO.Path.GetInvalidFileNameChars()) safe = safe.Replace(ch, '_');
        string path = AssetDatabase.GenerateUniqueAssetPath(YutInkEdges.Folder + "/" + safe.Replace(' ', '_') + "_InkEdges.asset");
        AssetDatabase.CreateAsset(strip, path);

        var go = new GameObject(YutInkEdges.ChildName, typeof(MeshFilter), typeof(MeshRenderer));
        Undo.RegisterCreatedObjectUndo(go, "Soul scale ink edges");
        go.transform.SetParent(parent, false);
        go.GetComponent<MeshFilter>().sharedMesh = strip;
        var mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = ink;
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
}
