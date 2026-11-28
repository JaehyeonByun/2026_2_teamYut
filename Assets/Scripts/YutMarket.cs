using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Lifetime is owned by the manager; the market never starts a turn of its own.
public sealed class YutMarket
{
    readonly Transform owner;
    readonly System.Random random = new System.Random();
    readonly int[,] items = new int[2,6];
    readonly bool[] freshWard = new bool[2];
    int round, visits, coins, roundBonus, selection = -1;
    GameObject overlay;
    Font font;
    static readonly string[] names = {"숯먹", "매듭끈", "밀랍 구슬", "붉은 인장", "먹빛 옥", "혼불 심지"};
    static readonly string[] effects = {"완주 피해 +2", "받는 완주 피해 −2", "말을 잡으면 체력 3 회복",
        "업은 말 완주 시 피해 +4", "매 라운드 처음 받는 완주 피해 −6", "매 라운드 시작 시 체력 4 회복"};
    public YutMarket(Transform owner) { this.owner = owner; }
    public void Reset()
    {
        Close(); round = visits = coins = roundBonus = 0;
        Array.Clear(items,0,items.Length); Array.Clear(freshWard,0,2);
    }
#if UNITY_EDITOR
    public void SetCompletedRoundsForPreview(int completed){ round=completed; }
#endif
    public int FinishModifier(bool player, int members)
    {
        int a = player ? 0 : 1, d = 1-a;
        int shield = freshWard[d] ? 6*items[d,4] : 0;
        freshWard[d] = false;
        return roundBonus + 2*items[a,0] + (members>=2 ? 4*items[a,3] : 0) - 2*items[d,1] - shield;
    }
    public void Captured(bool player, DuelHealth hp)
    {
        int n=items[player?0:1,2];
        if(n>0) hp.Heal(player,3*n);
    }
    public IEnumerator BeginRound(DuelHealth hp, CameraDirector camera, int first, int interval, float chance)
    {
        round++; roundBonus = 0;
        if(round<=3) yield break;
        coins++;
        first=Math.Max(first,4);
        bool shop = round>=first && (round-first)%Math.Max(1,interval)==0;
        if(shop || random.NextDouble()<chance)
        {
            camera.EndThrowFocus();
            if(shop) camera.ShowShop(); else camera.ShowDefault();
            yield return null;
            float timeout=Time.unscaledTime+3f;
            while(camera.IsBlending && Time.unscaledTime<timeout) yield return null;
            if(shop)
            {
                visits++;
                var pool=new List<int>{0,1,2,3};
                if(visits>=2) pool.Add(4);
                if(visits>=3) pool.Add(5);
                var picks=new int[3]; var labels=new string[3];
                for(int i=0;i<3;i++)
                {
                    int k=random.Next(pool.Count); picks[i]=pool[k]; pool.RemoveAt(k);
                    labels[i]=Describe(picks[i]);
                }
                Show("도깨비 장터", "한 가지를 가져가면 도깨비가 남은 둘 중 하나를 가져간다. (무료)",labels);
                while(selection<0) yield return null;
                int mine=selection, theirs=(mine+1+random.Next(2))%3;
                items[0,picks[mine]]++; items[1,picks[theirs]]++;
                Show("획득", "나: "+names[picks[mine]]+"   /   도깨비: "+names[picks[theirs]],new[]{"판으로 돌아가기"});
            }
            else
            {
                bool medicine=coins>=2 && hp.PlayerHP<hp.PlayerMaxHP && random.Next(2)==0;
                Show("도깨비의 제의", medicine ? "엽전 2개를 주면 지금 체력을 10까지 회복한다." :
                    "엽전 2개를 받는 대신 이번 라운드에는 양쪽 모두 완주 피해 +8.",new[]{"받아들인다","거절한다"});
                while(selection<0) yield return null;
                bool accepted=selection==0;
                string report="거래 없이 이번 판을 이어간다.";
                if(accepted && medicine){ coins-=2; report="체력 "+hp.Heal(true,10)+" 회복"; }
                else if(accepted){coins+=2;roundBonus=8;report="엽전 +2 · 이번 라운드 양쪽 완주 피해 +8";}
                Show("제의 결과", report,new[]{"계속"});
            }
            while(selection<0) yield return null;
            Close();
        }
        for(int i=0;i<2;i++)
        {
            freshWard[i]=true;
            if(items[i,5]>0) hp.Heal(i==0,4*items[i,5]);
        }
    }
    static string Describe(int i) => (i<4?"[일반] ":i<5?"[희귀] ":"[영웅] ")+names[i]+"  ·  "+effects[i];
    void Close()
    {
        if(overlay){overlay.SetActive(false);UnityEngine.Object.Destroy(overlay);}
        overlay=null;selection=-1;
    }
    void Show(string title,string info,string[] choices)
    {
        Close();
        if(!font) font=YutFontSettings.ResolveSource();
        if(!font) font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        overlay=new GameObject("Yut Market",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
        overlay.transform.SetParent(owner,false);
        var canvas=overlay.GetComponent<Canvas>(); canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=32000;
        var scaler=overlay.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution=new Vector2(1280,720);scaler.matchWidthOrHeight=.5f;
        var bg=Box(overlay.transform,"Shade",Vector2.zero,Vector2.one,new Color(.02f,.02f,.04f,.55f));
        var panel=Box(bg,"Market",new Vector2(.15f,.10f),new Vector2(.85f,.78f),new Color(.115f,.09f,.115f,.98f));
        Label(panel,title+"   |   "+round+"라운드   ·   엽전 "+coins,.80f,.98f,32);
        Label(panel,info,.60f,.80f,25);
        for(int i=0;i<choices.Length;i++)
        {
            float top=.58f-i*.17f;
            var r=Box(panel,"Choice",new Vector2(.07f,top-.14f),new Vector2(.93f,top),new Color(.31f,.21f,.22f,1));
            Label(r,choices[i],0,1,24);
            var button=r.gameObject.AddComponent<Button>();button.targetGraphic=r.GetComponent<Image>();
            int ix=i;button.onClick.AddListener(()=>{if(selection<0)selection=ix;});
        }
    }
    static RectTransform Rect(Transform parent,string name,Vector2 lo,Vector2 hi)
    {
        var r=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;r.SetParent(parent,false);
        r.anchorMin=lo;r.anchorMax=hi;r.offsetMin=r.offsetMax=Vector2.zero;return r;
    }
    static RectTransform Box(Transform parent,string name,Vector2 lo,Vector2 hi,Color color)
    {
        var r=Rect(parent,name,lo,hi);r.gameObject.AddComponent<Image>().color=color;return r;
    }
    void Label(Transform parent,string s,float lo,float hi,int size)
    {
        var r=Rect(parent,"Text",new Vector2(.03f,lo),new Vector2(.97f,hi));
        var t=r.gameObject.AddComponent<Text>();t.font=font;t.text=s;t.fontSize=size;
        t.resizeTextForBestFit=true;t.resizeTextMinSize=12;t.resizeTextMaxSize=size;
        t.color=new Color(1,.94f,.82f);t.alignment=TextAnchor.MiddleCenter;t.raycastTarget=false;
    }
}
