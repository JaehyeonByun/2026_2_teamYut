using System;
using System.Collections.Generic;
using UnityEngine;

// Remembers what Tools > Yut Duel > Look 2D changed, so "Revert" can put it all back (12/4).
// Created on a scene object "Yut_Look2D"; do not delete it while the 2D look is applied.
public sealed class YutLook2DRig : MonoBehaviour
{
    [Serializable] public sealed class JadeValues
    {
        public Color wallColor, wainscotColor, latticeColor, glowColor;
        public float glowIntensity, centerWindowGlow, bloomIntensity, exposure, saturation;
    }
    [Serializable] public sealed class CharacterState
    {
        public SpriteRenderer renderer;
        public Vector3 localPosition, localScale;
        public Material material;
    }
    [Serializable] public sealed class ImageState { public UnityEngine.UI.Image image; public Color color; }

    [Header("Look 2D (applied)")]
    public bool applied;
    public JadeValues jadeBefore = new JadeValues();
    public CharacterState characterBefore = new CharacterState();
    public bool hudBankMovedBefore;
    public List<ImageState> framesBefore = new List<ImageState>();
    public List<GameObject> createdObjects = new List<GameObject>();

    [Header("Painted background layers")]
    public Transform backgroundLayers;
    public bool backdropActiveBefore = true;
}
