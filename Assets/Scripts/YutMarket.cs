using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// The turn manager owns this coroutine. Cancelling or resetting closes all presentation.
public sealed class YutMarket
{
    readonly Transform owner;
    readonly System.Random random = new System.Random();
    readonly YutMarketRules rules = new YutMarketRules();
    readonly YutMarketSettings settings;
    readonly YutMarketView view;
    readonly OpponentReactionController reaction;
    readonly bool ownsSettings;
    int selection = -1;
    // 12/6: the bottom-left text box (coins / owned items) is hidden; coins stay on the draft HUD
    // and owned items on the table tray. Set true to bring the box back.
    public static bool ShowItemTextHud = false;
    GameObject overlay, hud;
    Text hudText;
    Font font;
    public YutMarket(Transform owner, YutMarketSettings settings = null,
        YutMarketView view = null, OpponentReactionController reaction = null)
    {
        this.owner = owner; this.view = view; this.reaction = reaction;
        ownsSettings = !settings;
        this.settings = settings ? settings : ScriptableObject.CreateInstance<YutMarketSettings>();
    }
    public void Reset() { Close(); rules.Reset(); RefreshHud(); RefreshTable(); }
    YutItemTray tray; bool trayLooked;
    // Shows owned items on the table (YutItemTray), if one is in the scene.
    void RefreshTable()
    {
        if (!trayLooked) { tray = UnityEngine.Object.FindFirstObjectByType<YutItemTray>(); trayLooked = true; }
        if (tray) tray.Refresh(rules.Held(true), rules.Held(false), settings);
        RefreshHud();
    }
    public void Dispose() { Reset(); if (hud) UnityEngine.Object.Destroy(hud); if (ownsSettings && settings) UnityEngine.Object.Destroy(settings); }
#if UNITY_EDITOR
    public void SetCompletedRoundsForPreview(int completed) { rules.SetCompletedRoundsForPreview(completed); }
#endif
    int Amount(int i) => Mathf.Max(0, settings.GetItem(i).amount);
    // Attacker-side finish bonus without consuming the defender's ward (used by the opponent AI).
    public int AttackBonus(bool player) => rules.RoundBonus + Amount(0) * rules.Count(player, 0);
    public int FinishModifier(bool player, int members)
    {
        var amounts = new int[6]; for (int i = 0; i < 6; i++) amounts[i] = Amount(i);
        return rules.FinishModifier(player, members, amounts);
    }
    public void Captured(bool player, DuelHealth hp)
    { int n = rules.Count(player, 2); if (n > 0) hp.Heal(player, Amount(2) * n); }
    public IEnumerator BeginRound(DuelHealth hp, CameraDirector camera, int first, int interval, float chance)
    {
        bool shop = rules.BeginRound(first, interval, settings.incomePerRound);
        if (rules.Round <= 3) yield break;
        // PRD: offers are spread out (chance grows each quiet round, resets after an offer).
        bool offer = !shop && rules.RollOffer(settings.offerCooldownRounds, Mathf.Clamp01(chance), random);
        try
        {
            if (shop || offer)
            {
                camera.EndThrowFocus();
                bool physical = shop && view && view.Ready && camera.HasShopCamera;
                if (shop) camera.ShowShop(); else camera.ShowDefault();
                yield return null;
                float timeout = Time.unscaledTime + 3f;
                while (camera.IsBlending && Time.unscaledTime < timeout) yield return null;
                // Never accept invisible world clicks if a different virtual camera won priority.
                physical = physical && camera.IsShopViewReady;
                if (shop)
                {
                    var unlocks = new int[6];
                    for (int i = 0; i < 6; i++) unlocks[i] = Mathf.Max(1, settings.GetItem(i).unlockVisit);
                    int eligible = 0; foreach (int unlock in unlocks) if (unlock <= rules.Visits) eligible++;
                    if (eligible < 3)
                    {
                        Debug.LogWarning("Market: at least three items must unlock on visit one. Using original unlocks for this visit.");
                        unlocks = new[] { 1, 1, 1, 1, 2, 3 };
                    }
                    int[] picks = rules.Draw(unlocks, random);
                    string[] labels = new string[3];
                    for (int i = 0; i < 3; i++) labels[i] = settings.Describe(picks[i]);
                    if (!rules.HasRoom(true))
                    {
                        // All four table slots are full: look only. The dokkaebi still takes one if it has room.
                        Show("영혼 장터", $"물건 자리 {rules.Capacity}칸이 가득 찼네. 이번엔 구경만 하고 가.", labels, physical, picks);
                        float lookUntil = Time.unscaledTime + Mathf.Max(1.5f, settings.opponentChoiceSeconds);
                        while (Time.unscaledTime < lookUntil) yield return null;
                        int taken = rules.HasRoom(false) ? random.Next(3) : -1;
                        if (taken >= 0) { rules.Award(false, picks[taken]); if (physical) view.MarkTaken(taken); RefreshTable(); }
                        string takenLine = taken >= 0 ? $"그럼 {settings.GetItem(picks[taken]).title}은 내가 가져갈게." : "나도 자리가 없네. 다음에 보자.";
                        Show(settings.speaker, takenLine, Array.Empty<string>());
                        yield return ReturnToBoard(camera, takenLine);
                        goto RoundEnd;
                    }
                    Show("영혼 장터", settings.shopGreeting + "\n이번 선택은 무료야.", labels, physical, picks);
                    while (selection < 0) yield return null;
                    int mine = selection;
                    rules.Award(true, picks[mine]);
                    RefreshTable();
                    if (physical) view.MarkTaken(mine);
                    if (reaction) reaction.SetThinking(true);
                    Show(settings.speaker, "그걸 골랐구나. 그럼 내 몫은…", Array.Empty<string>());
                    yield return new WaitForSecondsRealtime(Mathf.Max(settings.opponentChoiceSeconds,
                        "그걸 골랐구나. 그럼 내 몫은…".Length / Mathf.Max(1, settings.charactersPerSecond)));
                    int theirs = YutMarketRules.ChooseOpponentSlot(mine, random);
                    bool opponentTook = rules.Award(false, picks[theirs]);
                    RefreshTable();
                    if (physical && opponentTook) view.MarkTaken(theirs);
                    if (reaction) reaction.SetThinking(false);
                    // 12/6: both picked -> say what the dokkaebi took, then back to the board after 1 second.
                    string tookLine = opponentTook ? $"나는 {settings.GetItem(picks[theirs]).title}을 가져갈게." : "내 자리는 가득 찼네. 이번엔 넘어갈게.";
                    Show(settings.speaker, tookLine, Array.Empty<string>());
                    yield return ReturnToBoard(camera, tookLine);
                    goto RoundEnd;
                }
                else
                {
                    int cost = Mathf.Max(1, settings.medicineCost);
                    bool medicine = rules.Coins >= cost && hp.PlayerHP < hp.PlayerMaxHP && random.Next(2) == 0;
                    string terms = medicine ? $"엽전 {cost}개 지불 → 체력 최대 {settings.medicineHealing} 회복. 즉시 적용." :
                        $"엽전 {settings.riskCoins}개 획득 → 이번 턴 양쪽 완주 피해 +{settings.riskDamage}.\n다음 플레이어 턴 시작에 종료.";
                    if (reaction) reaction.SetThinking(true);
                    Show(settings.speaker + "의 제의", (medicine ? settings.medicineGreeting : settings.riskGreeting) +
                        "\n" + terms, new[] { "받아들인다", "거절한다" });
                    while (selection < 0) yield return null;
                    bool accepted = selection == 0;
                    string report = settings.refusedLine;
                    if (accepted && medicine && rules.TryPay(cost))
                        report = settings.acceptedLine + $"\n엽전 −{cost} · 체력 {hp.Heal(true, Mathf.Max(0, settings.medicineHealing))} 회복";
                    else if (accepted && !medicine)
                    {
                        rules.AcceptRisk(settings.riskCoins, settings.riskDamage);
                        report = settings.acceptedLine + $"\n엽전 +{settings.riskCoins} · 이번 턴 양쪽 완주 피해 +{settings.riskDamage}";
                    }
                    if (reaction) reaction.SetThinking(false);
                    Show(settings.speaker, report, new[] { "계속" });
                }
                while (selection < 0) yield return null;
                Close();
            }
        RoundEnd:
            for (int i = 0; i < 2; i++)
                if (rules.Count(i == 0, 5) > 0) hp.Heal(i == 0, Amount(5) * rules.Count(i == 0, 5));
        }
        finally { Close(); RefreshHud(); }
    }
    // Keeps the last line on screen for at least 1 second (longer only if it is still being typed),
    // then closes the shop and moves the camera back to the board.
    IEnumerator ReturnToBoard(CameraDirector camera, string line)
    {
        float wait = Mathf.Max(1f, line.Length / Mathf.Max(1, settings.charactersPerSecond) + .3f);
        yield return new WaitForSecondsRealtime(wait);
        Close();
        if (camera) camera.ShowBoard();
    }
    // Always-visible owned items and coins (handoff deck p.6: check owned effects at turn start).
    string Inventory(bool player)
    {
        var parts = new System.Collections.Generic.List<string>();
        for (int i = 0; i < 6; i++)
        {
            int n = rules.Count(player, i);
            if (n > 0) parts.Add(settings.GetItem(i).title + (n > 1 ? " x" + n : ""));
        }
        return parts.Count == 0 ? "없음" : string.Join(", ", parts);
    }
    YutDraftHud draftHud; bool draftLooked;
    void RefreshHud()
    {
        if (!draftLooked) { draftHud = UnityEngine.Object.FindFirstObjectByType<YutDraftHud>(); draftLooked = true; }
        if (draftHud) draftHud.SetCoins(rules.Coins);
        bool any = rules.Coins > 0;
        for (int i = 0; i < 6 && !any; i++) any = rules.Count(true, i) > 0 || rules.Count(false, i) > 0;
        if (!any || !ShowItemTextHud) { if (hud) hud.SetActive(false); return; }
        if (!hud)
        {
            if (!font) font = YutFontSettings.ResolveSource();
            if (!font) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            hud = new GameObject("Yut Item HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            hud.transform.SetParent(owner, false);
            var canvas = hud.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 70;
            var scaler = hud.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720); scaler.matchWidthOrHeight = .5f;
            var box = Box(hud.transform, "Items", new Vector2(.01f, .015f), new Vector2(.42f, .135f), new Color(.06f, .05f, .06f, .72f));
            box.GetComponent<Image>().raycastTarget = false;
            Label(box, "", 0f, 1f, 18);
            hudText = box.GetComponentInChildren<Text>();
            hudText.alignment = TextAnchor.MiddleLeft;
        }
        hud.SetActive(true);
        hudText.text = $"엽전 {rules.Coins}\n내 물건: {Inventory(true)}\n{settings.speaker}: {Inventory(false)}";
    }
    void CloseOverlay()
    {
        if (overlay) { overlay.SetActive(false); UnityEngine.Object.Destroy(overlay); }
        overlay = null; selection = -1;
    }
    void Close()
    {
        CloseOverlay(); if (view) view.Close();
        if (reaction) reaction.SetThinking(false);
    }
    void Show(string title, string info, string[] choices, bool physical = false, int[] picks = null)
    {
        CloseOverlay();
        string header = $"{title}  |  {rules.Round}턴 · 엽전 {rules.Coins}";
        if (view && view.Ready)
        {
            view.Present(header, info, choices, i => { if (selection < 0) selection = i; }, settings, physical, picks);
            return;
        }
        // Backward compatible fallback before the scene setup menu is run.
        if (!font) font = YutFontSettings.ResolveSource();
        if (!font) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        overlay = new GameObject("Yut Market", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        overlay.transform.SetParent(owner, false);
        var canvas = overlay.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 32000;
        var scaler = overlay.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720); scaler.matchWidthOrHeight = .5f;
        var panel = Box(overlay.transform, "Dialogue", new Vector2(.08f, .025f), new Vector2(.92f, .4f), new Color(.10f,.075f,.13f,.98f));
        Label(panel, header, .82f, 1, 23); Label(panel, info, .36f, .82f, 22);
        for (int i = 0; i < choices.Length; i++)
        {
            float width = .94f / choices.Length;
            var r = Box(panel, "Choice", new Vector2(.03f+i*width,.02f), new Vector2(.03f+(i+1)*width-.015f,.35f), new Color(.30f,.20f,.25f,1));
            Label(r, choices[i], 0, 1, 20);
            var button = r.gameObject.AddComponent<Button>(); button.targetGraphic = r.GetComponent<Image>();
            int index = i; float readyAt = Time.unscaledTime + Mathf.Max(.1f, settings.minimumReadingSeconds);
            button.onClick.AddListener(() => { if (selection < 0 && Time.unscaledTime >= readyAt) selection = index; });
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
