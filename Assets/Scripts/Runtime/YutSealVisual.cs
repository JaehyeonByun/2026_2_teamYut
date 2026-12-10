using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// 12/10: look of a sealed piece. Red chains wrap the piece in an X (links pop in one by one),
// and a red outline is drawn around it. Destroying the returned object removes everything.
[DisallowMultipleComponent]
public sealed class YutSealVisual : MonoBehaviour
{
    static readonly Color ChainColor = new Color(.62f, .05f, .04f);
    static readonly Color OutlineColor = new Color(1.6f, .08f, .05f, 1f);   // HDR: glows a little with bloom
    const float OutlineWidth = .004f;
    const float WrapSeconds = .45f;

    static Mesh linkMesh;
    readonly List<GameObject> hulls = new List<GameObject>();
    readonly List<Mesh> ownedMeshes = new List<Mesh>();
    Material outlineMaterial, chainMaterial;

    public static GameObject Create(Component piece)
    {
        var go = new GameObject("SealVisual (runtime)");
        go.transform.SetParent(piece.transform, false);
        var visual = go.AddComponent<YutSealVisual>();
        visual.Build(piece.transform);
        return go;
    }

    void Build(Transform piece)
    {
        var sources = new List<Renderer>();
        foreach (var r in piece.GetComponentsInChildren<Renderer>(true))
        {
            if (r.transform.IsChildOf(transform)) continue;
            if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
            if (r.gameObject.name.Contains("(runtime)") || !r.enabled || !r.gameObject.activeInHierarchy) continue;
            if (r.GetComponent<TextMesh>()) continue;
            sources.Add(r);
        }
        if (sources.Count == 0) return;
        Bounds b = sources[0].bounds;
        foreach (var r in sources) b.Encapsulate(r.bounds);

        // World-unit space under the piece, so the piece's own scale does not distort the chains.
        transform.position = b.center;
        var ls = piece.lossyScale;
        transform.localScale = new Vector3(1f / Mathf.Max(1e-3f, Mathf.Abs(ls.x)), 1f / Mathf.Max(1e-3f, Mathf.Abs(ls.y)), 1f / Mathf.Max(1e-3f, Mathf.Abs(ls.z)));

        BuildOutline(sources);
        BuildChains(b);
    }

    void BuildOutline(List<Renderer> sources)
    {
        var shader = Resources.Load<Shader>("YutInteraction/PieceOutline");
        if (shader == null || !shader.isSupported) return;
        outlineMaterial = new Material(shader) { name = "Seal outline (runtime)" };
        outlineMaterial.SetColor("_Color", OutlineColor);
        outlineMaterial.SetFloat("_Width", OutlineWidth);
        foreach (var source in sources)
        {
            var skinned = source as SkinnedMeshRenderer;
            var filter = source.GetComponent<MeshFilter>();
            Mesh mesh = skinned ? skinned.sharedMesh : filter ? filter.sharedMesh : null;
            if (!mesh) continue;
            mesh = SmoothNormals(mesh);
            var obj = new GameObject("Seal outline (runtime)") { layer = source.gameObject.layer };
            obj.transform.SetParent(source.transform, false);
            Renderer hull;
            if (skinned)
            {
                var t = obj.AddComponent<SkinnedMeshRenderer>();
                t.sharedMesh = mesh; t.bones = skinned.bones; t.rootBone = skinned.rootBone;
                t.localBounds = skinned.localBounds; t.updateWhenOffscreen = true;
                hull = t;
            }
            else { obj.AddComponent<MeshFilter>().sharedMesh = mesh; hull = obj.AddComponent<MeshRenderer>(); }
            var mats = new Material[mesh.subMeshCount];
            for (int i = 0; i < mats.Length; i++) mats[i] = outlineMaterial;
            hull.sharedMaterials = mats;
            hull.shadowCastingMode = ShadowCastingMode.Off;
            hull.receiveShadows = false;
            hulls.Add(obj);
        }
    }

    Mesh SmoothNormals(Mesh source)
    {
        if (!source.isReadable) return source;
        var v = source.vertices; var n = source.normals;
        if (v.Length != n.Length) return source;
        var sums = new Dictionary<Vector3, Vector3>();
        for (int i = 0; i < v.Length; i++) { sums.TryGetValue(v[i], out var s); sums[v[i]] = s + n[i]; }
        for (int i = 0; i < v.Length; i++) n[i] = sums[v[i]].normalized;
        var clone = Instantiate(source); clone.name = source.name + " (seal outline)"; clone.normals = n;
        ownedMeshes.Add(clone);
        return clone;
    }

    // Two chain loops tilted opposite ways around the piece: from the front they cross as an X.
    // The chain root turns to face the camera (yaw only), so the X always faces the viewer.
    void BuildChains(Bounds b)
    {
        var root = new GameObject("Seal chains (runtime)").transform;
        root.SetParent(transform, false);
        root.gameObject.AddComponent<YutBillboard>();
        chainMaterial = MakeChainMaterial();
        if (!linkMesh) linkMesh = BuildLinkMesh();

        float hw = Mathf.Max(b.extents.x, b.extents.z) * 1.12f;    // half width (faces the camera)
        float hh = b.extents.y * .92f;                              // half height
        float hd = Mathf.Max(b.extents.x, b.extents.z) * 1.12f;    // half depth
        float theta = Mathf.Atan2(hh, hw);
        float a = Mathf.Sqrt(hw * hw + hh * hh);
        float linkSize = Mathf.Clamp(Mathf.Min(hw, hh) * .2f, .003f, .03f);

        var links = new List<Transform>();
        for (int side = -1; side <= 1; side += 2)
        {
            // Approximate loop length, then lay links one link-length apart.
            int samples = 96; var pts = new Vector3[samples + 1]; float length = 0;
            for (int i = 0; i <= samples; i++)
            {
                float t = i * Mathf.PI * 2f / samples;
                float c = Mathf.Cos(t);
                pts[i] = new Vector3(a * c * Mathf.Cos(theta), side * a * c * Mathf.Sin(theta), hd * Mathf.Sin(t));
                if (i > 0) length += Vector3.Distance(pts[i], pts[i - 1]);
            }
            int count = Mathf.Max(12, Mathf.RoundToInt(length / (linkSize * .66f)));   // link pitch = inner length
            float step = length / count, walked = 0, next = 0; int seg = 1, n = 0;
            while (n < count && seg <= samples)
            {
                float d = Vector3.Distance(pts[seg], pts[seg - 1]);
                if (walked + d < next) { walked += d; seg++; continue; }
                float k = (next - walked) / Mathf.Max(1e-6f, d);
                var p = Vector3.Lerp(pts[seg - 1], pts[seg], k);
                var tangent = (pts[seg] - pts[seg - 1]).normalized;
                var link = new GameObject("Link").transform;
                link.SetParent(root, false);
                link.localPosition = p;
                // Alternate links turn 90 degrees around the chain direction, like a real chain.
                var outward = Vector3.ProjectOnPlane(p, tangent).normalized;
                if (outward.sqrMagnitude < 1e-6f) outward = Vector3.up;
                link.localRotation = Quaternion.LookRotation(tangent, outward) * Quaternion.Euler(0, 0, (n % 2) * 90f);
                link.localScale = Vector3.zero;
                link.gameObject.AddComponent<MeshFilter>().sharedMesh = linkMesh;
                var mr = link.gameObject.AddComponent<MeshRenderer>();
                mr.sharedMaterial = chainMaterial; mr.shadowCastingMode = ShadowCastingMode.Off;
                links.Add(link);
                n++; next += step;
            }
        }
        StartCoroutine(Wrap(links, linkSize));
    }

    // The links appear one after another along both loops at the same time.
    IEnumerator Wrap(List<Transform> links, float size)
    {
        int half = Mathf.Max(1, links.Count / 2);
        for (float t = 0; t < WrapSeconds + .15f; t += Time.deltaTime)
        {
            for (int i = 0; i < links.Count; i++)
            {
                float start = (i % half) / (float)half * WrapSeconds;
                float k = Mathf.Clamp01((t - start) / .12f);
                float pop = k < 1f ? Mathf.Sin(k * Mathf.PI * .5f) * (1f + .25f * Mathf.Sin(k * Mathf.PI)) : 1f;
                if (links[i]) links[i].localScale = Vector3.one * size * pop;
            }
            yield return null;
        }
        foreach (var l in links) if (l) l.localScale = Vector3.one * size;
    }

    static Material MakeChainMaterial()
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader)
        {
            var m = new Material(shader) { name = "Seal chain (runtime)" };
            m.SetColor("_BaseColor", ChainColor);
            m.SetFloat("_Metallic", .55f);
            m.SetFloat("_Smoothness", .55f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", ChainColor * .45f);
            return m;
        }
        shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
        var u = new Material(shader) { name = "Seal chain (runtime)" };
        u.color = ChainColor;
        if (u.HasProperty("_BaseColor")) u.SetColor("_BaseColor", ChainColor);
        return u;
    }

    // One oval chain link (torus stretched along Z), 1 unit long, built once and shared.
    static Mesh BuildLinkMesh()
    {
        const int ring = 14, tube = 6;
        float R = .32f, r = .1f, stretch = 1.45f;
        var verts = new List<Vector3>(); var norms = new List<Vector3>(); var tris = new List<int>();
        for (int i = 0; i <= ring; i++)
        {
            float u = i * Mathf.PI * 2f / ring;
            var dir = new Vector3(0, Mathf.Sin(u), Mathf.Cos(u));
            for (int j = 0; j <= tube; j++)
            {
                float w = j * Mathf.PI * 2f / tube;
                var n = dir * Mathf.Cos(w) + Vector3.right * Mathf.Sin(w);
                var p = dir * R + n * r;
                p.z *= stretch;
                verts.Add(p); norms.Add(n);
            }
        }
        for (int i = 0; i < ring; i++)
            for (int j = 0; j < tube; j++)
            {
                int a = i * (tube + 1) + j, b = a + tube + 1;
                tris.Add(a); tris.Add(b); tris.Add(a + 1);
                tris.Add(a + 1); tris.Add(b); tris.Add(b + 1);
            }
        var mesh = new Mesh { name = "Seal chain link (runtime)" };
        mesh.SetVertices(verts); mesh.SetNormals(norms); mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    void OnDestroy()
    {
        foreach (var h in hulls) if (h) Destroy(h);
        foreach (var m in ownedMeshes) if (m) Destroy(m);
        if (outlineMaterial) Destroy(outlineMaterial);
        if (chainMaterial) Destroy(chainMaterial);
    }
}
