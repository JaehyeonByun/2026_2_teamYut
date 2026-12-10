using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Tools > Yut Duel > Shop > 9 Shopkeeper On / 10 Shopkeeper Off   (12/10)
// 9: stands the shopkeeper drawing (Assets/YutUI/Characters/shopkeeper_temp.png) behind the counter on
//    the right of the shop camera's view. Its bottom edge is hidden behind the counter, head at about 80%
//    of the screen height, plain unlit sprite (drawn exactly as painted). Running it again re-places it.
//    12/10: with shopkeeper_arm.png the right arm is a second sprite on the counter top (elbow resting
//    on it); both sprites line up exactly on screen.
// 10: removes both. The PNGs and material stay in the project.
public static class YutShopkeeperSetup
{
    const string Menu = "Tools/Yut Duel/Shop/";
    const string ObjectName = "Shopkeeper2D";
    public const string TexturePath = "Assets/YutUI/Characters/shopkeeper_temp.png";
    // 12/10: the right arm cut out on the same canvas; it stands IN FRONT of the counter so the elbow
    // rests on the counter top while the body stays behind it.
    public const string ArmPath = "Assets/YutUI/Characters/shopkeeper_arm.png";
    const string ArmName = "Shopkeeper2D_Arm";
    const float ElbowPadPixels = 12f;     // the crops keep 12 px of empty space under the elbow
    const string PlainMat = "Assets/YutLook/Generated/YutCharacterPlain.mat";
    const string UnlitSprite = "Universal Render Pipeline/2D/Sprite-Unlit-Default";

    // Placement on the shop camera's screen (0..1). The shop camera is level; FOV 45, 16:9.
    const float ScreenX = .78f, HeadTopY = .80f, Fov = 45f, Aspect = 16f / 9f;
    const float BehindCounter = .3f;      // metres behind the counter's back edge
    const float HideBelowCounter = .08f;  // the drawing's bottom edge sits this far below the counter line

    [MenuItem(Menu + "9 Shopkeeper On")]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode first."); return; }
        var stageGo = GameObject.Find("ShopStage");
        var camGo = GameObject.Find("CM_Shop");
        if (!stageGo || !camGo) { Debug.LogWarning("ShopStage or CM_Shop not found in the open scene."); return; }
        var sprite = LoadSprite(TexturePath);
        var armSprite = LoadSprite(ArmPath);
        if (!sprite) { Debug.LogWarning("Sprite not found at " + TexturePath); return; }
        var stage = stageGo.transform;
        var cam = camGo.transform;

        // Counter in camera space: the painted 2D counter if it is showing, else the 3D CounterTop.
        Transform counter = stage.Find("Counter2D");
        if (!counter || !counter.gameObject.activeInHierarchy) counter = stage.Find("CounterTop");
        if (!counter) { Debug.LogWarning("ShopStage has no Counter2D or CounterTop."); return; }
        if (!LocalBounds(cam, counter, out float topY, out float backZ, out float frontZ)) { Debug.LogWarning("Counter has no mesh."); return; }

        float z = backZ + BehindCounter;
        var shelves = GameObject.Find("ShopShelves3D");
        // Stay in front of the shelves (squeeze between them and the counter if the gap is small).
        if (shelves && LocalBounds(cam, shelves.transform, out _, out _, out float shelfFrontZ) && shelfFrontZ > backZ)
            z = Mathf.Clamp(shelfFrontZ - .08f, backZ + .05f, backZ + BehindCounter);

        float halfH = z * Mathf.Tan(Fov * .5f * Mathf.Deg2Rad), halfW = halfH * Aspect;
        float top = (HeadTopY * 2f - 1f) * halfH;
        // Arm plane: on the counter top, a little behind its middle (just in front of a flat 2D counter).
        float armZ = backZ - frontZ < .03f ? backZ - .02f : Mathf.Lerp(frontZ, backZ, .6f);
        float bottom, height;
        if (armSprite)
        {
            // The elbow must land on the counter top: its ray at the arm plane hits height topY.
            float elbow = topY * z / armZ;
            float e = ElbowPadPixels / sprite.rect.height;
            height = Mathf.Max(.3f, (top - elbow) / (1f - e));
            bottom = elbow - e * height;
        }
        else
        {
            float occlusion = topY * z / backZ;                // counter's top edge seen at depth z
            bottom = occlusion - HideBelowCounter;
            height = Mathf.Max(.3f, top - bottom);
        }
        float scale = height / sprite.bounds.size.y;
        float width = sprite.bounds.size.x * scale;
        float x = (ScreenX * 2f - 1f) * halfW;
        x = Mathf.Min(x, halfW * .99f - width * .5f);         // keep the drawing on screen

        var go = stage.Find(ObjectName) ? stage.Find(ObjectName).gameObject : null;
        if (!go)
        {
            go = new GameObject(ObjectName);
            Undo.RegisterCreatedObjectUndo(go, "Shopkeeper");
            go.transform.SetParent(stage, false);
        }
        Undo.RecordObject(go.transform, "Shopkeeper");
        go.transform.position = cam.TransformPoint(new Vector3(x, bottom, z));
        go.transform.rotation = Quaternion.LookRotation(cam.forward, Vector3.up);
        go.transform.localScale = Vector3.one;
        var parentScale = go.transform.lossyScale;
        go.transform.localScale = new Vector3(scale / parentScale.x, scale / parentScale.y, scale / parentScale.z);

        var sr = go.GetComponent<SpriteRenderer>();
        if (!sr) sr = Undo.AddComponent<SpriteRenderer>(go);
        Undo.RecordObject(sr, "Shopkeeper");
        sr.sprite = sprite;
        var mat = PlainMaterial();
        if (mat) sr.sharedMaterial = mat;
        sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        sr.receiveShadows = false;

        // Right arm: same view ray, nearer plane, scaled by depth so it covers the body's arm exactly.
        var oldArm = stage.Find(ArmName);
        if (armSprite)
        {
            var arm = oldArm ? oldArm.gameObject : null;
            if (!arm)
            {
                arm = new GameObject(ArmName);
                Undo.RegisterCreatedObjectUndo(arm, "Shopkeeper arm");
                arm.transform.SetParent(stage, false);
            }
            float k = armZ / z;
            Undo.RecordObject(arm.transform, "Shopkeeper arm");
            arm.transform.position = cam.TransformPoint(new Vector3(x, bottom, z) * k);
            arm.transform.rotation = go.transform.rotation;
            arm.transform.localScale = go.transform.localScale * k;
            var asr = arm.GetComponent<SpriteRenderer>();
            if (!asr) asr = Undo.AddComponent<SpriteRenderer>(arm);
            Undo.RecordObject(asr, "Shopkeeper arm");
            asr.sprite = armSprite;
            asr.sharedMaterial = sr.sharedMaterial;
            asr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            asr.receiveShadows = false;
            asr.sortingOrder = sr.sortingOrder + 1;
        }
        else if (oldArm) Undo.DestroyObjectImmediate(oldArm.gameObject);

        EditorSceneManager.MarkSceneDirty(stage.gameObject.scene);
        Selection.activeGameObject = go;
        Debug.Log($"Shopkeeper placed behind the counter, right side of the shop view ({height:0.00} m tall){(armSprite ? ", right arm resting on the counter" : "")}. Save the scene. Remove with 10 Shopkeeper Off.", go);
    }

    [MenuItem(Menu + "10 Shopkeeper Off")]
    public static void Revert()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Stop Play mode first."); return; }
        var stage = GameObject.Find("ShopStage");
        var t = stage ? stage.transform.Find(ObjectName) : null;
        var a = stage ? stage.transform.Find(ArmName) : null;
        if (!t && !a) { Debug.Log("No shopkeeper to remove."); return; }
        var scene = stage.scene;
        if (a) Undo.DestroyObjectImmediate(a.gameObject);
        if (t) Undo.DestroyObjectImmediate(t.gameObject);
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("Shopkeeper removed. Save the scene.");
    }

    public static Sprite LoadSprite(string path)
    {
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (!importer) return null;
        bool changed = importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single
            || importer.maxTextureSize < 2048;
        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        if (settings.spriteAlignment != (int)SpriteAlignment.BottomCenter) changed = true;
        if (changed)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.maxTextureSize = 2048;
            importer.spritePixelsPerUnit = 1000f;
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.BottomCenter;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    // Bounds of every mesh under root, in the camera's local space (x right, y up, z forward).
    static bool LocalBounds(Transform cam, Transform root, out float topY, out float backZ)
        => LocalBounds(cam, root, out topY, out backZ, out _);
    static bool LocalBounds(Transform cam, Transform root, out float topY, out float backZ, out float frontZ)
    {
        topY = float.MinValue; backZ = float.MinValue; frontZ = float.MaxValue;
        bool any = false;
        foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if (!mf.sharedMesh || mf.name == YutInkEdges.ChildName) continue;
            var b = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                var corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                var p = cam.InverseTransformPoint(mf.transform.TransformPoint(corner));
                topY = Mathf.Max(topY, p.y); backZ = Mathf.Max(backZ, p.z); frontZ = Mathf.Min(frontZ, p.z);
                any = true;
            }
        }
        return any && backZ > .1f;
    }

    static Material PlainMaterial()
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(PlainMat);
        if (m) return m;
        var shader = Shader.Find(UnlitSprite);
        if (!shader) { Debug.LogWarning("Shader '" + UnlitSprite + "' not found; using the default sprite material."); return null; }
        if (!AssetDatabase.IsValidFolder("Assets/YutLook")) AssetDatabase.CreateFolder("Assets", "YutLook");
        if (!AssetDatabase.IsValidFolder("Assets/YutLook/Generated")) AssetDatabase.CreateFolder("Assets/YutLook", "Generated");
        m = new Material(shader) { name = "YutCharacterPlain" };
        AssetDatabase.CreateAsset(m, PlainMat);
        AssetDatabase.SaveAssets();
        return m;
    }
}
