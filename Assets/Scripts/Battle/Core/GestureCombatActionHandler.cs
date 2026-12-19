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
    }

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

    public void BeginStroke()
    {
        EndStroke();
        activeStroke = new StrokeContext(self);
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
    }

    private void HandlePlayerTurnStart()
    {
        currentTurnAttackPointCount = 0;
        Debug.Log("[韌性判定] 玩家新回合開始，攻擊點累積已清空");

        if (!HasValidTarget())
            TargetFrontEnemy();
    }

    /// <summary>玩家點選敵人。只能選在場上的那一隻；一筆正在結算時也不能換目標。</summary>
    public bool TrySelectTarget(CombatActor newTarget)
    {
        if (activeStroke != null || !CombatTargetQuery.IsOnStage(newTarget))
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
        if (target == null || target.currentHp <= 0 || attackCount <= 0)
            return 0;

        // 一個攻擊點 = 出手一次；傷害多少完全由 self 的攻擊力決定
        int totalDamage = 0;
        for (int i = 0; i < attackCount; i++)
        {
            if (target == null || target.currentHp <= 0)
                break;

            totalDamage += CombatActionResolver.Strike(self, target).HpLoss;
        }

        return totalDamage;
    }

    private void AccumulateAttackPointsAndApplyPoise(int attackCount)
    {
        if (attackCount <= 0)
            return;

        if (target == null)
        {
            Debug.Log("[韌性判定] target 是 null，無法累積韌性扣除");
            return;
        }

        if (target.currentHp <= 0)
        {
            Debug.Log($"[韌性判定] {target.actorId} 已死亡，不進行韌性累積");
            return;
        }

        EnemyPoise poise = target.GetComponent<EnemyPoise>();
        if (poise == null)
            poise = target.GetComponentInParent<EnemyPoise>();

        if (poise == null)
        {
            Debug.LogWarning($"[韌性判定] 在 {target.actorId} 身上找不到 EnemyPoise");
            return;
        }

        currentTurnAttackPointCount += attackCount;
        Debug.Log($"[韌性判定] 本回合累積攻擊點 = {currentTurnAttackPointCount}");

        if (attackPointsPerPoiseDamage <= 0)
            attackPointsPerPoiseDamage = 3;

        int poiseDamage = currentTurnAttackPointCount / attackPointsPerPoiseDamage;

        if (poiseDamage <= 0)
        {
            Debug.Log($"[韌性判定] 尚未達到 {attackPointsPerPoiseDamage} 點攻擊，不扣韌性");
            return;
        }

        currentTurnAttackPointCount %= attackPointsPerPoiseDamage;

        Debug.Log($"[韌性判定] 達成扣韌性條件，扣除 {poiseDamage} 點韌性，剩餘累積攻擊點 = {currentTurnAttackPointCount}");

        poise.ReducePoise(poiseDamage);
        CombatUI.Instance?.AppendBattleLog($"{target.actorId} 因連續攻擊，韌性 -{poiseDamage}");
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
        skill.Execute(context);
        return report;
    }

    private SkillExecutionContext CreateSkillExecutionContext(string skillId, GestureResult result, SkillExecutionReport report)
    {
        CombatTargetQuery.CollectAliveEnemies(aliveEnemies);
        return new SkillExecutionContext
        {
            self = self,
            target = target,
            gestureResult = result,
            report = report,
            skillUpgraded = SkillUpgradeManager.Instance != null && SkillUpgradeManager.Instance.IsUpgraded(skillId),
            allEnemies = aliveEnemies,
            stroke = activeStroke
        };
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