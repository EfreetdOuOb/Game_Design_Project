using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// 要比 CombatActor 早訂閱 OnTurnCleanup：炸彈引爆（吃玩家剩下的護盾）在護盾清零之前。
// 不固定的話，Unity 各物件 Start 的先後不一定，護盾能不能擋炸彈會變成隨機。
[DefaultExecutionOrder(-100)]
public class BattleBombManager : MonoBehaviour
{
    public static BattleBombManager Instance { get; private set; }

    private class BombState
    {
        public int pointId;
        public int remainingTurns;
        public bool touchedThisTurn;
        public bool delayed; // 每顆只能延一次
        public CombatActor owner; // 放炸彈的怪；玩家的埋雷是 null
    }

    [Header("炸彈數量上限")]
    [Tooltip("場上同時最多允許存在的炸彈數量")]
    [SerializeField] private int maxActiveBombs = 3;

    [Header("引爆傷害設定")]
    [SerializeField] private int damageOnTimerDetonate = 12;
    [SerializeField] private int damagePerBombOnPoiseBreak = 20;

    [Header("延緩設定")]
    [Tooltip("玩家碰到炸彈時，額外增加的回合數（在本回合正常倒數之前套用），每顆炸彈只生效一次")]
    [SerializeField] private int delayAmountOnTouch = 2;

    [SerializeField] private CombatActor playerActor;

    private readonly Dictionary<int, BombState> activeBombs = new Dictionary<int, BombState>();
    private bool subscribedToTurnManager;

    public event Action<int> OnBombDetonatedByTimer;
    public event Action<int, int, CombatActor> OnBombsConsumedForDamage; // bombCount, totalDamage, targetEnemy
    public event Action<int, int> OnBombRegistered;   // pointId, remainingTurns
    public event Action<int, int> OnBombTurnsChanged; // pointId, remainingTurns
    public event Action OnAllBombsCleared;

    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        SubscribeToTurnManager();
    }

    private void OnDisable()
    {
        UnsubscribeFromTurnManager();
    }

    private void OnDestroy()
    {
        UnsubscribeFromTurnManager();

        if (Instance == this)
            Instance = null;
    }

    private void SubscribeToTurnManager()
    {
        if (subscribedToTurnManager)
            return;

        if (TurnManager.Instance == null)
        {
            Debug.LogWarning("[炸彈] 找不到 TurnManager，無法訂閱 OnTurnCleanup，炸彈將不會倒數！");
            return;
        }

        TurnManager.Instance.OnTurnCleanup += ResolveTurn;
        subscribedToTurnManager = true;
        Debug.Log("[炸彈] 已成功訂閱 TurnManager.OnTurnCleanup");
    }

    private void UnsubscribeFromTurnManager()
    {
        if (!subscribedToTurnManager || TurnManager.Instance == null)
            return;

        TurnManager.Instance.OnTurnCleanup -= ResolveTurn;
        subscribedToTurnManager = false;
    }

    // 外部（例如 EnemyCombatAI）在放置炸彈前，先呼叫這個確認是否還有名額
    public bool CanRegisterMoreBombs()
    {
        return activeBombs.Count < maxActiveBombs;
    }

    public int MaxActiveBombs => maxActiveBombs;

    /// <summary>這隻怪目前還在場上的炸彈數（每隻怪有自己的同時上限）</summary>
    public int CountBombsOf(CombatActor owner) => activeBombs.Values.Count(b => b.owner == owner);

    /// <summary>手勢經過炸彈所在的點時，倒數延緩的回合數（說明文字用）</summary>
    public int DelayOnTouch => delayAmountOnTouch;
    /// <summary>敵人暈眩時，每顆打回去的傷害</summary>
    public int ReturnDamagePerBomb => damagePerBombOnPoiseBreak;

    /// <summary>一顆炸彈到期引爆時，對 target 造成的傷害（含遺物加成與易傷等倍率，還沒扣護盾）。</summary>
    public int PreviewSingleBombDamage(CombatActor target)
    {
        int damage = RelicManager.Instance != null
            ? RelicManager.Instance.ApplyBombDamageModifiers(damageOnTimerDetonate)
            : damageOnTimerDetonate;

        return target != null ? DamageCalculator.Calculate(new DamageRequest(null, target, damage)) : damage;
    }

    public bool RegisterBomb(int pointId, int initialTurns, CombatActor owner = null)
    {
        if (activeBombs.ContainsKey(pointId))
        {
            Debug.LogWarning($"[炸彈] pointId={pointId} 已存在炸彈，略過重複註冊");
            return false;
        }

        if (!CanRegisterMoreBombs())
        {
            Debug.Log($"[炸彈] 場上已達炸彈上限（{activeBombs.Count}/{maxActiveBombs}），無法再放置");
            return false;
        }

        activeBombs[pointId] = new BombState
        {
            pointId = pointId,
            remainingTurns = Mathf.Max(1, initialTurns),
            owner = owner,
            touchedThisTurn = false
        };

        Debug.Log($"[炸彈] 註冊炸彈 pointId={pointId}，倒數={initialTurns}（目前 {activeBombs.Count}/{maxActiveBombs}）");
        OnBombRegistered?.Invoke(pointId, activeBombs[pointId].remainingTurns);
        return true;
    }

    public void NotifyPointTouched(int pointId)
    {
        if (activeBombs.TryGetValue(pointId, out BombState bomb))
        {
            bomb.touchedThisTurn = true;
            Debug.Log($"[炸彈] pointId={pointId} 本回合被碰到" + (bomb.delayed ? "，已經延過" : "，倒數將延緩"));
        }
    }

    public void ClearAllBombs()
    {
        int clearedCount = activeBombs.Count;
        activeBombs.Clear();
        Debug.Log($"[炸彈] 戰鬥重置，清空 {clearedCount} 顆炸彈記錄");

        if (clearedCount > 0)
            OnAllBombsCleared?.Invoke();
    }

    private void ResolveTurn()
    {
        Debug.Log($"[炸彈] ResolveTurn 被呼叫，目前場上炸彈數={activeBombs.Count}");

        // 最後一隻敵人剛倒下時，死亡動畫還沒播完、戰鬥還沒判定勝利，回合就先清算了，炸彈不能再倒數
        if (CombatTargetQuery.FrontEnemy == null)
        {
            ClearAllBombs();
            return;
        }

        List<BombState> detonatedThisResolve = new List<BombState>();

        foreach (BombState bomb in activeBombs.Values.ToList())
        {
            // 第一步：先套用延緩加成
            int delay = DelayThisTurn(bomb);
            if (delay > 0)
            {
                bomb.remainingTurns += delay;
                bomb.delayed = true;
                Debug.Log($"[炸彈] pointId={bomb.pointId} 被延緩 +{delay}，暫時剩餘回合={bomb.remainingTurns}");
            }
            bomb.touchedThisTurn = false;

            // 第二步：最後才扣本回合的正常倒數（無論本回合是否被摸過都要扣）
            bomb.remainingTurns--;
            Debug.Log($"[炸彈] pointId={bomb.pointId} 倒數，最終剩餘回合={bomb.remainingTurns}");

            if (bomb.remainingTurns <= 0)
            {
                detonatedThisResolve.Add(bomb);
            }
            else
            {
                OnBombTurnsChanged?.Invoke(bomb.pointId, bomb.remainingTurns);
            }
        }

        foreach (BombState bomb in detonatedThisResolve)
        {
            DetonateByTimer(bomb);
        }
    }

    /// <summary>這回合結算時要加的延緩回合數（實際倒數和引爆預告共用）</summary>
    private int DelayThisTurn(BombState bomb)
    {
        return bomb.touchedThisTurn && !bomb.delayed ? delayAmountOnTouch : 0;
    }

    private void DetonateByTimer(BombState bomb)
    {
        activeBombs.Remove(bomb.pointId);

        int finalDamage = RelicManager.Instance != null
            ? RelicManager.Instance.ApplyBombDamageModifiers(damageOnTimerDetonate)
            : damageOnTimerDetonate;

        Debug.Log($"[炸彈] pointId={bomb.pointId} 倒數結束，引爆！（基礎傷害={damageOnTimerDetonate}，遺物加成後={finalDamage}）");
        int actualDamage = playerActor != null
            ? DamageCalculator.Deal(new DamageRequest(null, playerActor, finalDamage)).HpLoss
            : 0;
        CombatUI.Instance?.AppendBattleLog($"炸彈引爆，造成 {actualDamage} 傷害");

        OnBombDetonatedByTimer?.Invoke(bomb.pointId);
    }

    /// <summary>敵人暈眩時 bombCount 顆炸彈反打 target 的傷害（實際結算和預覽共用）</summary>
    public DamageRequest PoiseBreakDamage(int bombCount, CombatActor target)
    {
        return new DamageRequest(null, target, bombCount * damagePerBombOnPoiseBreak);
    }

    public void ConsumeAllBombsForDamage(CombatActor targetEnemy)
    {
        if (activeBombs.Count == 0)
        {
            Debug.Log("[炸彈] 敵人暈眩，但場上沒有未爆炸彈可利用");
            return;
        }

        int bombCount = activeBombs.Count;
        int totalDamage = PoiseBreakDamage(bombCount, targetEnemy).baseAmount;

        activeBombs.Clear();

        if (targetEnemy != null)
        {
            int actualDamage = DamageCalculator.Deal(PoiseBreakDamage(bombCount, targetEnemy)).HpLoss;
            Debug.Log($"[炸彈] 敵人暈眩，消耗 {bombCount} 顆未爆炸彈，造成 {actualDamage} 傷害");
            CombatUI.Instance?.AppendBattleLog($"{targetEnemy.actorId} 暈眩，{bombCount} 顆未爆炸彈反打造成 {actualDamage} 傷害");
        }

        OnBombsConsumedForDamage?.Invoke(bombCount, totalDamage, targetEnemy);
    }

    /// <summary>
    /// 預告：這回合結算時會引爆的炸彈，對 target 造成的傷害總和（吃完遺物與易傷等倍率，還沒扣護盾）。
    /// 規則和 ResolveTurn 一致：本回合被碰到且還沒延過的炸彈先延緩，再倒數 1。
    /// </summary>
    public int PreviewTimerDetonationDamage(CombatActor target)
    {
        if (target == null)
            return 0;

        int total = 0;
        foreach (BombState bomb in activeBombs.Values)
        {
            int remaining = bomb.remainingTurns + DelayThisTurn(bomb) - 1;
            if (remaining > 0)
                continue;

            int damage = RelicManager.Instance != null
                ? RelicManager.Instance.ApplyBombDamageModifiers(damageOnTimerDetonate)
                : damageOnTimerDetonate;

            total += DamageCalculator.Calculate(new DamageRequest(null, target, damage));
        }

        return total;
    }

    public bool HasBombAt(int pointId) => activeBombs.ContainsKey(pointId);
    public bool HasBeenDelayed(int pointId) => activeBombs.TryGetValue(pointId, out BombState bomb) && bomb.delayed;
    public int ActiveBombCount => activeBombs.Count;
    public IReadOnlyCollection<int> ActiveBombPointIds => activeBombs.Keys;

    /// <summary>放這顆炸彈的怪；沒有炸彈、或是玩家的埋雷回傳 null</summary>
    public CombatActor OwnerOf(int pointId) => activeBombs.TryGetValue(pointId, out BombState bomb) ? bomb.owner : null;

    public bool TryGetRemainingTurns(int pointId, out int remainingTurns)
    {
        if (activeBombs.TryGetValue(pointId, out BombState bomb))
        {
            remainingTurns = bomb.remainingTurns;
            return true;
        }

        remainingTurns = 0;
        return false;
    }
}