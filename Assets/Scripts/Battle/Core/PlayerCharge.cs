using UnityEngine;

/// <summary>
/// 充能格（0～3）：九個點連滿得 1 格，重抽花 1 格，加倍花 3 格。跨戰鬥保留，開新遊戲歸零。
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
    /// <summary>這一局第一次存滿</summary>
    public event System.Action OnFirstFull;

    private bool fullAnnounced;

    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    public void Gain(int amount)
    {
        Current = Mathf.Min(Max, Current + Mathf.Max(0, amount));
        OnChanged?.Invoke();

        if (Current >= Max && !fullAnnounced)
        {
            fullAnnounced = true;
            OnFirstFull?.Invoke();
        }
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

    public void ResetForNewRun()
    {
        Current = 0;
        BoostArmed = false;
        fullAnnounced = false;
        OnChanged?.Invoke();
    }
}
