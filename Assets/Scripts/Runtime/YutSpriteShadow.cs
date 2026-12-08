using UnityEngine;

// Follows another SpriteRenderer's sprite and flip, so a shadow copy changes with the character's
// expression sprites (12/8 blend test). Colour/alpha are set on this renderer.
[ExecuteAlways]
[RequireComponent(typeof(SpriteRenderer))]
public sealed class YutSpriteShadow : MonoBehaviour
{
    public SpriteRenderer source;
    SpriteRenderer self;

    void LateUpdate()
    {
        if (!source) return;
        if (!self) self = GetComponent<SpriteRenderer>();
        if (self.sprite != source.sprite) self.sprite = source.sprite;
        self.flipX = source.flipX; self.flipY = source.flipY;
        self.enabled = source.enabled && source.gameObject.activeInHierarchy;
    }
}
