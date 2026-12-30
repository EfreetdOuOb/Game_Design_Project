using UnityEngine;

/// <summary>
/// 充能格（0～3）：九個點連滿得 1 格，重抽花 1 格，加倍花 3 格。每場戰鬥開始時歸零，不帶到下一場。
/// 由 <see cref="GestureCombatActionHandler"/> 自動掛在玩家身上。
/// </summary>
public class PlayerCharge : MonoBehaviour
{
    public const int Max = 3;
    public const int RerollCost = 1;
    public const int BoostCost = 3;
    public const float BoostMultiplier = 2f;

    public static PlayerCharge Instance { get; private set; }

    public int Current { get; private set; }

    /// <summary>加倍已經按下、等放開線才扣</summary>
    public bool BoostArmed { get; private set; }

    public float Multiplier => BoostArmed ? BoostMultiplier : 1f;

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
        if (Current < BoostCost)
            BoostArmed = false;
        OnChanged?.Invoke();
        return true;
    }

    public void ToggleBoost()
    {
        SetBoost(!BoostArmed);
    }

    public void SetBoost(bool armed)
    {
        armed &= Current >= BoostCost;
        if (BoostArmed == armed)
            return;

        BoostArmed = armed;
        OnChanged?.Invoke();
    }

    /// <summary>放開線：預備中的加倍在這裡扣格子，回傳這一筆的倍率</summary>
    public float CommitBoost()
    {
        if (!BoostArmed)
            return 1f;

        BoostArmed = false;
        return TrySpend(BoostCost) ? BoostMultiplier : 1f;
    }

    /// <summary>新的一場戰鬥、或開新遊戲</summary>
    public void ResetCharge()
    {
        Current = 0;
        BoostArmed = false;
        OnChanged?.Invoke();
    }
}
