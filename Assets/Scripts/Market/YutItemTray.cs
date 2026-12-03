using System.Collections.Generic;
using UnityEngine;

// Shows each side's owned items on the table, one object per slot (4 per side by default).
// Slot anchors are ordinary scene Transforms: move them freely. Objects created here live under a
// runtime-only child of each anchor and are replaced on every Refresh.
[DisallowMultipleComponent]
public sealed class YutItemTray : MonoBehaviour
{
    [Tooltip("Player's item slots, in fill order.")]
    public Transform[] playerSlots = new Transform[4];
    [Tooltip("Opponent's item slots, in fill order.")]
    public Transform[] opponentSlots = new Transform[4];
    [Min(.02f)] public float placeholderSize = .11f;
    public Color[] itemColors =
    {
        new Color(.12f, .12f, .14f), new Color(.80f, .72f, .55f), new Color(.92f, .86f, .66f),
        new Color(.72f, .16f, .14f), new Color(.18f, .42f, .38f), new Color(1f, .58f, .28f)
    };
    readonly List<GameObject> spawned = new List<GameObject>();
    MaterialPropertyBlock block;

    public void Refresh(IReadOnlyList<int> player, IReadOnlyList<int> opponent, YutMarketSettings settings)
    {
        Clear();
        Fill(playerSlots, player, settings);
        Fill(opponentSlots, opponent, settings);
    }
    public void Clear()
    {
        foreach (var g in spawned) if (g) Destroy(g);
        spawned.Clear();
    }
    void OnDisable() => Clear();

    void Fill(Transform[] slots, IReadOnlyList<int> items, YutMarketSettings settings)
    {
        if (slots == null || items == null) return;
        for (int i = 0; i < items.Count && i < slots.Length; i++)
        {
            if (!slots[i]) continue;
            int id = items[i];
            var prefab = settings ? settings.GetItem(id).visualPrefab : null;
            var g = prefab ? Instantiate(prefab) : Placeholder(id);
            g.name = "Owned " + (settings ? settings.GetItem(id).title : id.ToString()) + " (runtime)";
            g.hideFlags = HideFlags.DontSave;
            g.transform.SetParent(slots[i], false);
            spawned.Add(g);
        }
    }

    GameObject Placeholder(int id)
    {
        PrimitiveType type; Vector3 size;
        switch (id)
        {
            case 0: type = PrimitiveType.Cube; size = new Vector3(.45f, 1f, .45f); break;     // 숯먹
            case 1: type = PrimitiveType.Capsule; size = new Vector3(.35f, .8f, .35f); break;  // 매듭끈
            case 2: type = PrimitiveType.Sphere; size = Vector3.one * .8f; break;              // 밀랍 구슬
            case 3: type = PrimitiveType.Cylinder; size = new Vector3(.75f, .5f, .75f); break; // 붉은 인장
            case 4: type = PrimitiveType.Sphere; size = new Vector3(.9f, .7f, .9f); break;     // 먹빛 옥
            default: type = PrimitiveType.Capsule; size = new Vector3(.3f, .9f, .3f); break;   // 혼불 심지
        }
        var g = GameObject.CreatePrimitive(type);
        var col = g.GetComponent<Collider>(); if (col) Destroy(col); // never block board clicks
        g.transform.localScale = size * placeholderSize;
        g.transform.localPosition = Vector3.up * (size.y * placeholderSize * (type == PrimitiveType.Cube || type == PrimitiveType.Sphere ? .5f : 1f));
        block ??= new MaterialPropertyBlock();
        var r = g.GetComponent<Renderer>();
        Color c = id >= 0 && id < itemColors.Length ? itemColors[id] : Color.gray;
        r.GetPropertyBlock(block); block.SetColor("_BaseColor", c); block.SetColor("_Color", c); r.SetPropertyBlock(block);
        return g;
    }

#if UNITY_EDITOR
    void OnDrawGizmos()
    {
        Gizmos.color = new Color(.4f, 1f, .8f, .8f);
        if (playerSlots != null) foreach (var s in playerSlots) if (s) Gizmos.DrawWireCube(s.position + Vector3.up * .04f, new Vector3(.16f, .08f, .16f));
        Gizmos.color = new Color(1f, .6f, .4f, .8f);
        if (opponentSlots != null) foreach (var s in opponentSlots) if (s) Gizmos.DrawWireCube(s.position + Vector3.up * .04f, new Vector3(.16f, .08f, .16f));
    }
#endif
}
