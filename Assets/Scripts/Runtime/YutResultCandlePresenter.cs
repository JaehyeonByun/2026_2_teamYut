using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using SoulFlameAsset;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// 12/11: the table candles are the throw tally (the old top-left screen panel is hidden).
//  - Four candles = four throw slots: the two on the holder (slots 1-2) and two small copies of the
//    short candle placed in front of it (slots 3-4), made at runtime.
//  - A candle burns while its slot holds a result that is not used yet (team colour of whose turn it is).
//  - Slots beyond this turn's throw limit are sealed: a talisman (부적) is stuck on the candle.
//  - Hovering a candle's flame shows its result as text ("봉인된 턴" for a sealed candle).
// State comes from YutDraftHud (same data the old panel showed).
[DefaultExecutionOrder(-50)]
[DisallowMultipleComponent]
public sealed class YutResultCandlePresenter : MonoBehaviour
{
    [SerializeField] private YutTurnManager turnManager;
    [SerializeField] private Transform firstSocket;
    [SerializeField] private Transform secondSocket;
    [SerializeField,Min(.01f)] private float flameWorldHeight=.10f;
    [SerializeField,Min(0f)] private float baseOffset=0f;
    [SerializeField,Min(.05f)] private float fadeSeconds=.25f;
    [Header("12/11 extra candles (copies of the short candle, beside the holder, off the board)")]
    [Tooltip("12/11: off. The two copies are not made; candle 2 also stands for throws 3 and 4.")]
    [SerializeField] private bool extraCandles=false;
    [SerializeField,Range(.2f,2f)] private float extraCandleScale=1.1f;
    [Tooltip("How far from the holder (on the side away from the board) and how far apart, in metres.")]
    [SerializeField] private float extraCandleDistance=.32f;
    [SerializeField] private float extraCandleSpacing=.26f;
    [Tooltip("12/11: world X of both extra candles (set by hand). Turn off to place them automatically.")]
    [SerializeField] private bool useExtraCandleX=true;
    [SerializeField] private float extraCandleX=-.738f;
    [Header("Hover")]
    [Tooltip("Hover radius around a flame, in screen pixels at 1080p.")]
    [SerializeField,Min(4f)] private float hoverRadius=46f;

    const int Slots=4;
    private readonly SoulFlameVisual[] flames=new SoulFlameVisual[Slots];
    private readonly Transform[] sockets=new Transform[Slots];
    private readonly Transform[] candles=new Transform[Slots];
    private readonly GameObject[] seals=new GameObject[Slots];
    private YutDraftHud hud;
    private bool built;
    private GameObject tipRoot; private RectTransform tipPanel; private Text tipText; private Canvas tipCanvas;
    private static Texture2D sealTexture;

    private void Reset(){FindSockets();}
    [ContextMenu("Find Candle Sockets")]
    private void FindSockets()
    {
        if(firstSocket==null)firstSocket=transform.Find("Candle_Short/FlameSocket");
        if(secondSocket==null)secondSocket=transform.Find("Candle_Tall/FlameSocket");
    }
    private void Start()
    {
        FindSockets();
        if(turnManager==null)turnManager=FindFirstObjectByType<YutTurnManager>();
        if(turnManager==null || firstSocket==null || secondSocket==null || firstSocket==secondSocket)
        {Debug.LogError("YutResultCandlePresenter: assign Turn Manager and two distinct FlameSocket transforms. Attach this component to TwinCandles.",this);enabled=false;return;}
        hud=FindFirstObjectByType<YutDraftHud>(FindObjectsInactive.Include);
        sockets[0]=firstSocket; sockets[1]=secondSocket;
        candles[0]=firstSocket.parent; candles[1]=secondSocket.parent;
        if(extraCandles)BuildExtraCandles();   // 12/11: off - only the two candles on the holder
        for(int i=0;i<Slots;i++)
        {
            if(!sockets[i])continue;
            var host=new GameObject("ResultCandleFlame_Runtime_"+(i+1));host.layer=sockets[i].gameObject.layer;
            host.transform.SetParent(sockets[i],false);
            flames[i]=host.AddComponent<SoulFlameVisual>();
            flames[i].ConfigureIndicator(FlameHeight(i),baseOffset,fadeSeconds);
            flames[i].SetIndicatorLit(false,true);
            seals[i]=BuildSeal(i);
        }
        built=true;
    }
    float FlameHeight(int i)=>flameWorldHeight*(i>=2?extraCandleScale:1f);

    // Two copies of the short candle stand on the table next to the holder, on the side away from the
    // board (12/11: never over the board), turned towards the player.
    private void BuildExtraCandles()
    {
        var src=firstSocket.parent;   // Candle_Short
        var cam=Camera.main;
        Vector3 toPlayer=cam?Vector3.ProjectOnPlane(cam.transform.position-transform.position,Vector3.up):-transform.forward;
        if(toPlayer.sqrMagnitude<1e-6f)toPlayer=-transform.forward;
        toPlayer.Normalize();
        bool haveBoard=BoardBounds(out Bounds board);
        Vector3 fwd=toPlayer;
        if(haveBoard)
        {
            Vector3 away=Vector3.ProjectOnPlane(transform.position-board.center,Vector3.up);
            if(away.sqrMagnitude>1e-6f)fwd=(away.normalized*.8f+toPlayer*.2f).normalized;
        }
        Vector3 right=Vector3.Cross(Vector3.up,fwd).normalized;
        float tableY=transform.position.y;
        var holder=Bounds(transform);   // the holder and its two candles, before the copies exist
        for(int k=0;k<2;k++)
        {
            var copy=Instantiate(src.gameObject,transform);
            copy.name="Candle_Extra_"+(k+1)+" (runtime)";
            foreach(var c in copy.GetComponentsInChildren<Collider>(true))Destroy(c);
            foreach(var f in copy.GetComponentsInChildren<SoulFlameVisual>(true))Destroy(f.gameObject);
            copy.transform.localScale=src.localScale*extraCandleScale;
            Vector3 p=transform.position+fwd*extraCandleDistance+right*((k==0?1f:-1f)*extraCandleSpacing*.5f);
            copy.transform.position=p;
            if(useExtraCandleX)
            {
                // 12/11: X set by hand; along Z the candles stand clear of the holder (TwinCandles),
                // on its side away from the board, one after the other.
                var q=copy.transform.position; q.x=extraCandleX;
                float r=Mathf.Max(Bounds(copy.transform).extents.x,Bounds(copy.transform).extents.z);
                float side=haveBoard?Mathf.Sign(holder.center.z-board.center.z):1f;
                if(side==0f)side=1f;
                float edge=side>0?holder.max.z:holder.min.z;
                q.z=edge+side*(r+.03f+k*(2f*r+Mathf.Max(.02f,extraCandleSpacing-2f*r)));
                copy.transform.position=q;
            }
            // Still touching the board? Step further away until it is clear.
            else if(haveBoard)
                for(int step=0;step<20;step++)
                {
                    var cb=Bounds(copy.transform); cb.Expand(new Vector3(.02f,10f,.02f));
                    var bb=board; bb.Expand(new Vector3(0,10f,0));
                    if(!cb.Intersects(bb))break;
                    copy.transform.position+=fwd*.03f;
                }
            // Stand it on the table top.
            var b=Bounds(copy.transform);
            copy.transform.position+=Vector3.up*(tableY-b.min.y+.001f);
            candles[2+k]=copy.transform;
            sockets[2+k]=copy.transform.Find("FlameSocket");
        }
    }
    // The yut board's top surface (largest renderer under WoodenYutBoardLayout).
    static bool BoardBounds(out Bounds b)
    {
        b=default;
        var layout=FindFirstObjectByType<WoodenYutBoardAsset.WoodenYutBoardLayout>();
        if(!layout)return false;
        float best=-1;
        foreach(var r in layout.GetComponentsInChildren<Renderer>())
        {
            float a=r.bounds.size.x*r.bounds.size.z;
            if(a>best){best=a;b=r.bounds;}
        }
        return best>0;
    }
    static Bounds Bounds(Transform t)
    {
        var rs=t.GetComponentsInChildren<Renderer>();
        var b=new Bounds(t.position,Vector3.zero); bool any=false;
        foreach(var r in rs){if(!any){b=r.bounds;any=true;}else b.Encapsulate(r.bounds);}
        return b;
    }

    // A paper talisman (yellow 부적, red border and marks) stuck on the front of the candle wax.
    private GameObject BuildSeal(int i)
    {
        if(!candles[i])return null;
        var wax=candles[i];
        var b=Bounds(wax);
        var cam=Camera.main;
        Vector3 fwd=cam?Vector3.ProjectOnPlane(cam.transform.position-b.center,Vector3.up).normalized:-transform.forward;
        float w=Mathf.Max(b.extents.x,b.extents.z)*1.25f, h=b.size.y*.62f;
        var go=GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name="Seal (runtime)";
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(wax,true);
        go.transform.position=b.center+fwd*(Mathf.Max(b.extents.x,b.extents.z)*.92f)-Vector3.up*b.size.y*.05f;
        go.transform.rotation=Quaternion.LookRotation(-fwd,Vector3.up)*Quaternion.Euler(0,0,-4f);
        var ls=wax.lossyScale;
        go.transform.localScale=new Vector3(w/Mathf.Max(1e-4f,Mathf.Abs(ls.x)),h/Mathf.Max(1e-4f,Mathf.Abs(ls.y)),1f);
        var r=go.GetComponent<MeshRenderer>();
        var shader=Shader.Find("Universal Render Pipeline/Unlit")??Shader.Find("Unlit/Texture");
        var m=new Material(shader){name="Candle seal (runtime)"};
        if(!sealTexture)sealTexture=MakeSealTexture();
        if(m.HasProperty("_BaseMap"))m.SetTexture("_BaseMap",sealTexture); else m.mainTexture=sealTexture;
        r.sharedMaterial=m; r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        go.SetActive(false);
        return go;
    }
    static Texture2D MakeSealTexture()
    {
        const int W=64,H=160;
        var t=new Texture2D(W,H,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear,name="Talisman (runtime)"};
        var paper=new Color(.93f,.80f,.38f); var ink=new Color(.72f,.08f,.06f);
        var rnd=new System.Random(7);
        for(int y=0;y<H;y++)for(int x=0;x<W;x++)
        {
            float n=(float)rnd.NextDouble()*.06f;
            Color c=paper*(1f-n); c.a=1f;
            bool border=x<4||x>=W-4||y<4||y>=H-4, inner=(x==7||x==W-8)&&y>7&&y<H-8 || (y==7||y==H-8)&&x>7&&x<W-8;
            if(border||inner)c=ink;
            // a column of stroke marks, like a written charm
            float cx=W*.5f;
            for(int s=0;s<5;s++)
            {
                float sy=22+s*26;
                if(Mathf.Abs(y-sy)<2.2f && Mathf.Abs(x-cx)<16)c=ink;                          // bars
                if(Mathf.Abs(x-cx-(y-sy)*.45f)<2f && y>sy-10 && y<sy+12)c=ink;                // slashes
            }
            if(Mathf.Abs(x-cx)<2f && y>14 && y<H-14)c=Color.Lerp(c,ink,.85f);                // spine
            t.SetPixel(x,y,c);
        }
        // red seal stamp near the bottom
        for(int y=12;y<34;y++)for(int x=W/2-11;x<W/2+11;x++)
            if(x<W/2-8||x>W/2+7||y<15||y>30||((x+y)%6==0))t.SetPixel(x,y,ink);
        t.Apply();
        return t;
    }

    private void Update()
    {
        if(!built)return;
        bool opponent=turnManager!=null && !turnManager.CandleResultsArePlayer;
        int count=turnManager!=null?turnManager.CandleResultCount:0;   // 0 = nothing unspent (or not playing)
        for(int i=0;i<Slots;i++)
        {
            bool sealedSlot=hud && i>=hud.Unlocked;
            if(!candles[i]){continue;}
            if(seals[i] && seals[i].activeSelf!=sealedSlot)seals[i].SetActive(sealedSlot);
            if(flames[i]==null)continue;
            flames[i].ConfigureIndicator(FlameHeight(i),baseOffset,fadeSeconds);
            flames[i].SetTeam(opponent);
            bool lit=count>0 && (hud!=null ? SlotLit(i) && !sealedSlot : i<Mathf.Min(count,2));
            flames[i].SetIndicatorLit(lit);
        }
        UpdateHover();
    }

    // Hover a candle's flame (or where it would burn) to see its result.
    // Hover a candle's flame to see its result. Only burning (result held) and sealed candles answer;
    // 12/11: the text stands above that candle while the pointer is on it.
    // 12/11: no linger - the text goes as soon as the pointer leaves the candle.
    private const float hoverLinger=0f;
    private int tipSlot=-1; private float tipUntil;
    private bool Answers(int i)=>hud && candles[i] && (i>=hud.Unlocked || SlotLit(i));
    // The last candle that exists also stands for the slots after it (no candle of their own).
    private int LastCandle(){int last=0;for(int i=0;i<Slots;i++)if(candles[i])last=i;return last;}
    private bool SlotLit(int i)
    {
        if(hud.SlotLit(i))return true;
        if(i==LastCandle())for(int j=i+1;j<hud.Unlocked;j++)if(hud.SlotLit(j))return true;
        return false;
    }
    private string SlotText(int i)
    {
        if(i>=hud.Unlocked)return hud.SlotText(i);
        var parts=new List<string>();
        string own=hud.SlotText(i); if(own.Length>0)parts.Add(own);
        if(i==LastCandle())for(int j=i+1;j<hud.Unlocked;j++){string t=hud.SlotText(j);if(t.Length>0)parts.Add(t);}
        return string.Join("\n",parts);
    }
    private void UpdateHover()
    {
        var cam=Camera.main;
        int best=-1;
        Vector2 mouse=default; bool havePointer=false;
#if ENABLE_INPUT_SYSTEM
        if(Mouse.current!=null){mouse=Mouse.current.position.ReadValue();havePointer=true;}
#else
        mouse=Input.mousePosition;havePointer=true;
#endif
        if(cam && hud && havePointer && !(EventSystem.current&&EventSystem.current.IsPointerOverGameObject()))
        {
            float bestD=hoverRadius*Screen.height/1080f;
            for(int i=0;i<Slots;i++)
            {
                if(!sockets[i]||!Answers(i))continue;
                var sp=cam.WorldToScreenPoint(FlamePoint(i));
                if(sp.z<=0f)continue;
                float d=Vector2.Distance(mouse,sp);
                if(d<bestD){bestD=d;best=i;}
            }
        }
        tipSlot=best; tipUntil=Time.unscaledTime+hoverLinger;
        if(tipSlot<0 || Time.unscaledTime>tipUntil || !cam || !Answers(tipSlot)){tipSlot=-1;HideTip();return;}
        var above=cam.WorldToScreenPoint(FlamePoint(tipSlot)+Vector3.up*FlameHeight(tipSlot)*1.1f);
        if(above.z<=0f){HideTip();return;}
        string text=SlotText(tipSlot);
        if(text.Length==0){HideTip();return;}
        ShowTip(text,above);
    }
    private Vector3 FlamePoint(int i)=>sockets[i].position+Vector3.up*FlameHeight(i)*.4f;
    // screen = the point above the candle; the text is centred on it, its bottom edge there.
    private void ShowTip(string text,Vector2 screen)
    {
        if(!tipRoot)BuildTip();
        tipRoot.SetActive(true);
        tipText.text=text;
        float k=tipCanvas.scaleFactor>0?tipCanvas.scaleFactor:1f;
        int lines=1; foreach(char ch in text)if(ch=='\n')lines++;
        tipPanel.sizeDelta=new Vector2(180,20+lines*30);
        Vector2 size=tipPanel.sizeDelta*k;
        float x=Mathf.Clamp(screen.x-size.x*.5f,8f,Screen.width-size.x-8f);
        float y=Mathf.Clamp(screen.y,8f,Screen.height-size.y-8f);
        tipPanel.position=new Vector3(x,y,0f);
    }
    private void HideTip(){if(tipRoot&&tipRoot.activeSelf)tipRoot.SetActive(false);}
    private void BuildTip()
    {
        tipRoot=new GameObject("Candle Tooltip (runtime)",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));
        tipRoot.transform.SetParent(transform,false);
        tipCanvas=tipRoot.GetComponent<Canvas>();tipCanvas.renderMode=RenderMode.ScreenSpaceOverlay;tipCanvas.sortingOrder=90;
        var scaler=tipRoot.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution=new Vector2(1280,720);scaler.matchWidthOrHeight=.5f;
        var panel=new GameObject("Panel",typeof(RectTransform),typeof(Image));
        panel.transform.SetParent(tipRoot.transform,false);
        tipPanel=(RectTransform)panel.transform;
        tipPanel.anchorMin=tipPanel.anchorMax=Vector2.zero;tipPanel.pivot=Vector2.zero;
        var img=panel.GetComponent<Image>();img.color=new Color(0,0,0,0);img.raycastTarget=false;   // 12/11: text only
        var label=new GameObject("Text",typeof(RectTransform),typeof(Text));
        label.transform.SetParent(panel.transform,false);
        var lr=(RectTransform)label.transform;lr.anchorMin=Vector2.zero;lr.anchorMax=Vector2.one;lr.offsetMin=new Vector2(12,8);lr.offsetMax=new Vector2(-12,-8);
        tipText=label.GetComponent<Text>();
        tipText.font=YutFontSettings.ResolveSource();
        if(!tipText.font)tipText.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        tipText.fontSize=24;tipText.color=new Color(1f,.94f,.82f);tipText.alignment=TextAnchor.MiddleCenter;
        tipText.supportRichText=false;tipText.raycastTarget=false;
        var outline=label.AddComponent<Outline>();outline.effectColor=new Color(0,0,0,.85f);outline.effectDistance=new Vector2(1.6f,-1.6f);
        var shadow=label.AddComponent<Shadow>();shadow.effectColor=new Color(0,0,0,.6f);shadow.effectDistance=new Vector2(2f,-3f);
        tipRoot.SetActive(false);
    }
    private void OnDisable()
    {foreach(var flame in flames)if(flame!=null)flame.SetIndicatorLit(false,true);HideTip();}
    private void OnDestroy()
    {foreach(var flame in flames)if(flame!=null)Destroy(flame.gameObject);}
}
