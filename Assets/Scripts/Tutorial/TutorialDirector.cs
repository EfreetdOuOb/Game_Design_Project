using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static TutorialSpotlight;

/// <summary>
/// 高亮教學的流程（工作單 07 第 3、4 段）：地圖第 1～7 層走固定路線，三場教學戰固定敵人、固定技能擺法、
/// 照指定路線畫，中間帶寶箱、商店、必經事件和休息。每一步只寫目標、文字和做完的條件。
/// 隨時可以跳過；重新開始、回標題都會整個收掉。
/// </summary>
public class TutorialDirector : MonoBehaviour
{
    public static TutorialDirector Instance { get; private set; }
    /// <summary>標題選了「開始教學」，遊戲場景一準備好就開始</summary>
    public static bool PendingStart { get; set; }
    public static bool IsRunning => Instance != null || PendingStart;

    private const string Sharpen = "磨刃";
    private const string DoubleHit = "雙擊";
    private const string Overflow = "餘勁";
    private const string Finisher = "收招";
    // 石碑送的技能；中途跳過教學也拿得到
    private const string Block = "格擋";
    private const int TutorialCorner = 1;
    private const string SkipButtonPath = "Ui/SkipTutorialButton";

    // 點位：1 左上、2 右上、3 左下、4 右下、5 左、6 右、7 下、8 上、9 中心
    // 技能槽順序：左(5)、右(6)、下(7)、上(8)、角落
    private static readonly string[] LayoutOne = { Sharpen, Overflow, string.Empty, DoubleHit };
    private static readonly string[] LayoutTwo = { Sharpen, Finisher, Overflow, DoubleHit };

    private static readonly int[] RouteFirst = { 1, 8, 2 };
    private static readonly int[] RouteCenter = { 1, 9, 2, 6, 4 };
    private static readonly int[] RouteAll = { 4, 6, 2, 8, 1, 5, 3 };

    private static readonly int[] RouteOrder = { 5, 8, 6 };
    private static readonly int[] RouteCross = { 5, 7, 3, 6 };

    private const float SkipRewardHeight = 140f;

    private static readonly int[] RouteLight = { 4, 7 };
    private static readonly int[] RoutePoise = { 2, 6, 4, 7, 3 };
    private static readonly int[] RouteBlock = { 2, 9, 4, 7, 3 };

    private TutorialSpotlight spotlight;
    private GameObject skipButton;
    private RectTransform skipRect;
    private Vector2 skipHome;
    private SkillRewardPanelUI rewardPanel;
    private ui_thread board;
    private CombatActor player;
    private CombatActor enemy;
    // 場上全部的敵人（戰鬥二有兩隻）
    private readonly List<CombatActor> enemies = new List<CombatActor>();
    private GestureCombatActionHandler handler;
    private LightPoint lightPoint;
    private GestureActionRouter router;
    private GameFlowController flow;
    private MapController map;
    private NodeContentManager content;
    private RestNodePanelUI rest;
    private bool released;
    private bool clicked;
    private bool restChosen;

    /// <summary>固定路線；地圖產生時讀它</summary>
    public TutorialRoute Route { get; private set; }
    /// <summary>打贏後指定要選的技能</summary>
    public SkillDefinition ForcedReward { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        PendingStart = false;
    }

    /// <summary>用教學模式開新的一局。現在不能開回傳 false。</summary>
    public static bool Begin()
    {
        PendingStart = false;
        GameFlowController flow = GameFlowController.Instance;
        if (flow == null || BattleTestSession.BlockedReason() != null)
        {
            Debug.LogWarning("[教學] 現在不能開始：" + BattleTestSession.BlockedReason());
            return false;
        }

        Instance?.End();
        InterferenceHint.ForgetAll();
        FirstTimeHint.ForgetAll();
        // 先掛上：重開一局時地圖照路線產生，也不會跳出圖片教學
        Instance = new GameObject("TutorialDirector").AddComponent<TutorialDirector>();
        Instance.Route = new TutorialRoute();
        flow.RestartRun();
        Instance.StartTutorial();
        return true;
    }

    private void StartTutorial()
    {
        flow = GameFlowController.Instance;
        flow.RunRestarting += End;

        PlayerSkillPool.Instance.ReplaceForTest(new[] { Skill(Sharpen), Skill(DoubleHit), Skill(Overflow) });
        // 收招要讓玩家自己從備用拖上場，拖過之前新技能不自動上場
        PlayerSkillPool.Instance.AutoFill = false;
        router = FindAnyObjectByType<GestureActionRouter>(FindObjectsInactive.Include);
        handler = FindAnyObjectByType<GestureCombatActionHandler>(FindObjectsInactive.Include);
        player = handler.self;
        lightPoint = handler.Light;
        map = FindAnyObjectByType<MapController>(FindObjectsInactive.Include);
        content = FindAnyObjectByType<NodeContentManager>(FindObjectsInactive.Include);
        rest = FindAnyObjectByType<RestNodePanelUI>(FindObjectsInactive.Include);

        board = FindAnyObjectByType<ui_thread>(FindObjectsInactive.Include);
        board.GuidedStrokeReleased += HandleReleased;
        board.GuidedStrokeRejected += HandleRejected;

        spotlight = TutorialSpotlight.Create();
        spotlight.Hide();

        GameObject prefab = Resources.Load<GameObject>(SkipButtonPath);
        if (prefab != null)
        {
            skipButton = Instantiate(prefab);
            Button button = skipButton.GetComponentInChildren<Button>();
            button.onClick.AddListener(AskSkip);
            skipRect = (RectTransform)button.transform;
            skipHome = skipRect.anchoredPosition;
            rewardPanel = FindAnyObjectByType<SkillRewardPanelUI>(FindObjectsInactive.Include);
        }
        else
        {
            Debug.LogWarning("[教學] 找不到 Resources/" + SkipButtonPath);
        }

        StartCoroutine(Run());
    }

    private IEnumerator Run()
    {
        yield return FirstMapStep();
        yield return BattleOne();
        yield return BattleTwo();
        yield return TreasureStep();
        yield return ShopStep();
        yield return EventStep();
        yield return BattleThree();
        yield return RestStep();
        yield return LastMapStep();
        End();
    }

    // ---- 地圖 ----

    private IEnumerator FirstMapStep()
    {
        yield return WaitForMap();
        spotlight.Show(new[] { Target.Circle(map.NodeRect(0, Route.NodeAt(0)), 22f) }, $"點擊{Key("亮起來")}的地方出發。", Side.Right);
        while (map.CurrentLayer < 0)
            yield return null;

        spotlight.Hide();
    }

    private IEnumerator LastMapStep()
    {
        yield return WaitForMap();
        map.OpenMap();   // 捲到現在的位置
        yield return ClickStep(Array.Empty<Target>(), $"接下來，技能的位置\n{Key("每回合都會更換")}。", Side.Right);
        yield return ClickStep(NamedButton("SkillListBtn"), $"將游標{Key("移到圖示上")}，\n即可查看說明。", Side.Right);
        yield return ClickStep(NamedButton("SettingsBtn"), $"規則可在設定裡的\n{Key("教學手冊")}查詢。", Side.Below);
        yield return ClickStep(map.SelectableNodeRects().Select(rect => Target.Circle(rect, 22f)),
            $"教學結束，接下來請{Key("自行選路")}。", Side.Left);
    }

    private IEnumerator WaitForMap()
    {
        yield return null;
        while (flow.CurrentPhase != GamePhase.Map || !map.IsMapShown || (map.CurrentLayer >= 0 && !map.IsCurrentNodeCompleted))
            yield return null;

        // 版面和捲動位置更新完
        yield return null;
    }

    // ---- 戰鬥 ----

    // 走進這一層的戰鬥：擺好技能、鎖住敵人和玩家的血量下限
    private IEnumerator EnterBattle(int layer, Func<string[]> layout)
    {
        while (flow.CurrentPhase != GamePhase.Battle || map.CurrentLayer != layer)
            yield return null;

        spotlight.Block();
        router.SetFixedLayout(layout());
        CombatTargetQuery.CollectAliveEnemies(enemies);
        handler.EnsureTarget();
        enemy = handler.CurrentTarget;
        foreach (CombatActor actor in enemies)
            actor.HpFloor = 1;
        player.HpFloor = 1;
    }

    // 之後恢復正常：技能隨機擺放、敵人打得死
    private void FreePlay()
    {
        router.SetFixedLayout(null);
        GesturePointRegistry.Instance.PinSkillCorner(0);
        lightPoint.Suppressed = false;
        ReleaseEnemies();
        spotlight.Hide();
    }

    private void ReleaseEnemies()
    {
        foreach (CombatActor actor in enemies)
        {
            if (actor != null)
                actor.HpFloor = 0;
        }
    }

    // 打完、選完獎勵回到地圖，回滿血
    private IEnumerator FinishBattle()
    {
        yield return WaitForMap();
        player.Heal(player.maxHp);
        player.HpFloor = 0;
    }

    private IEnumerator BattleOne()
    {
        // 還沒教到光點，先不出現
        lightPoint.Suppressed = true;
        ForcedReward = Skill(Finisher);
        yield return EnterBattle(0, () => LayoutOne);

        BattleSpeed.HoldForTutorial(true);   // 第一筆原速，看清楚出招
        yield return DrawStep(RouteFirst, $"按住亮起的點，沿虛線拖曳，\n{Key("放開")}即可出招。");

        yield return WaitForTurn();
        BattleSpeed.HoldForTutorial(false);
        yield return ClickStep(PointTargets(RouteFirst),
            $"{Key("攻擊點")}攻擊敵人 1 下，\n{Key("技能點")}發動技能效果。", Side.Right);
        yield return ClickStep(AllPoints(), $"每個點只能連{Key("1 次")}，\n線不能交叉，也不能跳過點。", Side.Right);
        yield return ClickStep(new[] { Target.Box(EnemyHud().IntentRect) },
            $"這是敵人的{Key("意圖")}：\n本回合將造成{Key("8 點傷害")}。", Side.Below);
        PlayerHealthRing ring = PlayerHealthRing.Instance;
        yield return ClickStep(new[] { Target.Box((RectTransform)ring.transform) },
            $"防禦點提供{Key("護盾")}抵擋傷害，\n本回合結束時消失。", Side.Right);
        yield return DrawStep(RouteCenter, $"過{Key("中心")}後，\n攻擊點改為{Key("防禦點")}。");

        yield return WaitForTurn();
        yield return ClickStep(AllPoints(), $"將線拉出後碰回{Key("最後連的點")}，\n即可取消該點。", Side.Right);
        yield return DrawStep(RouteAll, $"一筆連到{Key("中心以外所有的點")}，\n獲得{Key("1 格充能")}。");

        yield return WaitForTurn();
        ChargeBarUI charge = FindAnyObjectByType<ChargeBarUI>(FindObjectsInactive.Include);
        yield return ClickStep(new[] { Target.Box(charge.MeterRect), Target.Box(charge.RerollRect) },
            $"充能最多 3 格。{Key("畫線前")}\n可消耗 1 點充能重抽技能。", Side.Above);

        yield return ClickStep(AllPoints(), $"請自行{Key("擊敗敵人")}。", Side.Right);
        FreePlay();
        lightPoint.Suppressed = true;

        yield return PickForcedReward();
        yield return FinishBattle();
        yield return EquipStep();
    }

    private IEnumerator PickForcedReward()
    {
        SkillRewardPanelUI panel = FindAnyObjectByType<SkillRewardPanelUI>(FindObjectsInactive.Include);
        while (!panel.gameObject.activeInHierarchy || panel.MustPickBar == null)
            yield return null;

        spotlight.Show(new[] { Target.Box(panel.MustPickBar, 6f), Target.Box(panel.ConfirmRect) },
            $"請選擇{Key(Finisher)}：在它之前\n打中愈多下，傷害愈高。", Side.Right);
        while (!panel.HasSelection && !panel.HasChosen)
            yield return null;

        if (!panel.HasChosen)
            spotlight.Show(new[] { Target.Box(panel.MustPickBar, 6f), Target.Box(panel.ConfirmRect) },
                $"按下{Key("確定")}後才會取得。", Side.Right);
        while (!panel.HasChosen)
            yield return null;

        spotlight.Hide();
        ForcedReward = null;
    }

    // 打開技能書，把收招從備用拖到上場的空格
    private IEnumerator EquipStep()
    {
        SkillListPanelUI book = FindAnyObjectByType<SkillListPanelUI>(FindObjectsInactive.Include);
        PlayerSkillPool pool = PlayerSkillPool.Instance;
        while (!pool.IsInLineup(Finisher))
        {
            bool open = book.gameObject.activeInHierarchy;
            // 等版面排好
            yield return null;
            yield return null;
            if (!open)
            {
                spotlight.Show(NamedButton("SkillListBtn"),
                    $"{Key("上場")}的技能才會出現。\n請點擊{Key("技能書")}。", Side.Right);
                while (!book.gameObject.activeInHierarchy)
                    yield return null;
            }
            else
            {
                spotlight.Show(new[] { Target.Box(book.TileRect(Finisher)), Target.Box(book.FirstEmptySlot) },
                    $"{Key("上場")}的技能才會出現。\n請將{Key(Finisher)}拖入空格。", Side.Below);
                while (book.gameObject.activeInHierarchy && !pool.IsInLineup(Finisher))
                    yield return null;
            }

            spotlight.Block();
        }

        yield return null;
        yield return ClickStep(new[] { Target.Box(book.TileRect(Finisher)) },
            $"此後只要有空格，\n新技能會{Key("自動上場")}。", Side.Below);
        book.Close();
        spotlight.Hide();
    }

    // 用名字找畫面上的按鈕；找不到就不亮任何東西，只顯示文字
    private static Target[] NamedButton(string name)
    {
        GameObject button = GameObject.Find(name);
        return button != null ? new[] { Target.Box((RectTransform)button.transform) } : Array.Empty<Target>();
    }

    private IEnumerator BattleTwo()
    {
        yield return EnterBattle(1, () => LayoutTwo);

        yield return WaitForTurn();
        yield return SwitchTargetStep();
        int incoming = EnemyCombatAI.Active.Sum(ai => ai.PreviewDamageToPlayer());
        yield return ClickStep(enemies.Select(actor => Target.Box(Hud(actor).IntentRect)).ToArray(),
            $"兩個敵人都會攻擊，\n本回合共受{Key(incoming + " 點傷害")}。", Side.Below);

        yield return DrawStep(RouteOrder, $"效果依{Key("連接順序")}發動。\n先連{Sharpen}，最後連{Finisher}。");

        yield return WaitForTurn();
        yield return ClickStep(new[] { Target.Box(EnemyHud().HpRect) },
            $"相同的點若反向連接，\n只能造成{Key("10 點傷害")}。", Side.Below);

        StyleBadgesUI badges = FindAnyObjectByType<StyleBadgesUI>(FindObjectsInactive.Include);
        yield return ClickStep(new[] { Target.Box(badges.BadgeRect(SkillArchetype.Combo)) },
            $"上場 4 個連擊技能，\n線即可{Key("交叉 1 次")}。", Side.Above);
        yield return DrawStep(RouteCross, $"讓線{Key("交叉")}1 次，\n完成該段時多打 1 下。");

        yield return WaitForTurn();
        yield return ClickStep(AllPoints(), $"請自行{Key("擊敗敵人")}。", Side.Right);
        FreePlay();
        lightPoint.Suppressed = true;

        yield return FinishBattle();
    }

    // 點另一隻敵人，換成這一筆的目標
    private IEnumerator SwitchTargetStep()
    {
        CombatActor other = enemies.FirstOrDefault(actor => actor != handler.CurrentTarget);
        if (other == null)
            yield break;

        spotlight.Show(new[] { Target.Body(other.transform), Target.Box(Hud(other).IntentRect) },
            $"{Key("點擊")}敵人，\n指定這一筆的目標。", Side.Left);
        while (handler.CurrentTarget != other)
            yield return null;

        enemy = other;
        spotlight.Block();
    }

    private IEnumerator BattleThree()
    {
        lightPoint.Suppressed = true;
        yield return EnterBattle(5, CornerLayout);

        yield return WaitForTurn();
        lightPoint.Suppressed = false;
        lightPoint.Force(7, 2);
        yield return null;
        yield return DrawStep(RouteLight, $"此光點標示{Key("第 2")}：\n第 2 個連到它，效果變{Key("2 倍")}。", LightTag);

        // 接下來兩回合沒有光點，傷害才跟教的一樣。傷害在出手後才結算，回到自己的回合才能關
        yield return WaitForTurn();
        var lightTargets = new List<Target>();
        if (lightPoint.PointId > 0)
            lightTargets.AddRange(PointTargets(new[] { lightPoint.PointId }));
        yield return ClickStep(lightTargets, $"光點的位置和數字，\n{Key("每回合都會更換")}。", Side.Right);
        lightPoint.Suppressed = true;
        string poiseText = $"一筆連到 3 個攻擊點，\n敵人的{Key("韌性 -1")}。";
        yield return ClickStep(new[] { Target.Box(EnemyHud().PoiseRect) }, poiseText, Side.Below);
        yield return DrawStep(RoutePoise, poiseText);

        yield return DrawStep(RouteBlock, $"{Key("完全擋下")}敵人 1 下攻擊，\n韌性也會 -1。");

        yield return WaitForTurn();
        EnemyHudView hud = EnemyHud();
        yield return ClickStep(new[] { Target.Box(hud.HpRect), Target.Box(hud.PoiseRect) },
            $"韌性歸零時敵人{Key("暈眩")}，\n跳過下一次行動。", Side.Below);
        yield return ClickStep(new[] { Target.Box(EnemyHud().PoiseRect) },
            $"暈眩結束後，\n韌性會{Key("補滿")}。", Side.Below);
        FreePlay();

        yield return FinishBattle();
    }

    // 上 餘勁、右 磨刃、下 雙擊、左 收招，技能角落固定在左上放格擋
    private string[] CornerLayout()
    {
        GesturePointRegistry registry = GesturePointRegistry.Instance;
        registry.PinSkillCorner(TutorialCorner);

        var byPoint = new Dictionary<int, string>
        {
            { 8, Overflow },
            { 6, Sharpen },
            { 7, DoubleHit },
            { 5, Finisher },
            { TutorialCorner, Block }
        };

        var layout = new string[registry.SkillSlotCount];
        for (int slot = 0; slot < layout.Length; slot++)
            layout[slot] = byPoint.TryGetValue(registry.PointOfSlot(slot), out string id) ? id : string.Empty;

        return layout;
    }

    private RectTransform LightTag()
    {
        BoardStrokeView view = board.GetComponent<BoardStrokeView>();
        return view != null ? view.LightTag : null;
    }

    // ---- 寶箱、商店、事件、休息 ----

    private IEnumerator TreasureStep()
    {
        while (map.CurrentLayer != 2)
            yield return null;

        // 場上還有一個沒在用的舊寶箱，要拿節點內容管理器指定的那一個
        spotlight.Show(new[] { Target.World(content.TreasureChest.transform) }, $"點擊{Key("寶箱")}開啟。", Side.Above);
        while (content.InTreasure && !content.TreasureOpened)
            yield return null;

        spotlight.Hide();
    }

    private IEnumerator ShopStep()
    {
        while (map.CurrentLayer != 3)
            yield return null;

        ShopNodePanelUI shop = FindAnyObjectByType<ShopNodePanelUI>(FindObjectsInactive.Include);
        yield return ShowWhile(() => !content.InShop, () => shop.gameObject.activeInHierarchy, () =>
            spotlight.Show(shop.TutorialRects().Select(PressOrLook),
                $"可用金幣購買{Key("遺物")}，整局有效。\n若不購買，請按「關閉」。", Side.Right));
    }

    private IEnumerator EventStep()
    {
        while (map.CurrentLayer != 4)
            yield return null;

        EventEncounterPanelUI panel = FindAnyObjectByType<EventEncounterPanelUI>(FindObjectsInactive.Include);
        CornerPickPanelUI corner = FindAnyObjectByType<CornerPickPanelUI>(FindObjectsInactive.Include);

        yield return ShowWhile(() => corner.gameObject.activeSelf, () => panel.gameObject.activeInHierarchy, () =>
            spotlight.Show(panel.TutorialRects().Select(PressOrLook), $"點擊{Key("石碑")}。", Side.Above));

        // 面板剛打開，等版面排好
        yield return null;
        yield return ClickStep(new[] { Target.Box(corner.SwapCardRect) },
            $"轉換後，每回合會有\n1 個角落變為{Key("技能")}。", Side.Right);
        yield return ShowWhile(() => !corner.gameObject.activeSelf, () => true, () =>
            spotlight.Show(new[] { Target.Box(corner.SwapCardRect), Target.Box(corner.ConfirmRect) },
                $"該角落將無法攻擊或防禦，\n且{Key("本局無法變更")}。", Side.Right));

        GiftBlock();
        yield return WaitForMap();
        yield return ClickStep(Array.Empty<Target>(), $"獲得{Key(Block)}：\n連接後獲得護盾。", Side.Right);
        spotlight.Hide();
    }

    // 裡面有按鈕的才加四角框，純給人看的只打亮
    private static Target PressOrLook(RectTransform rect) =>
        rect.GetComponentInChildren<Button>() != null ? Target.Box(rect) : Target.Box(rect).Look();

    private static void GiftBlock() => PlayerSkillPool.Instance.TryAdd(Skill(Block), pickedByPlayer: false);

    private IEnumerator RestStep()
    {
        while (map.CurrentLayer != 6)
            yield return null;

        restChosen = false;
        rest.Confirmed += HandleRestChosen;
        yield return ShowWhile(() => restChosen || !content.InRest, () => rest.gameObject.activeInHierarchy, () =>
            spotlight.Show(new[] { Target.World(rest.CampfireSpot.transform), Target.World(rest.TentSpot.transform), Target.Box(rest.ConfirmRect) }
                    .Concat(rest.LabelRects.Select(label => Target.Box(label, 8f).Look())),
                $"在{Key("營火")}休息可回復生命，\n在{Key("帳棚")}冥想可強化能力。\n兩者只能擇一。", Side.Left));
    }

    private void HandleRestChosen() => restChosen = true;

    // 面板看得到時才亮；偷看地圖之類藏起來時收掉，免得整個畫面點不到
    private IEnumerator ShowWhile(Func<bool> done, Func<bool> visible, Action show)
    {
        bool shown = false;
        while (!done())
        {
            bool now = visible();
            if (now && !shown)
            {
                // 剛打開的面板等一格，版面才排好
                yield return null;
                if (done())
                    break;

                show();
                shown = true;
            }
            else if (!now && shown)
            {
                spotlight.Hide();
                shown = false;
            }

            yield return null;
        }

        spotlight.Hide();
    }

    // ---- 步驟 ----

    /// <summary>照指定路線畫一筆；連錯就重來，出招後才往下。</summary>
    private IEnumerator DrawStep(int[] ids, string text, Func<RectTransform> extra = null)
    {
        yield return WaitForTurn();

        RectTransform[] points = ids.Select(id => board.pointRegistry.GetPointTransformById(id)).ToArray();
        List<Target> lit = ids.SelectMany((id, index) => PointTargets(new[] { id }).Select(target => target.Step(index + 1))).ToList();
        RectTransform more = extra != null ? extra() : null;
        if (more != null)
            lit.Add(Target.Box(more, 6f).Look());

        // 小字放法陣上方，放不下元件會自己換邊
        spotlight.Show(lit, text, Side.Above);
        spotlight.ShowRoute(points, () => board.SelectedPoints.Count);
        released = false;
        board.GuidedRoute = ids;
        LiftStroke(true);
        while (!released)
            yield return null;

        LiftStroke(false);
        spotlight.Block();
    }

    private IEnumerator ClickStep(IEnumerable<Target> targets, string text, Side side)
    {
        clicked = false;
        spotlight.Show(targets, text, side, () => clicked = true);
        while (!clicked)
            yield return null;

        spotlight.Block();
    }

    // 等到玩家真的可以畫（敵人回合、準備時間都過了）
    private IEnumerator WaitForTurn()
    {
        yield return null;
        while (!board.isActiveAndEnabled || !board.CanUseCharge || !PlatesShown())
            yield return null;
    }

    // 第一場開場時名稱牌會晚一點才生出來，太早亮會漏掉它
    private bool PlatesShown()
    {
        BoardStrokeView view = board.GetComponent<BoardStrokeView>();
        return view != null && board.pointRegistry.GetAllRules()
            .All(rule => !router.TryGetSkillIdForPoint(rule.pointId, out _) || view.PlateRect(rule.pointId) != null);
    }

    private EnemyHudView EnemyHud() => Hud(enemy);

    private static EnemyHudView Hud(CombatActor actor) => EnemyHudView.Active.First(view => view.Actor == actor);

    // 全部能連的點：沒有技能的空格不亮
    private IEnumerable<Target> AllPoints() =>
        PointTargets(board.pointRegistry.GetAllRules()
            .Where(rule => rule.pointFunction != PointFunction.Skill || router.TryGetSkillIdForPoint(rule.pointId, out _))
            .Select(rule => rule.pointId));

    // 點本身是圓的；下面掛著技能名稱牌的，牌子一起亮
    private IEnumerable<Target> PointTargets(IEnumerable<int> ids)
    {
        BoardStrokeView view = board.GetComponent<BoardStrokeView>();
        foreach (int id in ids)
        {
            yield return Target.Circle(board.pointRegistry.GetPointTransformById(id));

            RectTransform plate = view.PlateRect(id);
            if (plate != null)
                yield return Target.Box(plate, 5f);
        }
    }

    private void LiftStroke(bool lift)
    {
        BoardStrokeView view = board != null ? board.GetComponent<BoardStrokeView>() : null;
        if (view != null)
            view.LiftStroke(lift);
    }

    private static SkillDefinition Skill(string id) => CombatCatalog.FindSkill(id);

    // 平常在血量環上面；獎勵畫面整條技能可點、會伸到那裡，改放到最下面
    private void LateUpdate()
    {
        if (skipRect != null)
            skipRect.anchoredPosition = rewardPanel != null && rewardPanel.gameObject.activeInHierarchy
                ? new Vector2(skipHome.x, SkipRewardHeight)
                : skipHome;
    }

    private void HandleReleased() => released = true;

    private void HandleRejected() => spotlight.Flash();

    // ---- 結束 ----

    // 跳過之後回不來，先問一次
    private void AskSkip() =>
        ChoiceDialogUI.Show("是否跳過教學？\n之後可於設定中重新觀看。", "繼續教學", null, "跳過", Skip);

    /// <summary>跳過教學：解除所有限制，從目前位置照常玩；這場敵人不變，之後的節點用正式規則。</summary>
    public void Skip()
    {
        // 還沒出發就跳過，跟「直接開始」一樣
        if (map.CurrentLayer < 0)
            PlayerSkillPool.Instance.ResetForNewRun();
        else
            GiftBlock();

        SkillRewardPanelUI panel = FindAnyObjectByType<SkillRewardPanelUI>();
        if (panel != null)
            panel.ReleaseMustPick();

        End();
    }

    /// <summary>收掉高亮和所有限制（教完、跳過、重新開始）</summary>
    public void End()
    {
        if (Instance != this)
            return;

        Instance = null;
        StopAllCoroutines();
        ForcedReward = null;
        BattleSpeed.HoldForTutorial(false);

        if (flow != null)
            flow.RunRestarting -= End;
        if (map != null)
            map.ReleaseTutorialRoute();
        if (board != null)
        {
            board.GuidedRoute = null;
            LiftStroke(false);
            board.GuidedStrokeReleased -= HandleReleased;
            board.GuidedStrokeRejected -= HandleRejected;
        }

        if (router != null)
            router.SetFixedLayout(null);
        GesturePointRegistry.Instance?.PinSkillCorner(0);
        if (lightPoint != null)
            lightPoint.Suppressed = false;
        if (player != null)
            player.HpFloor = 0;
        ReleaseEnemies();
        if (PlayerSkillPool.Instance != null)
            PlayerSkillPool.Instance.AutoFill = true;
        if (rest != null)
        {
            rest.Confirmed -= HandleRestChosen;
        }

        if (spotlight != null)
        {
            spotlight.Hide();
            Destroy(spotlight.gameObject);
        }

        ChoiceDialogUI.CloseCurrent();
        if (skipButton != null)
        {
            skipButton.SetActive(false);
            Destroy(skipButton);
        }

        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }
}
