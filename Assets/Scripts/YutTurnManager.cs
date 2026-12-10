using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Unity.Cinemachine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Phase order: resolve all earned rolls, select a saved result and piece,
// confirm movement, resolve landing, then repeat until the turn pool is empty.
public class YutTurnManager : MonoBehaviour
{
    public enum TurnState
    {
        Preparing, PlayerInput, PlayerMoving, OpponentThinking,
        OpponentMoving, GameOver, SetupError, ChoosingRoute, AwaitingRoll, Rolling, CardPlaying, ChargingThrow
    }
    [Header("Exactly four DIFFERENT pieces per team")]
    [SerializeField] private YutPieceMovement[] playerPieces = new YutPieceMovement[4];
    [SerializeField] private YutPieceMovement[] opponentPieces = new YutPieceMovement[4];
    [Header("UI: old Move Buttons now select saved results")]
    [SerializeField] private TMP_Text turnText;
    [SerializeField] private Button[] moveButtons;
    [SerializeField] private Button[] pieceButtons = new Button[4];
    [SerializeField] private Button outerRouteButton;
    [SerializeField] private Button shortcutRouteButton;
    [SerializeField] private Button rollButton;
    [SerializeField] private Button confirmMoveButton;
    [SerializeField] private TMP_Text resultText;
    [Header("Soul result UI")]
    [SerializeField] private bool useSoulResultUI = true;
    [Tooltip("12/10: show saved results on the candle tally only (the 'My results' box and its world-space popup stay off).")]
    [SerializeField] private bool resultsOnCandles = true;
    [SerializeField] private bool hideLegacyResultText = true;
    [SerializeField] private YutSoulResultUI soulResultUI;
    private bool legacyResultWasEnabled;
    private bool soulUIInitialized;
    [Header("Hold to throw")]
    [Tooltip("Hold-to-charge throw. Off for now (12/4): one click throws.")]
    [SerializeField] private bool usePowerCharge = false;
    [Header("Destination click movement")]
    [SerializeField] private bool useDestinationClicks = true;
    private YutDestinationPicker destinationPicker;
    private YutBoardPointer boardPointer;
    [Header("Player view buttons")]
    [SerializeField] private bool createPlayerViewButtons=true;
    private YutPlayerViewPanel playerViewPanel;
    [Header("Camera")]
    [SerializeField] private CameraDirector cameraDirector;
    [SerializeField] private CinemachineBrain cameraBrain;
    [Header("3D throw presentation")]
    [SerializeField] private YutThrowPresenter throwPresenter;
    [Header("Opponent reactions (optional)")]
    [SerializeField] private OpponentReactionController opponentReaction;
    [Header("Soul duel health (required)")]
    [SerializeField] private DuelHealth duelHealth;
    [Header("Legacy card UI - disabled for this demo")]
    [SerializeField] private Button healingCardButton;
    [SerializeField] private TMP_Text healingCardText;
    [Header("Scale presentation")]
    [SerializeField, Min(0f)] private float scaleLeadSeconds = 0.12f;
    [SerializeField, Min(0f)] private float scaleHoldSeconds = 2.6f;
    [SerializeField, Min(0f)] private float minimumScaleImpactViewSeconds = 2.6f;
    [Tooltip("12/10: damage from capturing a piece is shown on the scale this many times faster.")]
    [SerializeField, Min(1f)] private float captureScaleSpeed = 1.5f;
    [SerializeField] private SoulFlameAsset.SoulFlameDuelPresenter scaleImpactPresenter;
    [Header("Timing")]
    [SerializeField, Min(0f)] private float opponentThinkSeconds = 0.8f;
    [SerializeField, Min(0f)] private float resultHoldSeconds = 0.6f;
    [Header("Throw readability")]
    [SerializeField, Min(0f)] private float throwLeadSeconds = 0.3f;
    [SerializeField, Min(0f)] private float minimumResultViewSeconds = 1.8f;
    [SerializeField, Min(0f)] private float opponentBonusLookSeconds = 1f;
    [SerializeField, Min(0f)] private float opponentTurnEndLookSeconds = 1f;
    [Header("Testing only")]
    [SerializeField] private bool skipOpponentForRouteTests;
    [SerializeField] private TurnState currentState = TurnState.Preparing;

    private readonly YutTurnPool playerPool = new YutTurnPool();
    private readonly YutTurnPool opponentPool = new YutTurnPool();
    // AI decision randomness cannot alter either side's throw sequence.
    private readonly System.Random playerRollRandom = new System.Random(System.Guid.NewGuid().GetHashCode());
    private readonly System.Random opponentRollRandom = new System.Random(System.Guid.NewGuid().GetHashCode());
    private readonly System.Random opponentDecisionRandom = new System.Random(System.Guid.NewGuid().GetHashCode());
    private readonly System.Random opponentPowerRandom = new System.Random(System.Guid.NewGuid().GetHashCode());
    private readonly Queue<int> testPlayerRolls = new Queue<int>();
    private readonly Queue<int> testOpponentRolls = new Queue<int>();
    private bool ready;
    public bool CandleResultsArePlayer => showingPlayerPool;
    public int CandleResultCount => ready && isActiveAndEnabled
        && currentState!=TurnState.SetupError && currentState!=TurnState.GameOver
        ? (showingPlayerPool?playerPool:opponentPool).Results.Count : 0;
    private bool showingPlayerPool = true;
    private int selectedIndex = -1;
    private int selectedResultId = -1;
    private string lastOutcome = "";
    private string latestRoll = "None";
    private string lastUsedResult = "None";
    private string selectionPrompt = "";
    [SerializeField, Min(0f)] private float comboStepPause = 0.16f;
    private readonly List<YutMoveOption> shownMoves = new List<YutMoveOption>();
    private readonly TMP_Text[] resultLabels = new TMP_Text[5];

    [Header("Shop and offers")]
    [SerializeField] private bool enableMarket = true;
    [Tooltip("12/10 tempo: the shop opens every N rounds (3 = rounds 3, 6, 9, ...).")]
    [SerializeField, Min(1)] private int shopEveryRounds = 3;
    [SerializeField, Range(0,1)] private float offerChance = .30f;
    [SerializeField] private YutMarketSettings marketSettings;
    [SerializeField] private YutMarketView marketView;
    private YutMarket market;
    public enum ThrowMode { Probability, Physics }
    [Header("Yut throw")]
    [Tooltip("Probability: result decided first, scripted motion (default). Physics: legacy rigidbody throw.")]
    [SerializeField] private ThrowMode throwMode = ThrowMode.Probability;
    [Tooltip("Chance that one stick lands flat side up. 0.6 = real yut: Do 15%, Gae 35%, Geol 35%, Yut 13%, Mo 2.6%. 0.5 = old even odds.")]
    [SerializeField, Range(0.05f,0.95f)] private float flatSideChance = 0.6f;
    [Header("Draft screen UI (optional, found automatically)")]
    [SerializeField] private YutDraftHud draftHud;
    private int turnNumber; // 1 turn = my turn + the opponent's turn (12/4); counted at my turn start
    [Header("Opponent AI")]
    [Tooltip("0 = always the best-scored move, 1 = fully random (old behaviour).")]
    [SerializeField, Range(0,1)] private float opponentRandomness = .25f;
    [Header("Opening / ending direction (12/10) - untick to go back to the old flow")]
    [Tooltip("Fade in on the opponent, rules explained in dialogue, board reset, then the turn-order throw.")]
    [SerializeField] private bool playIntro = true;
    [Tooltip("Off: the full rules talk plays only in the first match; a rematch gets one short line.")]
    [SerializeField] private bool explainRulesEveryMatch = false;
    [Tooltip("Both sides throw once before the match; the higher result goes first (ties throw again).")]
    [SerializeField] private bool decideFirstByThrow = true;
    [Tooltip("Shop: back away into black, cut, then push in to the shop (and the same way back).")]
    [SerializeField] private bool shopFadeTransition = true;
    [Tooltip("Win/lose: camera locks on the opponent, reaction + lines, then a rematch button.")]
    [SerializeField] private bool playEnding = true;
    [Tooltip("12/10 test: drawn hands rise from the bottom in the throw view; click the screen to throw.")]
    [SerializeField] private bool useThrowHands = true;
    [SerializeField, Min(0f)] private float introFadeInSeconds = 1.2f;
    private bool rulesExplained;
    private bool opponentFirst;
    private int orderSteps;

    private IEnumerator Start()
    {
        SetState(TurnState.Preparing, "Preparing...");
        yield return null;
        ready = ValidateSetup();
        if (!ready) { Fail("Check CM_Throw, CM_Scale, Duel Health, pieces/UI/cameras and Throw Presenter (including its four sticks and landing points)."); yield break; }
        if (moveButtons != null)
            for (int i = 0; i < Mathf.Min(5, moveButtons.Length); i++)
                if (moveButtons[i] != null) resultLabels[i] = moveButtons[i].GetComponentInChildren<TMP_Text>(true);
        if (useDestinationClicks)
        {
            destinationPicker = GetComponent<YutDestinationPicker>();
            if (destinationPicker == null) destinationPicker = gameObject.AddComponent<YutDestinationPicker>();
            if (EventSystem.current == null || !destinationPicker.isActiveAndEnabled
                || !destinationPicker.Initialize(cameraBrain.GetComponent<Camera>()))
            { ready = false; Fail("Check EventSystem, Main Camera and Resources/YutInteraction/WhitePulse shader."); yield break; }
            boardPointer = GetComponent<YutBoardPointer>();
            if (boardPointer == null) boardPointer = gameObject.AddComponent<YutBoardPointer>();
            if (!boardPointer.isActiveAndEnabled || !boardPointer.Initialize(this, cameraBrain.GetComponent<Camera>(), playerPieces, opponentPieces, destinationPicker))
            { ready = false; Fail("Check piece meshes and Resources/YutInteraction/PieceOutline shader."); yield break; }
        }
        cameraDirector.BindPlayerViewGuard(()=>CanInspectPlayerView);
        if(createPlayerViewButtons)
        {
            playerViewPanel=GetComponent<YutPlayerViewPanel>();
            if(playerViewPanel==null)playerViewPanel=gameObject.AddComponent<YutPlayerViewPanel>();
            playerViewPanel.Initialize(this,resultText!=null?resultText.font:null);
        }
        if(usePowerCharge)
        {
            var powerButton=rollButton.GetComponent<YutPowerThrowButton>();
            if(powerButton==null) powerButton=rollButton.gameObject.AddComponent<YutPowerThrowButton>();
            if(!powerButton.isActiveAndEnabled || !powerButton.Initialize(this,rollButton,resultText.font))
            { ready=false;Fail("Power throw needs an enabled YutPowerThrowButton on the Roll UI button.");yield break; }
        }
        if(resultsOnCandles && resultText)
        {
            // The debug text block goes too; the candles carry the results now.
            legacyResultWasEnabled=resultText.enabled;
            if(hideLegacyResultText) resultText.enabled=false;
        }
        if(useSoulResultUI && !resultsOnCandles)
        {
            if(!soulResultUI) soulResultUI=GetComponent<YutSoulResultUI>();
            if(!soulResultUI) soulResultUI=gameObject.AddComponent<YutSoulResultUI>();
            legacyResultWasEnabled=resultText.enabled;
            soulUIInitialized=soulResultUI.isActiveAndEnabled && soulResultUI.Initialize(cameraBrain.GetComponent<Camera>(),resultText.font);
        }
        YutMarket.UseFadeTransition = shopFadeTransition;
        if (useThrowHands)
        {
            // 12/10 test: first-person hands that rise in the throw view; clicking the screen throws.
            var hands = GetComponent<YutThrowHands>();
            if (!hands) hands = gameObject.AddComponent<YutThrowHands>();
            // The hands are the throw control now: the old Roll button is switched off (kept for the code paths).
            if (hands.Initialize(this, cameraDirector, cameraBrain.GetComponent<Camera>(), throwPresenter) && rollButton)
                rollButton.gameObject.SetActive(false);
        }
        if(enableMarket) market = new YutMarket(transform, marketSettings, marketView, opponentReaction);
        if(draftHud==null) draftHud=FindFirstObjectByType<YutDraftHud>();
        if(draftHud && draftHud.moveResultBankBelow && soulUIInitialized && soulResultUI) soulResultUI.SetBankOffset(draftHud.resultBankOffset);
        RestartMatch();
    }
    private bool ValidateSetup()
    {
        if (turnText == null || resultText == null || turnText == resultText
            || duelHealth == null || !duelHealth.isActiveAndEnabled
            || cameraDirector == null || !cameraDirector.HasScaleCamera || !cameraDirector.HasThrowCamera || cameraBrain == null
            || throwPresenter == null || !throwPresenter.IsReady || !throwPresenter.isActiveAndEnabled
            || playerPieces == null || playerPieces.Length != 4
            || opponentPieces == null || opponentPieces.Length != 4
            || (!useDestinationClicks && (moveButtons == null || moveButtons.Length != 5))
            || (!useDestinationClicks && (pieceButtons == null || pieceButtons.Length != 4))) return false;
        var pieces = new HashSet<YutPieceMovement>();
        foreach (var team in new[] {playerPieces, opponentPieces})
            foreach (var piece in team)
                if (piece == null || !piece.IsReady || !piece.isActiveAndEnabled || !pieces.Add(piece)) return false;
        var buttons = new HashSet<Button>();
        foreach (var set in new[] {useDestinationClicks ? new Button[0] : moveButtons, useDestinationClicks ? new Button[0] : pieceButtons,
            useDestinationClicks ? new[] {rollButton} : new[] {outerRouteButton, shortcutRouteButton, rollButton, confirmMoveButton}})
            foreach (var button in set)
                if (button == null || !buttons.Add(button)) return false;
        if (healingCardButton != null && buttons.Contains(healingCardButton)) return false;
        return true;
    }
    private bool CanSelect() => ready && isActiveAndEnabled && cameraDirector!=null && !cameraDirector.IsBlending
        && currentState == TurnState.PlayerInput && playerPool.CanMove;

    public bool BoardPointerEnabled => useDestinationClicks && CanSelect();
    public bool CanPointerSelectPiece(int index)
    { return BoardPointerEnabled && index >= 0 && index < playerPieces.Length && PieceAvailable(playerPieces,index); }
    public bool SamePlayerGroup(int a, int b)
    { return YutSelectionRules.SameGroup(Nodes(playerPieces),a,b); }
    public bool IsSelectedPlayerGroup(int index)
    { return BoardPointerEnabled && selectedIndex >= 0 && SamePlayerGroup(index,selectedIndex); }

    public bool IsCapturableOpponent(int index)
    {
        return BoardPointerEnabled && selectedIndex>=0 && index>=0 && index<opponentPieces.Length
            && YutMoveOptions.CanCapture(shownMoves,opponentPieces[index].CurrentNodeId);
    }

    public bool IsStackablePlayer(int index)
    {
        return BoardPointerEnabled && selectedIndex>=0 && index>=0 && index<playerPieces.Length
            && !IsSelectedPlayerGroup(index) && PieceAvailable(playerPieces,index)
            && YutMoveOptions.CanLandOn(shownMoves,playerPieces[index].CurrentNodeId);
    }
    public void PreviewMove(YutMoveOption move)
    {
        if(!BoardPointerEnabled || turnText==null) return;
        turnText.text=selectionPrompt+(move==null?"":"\n"+move.Describe());
    }

    public bool CanInspectPlayerView => ready && isActiveAndEnabled
        && (currentState==TurnState.AwaitingRoll || currentState==TurnState.PlayerInput);
    public bool WaitingForPlayerRoll => ready && currentState==TurnState.AwaitingRoll && (playerPool.CanRoll || orderThrowPending);
    public CameraDirector PlayerCameraDirector => cameraDirector;
    // 12/10: true from the player's turn start until the opponent's turn starts (view buttons show then).
    public bool PlayerTurnActive => ready && showingPlayerPool && currentState != TurnState.GameOver && currentState != TurnState.SetupError;
    public bool CanThrowFromCurrentView => ready && isActiveAndEnabled && (playerPool.CanRoll || orderThrowPending)
        && (currentState==TurnState.AwaitingRoll || currentState==TurnState.ChargingThrow)
        && cameraDirector!=null && cameraDirector.IsThrowViewReady;
    public bool TryChoosePlayerView(CameraDirector.PlayerView view)
    {
        if(!CanInspectPlayerView || cameraDirector==null)return false;
        bool changed=cameraDirector.TryChoosePlayerView(view);
        if(changed)RefreshUI();return changed;
    }
    [Tooltip("12/9 test hotkey (Editor Play mode): F2 resets the match and opens the shop right away.")]
    [SerializeField] private bool shopHotkey = true;
    [Tooltip("12/10 test hotkey (Editor Play mode): F3 resets the match and opens the dokkaebi's offer right away.")]
    [SerializeField] private bool offerHotkey = true;
    private void Update()
    {
        // Refresh when a Cinemachine blend completes, without rebuilding move highlights.
        if(rollButton!=null)rollButton.interactable=CanThrowFromCurrentView;
#if UNITY_EDITOR
        if(shopHotkey && ShopHotkeyPressed()) PreviewFirstShop();
        if(offerHotkey && OfferHotkeyPressed()) PreviewFirstOffer();
#endif
    }
#if UNITY_EDITOR
    private static bool OfferHotkeyPressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.f3Key.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.F3);
#else
        return false;
#endif
    }
    private static bool ShopHotkeyPressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.f2Key.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.F2);
#else
        return false;
#endif
    }
#endif
    public bool IsPowerCharging => ready && isActiveAndEnabled && currentState==TurnState.ChargingThrow;
    public bool TryBeginPowerCharge()
    {
        if(!usePowerCharge || currentState!=TurnState.AwaitingRoll || !CanThrowFromCurrentView) return false;
        SetState(TurnState.ChargingThrow,"Hold to charge. Release on the button to throw; move outside to cancel.");
        return true;
    }
    public void CancelPowerCharge()
    {
        if(!IsPowerCharging) return;
        SetState(TurnState.AwaitingRoll,"Charge cancelled. Hold Roll to try again.");
    }
    public void ReleasePowerCharge(float power)
    {
        if(!IsPowerCharging) return;
        if(!CanThrowFromCurrentView) { CancelPowerCharge();return; }
        BeginPlayerRoll(power);
    }
    public void PlayerRoll()
    {
        // Preserve the old Button.OnClick binding without a second throw on pointer-up.
        if(usePowerCharge || currentState!=TurnState.AwaitingRoll || !CanThrowFromCurrentView) return;
        BeginPlayerRoll(0.5f);
    }
    private void BeginPlayerRoll(float power)
    {
        if(!CanThrowFromCurrentView)return;
        power=float.IsNaN(power)||float.IsInfinity(power)?0.5f:Mathf.Clamp01(power);
        if(orderThrowPending)
        {
            // 12/10: turn-order throw before the match; OrderThrow plays it.
            orderThrowPending=false; orderThrowRequested=true; orderThrowPower=power;
            SetState(TurnState.Rolling,"Turn order: rolling...");
            return;
        }
        SetState(TurnState.Rolling,"Rolling at "+Mathf.RoundToInt(power*100f)+"% power...");
        StartCoroutine(RollForPlayer(power));
    }
    private IEnumerator RollForPlayer(float power)
    {
        cameraDirector.PrepareThrowView(throwPresenter.ThrowViewBounds,throwPresenter.PlayerSide);
        cameraDirector.BeginThrowFocus();
        yield return WaitForCamera();
        yield return new WaitForSeconds(throwLeadSeconds);
        bool forced = testPlayerRolls.Count > 0;
        if (forced)
        {
            int forcedSteps = testPlayerRolls.Dequeue();
            yield return throwPresenter.PlayThrow(forcedSteps == 5 ? 0 : (1 << forcedSteps) - 1, false, power);
        }
        else if (throwMode == ThrowMode.Physics) yield return throwPresenter.PlayPhysicalThrow(false, power);
        else yield return throwPresenter.PlayScriptedThrow(YutThrow.RollMaskBoosted(playerRollRandom, flatSideChance, market != null ? market.YutMoBoost(true) : 1f), false, power);
        if (throwPresenter.LastCompletedMask < 0)
        { Fail("Throw failed: " + throwPresenter.LastError); yield break; }
        YutThrow generated = YutThrow.FromMask(throwPresenter.LastCompletedMask);
        int steps = generated.Steps;
        if (!playerPool.RecordRoll(steps)) { Fail("Roll had no matching roll credit."); yield break; }
        if (draftHud) draftHud.LightCandle(playerPool.RollsTaken - 1, steps, LastResultId(playerPool));
        latestRoll = "Player: " + YutThrow.Name(steps) + " (" + steps + " steps) | Power " + Mathf.RoundToInt(power*100f) + "%";
        lastOutcome = (forced ? "[TEST] " : "") + "Player rolled " + YutThrow.Name(steps) + ".";
        if (!forced) Debug.Log($"Player face mask: {generated.FaceMask}, result: {steps}", this);
        SetState(TurnState.Rolling, lastOutcome);
        yield return PresentSoulResult(playerPool,true);
        ApplyCursedYut(true, steps);
        yield return ShowRuleLine();
        yield return throwPresenter.DissolvePresentation();
        cameraDirector.EndThrowFocus();
        if (CheckDuelVictory()) yield break;
        yield return PreparePlayerPhase();
    }
    private IEnumerator PresentSoulResult(YutTurnPool pool,bool player)
    {
        float startTime=Time.time;
        if(useSoulResultUI && soulUIInitialized && soulResultUI && soulResultUI.isActiveAndEnabled && pool.Results.Count>0)
        {
            var saved=pool.Results[pool.Results.Count-1];
            Transform centre=playerPieces[0].GetBoardPoint(25);
            Vector3 point=centre ? centre.position+Vector3.up*.08f : Vector3.zero;
            yield return soulResultUI.Present(saved.Id,saved.Steps,player,point);
        }
        float remaining=Mathf.Max(resultHoldSeconds,minimumResultViewSeconds)-(Time.time-startTime);
        if(remaining>0) yield return new WaitForSeconds(remaining);
    }
    private static int LastResultId(YutTurnPool pool) => pool.Results.Count > 0 ? pool.Results[pool.Results.Count - 1].Id : -1;
    private void SyncSoulResultUI()
    {
        if(draftHud && resultsOnCandles) draftHud.SyncResults((showingPlayerPool ? playerPool : opponentPool).Results);
        if(!soulUIInitialized || !soulResultUI) return;
        bool active=useSoulResultUI && soulResultUI.isActiveAndEnabled;
        if(resultText) resultText.enabled=active && hideLegacyResultText ? false : legacyResultWasEnabled;
        if(!active || currentState==TurnState.SetupError) {soulResultUI.ClearAll();return;}
        soulResultUI.SyncResults(showingPlayerPool,(showingPlayerPool ? playerPool : opponentPool).Results);
    }
    public void SelectPlayerPiece(int index)
    {
        if (!CanSelect() || index < 0 || index >= 4 || !PieceAvailable(playerPieces, index)) return;
        selectedIndex = useDestinationClicks ? YutSelectionRules.Toggle(Nodes(playerPieces), selectedIndex, index) : index;
        ShowSelection();
    }
    // Keeps existing On Click bindings. This now SELECTS a result; it cannot manufacture one.
    public void PlayerMove(int steps) { SelectResult(steps); }
    public void SelectResult(int steps)
    {
        if (useDestinationClicks || !CanSelect()) return;
        YutSavedResult result = playerPool.First(steps);
        if (result == null) return;
        selectedResultId = result.Id;
        ShowSelection();
    }
    private void ShowSelection()
    {
        var result = playerPool.Find(selectedResultId);
        string piece = selectedIndex < 0 ? (useDestinationClicks ? "Click a player piece" : "Select P1-P4") :
            $"P{selectedIndex + 1} [{playerPieces[selectedIndex].CurrentNodeName}], group {YutGroupRules.Members(Nodes(playerPieces), selectedIndex).Count}";
        string value = useDestinationClicks ? "all saved results" : (result == null ? "select a result" : YutThrow.Name(result.Steps));
        SetState(TurnState.PlayerInput, piece + " / " + value + (useDestinationClicks ? ". Click a glowing circle; click this piece again to cancel. " : ". Then press Move. ") + Score());
    }
    public void ConfirmMove()
    {
        if (useDestinationClicks) { if (CanSelect()) ShowSelection(); return; }
        if (!CanSelect() || selectedIndex < 0 || !PieceAvailable(playerPieces, selectedIndex)) return;
        var result = playerPool.Find(selectedResultId);
        if (result == null) return;
        var piece = playerPieces[selectedIndex];
        if (piece.HasRouteChoice)
        {
            SetState(TurnState.ChoosingRoute,
                $"{result.Steps} steps - Outer: {piece.PreviewDestination(result.Steps, false)} / Shortcut: {piece.PreviewDestination(result.Steps, true)}");
            return;
        }
        StartPlayerMove(false);
    }
    public void ChooseOuterRoute() { ChooseRoute(false); }
    public void ChooseShortcutRoute() { ChooseRoute(true); }
    private void ChooseRoute(bool shortcut)
    {
        if (useDestinationClicks || !ready || !isActiveAndEnabled || currentState != TurnState.ChoosingRoute) return;
        StartPlayerMove(shortcut);
    }
    private void StartPlayerMove(bool shortcut)
    {
        SetState(TurnState.PlayerMoving, "Player group moving...");
        StartCoroutine(PlayPlayerAction(selectedIndex, selectedResultId, shortcut));
    }
    private IEnumerator PlayPlayerAction(int index, int resultId, bool shortcut)
    {
        var result=playerPool.Find(resultId);
        if(result==null) { Fail("Missing move result."); yield break; }
        int start=playerPieces[index].CurrentNodeId;
        var path=YutRouteRules.BuildMove(start,Walk(result.Steps,YutGroupRules.Members(Nodes(playerPieces),index).Count,StackMultiplier(true)),shortcut);
        if(path.Count==0) { Fail("No move path."); yield break; }
        yield return PlayPlayerPlan(index,new YutMoveOption(new YutMoveLeg(start,path[path.Count-1],shortcut,result.Id,result.Steps)));
    }
    private IEnumerator PlayPlayerPlan(int index,YutMoveOption plan)
    {
        for(int step=0;step<plan.Legs.Count;step++)
        {
            var leg=plan.Legs[step];
            var result=playerPool.Find(leg.ResultId);
            if(!playerPool.CanMove || !PieceAvailable(playerPieces,index)
                || playerPieces[index].CurrentNodeId!=leg.StartNode || result==null || result.Steps!=leg.Steps)
            { Fail("Combined move no longer matches the board/result pool."); yield break; }
            // Recompute group after every landing: newly stacked allies join the next move.
            var group=StartGroupMove(playerPieces,index,playerPool,leg.ResultId,leg.UseShortcut);
            if(group==null) yield break;
            RefreshUI();
            while(AnyMoving(group)) yield return null;
            if(playerPieces[index].CurrentNodeId!=leg.NodeId)
            { Fail("Combined move arrived at an unexpected node."); yield break; }
            bool finishing=playerPieces[index].IsFinished;
            if(finishing) yield return FocusScaleForAction();
            int captured=ResolveLanding(playerPieces,opponentPieces,index,"Player",group);
            while (CaptureEffectsRunning()) yield return null;
            yield return PlayCaptureDamage();
            yield return ShowRuleLine();
            if(!playerPool.CompleteMove(captured)) { Fail("Missing pending player move."); yield break; }
            if(captured>0) lastOutcome+=playerPool.PendingRolls>0?" Roll again.":" Turn bonus already used: no extra roll.";
            if(CheckDuelVictory()) yield break;
            if(leg.Steps==1 && market!=null && market.HasCup(true)) yield return CupAdvance(true, group);
            DiscardIfAllResting(playerPieces,playerPool);
            SetState(TurnState.PlayerMoving,lastOutcome+" "+Score());
            bool more=step+1<plan.Legs.Count;
            if(finishing) yield return WaitForScaleImpact();
            else yield return new WaitForSeconds(more?comboStepPause:resultHoldSeconds);
            if(finishing) cameraDirector.EndScaleFocus();
            // Never force a second leg after a finish or a required bonus-roll phase.
            if(finishing || playerPool.CanRoll || playerPool.IsComplete) break;
        }
        if(playerPool.IsComplete)
        {
            if(skipOpponentForRouteTests) yield return BeginPlayerTurn();
            else yield return OpponentTurn();
        }
        else yield return PreparePlayerPhase();
    }
    private IEnumerator BeginPlayerTurn()
    {
        if(market != null)
        {
            SetState(TurnState.Preparing, "Preparing next round...");
            yield return market.BeginRound(duelHealth, cameraDirector, shopEveryRounds, shopEveryRounds, offerChance, NodeOccupied);
            RefreshRuleMarkers();
        }
        if(!opponentFirst) turnNumber++;
        playerPool.RollLimit = market != null ? market.RollLimit(true) : YutTurnPool.MaxRollsPerTurn;
        if(draftHud) { draftHud.unlockedCandles = Mathf.Clamp(playerPool.RollLimit, 1, 4); draftHud.SetTurn(true, turnNumber); }
        duelHealth.BeginTurn(true);
        playerPool.BeginTurn();
        ApplyTurnStartItems(true);
        yield return PreparePlayerPhase();
    }
    private IEnumerator PreparePlayerPhase()
    {
        showingPlayerPool = true;
        selectedIndex = -1;
        selectedResultId = -1;
        SetState(TurnState.Preparing, "Your turn - camera moving...");
        cameraDirector.EndThrowFocus();
        if (playerPool.CanRoll)
        {
            cameraDirector.PrepareThrowView(throwPresenter.ThrowViewBounds,throwPresenter.PlayerSide);
            cameraDirector.ShowThrow();
        }
        else cameraDirector.ShowBoard();
        yield return WaitForCamera();
        if (playerPool.CanRoll) SetState(TurnState.AwaitingRoll, (usePowerCharge?"Hold Roll and release to throw. ":"Press Roll. ") + lastOutcome);
        else if (playerPool.CanMove) SetState(TurnState.PlayerInput, (useDestinationClicks ? "Click a player piece to see all destinations. Click the same piece again to cancel. " : "Select a saved result and P1-P4, then Move. ") + Score());
        else Fail("Player phase has no available action.");
    }

    private IEnumerator OpponentTurn()
    {
        // 12/10: when the opponent won the turn-order throw, a round starts on its turn.
        if(opponentFirst) turnNumber++;
        opponentPool.RollLimit = market != null ? market.RollLimit(false) : YutTurnPool.MaxRollsPerTurn;
        if(draftHud) { draftHud.unlockedCandles = Mathf.Clamp(opponentPool.RollLimit, 1, 4); draftHud.SetTurn(false, turnNumber); }
        duelHealth.BeginTurn(false);
        opponentPool.BeginTurn();
        ApplyTurnStartItems(false);
        showingPlayerPool = false;
        selectedIndex = -1;
        selectedResultId = -1;
        SetState(TurnState.OpponentThinking, "Opponent turn.");
        cameraDirector.ShowDefault();
        yield return WaitForCamera();
        bool bonusThrowPrepared=false;
        while (!opponentPool.IsComplete)
        {
            SetState(TurnState.OpponentThinking, "Opponent thinking... " + Score());
            if(!bonusThrowPrepared) yield return new WaitForSeconds(opponentThinkSeconds);
            if (opponentPool.CanRoll)
            {
                bool forced = testOpponentRolls.Count > 0;
                int forcedMask = -1;
                if (forced)
                {
                    int steps = testOpponentRolls.Dequeue();
                    forcedMask = steps == 5 ? 0 : (1 << steps) - 1;
                }
                SetState(TurnState.Rolling, "Opponent rolling...");
                cameraDirector.PrepareThrowView(throwPresenter.ThrowViewBounds,throwPresenter.PlayerSide);
                cameraDirector.BeginThrowFocus();
                bonusThrowPrepared=false;
                yield return WaitForCamera();
                yield return new WaitForSeconds(throwLeadSeconds);
                float power = 0.35f + (float)opponentPowerRandom.NextDouble()*0.5f;
                if (forced) yield return throwPresenter.PlayThrow(forcedMask, true, power);
                else if (throwMode == ThrowMode.Physics) yield return throwPresenter.PlayPhysicalThrow(true, power);
                else yield return throwPresenter.PlayScriptedThrow(YutThrow.RollMaskBoosted(opponentRollRandom, flatSideChance, market != null ? market.YutMoBoost(false) : 1f), true, power);
                if (throwPresenter.LastCompletedMask < 0)
                { Fail("Opponent throw failed: " + throwPresenter.LastError); yield break; }
                YutThrow roll = YutThrow.FromMask(throwPresenter.LastCompletedMask);
                if (!opponentPool.RecordRoll(roll.Steps)) { Fail("Opponent roll rejected."); yield break; }
                if (draftHud) draftHud.LightCandle(opponentPool.RollsTaken - 1, roll.Steps, LastResultId(opponentPool));
                latestRoll = "Opponent: " + YutThrow.Name(roll.Steps) + " (" + roll.Steps + " steps)";
                SetState(TurnState.OpponentThinking, "Opponent rolled " + YutThrow.Name(roll.Steps));
                if (roll.Steps >= 4 && opponentReaction != null) opponentReaction.OnGoodRoll();
                yield return PresentSoulResult(opponentPool,false);
                ApplyCursedYut(false, roll.Steps);
                yield return ShowRuleLine();
                yield return throwPresenter.DissolvePresentation();
                cameraDirector.EndThrowFocus();
                if (CheckDuelVictory()) yield break;
                // Only a Yut/Mo which actually earned the remaining throw gets this cutaway.
                if(roll.Steps>=4 && opponentPool.CanRoll)
                {
                    cameraDirector.BeginOpponentReactionFocus();
                    yield return WaitForCamera();
                    yield return new WaitForSeconds(opponentBonusLookSeconds);
                    cameraDirector.EndThrowFocus();
                    cameraDirector.BeginThrowFocus();
                    yield return WaitForCamera();
                    bonusThrowPrepared=true;
                }
                continue;
            }
            if (!opponentPool.CanMove) { Fail("Opponent has a pending action."); yield break; }
            cameraDirector.ShowBoard();
            yield return WaitForCamera();
            List<int> candidates = GroupRepresentatives(opponentPieces);
            if (candidates.Count == 0) { Fail("No opponent piece available."); yield break; }
            var saved = new List<KeyValuePair<int,int>>();
            foreach (var r in opponentPool.Results) saved.Add(new KeyValuePair<int,int>(r.Id, r.Steps));
            int bonus = market == null ? 0 : market.AttackBonus(false);
            var choice = YutOpponentBrain.Choose(Nodes(opponentPieces), Nodes(playerPieces), candidates, saved,
                bonus, opponentRandomness, opponentDecisionRandom, StackMultiplier(false));
            if (choice == null) { Fail("Opponent has no legal move."); yield break; }
            int index = choice.PieceIndex;
            var result = opponentPool.Find(choice.ResultId);
            bool shortcut = choice.UseShortcut && opponentPieces[index].HasRouteChoice;
            SetState(TurnState.OpponentMoving, $"Opponent P{index + 1}: {YutThrow.Name(result.Steps)}");
            var group = StartGroupMove(opponentPieces, index, opponentPool, result.Id, shortcut);
            if (group == null) yield break;
            RefreshUI();
            while (AnyMoving(group)) yield return null;
            bool finishing = opponentPieces[index].IsFinished;
            if (finishing) yield return FocusScaleForAction();
            int captured = ResolveLanding(opponentPieces, playerPieces, index, "Opponent", group);
            while (CaptureEffectsRunning()) yield return null;
            yield return PlayCaptureDamage();
            yield return ShowRuleLine();
            if (!opponentPool.CompleteMove(captured)) { Fail("Missing pending opponent move."); yield break; }
            if (captured > 0) lastOutcome += opponentPool.PendingRolls > 0 ? " Roll again." : " Turn bonus already used: no extra roll.";
            if (CheckDuelVictory()) yield break;
            if (result.Steps == 1 && market != null && market.HasCup(false)) yield return CupAdvance(false, group);
            DiscardIfAllResting(opponentPieces, opponentPool);
            SetState(TurnState.OpponentMoving, lastOutcome + " " + Score());
            if(finishing) yield return WaitForScaleImpact();
            else yield return new WaitForSeconds(resultHoldSeconds);
            if (finishing) cameraDirector.EndScaleFocus();
        }
        SetState(TurnState.Preparing, "Opponent turn complete.");
        cameraDirector.BeginOpponentReactionFocus();
        yield return WaitForCamera();
        yield return new WaitForSeconds(opponentTurnEndLookSeconds);
        cameraDirector.EndThrowFocus();
        yield return BeginPlayerTurn();
    }

    private List<YutPieceMovement> StartGroupMove(YutPieceMovement[] team, int index,
        YutTurnPool pool, int resultId, bool shortcut)
    {
        var result = pool.Find(resultId);
        if (result == null || !pool.CanMove || index < 0 || index >= team.Length || !PieceAvailable(team, index))
        { Fail("Result or piece is unavailable."); return null; }
        var group = new List<YutPieceMovement>();
        foreach (int member in YutGroupRules.Members(Nodes(team), index)) group.Add(team[member]);
        if (group.Count == 0) { Fail("Finished pieces cannot move."); return null; }
        foreach (var piece in group)
            if (!piece.IsReady || !piece.isActiveAndEnabled || piece.IsMoving || piece.IsFinished || (shortcut && !piece.HasRouteChoice))
            { Fail("Invalid group move."); return null; }
        YutSavedResult consumed;
        if (!pool.TryUse(resultId, out consumed)) { Fail("Result already used."); return null; }
        lastUsedResult = (team == playerPieces ? "Player: " : "Opponent: ") + YutThrow.Name(consumed.Steps);
        int walk = Walk(consumed.Steps, group.Count, StackMultiplier(team == playerPieces));
        foreach (var piece in group)
            if (!piece.TryMoveBySteps(walk, shortcut))
            { Fail("Unexpected group move failure."); return null; }
        return group;
    }
    private int ResolveLanding(YutPieceMovement[] allies, YutPieceMovement[] enemies, int selected,
        string actor, List<YutPieceMovement> movingGroup)
    {
        if (allies[selected].IsFinished)
        {
            // The moving group was captured BEFORE movement. Finished-node grouping returns empty,
            // and counting every finished piece would repeatedly damage for old completions.
            var members = new List<int>();
            foreach (var piece in movingGroup) members.Add(System.Array.IndexOf(allies, piece));
            bool player = allies == playerPieces;
            int damage = duelHealth.ResolveFinish(player, members, market == null ? 0 : market.FinishModifier(player, members.Count));
            int bell = market == null ? 0 : market.FinishHeal(player, duelHealth);   // 12/10 silver bell
            foreach (var piece in movingGroup) piece.ResetPiece();
            RefreshStacks();
            lastOutcome = $"{actor} finished {movingGroup.Count} piece(s): {damage} damage. Rest until next own turn." + (bell > 0 ? $" Bell heals {bell}." : "");
            if (opponentReaction != null && !duelHealth.IsOver)
            {
                if (player) opponentReaction.OnPiecesLost();
                else opponentReaction.OnCapture();
            }
            Debug.Log(lastOutcome + " " + Score(), this);
            return 0;
        }
        int destination = allies[selected].CurrentNodeId;
        List<int> captured = YutGroupRules.Captured(Nodes(enemies), destination);
        foreach (int index in captured) enemies[index].BeginCaptureReturn();
        RefreshStacks();
        int size = YutGroupRules.Members(Nodes(allies), selected).Count;
        lastOutcome = destination == YutRouteRules.Finished ? actor + " finished a group." :
            actor + " arrived at " + allies[selected].CurrentNodeName + $" (group {size}).";
        if (captured.Count > 0)
        {
            lastOutcome += $" Captured {captured.Count}!";
            // 12/10: capture damage (mosquito pumpkin item, capture rule) is applied on the scale shot
            // after the move (PlayCaptureDamage), so the hit can be seen.
            captureDamagePending = allies == playerPieces ? 1 : 2;
            if (opponentReaction != null)
            {
                if (allies == playerPieces) opponentReaction.OnPiecesLost();
                else opponentReaction.OnCapture();
            }
        }
        if (market != null && destination == market.TrapNode && !duelHealth.IsOver) TriggerTrap(allies, movingGroup);
        Debug.Log(lastOutcome, this);
        return captured.Count;
    }
    private bool CaptureEffectsRunning()
    {
        foreach(var piece in playerPieces) if(piece && piece.IsMoving) return true;
        foreach(var piece in opponentPieces) if(piece && piece.IsMoving) return true;
        return false;
    }
    private bool CheckDuelVictory()
    {
        if (!duelHealth.IsOver) return false;
        bool playerWon = duelHealth.PlayerWon;
        playerPool.DiscardRemainingActions(); opponentPool.DiscardRemainingActions();
        selectedIndex = selectedResultId = -1;
        SetState(TurnState.GameOver, (playerWon ? "You win! " : "Opponent wins! ") + Score() + " Press Reset.");
        if (opponentReaction != null && !playEnding) opponentReaction.ShowMatchResult(!playerWon);
        cameraDirector.BeginScaleFocus();
        StartCoroutine(playEnding ? EndingSequence(playerWon) : PresentDuelResult());
        return true;
    }
    private IEnumerator PresentDuelResult()
    {
        yield return WaitForCamera();
        if (currentState == TurnState.GameOver && duelHealth.IsOver) duelHealth.PublishResult();
    }
    private void DiscardIfAllResting(YutPieceMovement[] team, YutTurnPool pool)
    {
        if (GroupRepresentatives(team).Count > 0) return;
        pool.DiscardRemainingActions();
        lastOutcome += " All pieces resting: unused results discarded, turn ends.";
    }
    private bool PieceAvailable(YutPieceMovement[] team, int index)
    {
        if (!(index >= 0 && index < team.Length && team[index] != null && !team[index].IsFinished
            && duelHealth != null && duelHealth.CanUse(team == playerPieces, index))) return false;
        // 12/10 lost-property tag: a sealed piece (and any stack it is in) cannot move this turn.
        var seals = sealedPieces[team == playerPieces ? 0 : 1];
        if (seals.Count == 0) return true;
        if (seals.Contains(index)) return false;
        int node = team[index].CurrentNodeId;
        if (YutGroupRules.IsOnBoard(node))
            foreach (int s in seals) if (team[s] && team[s].CurrentNodeId == node) return false;
        return true;
    }

    // ================= 12/10 item effects =================
    private readonly HashSet<int>[] sealedPieces = { new HashSet<int>(), new HashSet<int>() };
    private readonly System.Random itemRandom = new System.Random(System.Guid.NewGuid().GetHashCode());
    private readonly List<GameObject> sealMarkers = new List<GameObject>();
    private int StackMultiplier(bool player) => market != null ? market.StackMultiplier(player) : 1;
    // 12/11 torn exam paper: a stacked group walks steps x (number of pieces in the stack), up to 10.
    private static int Walk(int steps, int members, int multiplier) => Mathf.Clamp(members >= 2 && multiplier > 1 ? steps * members : steps, 1, 10);
    private void ApplyTurnStartItems(bool player)
    {
        ClearSeals();
        if (market == null) return;
        var notes = new List<string>();
        ApplyTrapSeals(player, notes);
        int healed = market.TurnStartHeal(player, duelHealth);              // canned food
        if (healed > 0) notes.Add($"Canned food heals {healed}.");
        var team = player ? playerPieces : opponentPieces;
        int count = market.SealCount(player);                               // lost-property tag (other side's)
        if (count > 0)
        {
            var pool = new List<int>();
            for (int i = 0; i < team.Length; i++)
                if (team[i] && !team[i].IsFinished && duelHealth.CanUse(player, i)) pool.Add(i);
            // Never seal every movable piece: something must still be able to move this turn.
            for (int k = 0; k < count && pool.Count > 1 && GroupRepresentatives(team).Count > 0; k++)
            {
                int pick = pool[itemRandom.Next(pool.Count)];
                pool.Remove(pick);
                sealedPieces[player ? 0 : 1].Add(pick);
                if (GroupRepresentatives(team).Count == 0) { sealedPieces[player ? 0 : 1].Remove(pick); break; }
                sealMarkers.Add(SealMarker(team[pick]));
                notes.Add($"{(player ? "P" : "E")}{pick + 1} sealed.");
            }
        }
        if (notes.Count > 0) { lastOutcome = string.Join(" ", notes); Debug.Log("Items: " + lastOutcome, this); }
    }
    private void ClearSeals()
    {
        sealedPieces[0].Clear(); sealedPieces[1].Clear();
        foreach (var m in sealMarkers) if (m) Destroy(m);
        sealMarkers.Clear();
    }
    // 12/10: a sealed piece is wrapped in red chains (X) with a red outline (was a floating "봉인" tag).
    private GameObject SealMarker(YutPieceMovement piece) => YutSealVisual.Create(piece);
    // ================= 12/10 rule-change offers =================
    private readonly HashSet<int>[] pendingSeals = { new HashSet<int>(), new HashSet<int>() };
    private string ruleLine;
    private int captureDamagePending;   // 0 none, 1 the player captured, 2 the opponent captured
    // Capture damage: camera to the scale (everything 1.5x faster), apply the hit, watch it, back.
    private IEnumerator PlayCaptureDamage()
    {
        if (captureDamagePending == 0) yield break;
        bool capturer = captureDamagePending == 1;
        captureDamagePending = 0;
        if (market == null || duelHealth.IsOver) yield break;
        int ruleDamage = market.CaptureRuleDamage;
        if (market.Count(capturer, 9) <= 0 && ruleDamage <= 0) { market.Captured(capturer, duelHealth); yield break; }
        bool scaleShot = cameraDirector != null && cameraDirector.HasScaleCamera;
        float previousScale = Time.timeScale;
        if (scaleShot) { Time.timeScale = previousScale * Mathf.Max(1f, captureScaleSpeed); yield return FocusScaleForAction(); }
        market.Captured(capturer, duelHealth);                               // mosquito pumpkin
        if (ruleDamage > 0 && !duelHealth.IsOver)
        {
            duelHealth.ApplyDemoDamage(!capturer, ruleDamage);               // capture rule
            AddRuleLine($"{(capturer ? "도깨비" : "내")} 말이 잡혀 체력 −{ruleDamage}");
        }
        if (scaleShot)
        {
            yield return WaitForScaleImpact();
            Time.timeScale = previousScale;
            if (!duelHealth.IsOver) { cameraDirector.EndScaleFocus(); yield return WaitForCamera(); }
        }
    }
    private GameObject trapMarker, closedMarker;
    private int trapMarkerNode = -1, closedMarkerNode = -1;
    private bool NodeOccupied(int node)
    {
        foreach (var p in playerPieces) if (p && p.CurrentNodeId == node) return true;
        foreach (var p in opponentPieces) if (p && p.CurrentNodeId == node) return true;
        return false;
    }
    private void AddRuleLine(string line) { ruleLine = string.IsNullOrEmpty(ruleLine) ? line : ruleLine + "\n" + line; lastOutcome += " " + line; }
    // Rule notices use the story dialogue (bottom gradient, white text) and continue by themselves.
    private IEnumerator ShowRuleLine()
    {
        if (string.IsNullOrEmpty(ruleLine)) yield break;
        string line = ruleLine; ruleLine = null;
        yield return YutStageDialogue.Say(line, 1.4f, true);
        YutStageDialogue.Hide();
    }
    private void ApplyCursedYut(bool player, int steps)
    {
        int damage = market != null ? market.CursedYutDamage(steps) : 0;
        if (damage <= 0 || duelHealth.IsOver) return;
        duelHealth.ApplyDemoDamage(player, damage);
        string name = YutMarket.YutName(steps);
        AddRuleLine($"'{name}'{YutMarket.SubjectParticle(name)} 나왔습니다. {(player ? "내" : "도깨비")} 체력 −{damage}");
    }
    private void TriggerTrap(YutPieceMovement[] allies, List<YutPieceMovement> group)
    {
        bool player = allies == playerPieces;
        string who = player ? "내 말이 함정칸에 걸렸습니다." : "도깨비 말이 함정칸에 걸렸습니다.";
        switch (market.TrapType)
        {
            case 0:
                duelHealth.ApplyDemoDamage(player, market.TrapDamage);
                AddRuleLine($"{who} 체력 −{market.TrapDamage}");
                break;
            case 1:
                foreach (var piece in group) { int i = System.Array.IndexOf(allies, piece); if (i >= 0) pendingSeals[player ? 0 : 1].Add(i); }
                AddRuleLine($"{who} 다음 차례에 움직일 수 없습니다.");
                break;
            default:
                if (player) AddRuleLine($"{who} 엽전 {market.SeizeCoins()}개 압수");
                else AddRuleLine($"{who} 하지만 빼앗을 엽전이 없습니다.");
                break;
        }
    }
    // Trap (type 1): the caught pieces sit out this side's next turn. Never seals every movable piece.
    private void ApplyTrapSeals(bool player, List<string> notes)
    {
        var pending = pendingSeals[player ? 0 : 1];
        if (pending.Count == 0) return;
        var team = player ? playerPieces : opponentPieces;
        var seals = sealedPieces[player ? 0 : 1];
        foreach (int i in pending)
        {
            if (i < 0 || i >= team.Length || !team[i] || team[i].IsFinished || !YutGroupRules.IsOnBoard(team[i].CurrentNodeId)) continue;
            seals.Add(i);
            if (GroupRepresentatives(team).Count == 0) { seals.Remove(i); break; }
            sealMarkers.Add(SealMarker(team[i]));
            notes.Add($"{(player ? "P" : "E")}{i + 1} trapped.");
        }
        pending.Clear();
    }
    private void RefreshRuleMarkers()
    {
        int trap = market != null ? market.TrapNode : -1, closed = YutRouteRules.ClosedNode;
        if (trap != trapMarkerNode || (trap >= 0 && !trapMarker))
        {
            if (trapMarker) Destroy(trapMarker);
            trapMarker = trap >= 0 ? NodeMarker(trap, "함정", new Color(.9f, .25f, .15f)) : null;
            if (trapMarker) AddTrapOutline(trapMarker.transform, trap);
            trapMarkerNode = trap;
        }
        if (closed != closedMarkerNode || (closed >= 0 && !closedMarker))
        {
            if (closedMarker) Destroy(closedMarker);
            closedMarker = closed >= 0 ? NodeMarker(closed, "폐쇄", new Color(.55f, .55f, .6f)) : null;
            if (closedMarker) AddClosedRoadLine(closedMarker.transform, closed);
            closedMarkerNode = closed;
        }
    }
    // 12/11: a red line drawn over the closed stretch of the shortcut (from the node before to the node
    // after the closed one), child of the "폐쇄" label so it goes with it.
    static readonly System.Collections.Generic.Dictionary<int, (int, int)> ShortcutNeighbours =
        new System.Collections.Generic.Dictionary<int, (int, int)>
        { {21,(5,22)}, {22,(21,25)}, {23,(25,24)}, {24,(23,15)}, {26,(10,27)}, {27,(26,25)}, {28,(25,29)}, {29,(28,20)} };
    private void AddClosedRoadLine(Transform marker, int node)
    {
        var piece = playerPieces != null && playerPieces.Length > 0 ? playerPieces[0] : null;
        if (!piece || !ShortcutNeighbours.TryGetValue(node, out var n)) return;
        float lift = 0f; bool any = false; float minY = 0f;
        foreach (var r in piece.GetComponentsInChildren<Renderer>())
        {
            if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer) || r.gameObject.name.Contains("(runtime)")) continue;
            minY = any ? Mathf.Min(minY, r.bounds.min.y) : r.bounds.min.y; any = true;
        }
        if (any) lift = piece.transform.position.y - minY;
        Vector3 On(int id) => piece.BoardPosition(id) - Vector3.up * (lift - .003f);
        var go = new GameObject("ClosedRoad (runtime)");
        go.transform.SetParent(marker, true);
        var line = go.AddComponent<LineRenderer>();
        line.useWorldSpace = true; line.positionCount = 3;
        line.SetPosition(0, On(n.Item1)); line.SetPosition(1, On(node)); line.SetPosition(2, On(n.Item2));
        float span = Vector3.Distance(On(n.Item1), On(node));
        line.widthMultiplier = Mathf.Max(.003f, span * .12f);
        line.alignment = LineAlignment.TransformZ;
        go.transform.rotation = Quaternion.Euler(90f, 0, 0);   // the strip lies flat on the board
        line.numCapVertices = 4; line.numCornerVertices = 4;
        var shader = Shader.Find("Sprites/Default");
        if (shader) line.sharedMaterial = new Material(shader) { name = "Closed road (runtime)" };
        var red = new Color(.95f, .1f, .08f, .9f);
        line.startColor = red; line.endColor = red;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
    }
    // 12/10: red ring drawn flat on the board around the trap tile (child of the trap label).
    private void AddTrapOutline(Transform marker, int node)
    {
        var piece = playerPieces != null && playerPieces.Length > 0 ? playerPieces[0] : null;
        if (!piece) return;
        Bounds b = new Bounds(piece.transform.position, Vector3.one * .05f); bool any = false;
        foreach (var r in piece.GetComponentsInChildren<Renderer>())
        {
            if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
            if (r.gameObject.name.Contains("(runtime)")) continue;
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        float radius = Mathf.Max(b.extents.x, b.extents.z) * 1.35f;
        float lift = piece.transform.position.y - b.min.y;        // pivot height above the board top
        var center = piece.BoardPosition(node) - Vector3.up * (lift - .002f);
        var go = new GameObject("TrapOutline (runtime)");
        go.transform.SetParent(marker, true);
        go.transform.position = center;
        var line = go.AddComponent<LineRenderer>();
        const int segments = 48;
        line.useWorldSpace = false; line.loop = true; line.positionCount = segments;
        for (int i = 0; i < segments; i++)
        {
            float t = i * Mathf.PI * 2f / segments;
            line.SetPosition(i, new Vector3(Mathf.Cos(t) * radius, Mathf.Sin(t) * radius, 0));
        }
        line.widthMultiplier = Mathf.Max(.002f, radius * .09f);
        line.alignment = LineAlignment.TransformZ;
        go.transform.rotation = Quaternion.Euler(90f, 0, 0);   // ring drawn in local XY, turned to lie flat on the board
        var shader = Shader.Find("Sprites/Default");
        if (shader) line.sharedMaterial = new Material(shader) { name = "Trap outline (runtime)" };
        var red = new Color(1f, .12f, .08f, .95f);
        line.startColor = red; line.endColor = red;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
    }
    // Floating label over a board node (same look as the "봉인" tag).
    private GameObject NodeMarker(int node, string label, Color color)
    {
        var piece = playerPieces != null && playerPieces.Length > 0 ? playerPieces[0] : null;
        if (!piece || !piece.IsReady) return null;
        var go = new GameObject($"RuleMarker {label} (runtime)");
        go.transform.position = piece.BoardPosition(node) + Vector3.up * .04f;
        var text = go.AddComponent<TextMesh>();
        var font = YutFontSettings.ResolveSource();
        if (font) { text.font = font; go.GetComponent<MeshRenderer>().sharedMaterial = font.material; }
        text.text = label; text.anchor = TextAnchor.LowerCenter; text.alignment = TextAlignment.Center;
        text.fontSize = 64; text.characterSize = .012f; text.color = color;
        go.AddComponent<YutBillboard>();
        return go;
    }
    // Bronze cup: after a move with Do, all of the owner's pieces on the board step forward one square
    // (12/10: only the owner's own pieces, the one just moved included).
    // It never finishes a piece and never lands on an enemy (those pieces stay put).
    // 12/11: the moved piece (group) is left out again.
    private IEnumerator CupAdvance(bool player, List<YutPieceMovement> moved)
    {
        var movers = new List<YutPieceMovement>();
        foreach (var team in new[] { player ? playerPieces : opponentPieces })
        {
            var enemies = team == playerPieces ? opponentPieces : playerPieces;
            foreach (var piece in team)
            {
                if (!piece || piece.IsFinished || piece.IsMoving || (moved != null && moved.Contains(piece))) continue;
                int node = piece.CurrentNodeId;
                if (!YutGroupRules.IsOnBoard(node)) continue;
                var path = YutRouteRules.BuildMove(node, 1, false);
                if (path.Count == 0) continue;
                int dest = path[path.Count - 1];
                if (dest == YutRouteRules.Finished) continue;
                bool blocked = false;
                foreach (var e in enemies) if (e && e.CurrentNodeId == dest) blocked = true;
                if (!blocked) movers.Add(piece);
            }
        }
        if (movers.Count == 0) yield break;
        foreach (var piece in movers) piece.TryMoveBySteps(1, false);
        while (CaptureEffectsRunning()) yield return null;
        RefreshStacks();
        lastOutcome += $" Bronze cup: {movers.Count} piece(s) step forward.";
        RefreshUI();
    }
    // Player destinations with the stacked-move multiplier (same rule as StartGroupMove).
    private List<YutMoveOption> PlayerOptions(int pieceIndex, int startNode)
    {
        int mult = StackMultiplier(true);
        int m1 = YutGroupRules.Members(Nodes(playerPieces), pieceIndex).Count;
        if (mult <= 1) return YutMoveOptions.Build(startNode, playerPool.Results);
        return YutMoveOptions.Build(startNode, playerPool.Results,
            (node, s) => Walk(s, m1, mult),
            (node, s) =>
            {
                int extra = 0;
                if (YutGroupRules.IsOnBoard(node)) foreach (var p in playerPieces) if (p && p.CurrentNodeId == node) extra++;
                return Walk(s, m1 + extra, mult);
            });
    }
    private IEnumerator FocusScaleForAction()
    {
        cameraDirector.BeginScaleFocus();
        yield return WaitForCamera();
        yield return new WaitForSeconds(scaleLeadSeconds);
    }
    private IEnumerator WaitForScaleImpact()
    {
        // Existing scenes retain the old 0.85 value; the new minimum extends them as well.
        float until=Time.time+Mathf.Max(scaleHoldSeconds,minimumScaleImpactViewSeconds);
        if(scaleImpactPresenter==null || !scaleImpactPresenter.UsesHealth(duelHealth))
        {
            scaleImpactPresenter=null;
            foreach(var candidate in FindObjectsOfType<SoulFlameAsset.SoulFlameDuelPresenter>())
                if(candidate.UsesHealth(duelHealth)) {scaleImpactPresenter=candidate;break;}
        }
        // Give the health-observing presenter one Update after ResolveLanding.
        yield return null;
        while(Time.time<until || (scaleImpactPresenter!=null && scaleImpactPresenter.IsPresenting))
            yield return null;
    }
    // Preserve an existing UI binding while cards are excluded from the demo.
    public void UseHealingCard()
    { Debug.Log("Cards are disabled in the two-roll demo.", this); }
    // ================= 12/10: opening, turn-order throw, ending =================
    private static string KoreanName(int steps)
    {
        switch (steps) { case 1: return "도"; case 2: return "개"; case 3: return "걸"; case 4: return "윷"; case 5: return "모"; default: return "빽도"; }
    }
    private IEnumerator OpeningSequence()
    {
        SetState(TurnState.Preparing, "Opening...");
        YutScreenFader.Set(1f);
        YutUiVisibility.SetHidden(true);   // 12/10: HUD stays hidden until play starts
        if (draftHud) draftHud.ResetCandles();
        yield return cameraDirector.CutWhileBlack(cameraDirector.ShowDefault);
        yield return YutScreenFader.Fade(0f, introFadeInSeconds);
        StartCoroutine(CharacterHop(1, .02f));
        if (!rulesExplained || explainRulesEveryMatch)
        {
            int hp = duelHealth.PlayerMaxHP, dmg = duelHealth.DamagePerPiece;
            // (camera, line). Esc skips the rest and goes to the board reset.
            var lines = new List<KeyValuePair<System.Action, string>>();
            void Add(System.Action cam, string text) => lines.Add(new KeyValuePair<System.Action, string>(cam, text));
            Add(cameraDirector.ShowDefault, "어서 와. 오늘 밤은 영혼을 걸고 윷 한 판 두자. 규칙부터 알려 줄게.");
            Add(cameraDirector.ShowThrow, "윷가락 네 개를 던져서 평평한 면이 몇 개 위로 오느냐로 결과가 정해져.");
            Add(cameraDirector.ShowThrow, "하나면 도, 둘이면 개, 셋이면 걸, 넷이면 윷. 하나도 없으면 모야. 도는 한 칸, 개 두 칸, 걸 세 칸, 윷 네 칸, 모는 다섯 칸.");
            Add(cameraDirector.ShowThrow, "윷이나 모가 나오면 한 번 더 던져. 단, 한 차례에 던질 수 있는 건 많아야 두 번이야.");
            Add(cameraDirector.ShowThrow, "던진 결과는 촛불에 하나씩 켜져. 다 던진 다음, 원하는 순서대로 골라 쓰면 돼. 쓴 결과는 촛불이 꺼지고.");
            Add(cameraDirector.ShowBoard, "말은 각자 네 개. 모두 판 밖에서 출발해서 한 바퀴 돌아 나가는 게 목표야.");
            Add(cameraDirector.ShowBoard, useDestinationClicks
                ? "네 말을 누르면 갈 수 있는 자리가 빛나. 그 자리를 누르면 옮겨져. 같은 말을 다시 누르면 취소."
                : "쓸 결과와 말을 고른 다음 옮기면 돼.");
            Add(cameraDirector.ShowBoard, "모서리나 한가운데에 선 말은 지름길로 갈 수 있어. 길이 갈리면 갈 수 있는 자리가 둘 다 보일 거야.");
            Add(cameraDirector.ShowBoard, "내 말이 있는 칸에 또 내 말이 들어가면 업혀서 같이 움직여. 한 번에 멀리 가지만, 잡히면 같이 잡혀.");
            Add(cameraDirector.ShowBoard, "상대 말이 있는 칸에 들어가면 그 말을 잡아서 처음 자리로 돌려보내. 이번 차례에 아직 보너스를 안 썼다면 한 번 더 던질 수 있어.");
            Add(cameraDirector.BeginScaleFocus, $"말이 판을 다 돌아 나가면 나간 말 하나당 상대 영혼이 {dmg}씩 깎여. 업혀서 같이 나가면 그만큼 더 크게 깎이지.");
            Add(cameraDirector.BeginScaleFocus, $"다 돈 말은 처음 자리로 돌아와서 다음 내 차례까지 쉬어. 영혼은 각자 {hp}. 저울이 먼저 바닥나는 쪽이 지는 거야.");
            if (market != null)
                Add(cameraDirector.ShowDefault, $"{shopEveryRounds}턴마다 장터가 열려. 물건을 하나 고를 수 있고, 내가 룰을 바꾸자고 제의할 때도 있어.");
            foreach (var line in lines)
            {
                cameraDirector.EndScaleFocus();
                line.Key();
                yield return YutStageDialogue.Say(line.Value, 0f, true);
                if (YutStageDialogue.Skipped) break;
            }
            cameraDirector.EndScaleFocus();
            rulesExplained = true;
        }
        else yield return YutStageDialogue.Say("한 판 더? 좋아. 이번엔 안 봐줘.", 1.6f);

        // Board reset (pieces were already put back by RestartMatch; this shows it).
        cameraDirector.ShowBoard();
        yield return YutStageDialogue.Say("판은 새로 깔았어. 말도 모두 제자리야.", 1.4f);

        if (decideFirstByThrow)
        {
            yield return DecideFirstPlayer();
            if (currentState == TurnState.SetupError) yield break;
        }
        YutStageDialogue.Hide();
        cameraDirector.EndThrowFocus();
        YutUiVisibility.SetHidden(false);
        if (opponentFirst) yield return OpponentTurn();
        else yield return BeginPlayerTurn();
    }
    private IEnumerator DecideFirstPlayer()
    {
        bool tie = false;
        int mine, theirs;
        while (true)
        {
            cameraDirector.EndThrowFocus();
            cameraDirector.ShowDefault();
            yield return YutStageDialogue.Say(tie ? "비겼네. 다시 던지자." :
                "이제 순서를 정하자. 한 번씩 던져서 더 높게 나온 쪽이 먼저 해.");
            yield return OrderThrow(false);
            if (currentState == TurnState.SetupError) yield break;
            mine = orderSteps;
            yield return OrderThrow(true);
            if (currentState == TurnState.SetupError) yield break;
            theirs = orderSteps;
            tie = mine == theirs;
            if (!tie) break;
        }
        opponentFirst = theirs > mine;
        cameraDirector.EndThrowFocus();
        cameraDirector.BeginOpponentReactionFocus();
        yield return WaitForCamera();
        if (opponentFirst)
        {
            if (opponentReaction) opponentReaction.OnGoodRoll();
            StartCoroutine(CharacterHop(1, .025f));
            yield return YutStageDialogue.Say("내가 먼저네. 그럼 시작한다.", 1.4f);
        }
        else yield return YutStageDialogue.Say("너가 선공이네. 먼저 던져.", 1.4f);
        cameraDirector.EndThrowFocus();
    }
    // The player's turn-order throw waits for the real Roll button (see BeginPlayerRoll).
    private bool orderThrowPending, orderThrowRequested;
    private float orderThrowPower = .5f;
    private IEnumerator OrderThrow(bool opponent)
    {
        cameraDirector.PrepareThrowView(throwPresenter.ThrowViewBounds, throwPresenter.PlayerSide);
        cameraDirector.BeginThrowFocus();
        yield return WaitForCamera();
        float power;
        if (opponent)
        {
            SetState(TurnState.Preparing, "Turn order: opponent throws");
            yield return YutStageDialogue.Say("내 차례.", .8f);
            yield return YutStageDialogue.Lower();
            yield return new WaitForSeconds(throwLeadSeconds);
            power = .35f + (float)opponentPowerRandom.NextDouble() * .5f;
        }
        else
        {
            SetState(TurnState.Preparing, "Turn order: your throw");
            yield return YutStageDialogue.Say("자, 네가 먼저 던져 봐.", .9f);
            // 12/10: the line slides away before the throw; only the Roll button shows.
            yield return YutStageDialogue.Lower();
            orderThrowRequested = false;
            orderThrowPending = true;
            showingPlayerPool = true;   // 12/10: the throw hands show on the player's side (also in a rematch)
            YutUiVisibility.ShowAlone(rollButton, true);
            SetState(TurnState.AwaitingRoll, "Turn order: press Roll.");
            while (!orderThrowRequested) yield return null;
            orderThrowPending = false;
            YutUiVisibility.ShowAlone(rollButton, false);
            power = orderThrowPower;
        }
        if (throwMode == ThrowMode.Physics) yield return throwPresenter.PlayPhysicalThrow(opponent, power);
        else yield return throwPresenter.PlayScriptedThrow(YutThrow.RollMask(opponent ? opponentRollRandom : playerRollRandom, flatSideChance), opponent, power);
        if (throwPresenter.LastCompletedMask < 0) { Fail("Turn-order throw failed: " + throwPresenter.LastError); yield break; }
        orderSteps = YutThrow.FromMask(throwPresenter.LastCompletedMask).Steps;
        string name = KoreanName(orderSteps);
        yield return YutStageDialogue.Say(opponent ? $"나는 {name}." : $"너는 {name}.", 1.2f);
        yield return YutStageDialogue.Lower();
        yield return throwPresenter.DissolvePresentation();
        cameraDirector.EndThrowFocus();
    }
    private IEnumerator EndingSequence(bool playerWon)
    {
        // Let the last hit on the scale play out first (same shot as before).
        yield return WaitForCamera();
        yield return WaitForScaleImpact();
        if (currentState == TurnState.GameOver && duelHealth.IsOver) duelHealth.PublishResult();
        cameraDirector.EndScaleFocus();
        cameraDirector.EndThrowFocus();
        // Locked on the opponent until the rematch (throw focus blocks other camera requests).
        cameraDirector.BeginOpponentReactionFocus();
        yield return WaitForCamera();
        YutUiVisibility.SetHidden(true);
        if (opponentReaction) opponentReaction.ShowMatchResult(!playerWon);
        StartCoroutine(playerWon ? CharacterSlump() : CharacterHop(2, .035f));
        if (playerWon)
        {
            yield return YutStageDialogue.Say("…말도 안 돼. 저울이 내 쪽으로 기울다니.");
            yield return YutStageDialogue.Say("약속은 약속이지. 네 영혼은 돌려줄게. 이번만이야.", 0f, false, "한 판 더");
        }
        else
        {
            yield return YutStageDialogue.Say("후후, 저울은 거짓말을 안 하지.");
            yield return YutStageDialogue.Say("네 영혼은 내가 잘 맡아 둘게. 억울하면… 한 판 더 할래?", 0f, false, "한 판 더");
        }
        YutStageDialogue.Hide();
        yield return YutScreenFader.Fade(1f, .8f);
        cameraDirector.EndThrowFocus();
        RestartMatch();
    }
    // Simple code motion on the opponent sprite until real animation exists.
    private Transform motionTarget;
    private Vector3 motionBase;
    private Transform CharacterTransform => opponentReaction == null ? null
        : opponentReaction.CharacterRenderer != null ? opponentReaction.CharacterRenderer.transform : opponentReaction.transform;
    private float CharacterHeight => opponentReaction != null && opponentReaction.CharacterRenderer != null
        ? Mathf.Max(.1f, opponentReaction.CharacterRenderer.bounds.size.y) : 2f;
    private bool BeginCharacterMotion()
    {
        var t = CharacterTransform;
        if (t == null) return false;
        if (motionTarget != t) { RestoreCharacterMotion(); motionTarget = t; motionBase = t.position; }
        else t.position = motionBase;
        return true;
    }
    private void RestoreCharacterMotion()
    {
        if (motionTarget != null) motionTarget.position = motionBase;
        motionTarget = null;
    }
    private IEnumerator CharacterHop(int hops, float heightShare)
    {
        if (!BeginCharacterMotion()) yield break;
        float h = CharacterHeight * heightShare;
        for (int i = 0; i < hops; i++)
            for (float t = 0f; t < .3f; t += Time.deltaTime)
            {
                if (motionTarget == null) yield break;
                motionTarget.position = motionBase + Vector3.up * (Mathf.Sin(Mathf.PI * t / .3f) * h);
                yield return null;
            }
        if (motionTarget != null) motionTarget.position = motionBase;
    }
    private IEnumerator CharacterSlump()
    {
        if (!BeginCharacterMotion()) yield break;
        float sink = CharacterHeight * .03f, shake = CharacterHeight * .012f;
        Vector3 right = cameraBrain != null ? cameraBrain.transform.right : Vector3.right;
        for (float t = 0f; t < .6f; t += Time.deltaTime)
        {
            if (motionTarget == null) yield break;
            motionTarget.position = motionBase + Vector3.down * (sink * Mathf.SmoothStep(0f, 1f, t / .6f));
            yield return null;
        }
        // Slow head shake while slumped; stays down until the rematch resets it.
        for (float t = 0f; t < 1.2f; t += Time.deltaTime)
        {
            if (motionTarget == null) yield break;
            motionTarget.position = motionBase + Vector3.down * sink + right * (Mathf.Sin(t * 12f) * shake * (1f - t / 1.2f));
            yield return null;
        }
        if (motionTarget != null) motionTarget.position = motionBase + Vector3.down * sink;
    }

    private IEnumerator WaitForCamera()
    {
        yield return null;
        while (cameraBrain.IsBlending) yield return null;
    }
    private bool demoBusy;
    public bool TryDemoScale(bool targetPlayer, bool victory, int damage = 20)
    {
        if (demoBusy || !CanInspectPlayerView || duelHealth==null || duelHealth.IsOver
            || cameraDirector==null || !cameraDirector.HasScaleCamera || cameraDirector.IsBlending)
            return false;
        demoBusy=true;
        StopAllCoroutines();
        StartCoroutine(PlayDemoScale(targetPlayer,victory,Mathf.Max(1,damage)));
        return true;
    }
    private IEnumerator PlayDemoScale(bool targetPlayer,bool victory,int damage)
    {
        TurnState previousState=currentState;
        string previousMessage=turnText!=null?turnText.text:"";
        var previousView=CameraDirector.PlayerView.Board;
        foreach(CameraDirector.PlayerView view in System.Enum.GetValues(typeof(CameraDirector.PlayerView)))
            if(cameraDirector.IsSelectedPlayerView(view))previousView=view;
        SetState(TurnState.Preparing,"Demo: scale presentation");
        yield return FocusScaleForAction();
        // Move the camera BEFORE changing HP, so the beginning of the effect is visible.
        int amount=victory ? duelHealth.OpponentHP : damage;
        duelHealth.ApplyDemoDamage(victory?false:targetPlayer,amount);
        yield return WaitForScaleImpact();
        if(duelHealth.IsOver)
        {
            CheckDuelVictory();
            demoBusy=false;
            yield break;
        }
        cameraDirector.EndScaleFocus();
        SetState(previousState,previousMessage);
        cameraDirector.TryChoosePlayerView(previousView);
        demoBusy=false;
    }
    public bool TryDemoReset()
    {
        if(demoBusy || !ready || !isActiveAndEnabled
            || !(CanInspectPlayerView || currentState==TurnState.GameOver))return false;
        RestartMatch();return true;
    }
    public void RestartMatch()
    {
        if (!ready || !isActiveAndEnabled) return;
        if (cameraDirector != null) cameraDirector.EndThrowFocus();
        StopAllCoroutines();
        demoBusy=false;
        turnNumber=0;
        opponentFirst=false;
        skipOpponentForRouteTests = false;
        float black = YutScreenFader.Alpha;
        ResetAllPieces();
        if (playIntro) { StartCoroutine(OpeningSequence()); return; }
        // Coming back from the ending's fade-out without an intro: clear the black.
        if (black > 0f) { YutScreenFader.Set(black); StartCoroutine(YutScreenFader.Fade(0f, introFadeInSeconds)); }
        StartCoroutine(BeginPlayerTurn());
    }
    private void ResetAllPieces()
    {
        // 12/10: undo anything an interrupted opening / shop move / ending left on screen.
        YutStageDialogue.Hide();
        YutScreenFader.Clear();
        YutUiVisibility.SetHidden(false);
        YutUiVisibility.ShowAlone(rollButton, false);
        if (cameraDirector != null) cameraDirector.CancelTransitions();
        RestoreCharacterMotion();
        ClearSeals();
        opponentFirst=false;
        orderThrowPending=orderThrowRequested=false;
        market?.Reset();
        Time.timeScale = 1f; captureDamagePending = 0;
        YutRouteRules.ClosedNode = -1;
        pendingSeals[0].Clear(); pendingSeals[1].Clear();
        ruleLine = null;
        RefreshRuleMarkers();
        if(soulResultUI) soulResultUI.ClearAll();
        if (cameraDirector != null) cameraDirector.EndScaleFocus();
        if (duelHealth != null) duelHealth.ResetMatch();
        if (throwPresenter != null) throwPresenter.ResetPresentation();
        if (opponentReaction != null) opponentReaction.ResetReaction();
        selectedIndex = -1;
        selectedResultId = -1;
        lastOutcome = "";
        latestRoll = "None";
        lastUsedResult = "None";
        playerPool.Clear();
        opponentPool.Clear();
        testPlayerRolls.Clear();
        testOpponentRolls.Clear();
        foreach (var piece in playerPieces) piece.ResetPiece();
        foreach (var piece in opponentPieces) piece.ResetPiece();
        RefreshStacks();
    }
    private void RefreshStacks()
    {
        foreach(var team in new[]{playerPieces,opponentPieces})
        {
            var groups=new Dictionary<int,List<YutPieceMovement>>();
            foreach(var piece in team)
            {
                // Captured members remain visually hidden until their own waiting-point respawn.
                if(piece.IsMoving)continue;
                var countLabel=piece.GetComponent<YutStackCountLabel>();
                if(countLabel==null)countLabel=piece.gameObject.AddComponent<YutStackCountLabel>();
                countLabel.SetOpponent(team==opponentPieces);
                piece.SetStackLevel(0);
                int node=piece.CurrentNodeId;
                if(!YutGroupRules.IsOnBoard(node)){piece.SetStackPresentation(true,1);continue;}
                if(!groups.ContainsKey(node))groups[node]=new List<YutPieceMovement>();
                groups[node].Add(piece);
            }
            foreach(var group in groups.Values)
                for(int i=0;i<group.Count;i++)group[i].SetStackPresentation(i==0,group.Count);
        }
    }
    private static int[] Nodes(YutPieceMovement[] team)
    {
        var nodes = new int[team.Length];
        for (int i = 0; i < team.Length; i++) nodes[i] = team[i].CurrentNodeId;
        return nodes;
    }
    private static bool AnyMoving(List<YutPieceMovement> group)
    {
        foreach (var piece in group) if (piece.IsMoving) return true;
        return false;
    }
    private List<int> GroupRepresentatives(YutPieceMovement[] team)
    {
        var result = new List<int>();
        var seen = new HashSet<int>();
        for (int i = 0; i < team.Length; i++)
        {
            int node = team[i].CurrentNodeId;
            if (!PieceAvailable(team, i)) continue;
            if (node == YutRouteRules.Waiting || seen.Add(node)) result.Add(i);
        }
        return result;
    }
    private string Score() => duelHealth == null ? "HP unavailable" : duelHealth.Summary;

    private void SetState(TurnState state, string message)
    {
        currentState = state;
        if(state==TurnState.PlayerInput) selectionPrompt=message;
        if (opponentReaction != null) opponentReaction.SetThinking(state == TurnState.OpponentThinking);
        if (turnText != null) turnText.text = message;
        RefreshUI();
    }
    private void RefreshUI()
    {
        if (healingCardButton != null) healingCardButton.interactable = false;
        if (healingCardText != null) healingCardText.text = "Cards disabled";

        bool input = ready && currentState == TurnState.PlayerInput && playerPool.CanMove;
        if (rollButton != null) rollButton.interactable = CanThrowFromCurrentView;
        var selected = playerPool.Find(selectedResultId);
        if (confirmMoveButton != null) confirmMoveButton.interactable = !useDestinationClicks && input && selectedIndex >= 0
            && selected != null && PieceAvailable(playerPieces, selectedIndex);
        if (moveButtons != null)
            for (int i = 0; i < moveButtons.Length; i++)
            {
                if (moveButtons[i] != null) moveButtons[i].interactable = !useDestinationClicks && input && playerPool.Count(i + 1) > 0;
                if (i < resultLabels.Length && resultLabels[i] != null)
                    resultLabels[i].text = (selected != null && selected.Steps == i + 1 ? "* " : "")
                        + YutThrow.Name(i + 1) + " x" + playerPool.Count(i + 1);
            }
        if (pieceButtons != null)
            for (int i = 0; i < pieceButtons.Length; i++)
                if (pieceButtons[i] != null) pieceButtons[i].interactable = !useDestinationClicks && input && i < playerPieces.Length
                    && PieceAvailable(playerPieces, i);
        bool route = !useDestinationClicks && ready && currentState == TurnState.ChoosingRoute;
        if (outerRouteButton != null) outerRouteButton.interactable = route;
        if (shortcutRouteButton != null) shortcutRouteButton.interactable = route;
        if (resultText != null)
        {
            YutTurnPool pool = showingPlayerPool ? playerPool : opponentPool;
            var text = new StringBuilder("Last roll: " + latestRoll + "\n");
            text.Append(showingPlayerPool ? "Player" : "Opponent");
            text.Append(" | Throws: ").Append(pool.RollsTaken).Append(" / ").Append(pool.RollLimit);
            text.Append(" | Ready: ").Append(pool.PendingRolls);
            text.Append("\nBonus: ").Append(pool.BonusAwarded ? "already awarded" : "Yut / Mo / Capture required");
            text.Append("\nSaved: ");
            bool any = false;
            for (int steps = 1; steps <= 5; steps++)
            {
                int count = pool.Count(steps);
                if (count == 0) continue;
                if (any) text.Append(" / ");
                text.Append(YutThrow.Name(steps)).Append(" x").Append(count);
                any = true;
            }
            if (!any) text.Append("None");
            text.Append("\nLast used: ").Append(lastUsedResult);
            if (duelHealth != null)
            {
                text.Append("\nResting until next own turn:");
                bool resting = false;
                for (int i = 0; i < 4; i++)
                    if (duelHealth.IsResting(showingPlayerPool, i)) { text.Append(" P").Append(i + 1); resting = true; }
                if (!resting) text.Append(" None");
            }
            if (skipOpponentForRouteTests || testPlayerRolls.Count > 0 || testOpponentRolls.Count > 0) text.Append("\n[TEST MODE]");
            resultText.text = text.ToString();
        }
        SyncSoulResultUI();
        RefreshDestinations();
        if (boardPointer != null) boardPointer.RefreshVisuals();
    }
    private void RefreshDestinations()
    {
        shownMoves.Clear();
        if (destinationPicker == null) return;
        destinationPicker.Clear();
        if (!useDestinationClicks || !CanSelect() || selectedIndex < 0 || !PieceAvailable(playerPieces, selectedIndex)) return;
        int pieceIndex = selectedIndex;
        int startNode = playerPieces[pieceIndex].CurrentNodeId;
        shownMoves.AddRange(PlayerOptions(pieceIndex,startNode));
        destinationPicker.ShowMoves(playerPieces[pieceIndex], shownMoves,
            option => CommitDestination(pieceIndex,startNode,option));
    }
    private void CommitDestination(int pieceIndex, int startNode, YutMoveOption chosen)
    {
        if (!useDestinationClicks || !CanSelect() || pieceIndex != selectedIndex || chosen == null
            || !PieceAvailable(playerPieces, pieceIndex) || playerPieces[pieceIndex].CurrentNodeId != startNode) return;
        // Rebuild from the live pool. Old markers cannot spend an already-used result.
        foreach (var option in PlayerOptions(pieceIndex,startNode))
            if (YutMoveOptions.Matches(option,chosen))
            {
                selectedResultId=option.Legs[0].ResultId;
                SetState(TurnState.PlayerMoving,option.Describe());
                StartCoroutine(PlayPlayerPlan(pieceIndex,option));
                return;
            }
    }
    private void Fail(string reason)
    {
        if (cameraDirector != null) cameraDirector.EndThrowFocus();
        if (throwPresenter != null) throwPresenter.ResetPresentation();
        SetState(TurnState.SetupError, "Setup error: " + reason + " (see Console)");
        Debug.LogError("YutTurnManager: " + reason, this);
    }
    private void OnDestroy() { market?.Dispose(); }

    private void OnDisable()
    {
        Time.timeScale = 1f;
        market?.Reset();
        // Scene teardown may already have destroyed pieces and board transforms.
        // Do not restart gameplay, reset HP/pieces, or refresh board UI here.
        StopAllCoroutines();
        currentState = TurnState.Preparing;
        demoBusy=false;
        selectedIndex = selectedResultId = -1;
        playerPool.Clear();
        opponentPool.Clear();
        testPlayerRolls.Clear();
        testOpponentRolls.Clear();
        shownMoves.Clear();
        if (cameraDirector != null)
        {
            cameraDirector.EndThrowFocus();
            cameraDirector.EndScaleFocus();
        }
        if(soulResultUI) soulResultUI.ClearAll();
        if(soulUIInitialized && resultText) resultText.enabled=legacyResultWasEnabled;
    }

#if UNITY_EDITOR
    [ContextMenu("Tests/Market/Preview first shop (resets match)")]
    private void PreviewFirstShop()
    {
        if(market == null || !PrepareTest(false))return;
        market.SetCompletedRoundsForPreview(shopEveryRounds-1);
        StartCoroutine(BeginPlayerTurn());
    }
    [ContextMenu("Tests/Market/Preview offer (resets match)")]
    private void PreviewFirstOffer()
    {
        if(market == null || !PrepareTest(false))return;
        market.SetCompletedRoundsForPreview(3);
        StartCoroutine(PreviewOfferRoutine());
    }
    private IEnumerator PreviewOfferRoutine()
    {
        SetState(TurnState.Preparing,"Preview offer");
        yield return market.BeginRound(duelHealth,cameraDirector,5,10,1f,NodeOccupied);
        RefreshRuleMarkers();
        duelHealth.BeginTurn(true);playerPool.BeginTurn();
        yield return PreparePlayerPhase();
    }
    private bool PrepareTest(bool skipOpponent, params int[] forcedRolls)
    {
        if (!Application.isPlaying || !ready || !isActiveAndEnabled)
        { Debug.LogWarning("Enter Play mode with all fields assigned first.", this); return false; }
        if (cameraDirector != null) cameraDirector.EndThrowFocus();
        StopAllCoroutines();
        ResetAllPieces();
        skipOpponentForRouteTests = skipOpponent;
        foreach (int steps in forcedRolls) testPlayerRolls.Enqueue(steps);
        return true;
    }
    [ContextMenu("Tests/Combo/1 Mo Then Geol")]
    private void ComboMoGeol()
    { if(PrepareTest(true,5,3)) StartCoroutine(BeginPlayerTurn()); }
    [ContextMenu("Tests/Combo/2 Capture On Both Landings")]
    private void ComboCapture()
    {
        if(!PrepareTest(true,5,3)) return;
        opponentPieces[0].PlaceForTesting(5); opponentPieces[1].PlaceForTesting(8);
        RefreshStacks(); StartCoroutine(BeginPlayerTurn());
    }
    [ContextMenu("Tests/Combo/3 Join Ally Then Continue")]
    private void ComboStack()
    {
        if(!PrepareTest(true,5,3)) return;
        playerPieces[1].PlaceForTesting(5);
        RefreshStacks(); StartCoroutine(BeginPlayerTurn());
    }
    [ContextMenu("Tests/Combo/4 Stack Then Finish")]
    private void ComboFinish()
    {
        if(!PrepareTest(true,5,3)) return;
        playerPieces[0].PlaceForTesting(15); playerPieces[1].PlaceForTesting(20);
        RefreshStacks(); StartCoroutine(BeginPlayerTurn());
    }
    [ContextMenu("Tests/Combo/5 Double Yut")]
    private void ComboDouble()
    { if(PrepareTest(true,4,4)) StartCoroutine(BeginPlayerTurn()); }
    [ContextMenu("Tests/All Results/1 Four Destinations")]
    private void AllResultsFour()
    {
        if (!PrepareTest(true, 4, 2)) return;
        playerPieces[0].PlaceForTesting(5);
        StartCoroutine(BeginPlayerTurn());
    }
    [ContextMenu("Tests/All Results/2 Capture Targets")]
    private void AllResultsCapture()
    {
        if (!PrepareTest(true, 4, 2)) return;
        playerPieces[0].PlaceForTesting(5);
        opponentPieces[0].PlaceForTesting(7); opponentPieces[1].PlaceForTesting(7);
        opponentPieces[2].PlaceForTesting(23); opponentPieces[3].PlaceForTesting(12);
        RefreshStacks(); StartCoroutine(BeginPlayerTurn());
    }
    [ContextMenu("Tests/All Results/3 Same Finish Uses Do")]
    private void AllResultsFinish()
    {
        if (!PrepareTest(true, 4, 1)) return;
        playerPieces[0].PlaceForTesting(20);
        StartCoroutine(BeginPlayerTurn());
    }
    [ContextMenu("Tests/All Results/4 Double Yut")]
    private void AllResultsDouble()
    {
        if (!PrepareTest(true, 4, 4)) return;
        StartCoroutine(BeginPlayerTurn());
    }
    [ContextMenu("Tests/Pointer/1 Friendly Occupied Destination")]
    private void PointerFriendly()
    {
        if (!PrepareTest(true, 2)) return;
        playerPieces[0].PlaceForTesting(3); playerPieces[1].PlaceForTesting(5);
        RefreshStacks(); StartCoroutine(BeginPlayerTurn());
    }
    [ContextMenu("Tests/Pointer/2 Enemy Occupied Destination")]
    private void PointerEnemy()
    {
        if (!PrepareTest(true, 2, 1)) return;
        playerPieces[0].PlaceForTesting(3); opponentPieces[0].PlaceForTesting(5);
        RefreshStacks(); StartCoroutine(BeginPlayerTurn());
    }
    [ContextMenu("Tests/Pointer/3 Stacked Selection")]
    private void PointerStacked()
    {
        if (!PrepareTest(true, 3)) return;
        playerPieces[0].PlaceForTesting(5); playerPieces[1].PlaceForTesting(5);
        RefreshStacks(); StartCoroutine(BeginPlayerTurn());
    }
    [ContextMenu("Tests/Destination/1 Node 5 Geol")]
    private void DestinationFive()
    {
        if (!PrepareTest(true, 3)) return;
        playerPieces[0].PlaceForTesting(5);
        StartCoroutine(BeginPlayerTurn());
    }
    [ContextMenu("Tests/Destination/2 Node 10 Geol")]
    private void DestinationTen()
    {
        if (!PrepareTest(true, 3)) return;
        playerPieces[0].PlaceForTesting(10);
        StartCoroutine(BeginPlayerTurn());
    }
    [ContextMenu("Tests/Destination/3 Finish From 20")]
    private void DestinationFinish()
    {
        if (!PrepareTest(true, 1)) return;
        playerPieces[0].PlaceForTesting(20);
        StartCoroutine(BeginPlayerTurn());
    }
    [ContextMenu("Tests/Visual Do")]
    private void VisualDo() { if (PrepareTest(true, 1)) StartCoroutine(BeginPlayerTurn()); }
    [ContextMenu("Tests/Visual Gae")]
    private void VisualGae() { if (PrepareTest(true, 2)) StartCoroutine(BeginPlayerTurn()); }
    [ContextMenu("Tests/Visual Geol")]
    private void VisualGeol() { if (PrepareTest(true, 3)) StartCoroutine(BeginPlayerTurn()); }
    [ContextMenu("Tests/Visual Yut")]
    private void VisualYut() { if (PrepareTest(true, 4, 1)) StartCoroutine(BeginPlayerTurn()); }
    [ContextMenu("Tests/Visual Mo")]
    private void VisualMo() { if (PrepareTest(true, 5, 1)) StartCoroutine(BeginPlayerTurn()); }
    [ContextMenu("Tests/Load Yut Then Gae")]
    private void LoadYutThenGae()
    {
        if (!PrepareTest(true, 4, 2)) return;
        StartCoroutine(BeginPlayerTurn());
    }
    [ContextMenu("Tests/Load Double Yut")]
    private void LoadDoubleYut()
    {
        if (!PrepareTest(true, 4, 4)) return;
        StartCoroutine(BeginPlayerTurn());
    }
    [ContextMenu("Tests/Load Capture With Saved Result")]
    private void LoadCaptureWithSavedResult()
    {
        if (!PrepareTest(true, 4, 2)) return;
        playerPieces[0].PlaceForTesting(3);
        opponentPieces[0].PlaceForTesting(5);
        opponentPieces[1].PlaceForTesting(5);
        RefreshStacks();
        StartCoroutine(BeginPlayerTurn());
    }
    [ContextMenu("Tests/Load Yut Capture No Double Bonus")]
    private void LoadYutCapture()
    {
        if (!PrepareTest(true, 4, 1)) return;
        playerPieces[0].PlaceForTesting(1);
        opponentPieces[0].PlaceForTesting(5);
        RefreshStacks();
        StartCoroutine(BeginPlayerTurn());
    }
    [ContextMenu("Tests/Load Stack Test")]
    private void LoadStackTest()
    {
        if (!PrepareTest(true, 2)) return;
        playerPieces[0].PlaceForTesting(3);
        playerPieces[1].PlaceForTesting(5);
        RefreshStacks();
        StartCoroutine(BeginPlayerTurn());
    }
    [ContextMenu("Tests/Load Capture Test")]
    private void LoadCaptureTest()
    {
        if (!PrepareTest(false, 2, 1)) return;
        playerPieces[0].PlaceForTesting(3);
        opponentPieces[0].PlaceForTesting(5);
        opponentPieces[1].PlaceForTesting(5);
        RefreshStacks();
        StartCoroutine(BeginPlayerTurn());
    }
    [ContextMenu("Tests/Load Finish Test")]
    private void LoadFinishTest() { HealthStackDamage(); }
    [ContextMenu("Tests/Load Win With Unused Result")]
    private void LoadWinWithUnusedResult() { HealthPlayerWin(); }

    [ContextMenu("Tests/Turn Limit/1 Double Yut")]
    private void LimitDoubleYut()
    { if (PrepareTest(true, 4, 4)) StartCoroutine(BeginPlayerTurn()); }
    [ContextMenu("Tests/Turn Limit/2 Capture Then Mo")]
    private void LimitCaptureThenMo()
    {
        if (!PrepareTest(true, 2, 5)) return;
        playerPieces[0].PlaceForTesting(3);
        opponentPieces[0].PlaceForTesting(5);
        opponentPieces[1].PlaceForTesting(5);
        RefreshStacks(); StartCoroutine(BeginPlayerTurn());
    }
    [ContextMenu("Tests/Turn Limit/3 Capture After Two Rolls")]
    private void LimitCaptureAfterTwoRolls()
    {
        if (!PrepareTest(true, 4, 2)) return;
        playerPieces[0].PlaceForTesting(3);
        opponentPieces[0].PlaceForTesting(5);
        RefreshStacks(); StartCoroutine(BeginPlayerTurn());
    }
    [ContextMenu("Tests/Turn Limit/4 Opponent Yut Then Mo")]
    private void LimitOpponent()
    {
        if (!PrepareTest(false)) return;
        testOpponentRolls.Enqueue(4); testOpponentRolls.Enqueue(5);
        StartCoroutine(OpponentTurn());
    }
    [ContextMenu("Tests/Health/1 Single Finish")]
    private void HealthSingleFinish()
    {
        if (!PrepareTest(true, 4, 1)) return;
        playerPieces[0].PlaceForTesting(20);
        StartCoroutine(BeginPlayerTurn());
    }
    [ContextMenu("Tests/Health/2 Stack Damage")]
    private void HealthStackDamage()
    {
        if (!PrepareTest(true, 4, 1)) return;
        playerPieces[0].PlaceForTesting(20); playerPieces[1].PlaceForTesting(20);
        RefreshStacks(); StartCoroutine(BeginPlayerTurn());
    }
    [ContextMenu("Tests/Health/3 Player Win")]
    private void HealthPlayerWin()
    {
        if (!PrepareTest(true, 4, 1)) return;
        duelHealth.SetHealthForTesting(duelHealth.PlayerHP, 1);
        playerPieces[0].PlaceForTesting(20);
        StartCoroutine(BeginPlayerTurn());
    }
    [ContextMenu("Tests/Health/4 Opponent Win")]
    private void HealthOpponentWin()
    {
        if (!PrepareTest(false)) return;
        duelHealth.SetHealthForTesting(1, duelHealth.OpponentHP);
        foreach (var piece in opponentPieces) piece.PlaceForTesting(20);
        testOpponentRolls.Enqueue(1);
        RefreshStacks(); StartCoroutine(OpponentTurn());
    }
    [ContextMenu("Tests/Health/5 All Pieces Resting")]
    private void HealthAllResting()
    {
        if (!PrepareTest(false, 4, 1)) return;
        foreach (var piece in playerPieces) piece.PlaceForTesting(20);
        testOpponentRolls.Enqueue(1);
        RefreshStacks(); StartCoroutine(BeginPlayerTurn());
    }
#endif
}
