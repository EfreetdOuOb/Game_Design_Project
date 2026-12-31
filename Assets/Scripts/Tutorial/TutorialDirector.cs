using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static TutorialSpotlight;

/// <summary>
/// 高亮教學的流程（工作單 07 第 3 段：戰鬥一）。固定敵人、固定技能擺法、照指定路線畫，
/// 打贏後指定選「收招」。每一步只寫目標、文字和做完的條件。
/// </summary>
public class TutorialDirector : MonoBehaviour
{
    public static TutorialDirector Instance { get; private set; }
    public static bool IsRunning => Instance != null;

    private const string BattleOneId = "battle_tutorial_01";
    private const string Sharpen = "磨刃";
    private const string DoubleHit = "雙擊";
    private const string Overflow = "餘勁";
    private const string Finisher = "收招";

    // 點位：1 左上、2 右上、3 左下、4 右下、5 左、6 右、7 下、8 上、9 中心
    private static readonly int[] RouteFirst = { 1, 8, 2 };
    private static readonly int[] RouteCenter = { 1, 9, 2, 6, 4 };
    private static readonly int[] RouteAll = { 4, 6, 2, 8, 1, 5, 3, 9 };

    private TutorialSpotlight spotlight;
    private ui_thread board;
    private CombatActor player;
    private CombatActor enemy;
    private LightPoint light;
    private GestureActionRouter router;
    private bool released;
    private bool clicked;

    /// <summary>打贏後指定要選的技能</summary>
    public SkillDefinition ForcedReward { get; private set; }

    /// <summary>重開一局、用教學的開局技能打戰鬥一。開不了回傳 false。</summary>
    public static bool BeginBattleOne()
    {
        GameFlowController flow = GameFlowController.Instance;
        if (flow == null || BattleTestSession.BlockedReason() != null)
        {
            Debug.LogWarning("[教學] 現在不能開始：" + BattleTestSession.BlockedReason());
            return false;
        }

        BattleEncounterDefinition encounter = flow.TestEncounters.FirstOrDefault(e => e != null && e.contentId == BattleOneId);
        if (encounter == null)
        {
            Debug.LogWarning("[教學] 找不到教學戰 " + BattleOneId);
            return false;
        }

        Instance?.End();
        // 先掛上，重開一局時才不會跳出圖片教學
        Instance = new GameObject("TutorialDirector").AddComponent<TutorialDirector>();
        flow.RestartRun();
        Instance.StartBattle(encounter);
        return true;
    }

    private void StartBattle(BattleEncounterDefinition encounter)
    {
        GameFlowController flow = GameFlowController.Instance;
        flow.RunRestarting += End;

        PlayerSkillPool.Instance.ReplaceForTest(new[] { Skill(Sharpen), Skill(DoubleHit), Skill(Overflow) });
        router = FindAnyObjectByType<GestureActionRouter>(FindObjectsInactive.Include);
        // 技能槽順序：左、右、下、上
        router.SetFixedLayout(new[] { Sharpen, Overflow, string.Empty, DoubleHit });
        ForcedReward = Skill(Finisher);

        List<CombatActor> enemies = flow.StartTutorialBattle(encounter);
        enemy = enemies[0];
        enemy.HpFloor = 1;

        GestureCombatActionHandler handler = FindAnyObjectByType<GestureCombatActionHandler>(FindObjectsInactive.Include);
        player = handler.self;
        player.HpFloor = 1;
        light = handler.Light;
        light.Suppressed = true;

        board = FindAnyObjectByType<ui_thread>(FindObjectsInactive.Include);
        board.GuidedStrokeReleased += HandleReleased;
        board.GuidedStrokeRejected += HandleRejected;

        spotlight = TutorialSpotlight.Create();
        spotlight.Block();
        StartCoroutine(RunBattleOne());
    }

    private IEnumerator RunBattleOne()
    {
        yield return DrawStep(RouteFirst, $"按住「{Key("攻擊")}」，沿著線拖過去，\n放開就出招。");

        yield return WaitForTurn();
        yield return ClickStep(new[] { Target.Box(EnemyIntent()) },
            $"敵人這回合要{Key("打你 8")}。", Side.Below);
        yield return DrawStep(RouteCenter, $"連過{Key("中心")}後，\n後面的攻擊點會變成{Key("防禦")}。");

        yield return DrawStep(RouteAll, $"把{Key("每個點")}都連到，\n就得到 {Key("1 格充能")}。");

        yield return WaitForTurn();
        ChargeBarUI charge = FindAnyObjectByType<ChargeBarUI>(FindObjectsInactive.Include);
        yield return ClickStep(new[] { Target.Box(charge.MeterRect), Target.Box(charge.RerollRect) },
            $"1 格充能可以{Key("重抽技能")}。\n每場戰鬥從 0 開始。", Side.Above);

        yield return ClickStep(AllPoints(), $"換你了，{Key("自己畫畫看")}。", Side.Right);

        // 之後恢復正常：技能隨機擺放、敵人打得死
        router.SetFixedLayout(null);
        enemy.HpFloor = 0;
        spotlight.Hide();

        yield return PickReward();
    }

    private IEnumerator PickReward()
    {
        SkillRewardPanelUI panel = FindAnyObjectByType<SkillRewardPanelUI>(FindObjectsInactive.Include);
        while (!panel.gameObject.activeInHierarchy || panel.MustPickBar == null)
            yield return null;

        spotlight.Show(new[] { Target.Box(panel.MustPickBar, 6f) },
            $"選「{Key(Finisher)}」：\n前面打中越多下，它越痛。", Side.Right);
        while (!panel.HasChosen)
            yield return null;

        spotlight.Hide();
        while (GameFlowController.Instance.CurrentPhase != GamePhase.Map)
            yield return null;

        player.Heal(player.maxHp);
        End();
    }

    /// <summary>照指定路線畫一筆；連錯就重來，出招後才往下。</summary>
    private IEnumerator DrawStep(int[] ids, string text)
    {
        yield return WaitForTurn();

        RectTransform[] points = ids.Select(id => board.pointRegistry.GetPointTransformById(id)).ToArray();
        // 小字放法陣上方，放不下元件會自己換邊
        spotlight.Show(PointTargets(ids), text, Side.Above);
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

    private RectTransform EnemyIntent()
    {
        EnemyHudView hud = EnemyHudView.Active.FirstOrDefault(view => view.Actor == enemy);
        return hud != null ? hud.IntentRect : null;
    }

    private IEnumerable<Target> AllPoints() =>
        PointTargets(board.pointRegistry.GetAllRules().Select(rule => rule.pointId).Where(id => id != 7));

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

    private void HandleReleased() => released = true;

    private void HandleRejected() => spotlight.Flash();

    /// <summary>收掉高亮和所有限制（打完、重新開始、改開別的戰鬥）</summary>
    public void End()
    {
        if (Instance != this)
            return;

        Instance = null;
        StopAllCoroutines();

        if (GameFlowController.Instance != null)
            GameFlowController.Instance.RunRestarting -= End;
        if (board != null)
        {
            board.GuidedRoute = null;
            board.GuidedStrokeReleased -= HandleReleased;
            board.GuidedStrokeRejected -= HandleRejected;
        }

        if (router != null)
            router.SetFixedLayout(null);
        if (light != null)
            light.Suppressed = false;
        if (player != null)
            player.HpFloor = 0;
        if (spotlight != null)
        {
            spotlight.Hide();
            Destroy(spotlight.gameObject);
        }

        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }
}
