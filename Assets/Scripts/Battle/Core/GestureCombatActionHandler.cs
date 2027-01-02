using System.Text;
using UnityEngine;

/// <summary>
/// 法陣手勢 → 戰鬥的轉接器：只負責「回報」玩家畫了幾個攻擊／防禦／技能點，
/// 並把它們翻譯成對 <see cref="CombatActionResolver"/> 的呼叫。
/// 傷害與防禦的數值不在這裡，一律由 <see cref="CombatActor"/> 的攻擊力／防禦力決定（和敵人同一套基準）。
/// </summary>
public class GestureCombatActionHandler : MonoBehaviour, IGestureActionHandler
{
    public sealed class StagedSkillAnimationExecution
    {
        internal DamageSkillDefinition skill;
        internal DamageSkillDefinition.AnimationExecution damageExecution;
        internal SkillExecutionReport report;
    }

    [Header("Dependencies")]
    public CombatActor self;
    public CombatActor target;

    public MonoBehaviour skillSlotProviderBehaviour;
    public PlayerAnimator playerAnimator;

    [Header("Tuning")]
    public bool enableSummaryLog = true;

    [Header("Poise")]
    [SerializeField] private int attackPointsPerPoiseDamage = 3;

    

    /// <summary>每累計幾個攻擊點削 1 點敵人韌性（說明文字用）</summary>
    public int AttackPointsPerPoiseDamage => Mathf.Max(1, attackPointsPerPoiseDamage);

    /// <summary>實際放了一次技能（預覽不算），給測試紀錄用</summary>
    public event System.Action<SkillDefinition> OnSkillUsed;

    private ISkillSlotProvider skillSlotProvider;
    private int currentTurnAttackPointCount = 0;
    private StrokeContext activeStroke;
    private readonly System.Collections.Generic.List<CombatActor> aliveEnemies = new System.Collections.Generic.List<CombatActor>();

    /// <summary>目前選取的敵人改變時觸發（可能是 null）</summary>
    public event System.Action<CombatActor> OnTargetChanged;

    private void Awake()
    {
        skillSlotProvider = skillSlotProviderBehaviour as ISkillSlotProvider;
        if (self == null)
            self = GetComponent<CombatActor>();

        // 多個敵人時，標示目前選取誰的箭頭（預設版本；想換圖就自己在玩家身上掛這個元件）
        if (GetComponent<TargetMarker>() == null)
            gameObject.AddComponent<TargetMarker>();

        if (GetComponent<PlayerCharge>() == null)
            gameObject.AddComponent<PlayerCharge>();

        Light = GetComponent<LightPoint>();
        if (Light == null)
            Light = gameObject.AddComponent<LightPoint>();

        Ring = GetComponent<ExposeRing>();
        if (Ring == null)
            Ring = gameObject.AddComponent<ExposeRing>();
    }

    /// <summary>這回合的光點</summary>
    public LightPoint Light { get; private set; }

    /// <summary>這回合的破綻圈</summary>
    public ExposeRing Ring { get; private set; }

    private void OnEnable()
    {
        if (TurnManager.Instance != null)
            TurnManager.Instance.OnPlayerTurnStart += HandlePlayerTurnStart;
    }

    private void OnDisable()
    {
        if (TurnManager.Instance != null)
            TurnManager.Instance.OnPlayerTurnStart -= HandlePlayerTurnStart;

        EndStroke();
    }

    // ---- 一筆的生命週期：由 PlayerActionAnimationSequence 在結算整條手勢時呼叫 ----

    /// <summary>這回合累積、還沒換成削韌的攻擊點數</summary>
    public int PendingAttackPoints => currentTurnAttackPointCount;

    // 蝕毒類技能要知道上回合走過哪些線段
    private readonly System.Collections.Generic.HashSet<long> lastSegments = new System.Collections.Generic.HashSet<long>();
    private readonly System.Collections.Generic.HashSet<long> turnSegments = new System.Collections.Generic.HashSet<long>();

    public System.Collections.Generic.ICollection<long> LastTurnSegments => lastSegments;

    /// <summary>埋雷放的炸彈，隨機挑一個沒有炸彈的點</summary>
    private static void PlaceMine(int countdown)
    {
        BattleBombManager bombs = BattleBombManager.Instance;
        GesturePointRegistry registry = GesturePointRegistry.Instance;
        if (bombs == null || registry == null || !bombs.CanRegisterMoreBombs())
            return;

        System.Collections.Generic.List<int> free = new System.Collections.Generic.List<int>();
        foreach (GesturePointRegistry.PointRule rule in registry.GetAllRules())
        {
            if (rule != null && rule.point != null && !bombs.HasBombAt(rule.pointId))
                free.Add(rule.pointId);
        }

        if (free.Count > 0)
            bombs.RegisterBomb(free[Random.Range(0, free.Count)], countdown);
    }

    public void BeginStroke(GestureResult stroke)
    {
        EndStroke();
        activeStroke = new StrokeContext(self) { LastSegments = lastSegments, MinePlacer = PlaceMine };
        if (stroke == null)
            return;

        activeStroke.SetPath(stroke.pointSnapshots);
        for (int i = 1; i < stroke.pointSnapshots.Count; i++)
            turnSegments.Add(StrokeContext.Segment(stroke.pointSnapshots[i - 1].pointId, stroke.pointSnapshots[i].pointId));
    }

    /// <summary>開始結算這一筆的第 order 個點（從 1 開始，中心也算一個）。點的倍率等 <see cref="ApplyPointBonus"/> 才套上。</summary>
    public void BeginStrokePoint(GestureResult stroke, int order)
    {
        activeStroke?.BeginPoint(order, 0f, StrokeRules.LightOrdinal(stroke, order, Light));
    }

    /// <summary>流派動作（交叉、重走等）打完後，套上這一點自己的倍率</summary>
    public void ApplyPointBonus(GestureResult stroke, int order)
    {
        GesturePointSnapshot snap = stroke.pointSnapshots[order - 1];
        activeStroke?.SetPointBonus(
            StrokeRules.PointBonus(stroke, snap, order, Light),
            StrokeRules.HitsLight(stroke, snap, order, Light));
    }

    // ---- 流派動作 ----

    /// <summary>連擊：交叉處多打 1 下（等於一個攻擊點）</summary>
    public void ResolveCrossHit()
    {
        if (!EnsureTarget())
            return;

        StrokeRules.Attack(self, target, 1);
        AccumulateAttackPointsAndApplyPoise(1);
        CombatUI.Instance?.AppendBattleLog("連擊：交叉多打 1 下");
        BattleTestSession.RecordStyleAction(SkillArchetype.Combo);
    }

    public void ResolveReplay()
    {
        if (EnsureTarget() && StrokeRules.VenomReplay(self, target))
            BattleTestSession.RecordStyleAction(SkillArchetype.Venom);
    }

    public void ResolveLightPoise()
    {
        if (!EnsureTarget())
            return;

        StrokeRules.ReduceOnePoise(target);
        CombatUI.Instance?.AppendBattleLog("破韌：照順位連到光點，韌性 -1");
        BattleTestSession.RecordStyleAction(SkillArchetype.Break);
    }

    private readonly System.Collections.Generic.List<CombatActor> counterSources = new System.Collections.Generic.List<CombatActor>();

    /// <summary>反制：繞開封點、牆把能連的點全部連到，放干擾的敵人韌性 -1。整筆結算完才扣。</summary>
    public void ResolveBoardCounter()
    {
        StrokeRules.CollectCounterSources(counterSources);
        foreach (CombatActor source in counterSources)
        {
            StrokeRules.ReduceOnePoise(source);
            CombatUI.Instance?.AppendBattleLog("連滿：" + source.actorId + " 韌性 -1");
        }
    }

    public void ResolveLoopShield(GestureResult stroke)
    {
        if (StrokeRules.LoopShield(self, stroke) > 0)
            BattleTestSession.RecordStyleAction(SkillArchetype.Bulwark);
    }

    /// <summary>連回起點這種沒有點效果的步驟：線還是碰到了那個點（炸彈照樣拆）</summary>
    public void TouchPoint(int pointId)
    {
        BattleBombManager.Instance?.NotifyPointTouched(pointId);
    }

    public void NotifyStrokeCenter()
    {
        activeStroke?.EnterCenter();
    }

    public void EndStroke()
    {
        activeStroke?.End();
        activeStroke = null;
    }

    private void Start()
    {
        TargetFrontEnemy();
        if (TurnManager.Instance != null)
            TurnManager.Instance.OnBattleStart += ForgetSegments;
    }

    private void OnDestroy()
    {
        if (TurnManager.Instance != null)
            TurnManager.Instance.OnBattleStart -= ForgetSegments;
    }

    private void ForgetSegments()
    {
        lastSegments.Clear();
        turnSegments.Clear();
    }

    private void HandlePlayerTurnStart()
    {
        currentTurnAttackPointCount = 0;
        lastSegments.Clear();
        lastSegments.UnionWith(turnSegments);
        turnSegments.Clear();
        Debug.Log("[韌性判定] 玩家新回合開始，攻擊點累積已清空");

        if (!HasValidTarget())
            TargetFrontEnemy();
    }

    /// <summary>玩家點選敵人。單怪只能選在場上的那一隻，多怪戰哪隻都能選；一筆正在結算時不能換目標。</summary>
    public bool TrySelectTarget(CombatActor newTarget)
    {
        bool inGroup = BattleFormation.Instance != null && BattleFormation.Instance.TryGetSpot(newTarget, out _);
        if (activeStroke != null || !(inGroup || CombatTargetQuery.IsOnStage(newTarget)))
            return false;

        SetTarget(newTarget);
        return true;
    }

    public void SetTarget(CombatActor newTarget)
    {
        if (!CombatTargetQuery.IsAlive(newTarget))
            return;

        ChangeTarget(newTarget);
    }

    public void ClearTarget()
    {
        ChangeTarget(null);
    }

    private void ChangeTarget(CombatActor newTarget)
    {
        if (target == newTarget)
            return;

        target = newTarget;
        Debug.Log($"[Target] 目前目標 => {(target != null ? target.actorId : "無")}");
        OnTargetChanged?.Invoke(target);
    }

    /// <summary>目前目標倒下時換成下一個存活的敵人；場上沒有敵人時回傳 false。</summary>
    public bool EnsureTarget()
    {
        if (!HasValidTarget())
            TargetFrontEnemy();

        return HasValidTarget();
    }

    public bool HasValidTarget()
    {
        return CombatTargetQuery.IsAlive(target);
    }

    public CombatActor CurrentTarget => target;

    public string ResolveSkillIdForAnimation(GesturePointSnapshot snapshot)
    {
        if (snapshot == null || snapshot.finalFunction != PointFunction.Skill)
            return string.Empty;

        if (!string.IsNullOrEmpty(snapshot.resolvedSkillId))
            return snapshot.resolvedSkillId;

        if (skillSlotProvider != null && skillSlotProvider.TryGetSkillIdForPoint(snapshot.pointId, out string skillId))
            return skillId;

        return string.Empty;
    }

    public void ResolveSinglePoint(GestureResult result)
    {
        OnGestureResolved(result);
    }

    private void TargetFrontEnemy()
    {
        EnemyCombatAI front = CombatTargetQuery.FrontEnemy;
        if (front != null)
            SetTarget(front.enemyActor);
        else
            ClearTarget();
    }

    public void OnGestureResolved(GestureResult result)
    {
        OnGestureResolved(result, null);
    }

    private void OnGestureResolved(GestureResult result, SkillExecutionReport stagedSkillReport)
    {
        if (result == null)
            return;

        if (BattleBombManager.Instance != null)
        {
            for (int i = 0; i < result.pointSnapshots.Count; i++)
            {
                BattleBombManager.Instance.NotifyPointTouched(result.pointSnapshots[i].pointId);
            }
        }

        // 「轉換」結果只是通知系統形態切換了（技能格重抽等），由 GestureActionRouter 處理。
        // 它帶的是整條手勢，如果這裡也結算，後面動畫流程再逐點結算一次，所有點位的效果就會執行兩次。
        if (result.resolvedFunction == PointFunction.Transform)
            return;

        if (!HasValidTarget())
            TargetFrontEnemy();

        int attackCount = CountPoints(result, PointFunction.Attack);
        int defenseCount = CountPoints(result, PointFunction.Defense);
        int skillCount = CountPoints(result, PointFunction.Skill);

        Debug.Log($"[攻擊判定] 本次結算 Attack={attackCount}, Defense={defenseCount}, Skill={skillCount}");

        int totalAttackDamage = ExecuteAttack(attackCount);
        int totalDefenseAdded = ExecuteDefense(defenseCount);
        AccumulateAttackPointsAndApplyPoise(attackCount);
        if (attackCount > 0)
            StrokeRules.ResolveNextBonus(self, target, activeStroke, PointFunction.Attack);
        if (defenseCount > 0)
            StrokeRules.ResolveNextBonus(self, target, activeStroke, PointFunction.Defense);
        SkillExecutionReport skillReport = stagedSkillReport ?? ExecuteSkill(result, skillCount);

        LogTurnSummary(result, attackCount, defenseCount, skillCount, totalAttackDamage, totalDefenseAdded, skillReport);

        if (attackCount > 0)
        {
            if (HasValidTarget())
                CombatUI.Instance?.AppendBattleLog($"玩家攻擊 {attackCount} 次，造成 {totalAttackDamage} 傷害");
            else
                CombatUI.Instance?.AppendBattleLog("玩家有攻擊點，但目前沒有可攻擊的敵人");
        }
    }

    public StagedSkillAnimationExecution BeginStagedSkillAnimation(string skillId, GestureResult result)
    {
        if (string.IsNullOrEmpty(skillId) || result == null)
            return null;

        DamageSkillDefinition skill = CombatCatalog.FindSkill(skillId) as DamageSkillDefinition;
        if (skill == null)
            return null;

        OnSkillUsed?.Invoke(skill);
        SkillExecutionReport report = new SkillExecutionReport();
        SkillExecutionContext context = CreateSkillExecutionContext(skillId, result, report);
        return new StagedSkillAnimationExecution
        {
            skill = skill,
            report = report,
            damageExecution = skill.BeginAnimationExecution(context)
        };
    }

    public void ApplyStagedSkillAnimationDamage(StagedSkillAnimationExecution execution)
    {
        if (execution != null)
            execution.skill.ExecuteAnimationDamageHit(execution.damageExecution);
    }

    public void CompleteStagedSkillAnimation(StagedSkillAnimationExecution execution, GestureResult result)
    {
        if (execution == null || result == null)
            return;

        execution.skill.CompleteAnimationExecution(execution.damageExecution);
        OnGestureResolved(result, execution.report);
    }

    private int ExecuteAttack(int attackCount)
    {
        return StrokeRules.Attack(self, target, attackCount);
    }

    private void AccumulateAttackPointsAndApplyPoise(int attackCount)
    {
        StrokeRules.AccumulatePoise(target, attackCount, AttackPointsPerPoiseDamage, ref currentTurnAttackPointCount);
    }

    private int ExecuteDefense(int defenseCount)
    {
        // 一個防禦點 = 防守一次；防禦值多少完全由 self 的防禦力決定
        return CombatActionResolver.Defend(self, defenseCount);
    }

    private SkillExecutionReport ExecuteSkill(GestureResult result, int skillCount)
    {
        SkillExecutionReport report = new SkillExecutionReport();
        if (skillCount <= 0)
            return report;

        string skillId = ResolveSkillId(result);
        if (string.IsNullOrEmpty(skillId))
        {
            Debug.LogWarning("[戰鬥] 技能動作找不到可用的技能ID。");
            return report;
        }

        SkillDefinition skill = CombatCatalog.FindSkill(skillId);
        if (skill == null)
        {
            Debug.LogWarning($"[戰鬥] 找不到技能：{skillId}");
            return report;
        }

        SkillExecutionContext context = CreateSkillExecutionContext(skillId, result, report);
        OnSkillUsed?.Invoke(skill);
        skill.Execute(context);
        return report;
    }

    private SkillExecutionContext CreateSkillExecutionContext(string skillId, GestureResult result, SkillExecutionReport report)
    {
        CombatTargetQuery.CollectAliveEnemies(aliveEnemies);
        return StrokeRules.SkillContext(skillId, self, target, result, report, aliveEnemies, activeStroke);
    }


    private string ResolveSkillId(GestureResult result)
    {
        for (int i = result.pointSnapshots.Count - 1; i >= 0; i--)
        {
            GesturePointSnapshot snap = result.pointSnapshots[i];
            if (snap.finalFunction != PointFunction.Skill)
                continue;

            if (!string.IsNullOrEmpty(snap.resolvedSkillId))
                return snap.resolvedSkillId;

            if (skillSlotProvider != null && skillSlotProvider.TryGetSkillIdForPoint(snap.pointId, out string fallbackSkillId))
                return fallbackSkillId;
        }

        return string.Empty;
    }

    private int CountPoints(GestureResult result, PointFunction function)
    {
        int count = 0;
        for (int i = 0; i < result.pointSnapshots.Count; i++)
        {
            if (result.pointSnapshots[i].finalFunction == function)
                count++;
        }

        return count;
    }

    private void LogTurnSummary(
        GestureResult result,
        int attackCount,
        int defenseCount,
        int skillCount,
        int totalAttackDamage,
        int totalDefenseAdded,
        SkillExecutionReport skillReport)
    {
        if (!enableSummaryLog)
            return;

        StringBuilder points = new StringBuilder();
        for (int i = 0; i < result.pointSnapshots.Count; i++)
        {
            GesturePointSnapshot snap = result.pointSnapshots[i];
            if (i > 0)
                points.Append(" -> ");

            string skill = string.IsNullOrEmpty(snap.resolvedSkillId) ? "-" : snap.resolvedSkillId;
            points.Append($"[{snap.pointId}:{snap.finalFunction}:技能{skill}]");
        }

        string debuffText = (skillReport != null && skillReport.appliedDebuffs.Count > 0)
            ? string.Join(", ", skillReport.appliedDebuffs)
            : "-";

        int skillDamage = skillReport != null ? skillReport.totalDamageDealt : 0;
        int skillHeal = skillReport != null ? skillReport.totalHealDone : 0;
        int skillDefense = skillReport != null ? skillReport.totalDefenseAdded : 0;

        Debug.Log(
            "[總結]\n" +
            $"目前目標: {(target != null ? target.actorId : "None")}\n" +
            $"路徑: {points}\n" +
            $"攻擊點數={attackCount}（攻擊次數={attackCount}，總傷害={totalAttackDamage}）\n" +
            $"防禦點數={defenseCount}（本回合防禦加成={totalDefenseAdded}）\n" +
            $"技能點數={skillCount}（技能傷害={skillDamage}，技能治療={skillHeal}，技能防禦={skillDefense}，Debuff={debuffText}）\n" +
            $"本回合剩餘攻擊點累積={currentTurnAttackPointCount}");
    }
}