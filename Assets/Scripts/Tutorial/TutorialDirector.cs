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
    private const string SkipButtonPath = "Ui/SkipTutorialButton";

    // 點位：1 左上、2 右上、3 左下、4 右下、5 左、6 右、7 下、8 上、9 中心
    // 技能槽順序：左(5)、右(6)、下(7)、上(8)、角落
    private static readonly string[] LayoutOne = { Sharpen, Overflow, string.Empty, DoubleHit };
    private static readonly string[] LayoutTwo = { Sharpen, Finisher, Overflow, DoubleHit };

    private static readonly int[] RouteFirst = { 1, 8, 2 };
    private static readonly int[] RouteCenter = { 1, 9, 2, 6, 4 };
    private static readonly int[] RouteAll = { 4, 6, 2, 8, 1, 5, 3, 9 };

    private static readonly int[] RouteOrder = { 5, 8, 6 };
    private static readonly int[] RouteCross = { 5, 7, 3, 6 };

    // 戰鬥三：以玩家選了左上角為準，選別的角落整組跟著轉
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
    private LightPoint lightPoint;
    private GestureActionRouter router;
    private GameFlowController flow;
    private MapController map;
    private NodeContentManager content;
    private RestNodePanelUI rest;
    private bool released;
    private bool clicked;
    private bool restChosen;
    private int quarterTurns;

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
        router = FindAnyObjectByType<GestureActionRouter>(FindObjectsInactive.Include);
        GestureCombatActionHandler handler = FindAnyObjectByType<GestureCombatActionHandler>(FindObjectsInactive.Include);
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
        spotlight.Show(new[] { Target.Circle(map.NodeRect(0, Route.NodeAt(0)), 22f) }, $"點{Key("亮起來")}的地方出發。", Side.Right);
        while (map.CurrentLayer < 0)
            yield return null;

        spotlight.Hide();
    }

    private IEnumerator LastMapStep()
    {
        yield return WaitForMap();
        map.OpenMap();   // 捲到現在的位置
        yield return ClickStep(map.SelectableNodeRects().Select(rect => Target.Circle(rect, 22f)),
            $"教學結束，接下來的路{Key("自己選")}。", Side.Left);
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
        enemy = EnemyCombatAI.Active.First(ai => ai.IsOnStage).GetComponent<CombatActor>();
        enemy.HpFloor = 1;
        player.HpFloor = 1;
    }

    // 之後恢復正常：技能隨機擺放、敵人打得死
    private void FreePlay()
    {
        router.SetFixedLayout(null);
        lightPoint.Suppressed = false;
        enemy.HpFloor = 0;
        spotlight.Hide();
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

        yield return DrawStep(RouteFirst, $"按住「{Key("攻擊")}」，沿著線拖過去，\n放開就出招。");

        yield return WaitForTurn();
        yield return ClickStep(new[] { Target.Box(EnemyHud().IntentRect) },
            $"敵人這回合要攻擊你，\n會造成 {Key("8 點傷害")}。", Side.Below);
        yield return DrawStep(RouteCenter, $"連過{Key("中心")}後，\n後面的攻擊點會變成{Key("防禦")}。");

        yield return DrawStep(RouteAll, $"把{Key("每個點")}都連到，\n就得到 {Key("1 格充能")}。");

        yield return WaitForTurn();
        ChargeBarUI charge = FindAnyObjectByType<ChargeBarUI>(FindObjectsInactive.Include);
        yield return ClickStep(new[] { Target.Box(charge.MeterRect), Target.Box(charge.RerollRect) },
            $"1 格充能可以{Key("重抽技能")}。\n每場戰鬥從 0 開始。", Side.Above);

        yield return ClickStep(AllPoints(), $"換你了，{Key("自己畫畫看")}。", Side.Right);
        FreePlay();
        lightPoint.Suppressed = true;

        yield return PickForcedReward();
        yield return FinishBattle();
    }

    private IEnumerator PickForcedReward()
    {
        SkillRewardPanelUI panel = FindAnyObjectByType<SkillRewardPanelUI>(FindObjectsInactive.Include);
        while (!panel.gameObject.activeInHierarchy || panel.MustPickBar == null)
            yield return null;

        spotlight.Show(new[] { Target.Box(panel.MustPickBar, 6f) },
            $"選「{Key(Finisher)}」：\n前面打中越多下，它越痛。", Side.Right);
        while (!panel.HasChosen)
            yield return null;

        spotlight.Hide();
        ForcedReward = null;
    }

    private IEnumerator BattleTwo()
    {
        yield return EnterBattle(1, () => LayoutTwo);

        yield return DrawStep(RouteOrder, $"先{Key(Sharpen)}，後面每一下都更痛；\n{Key(Finisher)}放最後。");

        yield return WaitForTurn();
        yield return ClickStep(new[] { Target.Box(EnemyHud().HpRect) },
            $"反過來連只能造成 {Key("10 點傷害")}，\n順序很重要。", Side.Below);

        StyleBadgesUI badges = FindAnyObjectByType<StyleBadgesUI>(FindObjectsInactive.Include);
        yield return ClickStep(new[] { Target.Box(badges.BadgeRect(SkillArchetype.Combo)) },
            $"上場 4 個連擊技能，\n線就可以{Key("交叉 1 次")}。", Side.Above);
        yield return DrawStep(RouteCross, $"{Key("交叉")}的地方會多打 1 下。");

        yield return WaitForTurn();
        yield return ClickStep(AllPoints(), $"連擊就是這樣玩，{Key("換你了")}。", Side.Right);
        FreePlay();
        lightPoint.Suppressed = true;

        yield return FinishBattle();
    }

    private IEnumerator BattleThree()
    {
        lightPoint.Suppressed = true;
        yield return EnterBattle(5, CornerLayout);

        yield return WaitForTurn();
        lightPoint.Suppressed = false;
        lightPoint.Force(Rotate(7), 2);
        yield return null;
        yield return DrawStep(Rotate(RouteLight), $"這裡寫「第 2」，第 2 個連到它，\n{Key("效果 2 倍")}。", LightTag);

        // 接下來兩回合沒有光點，傷害才跟教的一樣。傷害在出手後才結算，回到自己的回合才能關
        yield return WaitForTurn();
        lightPoint.Suppressed = true;
        string poiseText = $"一筆連 3 個攻擊點，\n敵人的{Key("韌性少 1 格")}。";
        yield return ClickStep(new[] { Target.Box(EnemyHud().PoiseRect) }, poiseText, Side.Below);
        yield return DrawStep(Rotate(RoutePoise), poiseText);

        yield return DrawStep(Rotate(RouteBlock), $"{Key("完全擋下")}敵人的攻擊，\n韌性也會少 1 格。");

        yield return WaitForTurn();
        EnemyHudView hud = EnemyHud();
        yield return ClickStep(new[] { Target.Box(hud.HpRect), Target.Box(hud.PoiseRect) },
            $"韌性歸零，敵人{Key("暈眩")}，\n這回合不能動。趁現在！", Side.Below);
        FreePlay();

        yield return FinishBattle();
    }

    // 上 餘勁、右 磨刃、下 雙擊、左 收招、選的角落放另一個技能（沒有就空著），整組跟著角落轉
    private string[] CornerLayout()
    {
        GesturePointRegistry registry = GesturePointRegistry.Instance;
        int corner = registry.PointOfSlot(GesturePointRegistry.BaseSkillSlots);
        // 角落順時針：左上、右上、右下、左下
        quarterTurns = Mathf.Max(0, Array.IndexOf(new[] { 1, 2, 4, 3 }, corner));

        SkillDefinition other = PlayerSkillPool.Instance.Lineup.FirstOrDefault(skill =>
            skill.skillId != Sharpen && skill.skillId != DoubleHit && skill.skillId != Overflow && skill.skillId != Finisher);

        var byPoint = new Dictionary<int, string>
        {
            { Rotate(8), Overflow },
            { Rotate(6), Sharpen },
            { Rotate(7), DoubleHit },
            { Rotate(5), Finisher },
            { Rotate(1), other != null ? other.skillId : string.Empty }
        };

        var layout = new string[registry.SkillSlotCount];
        for (int slot = 0; slot < layout.Length; slot++)
            layout[slot] = byPoint.TryGetValue(registry.PointOfSlot(slot), out string id) ? id : string.Empty;

        return layout;
    }

    // 順時針轉 quarterTurns 個 90 度
    private int Rotate(int pointId)
    {
        int[][] rings = { new[] { 1, 2, 4, 3 }, new[] { 8, 6, 7, 5 } };
        foreach (int[] ring in rings)
        {
            int index = Array.IndexOf(ring, pointId);
            if (index >= 0)
                return ring[(index + quarterTurns) % ring.Length];
        }

        return pointId;
    }

    private int[] Rotate(int[] route) => route.Select(Rotate).ToArray();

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
        spotlight.Show(new[] { Target.World(content.TreasureChest.transform) }, $"點一下{Key("寶箱")}。", Side.Above);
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
            spotlight.Show(shop.TutorialRects().Select(rect => Target.Box(rect)),
                $"用金幣買{Key("遺物")}，整局都有效。\n不買就按「關閉」。", Side.Right));
    }

    private IEnumerator EventStep()
    {
        while (map.CurrentLayer != 4)
            yield return null;

        EventEncounterPanelUI panel = FindAnyObjectByType<EventEncounterPanelUI>(FindObjectsInactive.Include);
        CornerPickPanelUI corner = FindAnyObjectByType<CornerPickPanelUI>(FindObjectsInactive.Include);

        yield return ShowWhile(() => corner.gameObject.activeSelf, () => panel.gameObject.activeInHierarchy, () =>
            spotlight.Show(panel.TutorialRects().Select(rect => Target.Box(rect)), $"{Key("碰一下石碑")}。", Side.Above));

        yield return ShowWhile(() => !corner.gameObject.activeSelf, () => true, () =>
            spotlight.Show(corner.CornerRects().Select(rect => Target.Circle(rect, 6f))
                    .Append(Target.Box(corner.ConfirmRect)),
                $"選一個角落變成{Key("技能")}。\n這一局不能再改。", Side.Right));
    }

    private IEnumerator RestStep()
    {
        while (map.CurrentLayer != 6)
            yield return null;

        restChosen = false;
        rest.CampfireSpot.Clicked += HandleRestChosen;
        rest.TentSpot.Clicked += HandleRestChosen;
        yield return ShowWhile(() => restChosen || !content.InRest, () => rest.gameObject.activeInHierarchy, () =>
            spotlight.Show(new[] { Target.World(rest.CampfireSpot.transform), Target.World(rest.TentSpot.transform) }
                    .Concat(rest.LabelRects.Select(label => Target.Box(label, 8f))),
                $"營火回血，帳棚強化一個\n攻擊、防禦或技能。{Key("只能選一個")}。", Side.Left));
    }

    private void HandleRestChosen(RestSpotSelectable spot) => restChosen = true;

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
        List<Target> lit = PointTargets(ids).ToList();
        RectTransform more = extra != null ? extra() : null;
        if (more != null)
            lit.Add(Target.Box(more, 6f));

        // 小字放法陣上方，放不下元件會自己換邊
        spotlight.Show(lit, text, Side.Above);
        spotlight.ShowRoute(points, () => board.SelectedPoints.Count);
        released = false;
        board.GuidedRoute = ids;
        while (!released)
            yield return null;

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

    private EnemyHudView EnemyHud() => EnemyHudView.Active.First(view => view.Actor == enemy);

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
        ChoiceDialogUI.Show("確定要跳過教學嗎？", "繼續教學", null, "跳過", Skip);

    /// <summary>跳過教學：解除所有限制，從目前位置照常玩；這場敵人不變，之後的節點用正式規則。</summary>
    public void Skip()
    {
        // 還沒出發就跳過，跟「直接開始」一樣
        if (map.CurrentLayer < 0)
            PlayerSkillPool.Instance.ResetForNewRun();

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

        if (flow != null)
            flow.RunRestarting -= End;
        if (map != null)
            map.ReleaseTutorialRoute();
        if (board != null)
        {
            board.GuidedRoute = null;
            board.GuidedStrokeReleased -= HandleReleased;
            board.GuidedStrokeRejected -= HandleRejected;
        }

        if (router != null)
            router.SetFixedLayout(null);
        if (lightPoint != null)
            lightPoint.Suppressed = false;
        if (player != null)
            player.HpFloor = 0;
        if (enemy != null)
            enemy.HpFloor = 0;
        if (rest != null)
        {
            rest.CampfireSpot.Clicked -= HandleRestChosen;
            rest.TentSpot.Clicked -= HandleRestChosen;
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
