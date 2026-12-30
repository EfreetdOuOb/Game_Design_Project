/// <summary>
/// 「這一筆」的上下文：從第一個點結算到最後一個點，整筆共用同一份。
/// 技能靠它知道自己在一筆中的位置：前面打中幾下、過中心了沒、有沒有先蓄勢。
/// 由 <see cref="GestureCombatActionHandler"/> 在一筆開始時建立、結束時收掉。
/// </summary>
public class StrokeContext
{
    private readonly CombatActor actor;
    private float afterCenterBonus;
    private float pointBonus;
    private readonly float baseMultiplier;

    /// <summary>這一筆到目前為止打中敵人幾下（普攻、技能的每一下都算，被護盾擋掉也算）</summary>
    public int HitsLanded { get; private set; }

    /// <summary>是否已經過轉換點</summary>
    public bool PassedCenter { get; private set; }

    public StrokeContext(CombatActor actor, float baseMultiplier = 1f)
    {
        this.actor = actor;
        this.baseMultiplier = baseMultiplier;
        if (actor == null)
            return;

        actor.ActionMultiplier = baseMultiplier;
        actor.OnHitDealt += HandleHitDealt;
    }

    /// <summary>蓄勢：過中心之後，這一筆的傷害與護盾增加 bonus（0.5 = +50%）。已經過中心就沒有作用。</summary>
    public bool TryCharge(float bonus)
    {
        if (PassedCenter)
            return false;

        afterCenterBonus = UnityEngine.Mathf.Max(afterCenterBonus, bonus);
        return true;
    }

    public void EnterCenter()
    {
        if (PassedCenter)
            return;

        PassedCenter = true;
        ApplyMultiplier();
    }

    /// <summary>「單一個點」多加幾倍（光點 1 = 2 倍）。每結算一個點都要設一次，沒有加成就給 0。</summary>
    public void SetPointBonus(float bonus)
    {
        pointBonus = bonus;
        ApplyMultiplier();
    }

    private void ApplyMultiplier()
    {
        if (actor == null)
            return;

        float center = PassedCenter ? 1f + afterCenterBonus : 1f;
        actor.ActionMultiplier = baseMultiplier * center * (1f + pointBonus);
    }

    public void End()
    {
        if (actor == null)
            return;

        actor.OnHitDealt -= HandleHitDealt;
        actor.ActionMultiplier = 1f;
    }

    private void HandleHitDealt(DamageResult result)
    {
        HitsLanded++;
    }
}
