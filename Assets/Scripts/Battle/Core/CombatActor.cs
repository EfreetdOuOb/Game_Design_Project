using System;
using UnityEngine;
using System.Collections.Generic;

public class CombatActor : MonoBehaviour
{
    public const string VulnerableDebuffId = "Vulnerable";
    public const string WeakDebuffId = "Weak";
    public const string ParalysisDebuffId = "Paralysis";
    public const string PoisonDebuffId = "Poison";
    /// <summary>有易傷時，下一次受到的傷害乘上這個倍率（打中用掉 1 層）</summary>
    public const float VulnerableMultiplier = 2f;

    public class DebuffState
    {
        public string debuffId;
        public int stacks;
        /// <summary>剩餘回合；不會到期的狀態固定為 0</summary>
        public int remainingTurns;
    }

    private class RegenState
    {
        public int healPerTurn;
        public int remainingTurns;
    }

    [Header("Stats")]
    public string actorId = "Actor";
    public int maxHp = 100;
    public int attackPower = 10;
    public int defensePower = 5;

    [Header("Runtime")]
    public int currentHp = 100;
    [Tooltip("護盾：先吸收傷害並被扣掉，回合清算時歸零")]
    [UnityEngine.Serialization.FormerlySerializedAs("temporaryDefenseBonus")]
    public int shield = 0;
    [SerializeField] private List<DebuffState> debuffs = new List<DebuffState>();
    private readonly List<RegenState> regens = new List<RegenState>();

    [Header("虛弱設定")]
    [Tooltip("虛弱每層降低的輸出傷害比例")]
    [SerializeField] private float weakReductionPerStack = 0.2f;
    [Tooltip("虛弱能把輸出傷害壓到的最低比例")]
    [SerializeField] private float weakMinMultiplier = 0.2f;

    public IReadOnlyList<DebuffState> ActiveDebuffs => debuffs;
    /// <summary>每一層虛弱讓造成的傷害降低的比例（說明文字用）</summary>
    public float WeakReductionPerStack => weakReductionPerStack;
    public float WeakMinMultiplier => weakMinMultiplier;

    private readonly List<IStatModifier> statModifiers = new List<IStatModifier>();
    private int attackBuff;

    /// <summary>戰鬥中累積的攻擊力強化（敵人的「強化」招式），戰鬥重置時歸零</summary>
    public int AttackBuff => attackBuff;
    public event Action<int> OnAttackBuffed;

    public void AddAttackBuff(int amount)
    {
        if (amount <= 0)
            return;

        attackBuff += amount;
        Debug.Log($"[戰鬥] {actorId} 攻擊力強化 +{amount}（累計 +{attackBuff}）");
        OnAttackBuffed?.Invoke(amount);
    }

    /// <summary>
    /// 這一筆手勢的出手倍率（傷害與護盾共用），由 <see cref="StrokeContext"/> 在一筆之內設定，平常是 1。
    /// </summary>
    public float ActionMultiplier { get; set; } = 1f;

    /// <summary>這一筆之後每一下攻擊額外增加的基礎傷害（磨刃），一筆結束時歸零</summary>
    public int HitDamageBonus { get; private set; }

    /// <summary>一個攻擊點實際打多少（還沒吃倍率），畫面上的數字用這個</summary>
    public int AttackPointDamage => EffectiveAttackPower + HitDamageBonus;

    public void AddHitDamageBonus(int amount)
    {
        if (amount <= 0)
            return;

        HitDamageBonus += amount;
        OnHitDamageBonusGained?.Invoke(amount);
    }

    public void ClearHitDamageBonus() => HitDamageBonus = 0;

    // ---- 反震：這回合敵人的攻擊被完全擋下時打回去，一回合一次 ----

    /// <summary>可以打回去的傷害上限；0 = 沒有架起反震</summary>
    public int CounterCap { get; private set; }
    public float CounterMultiplier { get; private set; } = 1f;

    /// <summary>打回去的傷害是擋下那一下的幾倍（上限套在這之後）</summary>
    public float CounterRate { get; private set; } = 1f;

    public void ArmCounter(int cap, float multiplier, float rate)
    {
        CounterRate = Mathf.Max(CounterRate, rate);
        CounterCap = Mathf.Max(CounterCap, cap);
        CounterMultiplier = Mathf.Max(CounterMultiplier, multiplier);
    }

    public void ClearCounter()
    {
        CounterCap = 0;
        CounterMultiplier = 1f;
        CounterRate = 1f;
    }

    // ---- 毒 ----

    private bool poisonDormant;
    private bool poisonAmplified;

    public int PoisonStacks => GetDebuffStacks(PoisonDebuffId);

    /// <summary>潛伏：這回合毒不扣血也不減少，下回合的傷害 2 倍</summary>
    public void SuspendPoison() => poisonDormant = true;

    public bool PoisonDormant => poisonDormant;
    public bool PoisonAmplified => poisonAmplified;

    public void ClearPoison()
    {
        RemoveDebuff(PoisonDebuffId);
        poisonDormant = false;
        poisonAmplified = false;
    }

    /// <summary>敵人回合結束時的毒：扣「層數」的血（無視護盾），再少 1 層。回傳扣掉的血。</summary>
    public int TickPoison()
    {
        DebuffState state = FindDebuff(PoisonDebuffId);
        if (state == null || IsDead)
        {
            poisonDormant = false;
            poisonAmplified = false;
            return 0;
        }

        if (poisonDormant)
        {
            poisonDormant = false;
            poisonAmplified = true;
            return 0;
        }

        int damage = state.stacks * (poisonAmplified ? 2 : 1);
        poisonAmplified = false;
        state.stacks--;
        if (state.stacks <= 0)
            debuffs.Remove(state);

        CombatUI.Instance?.AppendBattleLog($"{actorId} 中毒");
        return DamageCalculator.Deal(new DamageRequest(null, this, damage, 1f, DamageFlags.IgnoreShield | DamageFlags.Raw)).HpLoss;
    }

    /// <summary>用掉 1 層狀態（易傷被打中時）</summary>
    public void ConsumeDebuffStack(string debuffId)
    {
        DebuffState state = FindDebuff(debuffId);
        if (state == null)
            return;

        state.stacks--;
        if (state.stacks <= 0)
            debuffs.Remove(state);
    }

    public int GetDebuffTurns(string debuffId)
    {
        DebuffState state = FindDebuff(debuffId);
        return state != null ? state.remainingTurns : 0;
    }

    /// <summary>戰鬥開始時呼叫：清掉只在單場戰鬥有效的增益</summary>
    public void ResetBattleBuffs()
    {
        HitDamageBonus = 0;
        ActionMultiplier = 1f;
    }

    // 有效攻擊／防禦 = 基礎數值 + 戰鬥中的強化 + 所有加成來源（技能升級、遺物…）。戰鬥結算一律用這兩個
    public int EffectiveAttackPower
    {
        get
        {
            int total = attackPower + attackBuff;
            for (int i = 0; i < statModifiers.Count; i++)
                total += statModifiers[i].AttackBonus;
            return Mathf.Max(0, total);
        }
    }

    public int EffectiveDefensePower
    {
        get
        {
            int total = defensePower;
            for (int i = 0; i < statModifiers.Count; i++)
                total += statModifiers[i].DefenseBonus;
            return Mathf.Max(0, total);
        }
    }

    public void AddStatModifier(IStatModifier modifier)
    {
        if (modifier != null && !statModifiers.Contains(modifier))
            statModifiers.Add(modifier);
    }

    public void RemoveStatModifier(IStatModifier modifier)
    {
        statModifiers.Remove(modifier);
    }

    public event Action OnDeath;
    public event Action<int> OnDamaged;

    // ---- 數值變化事件：給戰鬥回饋（跳字等）用，只通知「發生了什麼」，不影響任何數值 ----
    /// <summary>一次傷害結算完成（含被護盾吸收的量、是否完全擋下）</summary>
    public event Action<DamageResult> OnDamageResolved;
    /// <summary>實際回復了多少血</summary>
    public event Action<int> OnHealed;
    /// <summary>獲得了多少護盾</summary>
    public event Action<int> OnShieldGained;
    /// <summary>回合結算時，還沒用掉就消失的護盾量</summary>
    public event Action<int> OnShieldExpired;
    /// <summary>被施加 debuff：id、這次增加的層數、施加後剩餘回合</summary>
    public event Action<string, int, int> OnDebuffApplied;
    /// <summary>每一下攻擊的傷害提高了多少（磨刃）</summary>
    public event Action<int> OnHitDamageBonusGained;
    /// <summary>自己打中別人一下（含被護盾擋掉的），帶結算結果</summary>
    public event Action<DamageResult> OnHitDealt;

    /// <summary>只給 DamageCalculator 呼叫：自己出手打中目標後通知外界。</summary>
    public void NotifyHitDealt(DamageResult result)
    {
        OnHitDealt?.Invoke(result);
    }

    /// <summary>只給 DamageCalculator 呼叫：傷害結算完成後通知外界。</summary>
    public void NotifyDamageResolved(DamageResult result)
    {
        OnDamageResolved?.Invoke(result);
    }

    public bool IsDead { get; private set; }

    /// <summary>把另一個角色目前的戰鬥狀態整份抄過來（給預覽用的影子角色）。事件訂閱不抄。</summary>
    public void CopyStateFrom(CombatActor source)
    {
        actorId = source.actorId;
        maxHp = source.maxHp;
        currentHp = source.currentHp;
        IsDead = source.IsDead;
        attackPower = source.attackPower;
        defensePower = source.defensePower;
        shield = source.shield;
        attackBuff = source.attackBuff;
        HitDamageBonus = source.HitDamageBonus;
        ActionMultiplier = source.ActionMultiplier;
        weakReductionPerStack = source.weakReductionPerStack;
        weakMinMultiplier = source.weakMinMultiplier;
        CounterCap = source.CounterCap;
        CounterMultiplier = source.CounterMultiplier;
        CounterRate = source.CounterRate;
        poisonDormant = source.poisonDormant;
        poisonAmplified = source.poisonAmplified;

        debuffs.Clear();
        for (int i = 0; i < source.debuffs.Count; i++)
        {
            DebuffState state = source.debuffs[i];
            if (state != null)
                debuffs.Add(new DebuffState { debuffId = state.debuffId, stacks = state.stacks, remainingTurns = state.remainingTurns });
        }

        regens.Clear();
        for (int i = 0; i < source.regens.Count; i++)
            regens.Add(new RegenState { healPerTurn = source.regens[i].healPerTurn, remainingTurns = source.regens[i].remainingTurns });

        statModifiers.Clear();
        statModifiers.AddRange(source.statModifiers);
    }

    private void Awake()
    {
        currentHp = Mathf.Clamp(currentHp <= 0 ? maxHp : currentHp, 0, maxHp);
        IsDead = currentHp <= 0;

        // 傷害、回復、護盾等數值變化的跳字提示（預設版本，不用改 prefab）
        if (GetComponent<CombatFeedbackPresenter>() == null)
            gameObject.AddComponent<CombatFeedbackPresenter>();

        // 受傷、護盾、回血等的聲音（預設版本，不用改 prefab）
        if (GetComponent<CombatActorAudio>() == null)
            gameObject.AddComponent<CombatActorAudio>();
    }
    private void Start()  
{
    if (TurnManager.Instance != null)
    {
        TurnManager.Instance.OnTurnCleanup += ClearRoundDefense;
        TurnManager.Instance.OnTurnCleanup += TickDebuffs;
        TurnManager.Instance.OnTurnCleanup += TickRegen;
    }
    else
    {
        Debug.LogError($"[{actorId}] TurnManager.Instance 是 null，訂閱失敗！");
    }
}

    private void OnDestroy()
    {
        if (TurnManager.Instance != null)
        {
            TurnManager.Instance.OnTurnCleanup -= ClearRoundDefense;
            TurnManager.Instance.OnTurnCleanup -= TickDebuffs;
            TurnManager.Instance.OnTurnCleanup -= TickRegen;
        }
    }

    /// <summary>扣血最低只會扣到這裡（教學用）；0 = 不限制</summary>
    public int HpFloor { get; set; }

    /// <summary>
    /// 直接扣血並處理受傷／死亡事件，不做任何傷害計算。
    /// 只給 <see cref="DamageCalculator"/> 呼叫；要傷害一個角色請走 DamageCalculator.Deal。
    /// </summary>
    public int ApplyHpLoss(int amount)
    {
        if (IsDead)
            return 0;

        int loss = Mathf.Max(0, amount);
        currentHp = Mathf.Max(Mathf.Min(HpFloor, currentHp), currentHp - loss);
        if (loss > 0 && currentHp > 0)
            OnDamaged?.Invoke(loss);

        if (currentHp <= 0)
            MarkDead();

        return loss;
    }

    /// <summary>
    /// 護盾先吸收傷害，被吸收的部分會從護盾扣掉；回傳實際吸收量。
    /// 只給 <see cref="DamageCalculator"/> 呼叫。
    /// </summary>
    public int AbsorbWithShield(int damage)
    {
        int absorbed = Mathf.Clamp(damage, 0, shield);
        shield -= absorbed;
        return absorbed;
    }

    public void ResetToDefaultStats()
    {
        gameObject.SetActive(true);
        IsDead = false;
        currentHp = maxHp;
        shield = 0;
        attackBuff = 0;
        ResetBattleBuffs();
        debuffs.Clear();
        regens.Clear();
        poisonDormant = false;
        poisonAmplified = false;
        ClearCounter();
    }

    // 虛弱：降低這個角色「造成」的傷害。由 DamageCalculator 統一乘上。
    public float GetOutgoingDamageMultiplier()
    {
        int weakStacks = GetDebuffStacks(WeakDebuffId);
        if (weakStacks <= 0)
            return 1f;

        float multiplier = 1f - weakReductionPerStack * weakStacks;
        return Mathf.Clamp(multiplier, weakMinMultiplier, 1f);
    }

    // 持續回血（HoT）：每次回合清算時回復固定量，持續數回合
    public void AddRegen(int healPerTurn, int turns)
    {
        if (healPerTurn <= 0 || turns <= 0)
            return;

        regens.Add(new RegenState { healPerTurn = healPerTurn, remainingTurns = turns });
        Debug.Log($"[戰鬥] {actorId} 獲得持續回血，每回合 +{healPerTurn}，持續 {turns} 回合");
        CombatUI.Instance?.AppendBattleLog($"{actorId} 獲得持續回血（每回合 +{healPerTurn}，{turns} 回合）");
    }

    private void TickRegen()
    {
        for (int i = regens.Count - 1; i >= 0; i--)
        {
            RegenState regen = regens[i];
            int healed = Heal(regen.healPerTurn);
            if (healed > 0)
                CombatUI.Instance?.AppendBattleLog($"{actorId} 持續回血 +{healed}");

            regen.remainingTurns--;
            if (regen.remainingTurns <= 0)
                regens.RemoveAt(i);
        }
    }

    private void MarkDead()
    {
        if (IsDead)
        {
            return;
        }

        IsDead = true;
        currentHp = 0;
        OnDeath?.Invoke();
    }

    public int Heal(int amount)
    {
        int before = currentHp;
        currentHp = Mathf.Min(maxHp, currentHp + Mathf.Max(0, amount));
        int actual = currentHp - before;
        Debug.Log($"[戰鬥] {actorId} 回復 {actual}，HP={currentHp}/{maxHp}");
        if (actual > 0)
            OnHealed?.Invoke(actual);
        return actual;
    }

    public void AddShield(int amount)
    {
        shield += Mathf.Max(0, amount);
        Debug.Log($"[戰鬥] {actorId} 護盾 +{amount}，目前護盾={shield}");
        if (amount > 0)
            OnShieldGained?.Invoke(amount);
    }

    private void ClearRoundDefense()
    {
        int expired = shield;
        shield = 0;
        ClearCounter();
        if (expired > 0)
            OnShieldExpired?.Invoke(expired);
        Debug.Log($"[回合清算] {actorId} 護盾已清除");
    }

    public void ApplyDebuff(string debuffId, int stacks, int durationTurns)
    {
        if (string.IsNullOrEmpty(debuffId))
        {
            return;
        }

        StatusDefinition rule = CombatCatalog.GetStatus(debuffId);
        DebuffState state = FindDebuff(debuffId);
        int stacksBefore = state != null ? state.stacks : 0;

        if (state == null)
        {
            state = new DebuffState
            {
                debuffId = debuffId,
                stacks = rule.ClampStacks(Mathf.Max(1, stacks)),
                remainingTurns = rule.persistent ? 0 : Mathf.Max(1, durationTurns)
            };
            debuffs.Add(state);
        }
        else
        {
            state.stacks = rule.ClampStacks(state.stacks + Mathf.Max(1, stacks));
            if (!rule.persistent)
                state.remainingTurns = Mathf.Max(state.remainingTurns, durationTurns);
        }

        Debug.Log($"[戰鬥] {actorId} 被施加 Debuff：{debuffId}，層數={state.stacks}，剩餘回合={state.remainingTurns}");
        OnDebuffApplied?.Invoke(debuffId, state.stacks - stacksBefore, state.remainingTurns);
    }

    public void RemoveDebuff(string debuffId)
    {
        DebuffState state = FindDebuff(debuffId);
        if (state != null)
            debuffs.Remove(state);
    }

    private DebuffState FindDebuff(string debuffId)
    {
        for (int i = 0; i < debuffs.Count; i++)
        {
            if (debuffs[i] != null && debuffs[i].debuffId == debuffId)
                return debuffs[i];
        }

        return null;
    }

    public bool HasDebuff(string debuffId)
    {
        if (string.IsNullOrEmpty(debuffId) || debuffs == null)
        {
            return false;
        }

        for (int i = 0; i < debuffs.Count; i++)
        {
            if (debuffs[i] != null && debuffs[i].debuffId == debuffId)
            {
                return true;
            }
        }

        return false;
    }

    public int GetDebuffStacks(string debuffId)
    {
        if (string.IsNullOrEmpty(debuffId) || debuffs == null)
        {
            return 0;
        }

        for (int i = 0; i < debuffs.Count; i++)
        {
            if (debuffs[i] != null && debuffs[i].debuffId == debuffId)
            {
                return debuffs[i].stacks;
            }
        }

        return 0;
    }

    public float GetDamageMultiplierFromDebuffs()
    {
        return HasDebuff(VulnerableDebuffId) ? VulnerableMultiplier : 1f;
    }

    private void TickDebuffs()
    {
        for (int i = debuffs.Count - 1; i >= 0; i--)
        {
            if (CombatCatalog.GetStatus(debuffs[i].debuffId).persistent)
                continue;

            debuffs[i].remainingTurns--;
            if (debuffs[i].remainingTurns <= 0)
            {
                Debug.Log($"[回合清算] {actorId} Debuff 到期：{debuffs[i].debuffId}");
                debuffs.RemoveAt(i);
            }
        }
    }

    
}
