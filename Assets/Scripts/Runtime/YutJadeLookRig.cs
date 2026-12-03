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
    public Color wallColor = new Color(.075f, .27f, .245f);
    public Color wainscotColor = new Color(.045f, .17f, .155f);
    public Color woodColor = new Color(.16f, .10f, .075f);
    public Color latticeColor = new Color(.03f, .10f, .09f);
    [Header("Backlit windows behind the character")]
    public Color glowColor = new Color(.42f, .95f, .80f);
    [Range(1f, 6f)] public float glowIntensity = 2.6f;
    [Header("Rim light behind the character")]
    public Color rimColor = new Color(.38f, .92f, .78f);
    [Min(0f)] public float rimIntensity = 2.2f;
    [Min(.1f)] public float rimRange = 3.5f;
    [Header("Fill light colour (replaces the cold blue fill)")]
    public Color fillColor = new Color(.35f, .80f, .70f);
    [Min(0f)] public float fillIntensity = .6f;
    [Header("Air: coloured haze far away instead of black fog")]
    public bool fog = true;
    public Color fogColor = new Color(.05f, .19f, .17f);
    [Min(0f)] public float fogStart = 6f;
    [Min(.1f)] public float fogEnd = 16f;
    public Color ambientSky = new Color(.12f, .34f, .30f);
    public Color ambientEquator = new Color(.09f, .23f, .21f);
    public Color ambientGround = new Color(.13f, .09f, .065f);
    public Color cameraBackground = new Color(.03f, .12f, .105f);
    [Header("Post processing")]
    [Range(0f, 3f)] public float bloomIntensity = .85f;
    [Range(0f, 2f)] public float bloomThreshold = .9f;
    [Range(-1f, 1f)] public float exposure = .2f;
    [Range(-100f, 100f)] public float saturation = 18f;
    [Range(-100f, 100f)] public float contrast = 10f;
    [Range(0f, 1f)] public float vignette = .28f;

    [Header("Created objects (do not delete while applied)")]
    public Transform backdrop;
    public Light rimLight;
    public Volume volume;
    public Material wallMaterial, wainscotMaterial, woodMaterial, latticeMaterial, glowMaterial;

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
