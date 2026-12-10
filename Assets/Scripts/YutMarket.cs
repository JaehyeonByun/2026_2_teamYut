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
    // 12/10: going to / leaving the shop backs away into black, cuts, then pushes in (set by YutTurnManager).
    public static bool UseFadeTransition = true;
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
    public void Reset() { Close(); rules.Reset(); ResetRuleChanges(); RefreshHud(); RefreshTable(); }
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
    int[] Amounts() { var a = new int[YutMarketRules.ItemCount]; for (int i = 0; i < a.Length; i++) a[i] = Amount(i); return a; }
    public int Count(bool player, int item) => rules.Count(player, item);
    // Attacker-side finish bonus (used by the opponent AI's scoring).
    public int AttackBonus(bool player) => Amount(3) * rules.Count(player, 3);
    public int FinishModifier(bool player, int members) => rules.FinishModifier(player, members, Amounts());

    // ---- 12/10 item effects (ids: see YutMarketSettings) ----
    // 0 dinosaur: Yut/Mo weight multiplier for this side's throws.
    public float YutMoBoost(bool player) { int n = rules.Count(player, 0); return n == 0 ? 1f : 1f + (Mathf.Max(1, Amount(0)) - 1f) * n; }
    // 1 canned food: heal at the start of the owner's turn. Returns the amount healed.
    public int TurnStartHeal(bool player, DuelHealth hp)
    { int n = rules.Count(player, 1); return n > 0 ? hp.Heal(player, Amount(1) * n) : 0; }
    // 4 lost-property tag: how many of 'victim's pieces get sealed this turn (from the other side's tags).
    public int SealCount(bool victimIsPlayer) => rules.Count(!victimIsPlayer, 4) * Mathf.Max(1, Amount(4));
    // 5 torn exam paper: step multiplier for a moving group of 2+ pieces.
    // 12/11: owned = 2 (a flag; the walk is steps x the stack's piece count), else 1.
    public int StackMultiplier(bool player) => rules.Count(player, 5) > 0 ? 2 : 1;
    // 6 old cheque (12/10): rule-change offers and rare goods in the shop are (1 + amount%) times as likely.
    // Offers are shared, so either side's cheque raises their chance; rare goods follow the player's cheque.
    public float ChequeFactor(bool player) => rules.Count(player, 6) > 0 ? 1f + Amount(6) / 100f : 1f;
    float OfferFactor => Mathf.Max(ChequeFactor(true), ChequeFactor(false));
    public int Price(int cost) => Mathf.Max(1, cost);   // coins are off; kept for old callers
    // 7 silver bell: heal when one of the owner's groups finishes.
    public int FinishHeal(bool player, DuelHealth hp)
    { int n = rules.Count(player, 7); return n > 0 ? hp.Heal(player, Amount(7) * n) : 0; }
    // 8 melted candle: throw limit for this side (2 = one throw + one bonus).
    public int RollLimit(bool player) => YutTurnPool.MaxRollsPerTurn + rules.Count(player, 8) * Mathf.Max(1, Amount(8));
    // 9 mosquito pumpkin: capturing deals damage (carrot/feather apply) and heals the capturer.
    public void Captured(bool player, DuelHealth hp)
    {
        int n = rules.Count(player, 9);
        if (n <= 0) return;
        int dmg = rules.AdjustDamage(player, Amount(9) * n, Amounts());
        if (dmg > 0) hp.ApplyDemoDamage(!player, dmg);
        if (!hp.IsOver && dmg > 0) hp.Heal(player, dmg);   // 12/11: heal as much as the damage dealt
    }
    // 10 bronze cup: moving with Do pushes every other piece on the board forward.
    public bool HasCup(bool player) => rules.Count(player, 10) > 0;
    // ---- 12/10 rule-change offers ----
    // Lasting rules count down once per round; the board markers are drawn by YutTurnManager.
    public int TrapNode { get; private set; } = -1;
    public int TrapType { get; private set; }          // 0: HP loss, 1: that piece skips its next turn, 2: coins taken
    public int TrapDamage => Mathf.Max(0, settings.trapDamage);
    public int CursedSteps => cursedLeft > 0 ? cursedSteps : -1;
    int trapLeft, closedLeft, captureLeft, cursedLeft, cursedSteps = -1;
    void ResetRuleChanges()
    {
        TrapNode = -1; trapLeft = closedLeft = captureLeft = cursedLeft = 0; cursedSteps = -1;
        YutRouteRules.ClosedNode = -1;
    }
    void TickRuleChanges()
    {
        if (trapLeft > 0 && --trapLeft == 0) TrapNode = -1;
        if (closedLeft > 0 && --closedLeft == 0) YutRouteRules.ClosedNode = -1;
        if (captureLeft > 0) captureLeft--;
        if (cursedLeft > 0 && --cursedLeft == 0) cursedSteps = -1;
    }
    public int SeizeCoins() { int n = rules.Seize(settings.trapCoins); RefreshHud(); return n; }
    public int CaptureRuleDamage => captureLeft > 0 ? Mathf.Max(0, settings.captureDamage) : 0;
    public int CursedYutDamage(int steps) => cursedLeft > 0 && steps == cursedSteps ? Mathf.Max(0, settings.yutDamage) : 0;
    static readonly int[] TrapNodes = { 1, 2, 3, 4, 6, 7, 8, 9, 11, 12, 13, 14, 16, 17, 18, 19, 21, 22, 23, 24, 26, 27, 28, 29 };
    static readonly int[] ShortcutNodes = { 21, 22, 23, 24, 26, 27, 28, 29 };
    int PickNode(int[] from, Func<int, bool> occupied)
    {
        var free = new System.Collections.Generic.List<int>();
        foreach (int n in from)
            if (n != TrapNode && n != YutRouteRules.ClosedNode && (occupied == null || !occupied(n))) free.Add(n);
        return free.Count == 0 ? -1 : free[random.Next(free.Count)];
    }
    public static string YutName(int steps) => steps switch { 1 => "도", 2 => "개", 3 => "걸", 4 => "윷", 5 => "모", _ => "?" };
    static bool HasFinalConsonant(string s)
    { if (string.IsNullOrEmpty(s)) return false; char c = s[s.Length - 1]; return c >= 0xAC00 && c <= 0xD7A3 && (c - 0xAC00) % 28 != 0; }
    public static string SubjectParticle(string s) => HasFinalConsonant(s) ? "이" : "가";
    public static string ObjectParticle(string s) => HasFinalConsonant(s) ? "을" : "를";
    // One random rule change the dokkaebi can propose right now. Returns the terms and what accepting does.
    (string terms, Func<DuelHealth, string> apply) PickRule(DuelHealth hp, Func<int, bool> occupied)
    {
        var options = new System.Collections.Generic.List<(string, Func<DuelHealth, string>)>();
        void Add(string terms, Func<DuelHealth, string> apply) => options.Add((terms, apply));
        int rounds = Mathf.Max(1, settings.ruleRounds);
        string during = "";   // 12/11: the offer no longer states how many rounds a rule lasts
        if (trapLeft <= 0)
        {
            int node = PickNode(TrapNodes, null), type = random.Next(settings.useCoins ? 3 : 2);
            string effect = type == 0 ? $"체력 −{TrapDamage}" : type == 1 ? "그 말은 다음 차례에 움직일 수 없음" : $"엽전 {settings.trapCoins}개 압수";
            if (node >= 0) Add($"함정칸: 판 위 한 칸이 함정이 됩니다.\n말이 그 칸에 멈추면 {effect}.{during}",
                h => { TrapNode = node; TrapType = type; trapLeft = rounds; return "판 위에 함정칸이 생겼습니다."; });
        }
        if (closedLeft <= 0)
        {
            int node = PickNode(ShortcutNodes, occupied);
            if (node >= 0) Add($"지름길 칸 중 한 곳이 막힙니다.\n막힌 길을 만나면 길이 나올 때까지 되돌아갑니다.{during}",
                h => { YutRouteRules.ClosedNode = node; closedLeft = rounds; return "지름길 한 칸이 막혔습니다."; });
        }
        int x = Mathf.Max(0, settings.mutualDamage);
        Add($"서로 체력 −{x}. 즉시 적용됩니다.", h =>
        {
            h.ApplyDemoDamage(true, Mathf.Clamp(x, 0, h.PlayerHP - 1));      // never ends the match by itself
            h.ApplyDemoDamage(false, Mathf.Clamp(x, 0, h.OpponentHP - 1));
            return $"서로 체력 −{x}";
        });
        if (hp.PlayerHP <= settings.healThreshold || hp.OpponentHP <= settings.healThreshold)
        {
            int lo = Mathf.Max(0, settings.healMin), heal = random.Next(lo, Mathf.Max(lo, settings.healMax) + 1);
            Add($"서로 체력 +{heal} 회복. 즉시 적용됩니다.", h => { h.Heal(true, heal); h.Heal(false, heal); return $"서로 체력 +{heal} 회복"; });
        }
        if (captureLeft <= 0)
            Add($"말을 잡으면 잡힌 쪽 체력 −{Mathf.Max(0, settings.captureDamage)}.{during}",
                h => { captureLeft = rounds; return "이제 말을 잡히면 체력이 깎입니다."; });
        if (cursedLeft <= 0)
        {
            int steps = random.Next(1, 6); string name = YutName(steps);
            Add($"'{name}'{ObjectParticle(name)} 던진 쪽은 체력 −{Mathf.Max(0, settings.yutDamage)}.{during}",
                h => { cursedSteps = steps; cursedLeft = rounds; return $"이제 '{name}'{SubjectParticle(name)} 나오면 던진 쪽 체력이 깎입니다."; });
        }
        return options[random.Next(options.Count)];
    }
    // occupied (optional): true for board nodes with a piece on them (a shortcut node is only closed when empty).
    public IEnumerator BeginRound(DuelHealth hp, CameraDirector camera, int first, int interval, float chance, Func<int, bool> occupied = null)
    {
        TickRuleChanges();
        bool shop = rules.BeginRound(first, interval, settings.useCoins ? settings.coinsPerTurn : 0);
        RefreshHud();
        if (!shop && rules.Round <= 3) yield break;    // no offers in the first three rounds
        // PRD: offers are spread out (chance grows each quiet round, resets after an offer).
        bool offer = !shop && rules.RollOffer(settings.offerCooldownRounds, Mathf.Clamp01(chance * OfferFactor), random);
        try
        {
            if (shop || offer)
            {
                camera.EndThrowFocus();
                bool physical = shop && view && view.Ready && camera.HasShopCamera;
                if (shop && UseFadeTransition && camera.HasShopCamera) yield return camera.FadeTransition(camera.ShowShop);
                else if (shop) camera.ShowShop(); else camera.ShowDefault();
                yield return null;
                float timeout = Time.unscaledTime + 3f;
                while (camera.IsBlending && Time.unscaledTime < timeout) yield return null;
                // Never accept invisible world clicks if a different virtual camera won priority.
                physical = physical && camera.IsShopViewReady;
                if (shop)
                {
                    var unlocks = new int[YutMarketRules.ItemCount];
                    var weights = new int[YutMarketRules.ItemCount];
                    for (int i = 0; i < unlocks.Length; i++)
                    {
                        unlocks[i] = Mathf.Max(1, settings.GetItem(i).unlockVisit);
                        // 12/10: rare goods appear a third as often (2 vs 6); the player's cheque multiplies rare weight.
                        weights[i] = settings.GetItem(i).rare ? Mathf.RoundToInt(2f * ChequeFactor(true)) : 6;
                    }
                    int eligible = 0; foreach (int unlock in unlocks) if (unlock <= rules.Visits) eligible++;
                    if (eligible < 3)
                    {
                        Debug.LogWarning("Market: at least three items must unlock on visit one. Using original unlocks for this visit.");
                        for (int i = 0; i < unlocks.Length; i++) unlocks[i] = 1;
                    }
                    int[] picks = rules.Draw(unlocks, random, weights);
                    string[] labels = new string[3];
                    for (int i = 0; i < 3; i++) labels[i] = settings.Describe(picks[i]);
                    if (!rules.HasRoom(true))
                    {
                        // All four table slots are full: look only. The dokkaebi still takes one if it has room.
                        Show("영혼 장터", $"물건 자리 {rules.Capacity}칸이 가득 찼네. 이번엔 구경만 하고 가.", labels, physical, picks);
                        float lookUntil = Time.unscaledTime + Mathf.Max(1.5f, settings.opponentChoiceSeconds);
                        while (Time.unscaledTime < lookUntil) yield return null;
                        int taken = rules.HasRoom(false) ? OpponentSlot(picks, -1) : -1;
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
                    // 12/10: goods never stack, so the dokkaebi only takes something it does not have yet.
                    int theirs = OpponentSlot(picks, mine);
                    bool opponentTook = theirs >= 0 && rules.Award(false, picks[theirs]);
                    RefreshTable();
                    if (reaction) reaction.SetThinking(false);
                    string tookLine = opponentTook ? $"나는 {settings.GetItem(picks[theirs]).title}{ObjectParticle(settings.GetItem(picks[theirs]).title)} 가져갈게." : "마음에 드는 게 없네. 이번엔 넘어갈게.";
                    Show(settings.speaker, tookLine, Array.Empty<string>());
                    // 12/10: its pick is outlined, then lifted away (you see it go), then 1.5 s later back to the board.
                    if (physical && opponentTook) yield return view.TakeOpponentPick(theirs);
                    yield return ReturnToBoard(camera, tookLine, 1.5f, true);
                    goto RoundEnd;
                }
                else
                {
                    // 12/10: a rule-change offer. Plain notice text, no spoken lines.
                    var rule = PickRule(hp, occupied);
                    if (reaction) reaction.SetThinking(true);
                    Show("룰 변경 제의", $"{settings.speaker}{SubjectParticle(settings.speaker)} 룰 변경을 제의합니다.\n{rule.terms}",
                        new[] { "받아들인다", "거절한다" });
                    while (selection < 0) yield return null;
                    string report = selection == 0 ? "룰이 변경되었습니다.\n" + rule.apply(hp) : "제의를 거절했습니다. 룰은 그대로입니다.";
                    if (reaction) reaction.SetThinking(false);
                    Show("룰 변경 제의", report, new[] { "계속" });
                }
                while (selection < 0) yield return null;
                Close();
            }
        RoundEnd:;
        }
        finally { Close(); RefreshHud(); }
    }
    // Keeps the last line on screen for at least 1 second (longer only if it is still being typed),
    // then closes the shop and moves the camera back to the board.
    // A random slot (not 'exclude') holding something the opponent does not own yet; -1 if none.
    int OpponentSlot(int[] picks, int exclude)
    {
        var free = new System.Collections.Generic.List<int>();
        for (int i = 0; i < picks.Length; i++) if (i != exclude && rules.Count(false, picks[i]) == 0) free.Add(i);
        return free.Count == 0 ? -1 : free[random.Next(free.Count)];
    }
    IEnumerator ReturnToBoard(CameraDirector camera, string line, float minSeconds = 1f, bool exact = false)
    {
        float wait = exact ? minSeconds : Mathf.Max(minSeconds, line.Length / Mathf.Max(1, settings.charactersPerSecond) + .3f);
        yield return new WaitForSecondsRealtime(wait);
        if (camera && UseFadeTransition && camera.HasShopCamera)
            yield return camera.FadeTransition(() => { Close(); camera.ShowBoard(); });
        else { Close(); if (camera) camera.ShowBoard(); }
    }
    // Always-visible owned items and coins (handoff deck p.6: check owned effects at turn start).
    string Inventory(bool player)
    {
        var parts = new System.Collections.Generic.List<string>();
        for (int i = 0; i < YutMarketRules.ItemCount; i++)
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
        if (draftHud) draftHud.SetCoins(settings.useCoins ? rules.Coins : -1);
        bool any = settings.useCoins && rules.Coins > 0;
        for (int i = 0; i < YutMarketRules.ItemCount && !any; i++) any = rules.Count(true, i) > 0 || rules.Count(false, i) > 0;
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
        hudText.text = (settings.useCoins ? $"엽전 {rules.Coins}\n" : "") + $"내 물건: {Inventory(true)}\n{settings.speaker}: {Inventory(false)}";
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
        string header = settings.useCoins ? $"{title}  |  {rules.Round}턴 · 엽전 {rules.Coins}" : $"{title}  |  {rules.Round}턴";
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
