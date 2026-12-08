using UnityEngine;
using UnityEngine.UI;

// Paper texture + film grain overlay (12/8 blend test): tiles a RawImage over the screen at a fixed
// pixel size and jumps its offset a few times a second, so the grain flickers like film.
[RequireComponent(typeof(RawImage))]
public sealed class YutGrainJitter : MonoBehaviour
{
    [Min(16f)] public float tilePixels = 512f;
    [Min(0f)] public float jumpsPerSecond = 12f;
    RawImage image;
    float next;

    void OnEnable() { image = GetComponent<RawImage>(); Apply(true); }
    void Update() { Apply(false); }

    void Apply(bool force)
    {
        if (!image) return;
        float t = Time.unscaledTime;
        if (!force && (jumpsPerSecond <= 0f || t < next)) return;
        next = t + (jumpsPerSecond > 0f ? 1f / jumpsPerSecond : 1e9f);
        var size = new Vector2(Screen.width / tilePixels, Screen.height / tilePixels);
        image.uvRect = new Rect(Random.value, Random.value, size.x, size.y);
    }
}
