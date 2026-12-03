#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Unity.Cinemachine;

public static class YutMarketSceneSetup
{
    const string Folder = "Assets/YutMarketUpdate";
    [MenuItem("Tools/Yut Duel/Market/Connect World Shop and Dialogue")]
    static void Setup()
    {
        if (Application.isPlaying) { Debug.LogWarning("Stop Play mode before connecting the shop."); return; }
        var manager = Object.FindFirstObjectByType<YutTurnManager>();
        var director = Object.FindFirstObjectByType<CameraDirector>();
        var stage = GameObject.Find("ShopStage") ?? GameObject.Find("ShopRoot");
        var cameraObject = GameObject.Find("CM_Shop");
        var shopCamera = cameraObject ? cameraObject.GetComponent<CinemachineCamera>() : null;
        var brain = Object.FindFirstObjectByType<CinemachineBrain>();
        if (!manager || !director || !stage || !shopCamera || !brain)
        { Debug.LogError("Open YutDuel_Visual. Assign ShopStage (or ShopRoot), CM_Shop, CameraDirector, YutTurnManager and a CinemachineBrain first."); return; }
        var source = YutFontSettings.ResolveSource();
        if (!source) { Debug.LogError("Connect the original font first: Tools > Yut Duel > Fonts > Connect Original Font."); return; }
        if (stage.transform.Find("ShopPresentation"))
        { Debug.Log("ShopPresentation already exists. Edit its objects and MarketSettings in the Inspector; setup will not overwrite your edits."); return; }
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets", "YutMarketUpdate");
        var settings = AssetDatabase.LoadAssetAtPath<YutMarketSettings>(Folder + "/MarketSettings.asset");
        if (!settings) { settings = ScriptableObject.CreateInstance<YutMarketSettings>(); AssetDatabase.CreateAsset(settings, Folder + "/MarketSettings.asset"); }
        Undo.IncrementCurrentGroup(); int undo = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("Connect world shop");
        var root = new GameObject("ShopPresentation"); Undo.RegisterCreatedObjectUndo(root, "Create shop presentation");
        root.transform.SetParent(stage.transform, false);
        var view = root.AddComponent<YutMarketView>(); view.renderCamera = brain.GetComponent<Camera>();
        Material wood = Material("MutedWood", new Color(.24f,.19f,.21f), false);
        Material paper = Material("WarmPaper", new Color(.73f,.67f,.61f), false);
        Material coral = Material("CoralAccent", new Color(.63f,.31f,.30f), false);
        Material glow = Material("SoulHighlight", new Color(.45f,.88f,.80f), true);
        for (int i = 0; i < 3; i++)
        {
            var slotObject = new GameObject("ItemSlot_" + (i + 1)); slotObject.transform.SetParent(root.transform, false);
            slotObject.transform.localPosition = new Vector3((i-1)*.72f, .90f, -.20f);
            var slot = slotObject.AddComponent<YutShopSlot>(); view.slots[i] = slot;
            var box = slotObject.AddComponent<BoxCollider>(); box.center = new Vector3(0,.22f,0); box.size = new Vector3(.48f,.48f,.32f); slot.hitArea = box;
            Mesh(slotObject.transform,"DisplayBase", PrimitiveType.Cube,new Vector3(0,.025f,0),new Vector3(.48f,.05f,.34f),wood);
            var anchor = new GameObject("VisualAnchor"); anchor.transform.SetParent(slotObject.transform,false);
            anchor.transform.localPosition = new Vector3(0,.24f,0); slot.visualAnchor = anchor.transform;
            slot.placeholder = Mesh(anchor.transform,"TemporaryItem",PrimitiveType.Cube,Vector3.zero,new Vector3(.20f,.33f,.10f),i==1?coral:paper);
            slot.highlight = Mesh(slotObject.transform,"HoverGlow",PrimitiveType.Cylinder,new Vector3(0,.056f,0),new Vector3(.50f,.004f,.36f),glow);
            slot.highlight.SetActive(false); slot.placeholder.SetActive(false); box.enabled=false;
        }
        // Keep the user's camera pose and stage location. Lights are local to the shop.
        var lightRoot = new GameObject("ShopLighting"); lightRoot.transform.SetParent(root.transform,false);
        AddLight(lightRoot.transform,"SoftKey",new Vector3(0,2.5f,-1),new Color(.91f,.80f,.75f),2f,4f);
        AddLight(lightRoot.transform,"SoulFill",new Vector3(-1.3f,1.5f,.5f),new Color(.37f,.63f,.65f),.45f,2.8f);
        var environment = Object.FindFirstObjectByType<YutHorrorEnvironmentRig>();
        if (environment)
        {
            Undo.RecordObject(environment,"Protect shop lights");
            if (environment.protectedLightRoots == null) environment.protectedLightRoots = new System.Collections.Generic.List<Transform>();
            environment.protectedLightRoots.Add(lightRoot.transform); EditorUtility.SetDirty(environment);
        }
        var canvasObject = new GameObject("ShopDialogueCanvas",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(root.transform,false); view.dialogueRoot=canvasObject;
        var canvas=canvasObject.GetComponent<Canvas>(); canvas.renderMode=RenderMode.ScreenSpaceOverlay; canvas.sortingOrder=32000;
        var scaler=canvasObject.GetComponent<CanvasScaler>(); scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution=new Vector2(1280,720); scaler.matchWidthOrHeight=.5f;
        var panel=Box(canvasObject.transform,"DialoguePanel",new Vector2(.07f,.025f),new Vector2(.93f,.34f),new Color(.10f,.075f,.13f,.97f));
        view.titleText=Text(panel,"Speaker",new Vector2(.025f,.82f),new Vector2(.975f,.98f),source,21);
        view.dialogueText=Text(panel,"Dialogue",new Vector2(.025f,.34f),new Vector2(.975f,.81f),source,22);
        view.detailsText=Text(panel,"HoveredItem",new Vector2(.025f,.03f),new Vector2(.975f,.32f),source,20);
        view.choiceButtons=new Button[3];view.choiceLabels=new Text[3];
        for(int i=0;i<3;i++)
        {
            var buttonRect=Box(panel,"Choice_"+(i+1),new Vector2(.025f+i*.32f,.025f),new Vector2(.325f+i*.32f,.32f),new Color(.30f,.20f,.25f,1));
            view.choiceButtons[i]=buttonRect.gameObject.AddComponent<Button>();view.choiceButtons[i].targetGraphic=buttonRect.GetComponent<Image>();
            view.choiceLabels[i]=Text(buttonRect,"Label",new Vector2(.03f,.03f),new Vector2(.97f,.97f),source,18);
        }
        canvasObject.SetActive(false);
        Assign(manager,"marketSettings",settings); Assign(manager,"marketView",view); Assign(director,"shopCamera",shopCamera);
        // No guessed character sprites or animator: existing reaction integration remains optional.
        EditorUtility.SetDirty(view); EditorSceneManager.MarkSceneDirty(manager.gameObject.scene);
        AssetDatabase.SaveAssets(); Undo.CollapseUndoOperations(undo); Selection.activeGameObject=root;
        Debug.Log("World shop connected. Save scene. Edit ItemSlot_1..3, ShopLighting, ShopDialogueCanvas and MarketSettings. Test through YutTurnManager > Tests/Market.");
    }
    static void Assign(Object target,string name,Object value)
    {
        Undo.RecordObject(target,"Connect shop references"); var serialized=new SerializedObject(target);
        serialized.FindProperty(name).objectReferenceValue=value;serialized.ApplyModifiedProperties();
    }
    static Material Material(string name,Color color,bool unlit)
    {
        string path=Folder+"/"+name+".mat"; var material=AssetDatabase.LoadAssetAtPath<Material>(path);if(material)return material;
        var shader=Shader.Find(unlit?"Universal Render Pipeline/Unlit":"Universal Render Pipeline/Lit");
        material=new Material(shader);material.SetColor("_BaseColor",color);
        if(!unlit){material.SetFloat("_Smoothness",0);material.SetFloat("_Metallic",0);material.EnableKeyword("_EMISSION");material.SetColor("_EmissionColor",color*.10f);}
        AssetDatabase.CreateAsset(material,path);return material;
    }
    static GameObject Mesh(Transform parent,string name,PrimitiveType type,Vector3 position,Vector3 scale,Material material)
    {
        var o=GameObject.CreatePrimitive(type);o.name=name;o.transform.SetParent(parent,false);o.transform.localPosition=position;o.transform.localScale=scale;
        Object.DestroyImmediate(o.GetComponent<Collider>());o.GetComponent<Renderer>().sharedMaterial=material;return o;
    }
    static void AddLight(Transform parent,string name,Vector3 position,Color color,float intensity,float range)
    {
        var o=new GameObject(name,typeof(Light));o.transform.SetParent(parent,false);o.transform.localPosition=position;
        var light=o.GetComponent<Light>();light.type=LightType.Point;light.color=color;light.intensity=intensity;light.range=range;light.shadows=LightShadows.None;
    }
    static RectTransform Rect(Transform parent,string name,Vector2 lo,Vector2 hi)
    {
        var r=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;r.SetParent(parent,false);
        r.anchorMin=lo;r.anchorMax=hi;r.offsetMin=r.offsetMax=Vector2.zero;return r;
    }
    static RectTransform Box(Transform parent,string name,Vector2 lo,Vector2 hi,Color color)
    {var r=Rect(parent,name,lo,hi);r.gameObject.AddComponent<Image>().color=color;return r;}
    static Text Text(Transform parent,string name,Vector2 lo,Vector2 hi,Font font,int size)
    {
        var r=Rect(parent,name,lo,hi);var text=r.gameObject.AddComponent<Text>();text.font=font;text.fontSize=size;
        text.resizeTextForBestFit=true;text.resizeTextMinSize=13;text.resizeTextMaxSize=size;text.color=new Color(.91f,.86f,.80f);
        text.alignment=TextAnchor.MiddleLeft;text.supportRichText=false;text.raycastTarget=false;return text;
    }
}
#endif
