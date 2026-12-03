using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Jade backlit look (user decision 2026-12-04): a saturated, dense coloured background
// instead of grey darkness and fog. Values live here; Tools > Yut Duel > Jade Look applies them
// in the editor and they are saved with the scene. Restore puts the previous look back.
public sealed class YutJadeLookRig : MonoBehaviour
{
    [Header("Background wall (unlit, so the colour stays dense)")]
    // Softer preset (12/4 feedback: too bright). Deep, dense colour with lower value.
    public Color wallColor = new Color(.055f, .19f, .175f);
    public Color wainscotColor = new Color(.035f, .12f, .11f);
    public Color woodColor = new Color(.13f, .085f, .065f);
    public Color latticeColor = new Color(.025f, .075f, .07f);
    [Header("Backlit windows")]
    public Color glowColor = new Color(.30f, .66f, .58f);
    [Range(.5f, 6f)] public float glowIntensity = 1.6f;
    [Tooltip("The window right behind the 2D character is dimmer so the drawing reads in front of it.")]
    [Range(0f, 1f)] public float centerWindowGlow = .45f;
    [Header("Rim light behind the character")]
    public Color rimColor = new Color(.32f, .72f, .62f);
    [Min(0f)] public float rimIntensity = 1.2f;
    [Min(.1f)] public float rimRange = 3.5f;
    [Header("Fill light colour (replaces the cold blue fill)")]
    public Color fillColor = new Color(.30f, .62f, .56f);
    [Min(0f)] public float fillIntensity = .45f;
    [Header("Air: coloured haze far away instead of black fog")]
    public bool fog = true;
    public Color fogColor = new Color(.035f, .13f, .12f);
    [Min(0f)] public float fogStart = 6f;
    [Min(.1f)] public float fogEnd = 16f;
    public Color ambientSky = new Color(.10f, .26f, .235f);
    public Color ambientEquator = new Color(.075f, .18f, .165f);
    public Color ambientGround = new Color(.13f, .09f, .065f);
    public Color cameraBackground = new Color(.02f, .085f, .075f);
    [Header("Post processing")]
    [Range(0f, 3f)] public float bloomIntensity = .4f;
    [Range(0f, 2f)] public float bloomThreshold = .95f;
    [Range(-1f, 1f)] public float exposure = 0f;
    [Range(-100f, 100f)] public float saturation = 8f;
    [Range(-100f, 100f)] public float contrast = 6f;
    [Range(0f, 1f)] public float vignette = .32f;

    [Header("Created objects (do not delete while applied)")]
    public Transform backdrop;
    public Light rimLight;
    public Volume volume;
    public Material wallMaterial, wainscotMaterial, woodMaterial, latticeMaterial, glowMaterial, centerGlowMaterial;

    [HideInInspector] public bool hasBackup;
    [HideInInspector] public bool oldFog;
    [HideInInspector] public FogMode oldFogMode;
    [HideInInspector] public float oldFogStart, oldFogEnd, oldFogDensity, oldAmbientIntensity, oldReflectionIntensity;
    [HideInInspector] public Color oldFogColor, oldAmbientLight, oldAmbientSky, oldAmbientEquator, oldAmbientGround;
    [HideInInspector] public AmbientMode oldAmbientMode;
    [Serializable] public sealed class LightState { public Light light; public Color color; public float intensity; }
    [Serializable] public sealed class CameraState { public Camera camera; public CameraClearFlags clearFlags; public Color background; public bool postProcessing; }
    [Serializable] public sealed class ObjectState { public GameObject target; public bool active; }
    [HideInInspector] public List<LightState> savedLights = new List<LightState>();
    [HideInInspector] public List<CameraState> savedCameras = new List<CameraState>();
    [HideInInspector] public List<ObjectState> savedObjects = new List<ObjectState>();
}
