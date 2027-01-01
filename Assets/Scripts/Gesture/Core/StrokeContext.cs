using System;
using System.Collections.Generic;

/// <summary>「下一個」類技能（餘勁、回刃、相扣、蔓延）留給線上下一點的加成。</summary>
public struct NextPointBonus
{
    public int extraHits;
    public int extraDamage;
    public int extraShield;
    public int poison;
}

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

    /// <summary>整條線上的點（中心也在裡面）</summary>
    private IReadOnlyList<GesturePointSnapshot> path;
    private NextPointBonus queued;
    private int centerShield;
    private float centerShieldPointBonus;

    /// <summary>正在結算第幾個點（從 1 開始，中心也算一個）</summary>
    public int Order { get; private set; }
    private int lightOrdinal;

    /// <summary>上一回合那一筆走過的線段</summary>
    public ICollection<long> LastSegments { get; set; }
    /// <summary>埋雷：放一顆倒數 N 的炸彈。實際結算和預覽各自給做法。</summary>
    public Action<int> MinePlacer { get; set; }

    /// <summary>現在這個點拿到的「下一個」加成</summary>
    public NextPointBonus Incoming { get; private set; }
    /// <summary>現在這個點的光點加成（0 = 沒有）</summary>
    public float PointBonus => pointBonus;
    /// <summary>踩中光點時，層數、虛弱回合、技能削韌要乘的倍數</summary>
    public int LightFactor { get; private set; } = 1;
    /// <summary>順位和光點數字相同</summary>
    public bool OnLightOrder => lightOrdinal > 0 && Order == lightOrdinal;

    public void SetPath(IReadOnlyList<GesturePointSnapshot> points)
    {
        path = points;
    }

    /// <summary>開始結算第 order 個點</summary>
    public void BeginPoint(int order, float bonus, int ordinal)
    {
        Order = order;
        lightOrdinal = ordinal;
        Incoming = queued;
        queued = default;
        SetPointBonus(bonus);
    }

    /// <summary>線上緊接著的那一點是什麼；沒有就是 None</summary>
    public PointFunction NextFunction =>
        path != null && Order >= 0 && Order < path.Count && !path[Order].skipped && !path[Order].closing
            ? path[Order].finalFunction : PointFunction.None;

    public void QueueNext(NextPointBonus bonus)
    {
        queued.extraHits += bonus.extraHits;
        queued.extraDamage += bonus.extraDamage;
        queued.extraShield += bonus.extraShield;
        queued.poison += bonus.poison;
    }

    /// <summary>第一次過中心之前連了幾點；這一筆沒有過中心是 -1</summary>
    public int PointsBeforeCenter
    {
        get
        {
            for (int i = 0; path != null && i < path.Count; i++)
            {
                if (path[i].finalFunction == PointFunction.Transform)
                    return i;
            }

            return -1;
        }
    }

    /// <summary>第一次過中心的前後點數一樣多（均衡）</summary>
    public bool BalancedAroundCenter
    {
        get
        {
            int before = PointsBeforeCenter;
            if (before < 0)
                return false;

            int after = 0;
            for (int i = before + 1; i < path.Count; i++)
            {
                if (path[i].finalFunction != PointFunction.Transform && !path[i].closing)
                    after++;
            }

            return before == after;
        }
    }

    /// <summary>走到這個點的那一段，上回合也走過（方向不限）</summary>
    public bool OnLastSegment =>
        path != null && LastSegments != null && Order >= 2 && Order <= path.Count
        && LastSegments.Contains(Segment(path[Order - 2].pointId, path[Order - 1].pointId));

    public static long Segment(int a, int b)
    {
        return ((long)Math.Min(a, b) << 32) | (uint)Math.Max(a, b);
    }

    /// <summary>蓄能：過中心的那一刻得到護盾</summary>
    public void QueueCenterShield(int amount)
    {
        centerShield += amount;
        centerShieldPointBonus = pointBonus;
    }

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
        float previous = pointBonus;
        pointBonus = centerShieldPointBonus;
        ApplyMultiplier();
        if (centerShield > 0)
            CombatActionResolver.GrantShield(actor, centerShield);
        centerShield = 0;
        pointBonus = previous;
        ApplyMultiplier();
    }

    /// <summary>「單一個點」多加幾倍（光點 1 = 2 倍）。每結算一個點都要設一次，沒有加成就給 0。</summary>
    public void SetPointBonus(float bonus, bool lightHit = false)
    {
        LightFactor = lightHit ? 2 : 1;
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
        actor.ClearHitDamageBonus();
    }

    private void HandleHitDealt(DamageResult result)
    {
        HitsLanded++;
    }
}
