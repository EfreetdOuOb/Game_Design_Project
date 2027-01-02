using UnityEngine;

/// <summary>
/// 充能格（0～3）：中心以外的點連滿得 1 格，重抽花 1 格，淨化花 2 格。
/// 每場戰鬥重新累積，不帶到下一場；起始格數看遺物。
/// 由 <see cref="GestureCombatActionHandler"/> 自動掛在玩家身上。
/// </summary>
public class PlayerCharge : MonoBehaviour
{
    public const int Max = 3;
    public const int RerollCost = 1;
    public const int PurifyCost = 2;

    public static PlayerCharge Instance { get; private set; }

    public int Current { get; private set; }

    /// <summary>每場戰鬥開始時有幾格（沒有相關遺物是 0）</summary>
    public static int StartAmount =>
        RelicManager.Instance != null ? Mathf.Clamp(RelicManager.Instance.ApplyStartingChargeModifiers(0), 0, Max) : 0;

    public event System.Action OnChanged;
    private void Awake()
    {
        Instance = this;
    }

    // Start 在所有 Awake 之後執行，此時 TurnManager.Instance 已就緒
    private void Start()
    {
        if (TurnManager.Instance != null)
            TurnManager.Instance.OnBattleStart += ResetCharge;
    }

    private void OnDestroy()
    {
        if (TurnManager.Instance != null)
            TurnManager.Instance.OnBattleStart -= ResetCharge;

        if (Instance == this)
            Instance = null;
    }

    public void Gain(int amount)
    {
        Current = Mathf.Min(Max, Current + Mathf.Max(0, amount));
        OnChanged?.Invoke();
    }

    public bool TrySpend(int cost)
    {
        if (Current < cost)
            return false;

        Current -= cost;
        OnChanged?.Invoke();
        return true;
    }

    /// <summary>新的一場戰鬥、或開新遊戲</summary>
    public void ResetCharge()
    {
        Current = StartAmount;
        OnChanged?.Invoke();
    }
}
