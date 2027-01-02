using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum EnemyActionType
{
    Attack,
    Defense,
    HeavyAttack,
    Combo,
    Heal,
    Empower,
    Charge,
    Wait    // 多怪時輪不到攻擊、又沒有別招可出。新類型一律加在最後面：prefab 存的是數字
}

[System.Serializable]
public class EnemyActionStep
{
    public EnemyActionType actionType = EnemyActionType.Attack;
    public string animationStateName = "";
    public float animationDuration = 0.3f;
    public GameObject intentIcon;
    [Header("抽招")]
    [Tooltip("抽到的權重；0 = 平常抽不到（例如蓄力後才用的重擊）。")]
    [Min(0f)] public float weight = 1f;
    [Tooltip("最多連續出幾次；0 = 照預設（一般攻擊 2、其他 1）。")]
    [Min(0)] public int maxInARow;
    [Tooltip("出手前先停多久（秒），讓重擊和一般攻擊看得出差別。")]
    [Min(0f)] public float windupPause;
    public int healAmount = 10;
    public int attackPowerIncrease = 2;

    [Header("攻擊類招式（Attack / HeavyAttack / Combo）")]
    [Tooltip("這個招式每一下的傷害 = 敵人攻擊力 × 這個倍率。每個招式獨立調整，不互相影響。")]
    public float damageMultiplier = 1f;
    [Tooltip("這個招式連續打幾下（連擊設 3，其餘通常是 1）。")]
    [Min(1)] public int hitCount = 1;
    [Tooltip("逐下指定攻擊動畫；第 N 格對應第 N 下。未填或超出列表時沿用上方動畫。")]
    public List<string> hitAnimationStateNames = new List<string>();
    [Tooltip("每一下的動畫播到幾成時出手（0～1）。0 = 用敵人的「出手比例」預設。")]
    [Range(0f, 1f)] public float releaseNormalizedTime;
    [Header("攻擊收尾動畫（選填）")]
    [Tooltip("所有攻擊段落完成後播放；留空時沿用原本最後一下後回 idle 的行為。")]
    public string finishAnimationStateName = "";
}

/// <summary>一個敵人招式「實際會發生什麼」的數值整理，給意圖數字與懸浮說明共用。</summary>
public struct IntentInfo
{
    public EnemyActionType type;
    /// <summary>攻擊類：每一下的傷害（吃完攻擊力、倍率、虛弱、易傷，還沒扣護盾）</summary>
    public int perHit;
    /// <summary>攻擊類：打幾下</summary>
    public int hits;
    /// <summary>防禦：獲得的護盾；回血：回復量；強化：攻擊力增加量</summary>
    public int amount;
    /// <summary>攻擊類的倍率（對照敵人攻擊力用）</summary>
    public float multiplier;
    /// <summary>圖示旁的短標籤，例如「12」「8×3」「+10」「攻+10」</summary>
    public string label;

    public bool IsAttack => type == EnemyActionType.Attack || type == EnemyActionType.HeavyAttack || type == EnemyActionType.Combo;
    public int TotalDamage => IsAttack ? perHit * hits : 0;
}

public class EnemyCombatAI : MonoBehaviour
{
    public CombatActor enemyActor;
    public CombatActor playerActor;
    [Tooltip("說明文字裡怎麼稱呼這隻怪")]
    public string displayName = "敵人";
    public float actionDelay = 0.4f;
    [Tooltip("敵人因暈眩跳過行動時，停下來給玩家看暈眩特效的時間（秒）")]
    public float stunBeatDuration = 1.0f;
    public string attackAnimationStateName = "Armature|攻擊";
    public string hitAnimationStateName = "Armature|受擊";
    public string idleAnimationStateName = "Armature|idle";
    public float attackAnimationDuration = 0.3f;
    [Tooltip("攻擊動畫播到幾成時出手（特效飛出去）。每個招式可以在「行動順序」裡個別覆寫。")]
    [Range(0.05f, 1f)] public float attackReleaseRatio = 0.6f;

    [Header("招式")]
    [Tooltip("第一回合一定出清單裡的第幾招（從 0 算）；-1 = 照權重抽。")]
    public int firstActionIndex = -1;
    [Tooltip("打開後不抽招，照清單順序循環（教學戰用）。")]
    public bool followSequenceOrder;
    [Tooltip("敵人會用的招式，照各招的權重抽。")]
    public List<EnemyActionStep> actionSequence = new List<EnemyActionStep>
    {
        new EnemyActionStep { actionType = EnemyActionType.Attack, animationStateName = "Armature|攻擊" },
        new EnemyActionStep { actionType = EnemyActionType.Defense, animationStateName = "" },
        new EnemyActionStep { actionType = EnemyActionType.HeavyAttack, animationStateName = "Armature|攻擊" }
    };

    [Header("炸彈放置設定")]
    [Tooltip("是否啟用此敵人的炸彈放置行為")]
    [SerializeField] private bool canPlaceBomb = true;

    [Tooltip("每次行動放置炸彈的機率（0 = 永不放置，1 = 必定放置）")]
    [SerializeField, Range(0f, 1f)] private float bombPlacementChance = 0.5f;

    [Tooltip("炸彈放置時的初始倒數回合數")]
    [SerializeField] private int bombInitialTurns = 3;

    [Tooltip("這隻怪同時在場的炸彈上限（全場上限另外由 BattleBombManager 控制）")]
    [SerializeField, Min(0)] private int maxBombs = 1;

    [Header("干擾：封點")]
    [Tooltip("是否會封住法陣上的一個點")]
    [SerializeField] private bool canSealPoint;
    [Tooltip("每次行動後封點的機率")]
    [SerializeField, Range(0f, 1f)] private float sealChance = 0.5f;

    [Header("干擾：移光")]
    [Tooltip("是否會讓光點在連過中心後移到對面")]
    [SerializeField] private bool canMoveLight;
    [SerializeField, Range(0f, 1f)] private float lightMoveChance = 0.5f;

    [Header("干擾：牆")]
    [Tooltip("是否會立牆。打開時牆和炸彈只骰一次，不會同一回合一起出現")]
    [SerializeField] private bool canRaiseWall;
    [SerializeField, Range(0f, 1f)] private float wallChance = 0.5f;

    private Animator animator;
    private EnemyHitAnimator animationController;
    private EffectVFX effectVFX;
    private EnemyPoise enemyPoise;
    private int currentActionIndex = -1;  // 下一次要出的招；-1 = 還沒抽
    private int sameActionStreak;         // 這一招已經連續抽到幾次
    private bool heavyForced;             // 剛蓄力完，下一招固定是重擊
    private bool waiting;                 // 多怪的出手限制讓這回合沒有招可出
    private bool skippedByStun;           // 這回合被暈眩跳過
    private readonly EnemyActionStep waitStep = new EnemyActionStep { actionType = EnemyActionType.Wait };
    private bool defensePreparedThisTurn;

    private void Awake()
    {
        animator = GetComponent<Animator>();
        enemyPoise = GetComponent<EnemyPoise>();
        effectVFX = GetComponent<EffectVFX>();
        if (effectVFX == null)
            effectVFX = GetComponentInChildren<EffectVFX>();
        if (effectVFX == null)
            effectVFX = GetComponentInParent<EffectVFX>();

        animationController = GetComponent<EnemyHitAnimator>();
        if (animationController == null)
        {
            animationController = gameObject.AddComponent<EnemyHitAnimator>();
        }

        animationController.hitAnimationStateName = hitAnimationStateName;
        animationController.idleAnimationStateName = idleAnimationStateName;

        // 強化招式的「閃光 + 跳字」表現（預設版本，不用改 prefab）
        if (GetComponent<EnemyBuffFeedback>() == null)
            gameObject.AddComponent<EnemyBuffFeedback>();

        // 打破韌性時炸彈反打：prefab 沒掛也補上（王原本漏了）
        if (enemyPoise != null && GetComponent<BombPoiseBridge>() == null)
            gameObject.AddComponent<BombPoiseBridge>();
    }

    private static readonly List<EnemyCombatAI> ActiveEnemies = new List<EnemyCombatAI>();

    /// <summary>目前啟用中的敵人（UI 預告傷害用，免得每幀去 Find）</summary>
    public static IReadOnlyList<EnemyCombatAI> Active => ActiveEnemies;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        ActiveEnemies.Clear();
    }

    private void OnEnable()
    {
        ActiveEnemies.Add(this);

        if (TurnManager.Instance != null)
            TurnManager.Instance.OnPlayerTurnStart += HandlePlayerTurnStart;
    }

    private void OnDisable()
    {
        ActiveEnemies.Remove(this);

        if (TurnManager.Instance != null)
            TurnManager.Instance.OnPlayerTurnStart -= HandlePlayerTurnStart;
    }

    /// <summary>
    /// 預告：這個敵人這回合出手會對玩家造成多少傷害（吃完虛弱、易傷等倍率，還沒扣護盾）。
    /// 暈眩中、無法行動、或這招不是攻擊類就回傳 0。
    /// </summary>
    public int PreviewDamageToPlayer()
    {
        if (!CanAct() || (enemyPoise != null && enemyPoise.IsStunned))
            return 0;

        EnemyActionStep step = GetCurrentAction();
        if (step.actionType != EnemyActionType.Attack
            && step.actionType != EnemyActionType.HeavyAttack
            && step.actionType != EnemyActionType.Combo)
            return 0;

        int perHit = DamageCalculator.Calculate(new DamageRequest(
            enemyActor, playerActor, enemyActor.EffectiveAttackPower, Mathf.Max(0f, step.damageMultiplier)));

        return perHit * Mathf.Max(1, step.hitCount);
    }

    // 防禦動作要在玩家出手之前生效，所以在玩家回合開始時先套用當前序列動作。
    private void HandlePlayerTurnStart()
    {
        if (!CanAct())
            return;

        if (enemyPoise != null && enemyPoise.IsStunned)
            return;

        defensePreparedThisTurn = false;
        EnemyActionStep current = GetCurrentAction();
        if (current.actionType == EnemyActionType.Defense && PrepareDefense())
            StartCoroutine(PlayActionAnimation(current)); // 上盾這一刻就擺出防禦動作，特效、聲音、跳字同一格
    }

    /// <summary>這回合要出的招式種類</summary>
    public EnemyActionType CurrentActionType => GetCurrentAction().actionType;

    public bool CanAct()
    {
        return enemyActor != null
            && playerActor != null
            && !playerActor.IsDead
            && enemyActor.currentHp > 0;
    }

    /// <summary>執行這回合的招式和干擾。下一回合要由呼叫的人接著用 <see cref="PlanNextTurn"/> 排。</summary>
    public IEnumerator ExecuteTurn()
    {
        if (!CanAct())
            yield break;

        if (enemyPoise != null && enemyPoise.IsStunned)
        {
            // 先停一拍，讓玩家看到暈眩（星星、變色）再扣掉暈眩回合；
            // 不然暈眩剛成立就在同一刻被消耗，特效根本來不及出現
            yield return new WaitForSeconds(stunBeatDuration);
            enemyPoise.TryConsumeStunTurn();

            // 被跳過的那一招和預告過的干擾都作廢
            heavyForced = false;
            skippedByStun = true;
            HasPlan = false;
            yield break;
        }

        EnemyActionStep actionStep = GetCurrentAction();
        EnsureInterferencePlan();
        yield return PerformAction(actionStep);

        // 出招時被打暈（反震、完全擋下），預告過的干擾一樣取消
        if (enemyActor.currentHp > 0 && (enemyPoise == null || !enemyPoise.IsStunned))
            yield return ExecuteInterferencePlan();

        heavyForced = actionStep.actionType == EnemyActionType.Charge;
        HasPlan = false;
    }

    // ---- 排下一回合 ----

    /// <summary>下一回合已經排好了（行動完到重新排之前是 false）</summary>
    public bool HasPlan { get; private set; }

    /// <summary>下一招不是用抽的：蓄力後的重擊、照清單順序的教學敵人</summary>
    public bool NextActionIsFixed => heavyForced || followSequenceOrder;

    /// <summary>開戰時清掉舊的安排</summary>
    public void ResetPlan()
    {
        currentActionIndex = -1;
        sameActionStreak = 0;
        heavyForced = waiting = skippedByStun = planRolled = HasPlan = false;
    }

    /// <summary>敵人行動完就排下一回合的招式和干擾，玩家回合一開始就看得到。</summary>
    /// <param name="budget">多怪共用的出手限制；null = 沒有限制</param>
    public void PlanNextTurn(EnemyTurnBudget budget = null)
    {
        if (!CanAct())
            return;

        // 還暈著的下回合不會出手，不佔別隻的額度
        if (enemyPoise != null && enemyPoise.IsStunned)
            budget = null;

        if (skippedByStun)
        {
            DrawNextAction(budget);
            RollInterferencePlan(budget);
        }
        else
        {
            RollInterferencePlan(budget);
            DrawNextAction(budget);
        }

        skippedByStun = false;
        HasPlan = true;
    }

    // 沒算虛弱：虛弱會在出手前過期，額度要用最痛的情況算
    private int PlannedDamage(EnemyActionStep step)
    {
        if (!IsStrike(step.actionType))
            return 0;

        return Mathf.RoundToInt(enemyActor.EffectiveAttackPower * Mathf.Max(0f, step.damageMultiplier)) * Mathf.Max(1, step.hitCount);
    }

    private static bool IsStrike(EnemyActionType type) =>
        type == EnemyActionType.Attack || type == EnemyActionType.HeavyAttack || type == EnemyActionType.Combo;

    private IEnumerator PerformAction(EnemyActionStep actionStep)
    {
        EnemyActionType action = actionStep.actionType;

        // 特效由各招式自己在生效那一格放（攻擊在命中、回血／強化在回血／加攻擊力、防禦在上盾），聲音和跳字才會同步
        switch (action)
        {
            case EnemyActionType.Defense:
                yield return ExecuteDefend(actionStep);
                break;
            case EnemyActionType.HeavyAttack:
            case EnemyActionType.Combo:
            case EnemyActionType.Attack:
                yield return ExecuteStrike(actionStep);
                break;
            case EnemyActionType.Heal:
                yield return ExecuteHeal(actionStep);
                break;
            case EnemyActionType.Empower:
                yield return ExecuteEmpower(actionStep);
                break;
            case EnemyActionType.Charge:
                yield return ExecuteCharge(actionStep);
                break;
            case EnemyActionType.Wait:
                yield return new WaitForSeconds(actionDelay);
                break;
            default:
                yield return ExecuteStrike(actionStep);
                break;
        }

        ApplyCounter();
    }

    // ---- 干擾：提前一回合決定 ----
    // 玩家回合看得到「下回合要做什麼」，敵人行動完才發生；打暈就取消。位置等發生時才挑。

    private bool planRolled, plannedWall, plannedBomb, plannedSeal, plannedLight;

    private void EnsureInterferencePlan()
    {
        if (!planRolled)
            RollInterferencePlan();
    }

    private bool alwaysInterfere;

    /// <summary>之後每回合一定放牆或炸彈（王的第二階段）。下一回合已經排好的話，干擾重骰一次。</summary>
    public void AlwaysInterfere()
    {
        alwaysInterfere = true;
        if (HasPlan)
            RollInterferencePlan();
    }

    // 牆和炸彈共用一次骰：先看牆，接著的區間才是炸彈，剩下的什麼都沒有
    private void RollInterferencePlan(EnemyTurnBudget budget = null)
    {
        planRolled = true;
        float roll = Random.value;
        plannedWall = canRaiseWall && roll < wallChance;
        float bombFrom = canRaiseWall ? wallChance : 0f;
        plannedBomb = !plannedWall && canPlaceBomb && roll < bombFrom + bombPlacementChance;
        if (alwaysInterfere && canRaiseWall)
        {
            // 把「什麼都沒有」的區間照比例分掉；炸彈放不下就改立牆
            float bombShare = canPlaceBomb && CanPlaceBombNow ? bombPlacementChance : 0f;
            plannedBomb = roll * (wallChance + bombShare) >= wallChance && bombShare > 0f;
            plannedWall = !plannedBomb;
        }
        plannedSeal = canSealPoint && Random.value < sealChance;
        plannedLight = canMoveLight && Random.value < lightMoveChance;

        bool any = plannedWall || plannedBomb || plannedSeal || plannedLight;
        if (any && budget != null && !budget.TryTakeInterference())
            plannedWall = plannedBomb = plannedSeal = plannedLight = false;
    }

    /// <summary>這隻怪會哪些干擾（常駐圖示用）：看機率有沒有填，新怪物不用另外登記</summary>
    public void CollectInterferenceAbilities(List<BoardInterference.Kind> kinds)
    {
        kinds.Clear();
        if (canSealPoint && sealChance > 0f)
            kinds.Add(BoardInterference.Kind.Seal);
        if (canRaiseWall && wallChance > 0f)
            kinds.Add(BoardInterference.Kind.Wall);
        if (canMoveLight && lightMoveChance > 0f)
            kinds.Add(BoardInterference.Kind.LightMove);
        if (canPlaceBomb && bombPlacementChance > 0f && maxBombs > 0)
            kinds.Add(BoardInterference.Kind.Bomb);
    }

    /// <summary>下回合要做的干擾；暈眩中（會取消）就沒有</summary>
    public void CollectPlannedInterference(List<BoardInterference.Kind> kinds)
    {
        kinds.Clear();
        if (!CanAct() || (enemyPoise != null && enemyPoise.IsStunned))
            return;

        EnsureInterferencePlan();
        if (plannedSeal)
            kinds.Add(BoardInterference.Kind.Seal);
        if (plannedWall)
            kinds.Add(BoardInterference.Kind.Wall);
        if (plannedLight)
            kinds.Add(BoardInterference.Kind.LightMove);
        if (plannedBomb && CanPlaceBombNow)
            kinds.Add(BoardInterference.Kind.Bomb);
    }

    private bool CanPlaceBombNow => BattleBombManager.Instance != null
        && BattleBombManager.Instance.CanRegisterMoreBombs()
        && BattleBombManager.Instance.CountBombsOf(enemyActor) < maxBombs;

    private IEnumerator ExecuteInterferencePlan()
    {
        if (plannedWall)
        {
            BoardInterference.RaiseWall(enemyActor, Random.Range(0, GestureBoardRules.WallSpots.Length));
            CombatUI.Instance?.AppendBattleLog($"{displayName}立起一道牆");
        }
        else if (plannedBomb)
        {
            yield return PlaceRandomBomb();
        }

        if (plannedSeal)
            SealRandomPoint(); // 放在炸彈之後，才不會封到剛放炸彈的點

        if (plannedLight)
        {
            BoardInterference.MoveLight(enemyActor);
            CombatUI.Instance?.AppendBattleLog($"{displayName}讓光點晃動起來");
        }
    }

    // 從下回合連得到的點裡挑一個：不含中心和炸彈點
    private void SealRandomPoint()
    {
        GesturePointRegistry registry = GesturePointRegistry.Instance;
        GestureActionRouter router = FindAnyObjectByType<GestureActionRouter>();
        if (registry == null)
            return;

        List<int> candidates = new List<int>();
        foreach (GesturePointRegistry.PointRule rule in registry.GetAllRules())
        {
            if (rule == null || rule.point == null || rule.isMiddlePoint)
                continue;
            if (BattleBombManager.Instance != null && BattleBombManager.Instance.HasBombAt(rule.pointId))
                continue;
            // 沒有技能的技能格本來就不能連
            if (rule.pointFunction == PointFunction.Skill && router != null && !router.TryGetSkillIdForPoint(rule.pointId, out _))
                continue;

            candidates.Add(rule.pointId);
        }

        if (candidates.Count == 0)
            return;

        int pointId = candidates[Random.Range(0, candidates.Count)];
        BoardInterference.Seal(enemyActor, pointId);
        CombatUI.Instance?.AppendBattleLog($"{displayName}封住了法陣點位 {pointId}");
    }

    /// <summary>招式的顯示名稱（意圖數字旁、懸浮說明用）</summary>
    public static string ActionName(EnemyActionType type)
    {
        switch (type)
        {
            case EnemyActionType.HeavyAttack: return "重擊";
            case EnemyActionType.Combo: return "連擊";
            case EnemyActionType.Defense: return "防禦";
            case EnemyActionType.Heal: return "回復";
            case EnemyActionType.Empower: return "強化";
            case EnemyActionType.Charge: return "蓄力";
            case EnemyActionType.Wait: return "觀望";
            default: return "攻擊";
        }
    }

    /// <summary>沒有圖示時，意圖只顯示文字的招式</summary>
    public static bool IsTextOnlyIntent(EnemyActionType type) => type == EnemyActionType.Charge || type == EnemyActionType.Wait;

    /// <summary>
    /// 整理某個招式實際的數值（目前狀態下）：攻擊類每下多少、打幾下；防禦／回血／強化的量。
    /// 數字用的是和實際結算同一套公式，所以會即時反映敵人的強化、玩家的易傷等。
    /// </summary>
    public IntentInfo DescribeIntent(EnemyActionStep step)
    {
        IntentInfo info = new IntentInfo { type = step.actionType, hits = 1, multiplier = 1f, label = string.Empty };
        if (enemyActor == null)
            return info;

        switch (step.actionType)
        {
            case EnemyActionType.Attack:
            case EnemyActionType.HeavyAttack:
            case EnemyActionType.Combo:
                info.multiplier = Mathf.Max(0f, step.damageMultiplier);
                info.hits = Mathf.Max(1, step.hitCount);
                info.perHit = playerActor != null && !playerActor.IsDead
                    ? DamageCalculator.Calculate(new DamageRequest(enemyActor, playerActor, enemyActor.EffectiveAttackPower, info.multiplier))
                    : Mathf.RoundToInt(enemyActor.EffectiveAttackPower * info.multiplier * enemyActor.GetOutgoingDamageMultiplier());
                info.label = info.hits > 1 ? (info.perHit + "×" + info.hits) : info.perHit.ToString();
                break;

            case EnemyActionType.Defense:
                info.amount = enemyActor.EffectiveDefensePower;
                info.label = "+" + info.amount;
                break;

            case EnemyActionType.Heal:
                info.amount = Mathf.Max(0, step.healAmount);
                info.label = "+" + info.amount;
                break;

            case EnemyActionType.Empower:
                info.amount = Mathf.Max(0, step.attackPowerIncrease);
                info.label = "攻+" + info.amount;
                break;

            case EnemyActionType.Charge:
                EnemyActionStep heavy = FindHeavyStep();
                if (heavy != null)
                    info.amount = DescribeIntent(heavy).TotalDamage;
                info.label = "蓄力";
                break;

            case EnemyActionType.Wait:
                info.label = ActionName(step.actionType);
                break;
        }

        return info;
    }

    private EnemyActionStep GetCurrentAction()
    {
        if (actionSequence == null || actionSequence.Count == 0)
        {
            return new EnemyActionStep
            {
                actionType = EnemyActionType.Attack,
                animationStateName = attackAnimationStateName,
                animationDuration = attackAnimationDuration
            };
        }

        if (waiting)
            return waitStep;

        if (currentActionIndex < 0 || currentActionIndex >= actionSequence.Count)
            DrawNextAction();

        return actionSequence[currentActionIndex];
    }

    public EnemyActionStep CurrentAction => GetCurrentAction();

    // ---- 抽招 ----

    private void DrawNextAction(EnemyTurnBudget budget = null)
    {
        waiting = false;
        if (actionSequence == null || actionSequence.Count == 0)
            return;

        for (int i = 0; i < actionSequence.Count; i++)
        {
            if (actionSequence[i] == null)
                actionSequence[i] = new EnemyActionStep();
        }

        int next = -1;
        if (budget != null && budget.PreferDefense && Allowed(budget, FindDefenseStep()))
            next = actionSequence.IndexOf(FindDefenseStep());
        else if (followSequenceOrder)
            next = (currentActionIndex + 1) % actionSequence.Count;
        else if (currentActionIndex < 0 && firstActionIndex >= 0 && firstActionIndex < actionSequence.Count
            && Allowed(budget, actionSequence[firstActionIndex]))
            next = firstActionIndex;
        else if (heavyForced)
            next = actionSequence.IndexOf(FindHeavyStep());

        if (next < 0)
            next = PickWeighted(true, budget);
        if (next < 0)
            next = PickWeighted(false, budget); // 能抽的都被連續上限擋掉：這次不管上限

        heavyForced = false;
        if (next < 0 && budget != null)
        {
            waiting = true;
            sameActionStreak = 0;
            return;
        }

        if (next < 0)
            next = 0;

        budget?.Take(actionSequence[next], PlannedDamage(actionSequence[next]));
        sameActionStreak = next == currentActionIndex ? sameActionStreak + 1 : 1;
        currentActionIndex = next;
    }

    private bool Allowed(EnemyTurnBudget budget, EnemyActionStep step) =>
        step != null && (budget == null || budget.Allows(step, PlannedDamage(step)));

    public bool HasDefense => FindDefenseStep() != null;

    private EnemyActionStep FindDefenseStep() =>
        actionSequence?.Find(step => step != null && step.actionType == EnemyActionType.Defense);

    private int PickWeighted(bool respectLimit, EnemyTurnBudget budget)
    {
        // 整張清單都沒填權重（Inspector 新增的格子是 0）時，當成每招一樣重
        bool anyWeight = false;
        foreach (EnemyActionStep step in actionSequence)
            anyWeight |= step.weight > 0f;

        float total = 0f;
        for (int i = 0; i < actionSequence.Count; i++)
            total += DrawWeight(i, anyWeight, respectLimit, budget);

        if (total <= 0f)
            return -1;

        float roll = Random.value * total;
        int picked = -1;
        for (int i = 0; i < actionSequence.Count; i++)
        {
            float weight = DrawWeight(i, anyWeight, respectLimit, budget);
            if (weight <= 0f)
                continue;

            picked = i;
            roll -= weight;
            if (roll < 0f)
                break;
        }

        return picked;
    }

    // 這一招現在抽得到的權重；抽不到回傳 0
    private float DrawWeight(int index, bool anyWeight, bool respectLimit, EnemyTurnBudget budget)
    {
        EnemyActionStep step = actionSequence[index];

        if (step.actionType == EnemyActionType.Heal && enemyActor != null && enemyActor.currentHp >= enemyActor.maxHp)
            return 0f;
        if (step.actionType == EnemyActionType.Charge && FindHeavyStep() == null)
            return 0f;
        if (respectLimit && index == currentActionIndex && sameActionStreak >= MaxInARow(step))
            return 0f;
        if (!Allowed(budget, step))
            return 0f;

        return anyWeight ? Mathf.Max(0f, step.weight) : 1f;
    }

    public static int MaxInARow(EnemyActionStep step)
    {
        if (step.maxInARow > 0)
            return step.maxInARow;

        return step.actionType == EnemyActionType.Attack ? 2 : 1;
    }

    private EnemyActionStep FindHeavyStep()
    {
        return actionSequence != null
            ? actionSequence.Find(step => step != null && step.actionType == EnemyActionType.HeavyAttack)
            : null;
    }

    /// <summary>上盾並放防禦特效（同一格）。這回合已經上過就不動，回傳 false。</summary>
    private bool PrepareDefense()
    {
        if (defensePreparedThisTurn || enemyActor == null)
            return false;

        if (effectVFX != null)
            effectVFX.PlayActionEffect(EnemyActionType.Defense);

        int added = CombatActionResolver.Defend(enemyActor);
        CombatUI.Instance?.AppendBattleLog($"{enemyActor.actorId} 擺出防禦姿態，+{added} 護盾");
        defensePreparedThisTurn = true;
        return true;
    }

    // 攻擊類招式共用：每一下傷害 = 攻擊力 × 該招式的 damageMultiplier，打 hitCount 下。
    // 各招式的傷害在 EnemyActionStep 上各自設定，不再寫死「重擊 2 倍、連擊 3 下」。
    private IEnumerator ExecuteStrike(EnemyActionStep actionStep)
    {
        int hits = Mathf.Max(1, actionStep.hitCount);
        float multiplier = Mathf.Max(0f, actionStep.damageMultiplier);
        string actionName = GetStrikeName(actionStep.actionType);
        bool hasFinishAnimation = !string.IsNullOrEmpty(actionStep.finishAnimationStateName);
        bool attackAnimationReturnedToIdle = true;
        int completedHits = 0;

        if (actionStep.windupPause > 0f)
            yield return new WaitForSeconds(actionStep.windupPause);

        for (int i = 0; i < hits; i++)
        {
            if (playerActor == null || playerActor.IsDead || (enemyPoise != null && enemyPoise.IsStunned))
                break;

            attackAnimationReturnedToIdle = i == hits - 1 && !hasFinishAnimation;

            // 揮到出手比例就出手：飛行 → 命中 → 扣血在背景跑，動畫照常播完
            string strikeLabel = hits > 1 ? $"{actionName} ({i + 1}/{hits})" : actionName;
            PendingStrike strike = null;
            strike = new PendingStrike(this, () => StrikeFlow(actionStep, multiplier, strikeLabel, () => strike.Hit = true));

            yield return PlayActionAnimation(
                actionStep,
                GetStrikeAnimationStateName(actionStep, i),
                attackAnimationReturnedToIdle,
                actionStep.releaseNormalizedTime > 0f ? actionStep.releaseNormalizedTime : attackReleaseRatio,
                strike.Release);

            // 前一下飛到、扣完血，下一下才開始
            yield return strike.Finish();

            if (strike.Hit)
                completedHits++;

            if (playerActor == null || playerActor.IsDead || (enemyPoise != null && enemyPoise.IsStunned))
                break;
        }

        if (enemyPoise != null && enemyPoise.IsStunned)
        {
            if (!attackAnimationReturnedToIdle && animationController != null)
                animationController.ReturnToIdle();
            yield break;
        }

        if (hasFinishAnimation && completedHits == hits)
        {
            yield return PlayActionAnimation(actionStep, actionStep.finishAnimationStateName);
        }
        else if (!attackAnimationReturnedToIdle && animationController != null)
        {
            animationController.ReturnToIdle();
        }

        yield return new WaitForSeconds(actionDelay);
    }

    // 出手聲 + 飛行 → 命中特效 + 扣血 → 命中停頓。strike.Hit 讓呼叫的人知道這一下有沒有打到。
    private IEnumerator StrikeFlow(EnemyActionStep actionStep, float multiplier, string label, System.Action markHit)
    {
        if (playerActor == null || playerActor.IsDead || (enemyPoise != null && enemyPoise.IsStunned))
            yield break;

        Transform target = playerActor.transform; // 出手那一刻鎖定目標
        if (effectVFX != null)
            yield return effectVFX.FlyAttack(target, actionStep.actionType == EnemyActionType.HeavyAttack ? 0.85f : 1f);

        if (playerActor == null || playerActor.IsDead)
            yield break;

        if (effectVFX != null)
            effectVFX.PlayActionEffect(actionStep.actionType, target);

        DealDamage(multiplier, label);
        markHit();
        yield return HitStop.Run(this, target);
    }

    private static string GetStrikeName(EnemyActionType type)
    {
        switch (type)
        {
            case EnemyActionType.HeavyAttack: return "重擊";
            case EnemyActionType.Combo: return "連擊";
            default: return "攻擊";
        }
    }

    private string GetStrikeAnimationStateName(EnemyActionStep actionStep, int hitIndex)
    {
        if (actionStep.hitAnimationStateNames != null
            && hitIndex < actionStep.hitAnimationStateNames.Count
            && !string.IsNullOrEmpty(actionStep.hitAnimationStateNames[hitIndex]))
        {
            return actionStep.hitAnimationStateNames[hitIndex];
        }

        return actionStep.animationStateName;
    }

    // 回血、強化：特效、聲音、跳字在動作開始同一格出現，動畫照常播完
    private IEnumerator ExecuteHeal(EnemyActionStep actionStep)
    {
        if (effectVFX != null)
            effectVFX.PlayActionEffect(EnemyActionType.Heal);
        int healAmount = Mathf.Max(0, actionStep.healAmount);
        int actualHealed = enemyActor.Heal(healAmount);
        CombatUI.Instance?.AppendBattleLog($"{enemyActor.actorId} 回血 {actualHealed} 點");

        yield return PlayActionAnimation(actionStep);
        yield return new WaitForSeconds(actionDelay);
    }

    private IEnumerator ExecuteEmpower(EnemyActionStep actionStep)
    {
        if (effectVFX != null)
            effectVFX.PlayActionEffect(EnemyActionType.Empower);
        int attackPowerIncrease = Mathf.Max(0, actionStep.attackPowerIncrease);
        enemyActor.AddAttackBuff(attackPowerIncrease);
        CombatUI.Instance?.AppendBattleLog($"{enemyActor.actorId} 強化攻擊力 +{attackPowerIncrease}（目前 {enemyActor.EffectiveAttackPower}）");

        yield return PlayActionAnimation(actionStep);
        yield return new WaitForSeconds(actionDelay);
    }

    // 蓄力：這回合不攻擊，下一招固定是重擊
    private IEnumerator ExecuteCharge(EnemyActionStep actionStep)
    {
        GetComponent<CombatFeedbackPresenter>()?.Announce("蓄力", CombatPalette.Damage);
        CombatUI.Instance?.AppendBattleLog($"{enemyActor.actorId} 正在蓄力");

        yield return PlayActionAnimation(actionStep);
        yield return new WaitForSeconds(actionDelay);
    }

    private IEnumerator PlayActionAnimation(
        EnemyActionStep actionStep,
        string stateNameOverride = null,
        bool returnToIdle = true,
        float releaseRatio = 1f,
        System.Action onRelease = null)
    {
        string stateName = !string.IsNullOrEmpty(stateNameOverride)
            ? stateNameOverride
            : actionStep != null ? actionStep.animationStateName : string.Empty;
        float duration = actionStep != null ? actionStep.animationDuration : 0f;

        if (string.IsNullOrEmpty(stateName))
            stateName = attackAnimationStateName;

        if (duration <= 0f)
            duration = attackAnimationDuration;

        if (animationController != null)
        {
            yield return animationController.PlayAttackAnimationAndWait(stateName, duration, returnToIdle, releaseRatio, onRelease);
        }
        else if (onRelease != null)
        {
            float releaseAt = duration * Mathf.Clamp01(releaseRatio);
            yield return new WaitForSeconds(releaseAt);
            onRelease();
            yield return new WaitForSeconds(duration - releaseAt);
        }
        else
        {
            yield return new WaitForSeconds(duration);
        }
    }

    private int counterDamage;

    private void ApplyCounter()
    {
        if (counterDamage <= 0)
            return;

        CombatUI.Instance?.AppendBattleLog($"反震：打回 {counterDamage} 傷害");
        DamageCalculator.Deal(new DamageRequest(null, enemyActor, counterDamage));
        counterDamage = 0;
    }

    private void DealDamage(float powerMultiplier, string actionName)
    {
        if (playerActor == null || playerActor.IsDead)
            return;

        DamageResult result = CombatActionResolver.Strike(enemyActor, playerActor, powerMultiplier);

        // 反震：整下被擋住就記下來，這一招打完再打回去（一回合一次）
        if (result.FullyBlocked && playerActor.CounterCap > 0 && counterDamage <= 0)
        {
            counterDamage = Mathf.RoundToInt(Mathf.Min(result.Calculated * playerActor.CounterRate, playerActor.CounterCap) * playerActor.CounterMultiplier);
            playerActor.ClearCounter();
        }

        // 每一下各自判斷：這一下被護盾完全吃掉，就扣敵人 1 點韌性
        if (result.FullyBlocked && enemyPoise != null)
        {
            enemyPoise.ReducePoise(1);
            CombatUI.Instance?.AppendBattleLog($"{enemyActor.actorId} 的攻擊被完全防禦，韌性 -1");
        }

        CombatUI.Instance?.AppendBattleLog($"{enemyActor.actorId} {actionName}玩家，造成 {result.HpLoss} 傷害");
    }

    // 防禦通常在玩家回合開始時就上好盾、播過動作了（見 HandlePlayerTurnStart），輪到自己時不再重播；
    // 那時沒上到才在這裡上盾並播動作
    private IEnumerator ExecuteDefend(EnemyActionStep actionStep)
    {
        bool raisedNow = PrepareDefense();
        defensePreparedThisTurn = false;
        if (raisedNow)
            yield return PlayActionAnimation(actionStep);
        yield return new WaitForSeconds(actionDelay);
    }

    private IEnumerator PlaceRandomBomb()
{
    if (BattleBombManager.Instance == null)
    {
        Debug.LogWarning("[炸彈] 場景中找不到 BattleBombManager，無法放置炸彈");
        yield break;
    }

    if (!BattleBombManager.Instance.CanRegisterMoreBombs())
    {
        Debug.Log($"[炸彈] 場上炸彈已達上限（{BattleBombManager.Instance.ActiveBombCount}/{BattleBombManager.Instance.MaxActiveBombs}），本回合放棄放置");
        yield break;
    }

    if (BattleBombManager.Instance.CountBombsOf(enemyActor) >= maxBombs)
    {
        Debug.Log($"[炸彈] {enemyActor.actorId} 場上的炸彈已達自己的上限（{maxBombs}），本回合放棄放置");
        yield break;
    }

    if (GesturePointRegistry.Instance == null)
    {
        Debug.LogWarning("[炸彈] 場景中找不到 GesturePointRegistry，無法放置炸彈");
        yield break;
    }

    List<int> availablePointIds = new List<int>();
    var rules = GesturePointRegistry.Instance.GetAllRules();

    for (int i = 0; i < rules.Count; i++)
    {
        var rule = rules[i];
        if (rule == null || rule.point == null)
            continue;

        if (BattleBombManager.Instance.HasBombAt(rule.pointId))
            continue;

        availablePointIds.Add(rule.pointId);
    }

    if (availablePointIds.Count == 0)
    {
        Debug.Log("[炸彈] 所有點位都已經有炸彈，無法再放置");
        yield break;
    }

    int chosenPointId = availablePointIds[Random.Range(0, availablePointIds.Count)];
    // 跳字和飛過去的光在下一個玩家回合、法陣放回來之後演
    BoardInterference.QueueBomb(enemyActor, chosenPointId);
    bool success = BattleBombManager.Instance.RegisterBomb(chosenPointId, bombInitialTurns, enemyActor);

    if (success)
    {
        CombatUI.Instance?.AppendBattleLog($"{enemyActor.actorId} 在法陣點位 {chosenPointId} 放置了炸彈");
        yield return new WaitForSeconds(actionDelay);
    }
}

}
