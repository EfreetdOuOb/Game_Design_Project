using System.Collections.Generic;

/// <summary>對戰鬥目標的唯讀查詢：身上有幾層負面狀態、場上還有誰活著。</summary>
public static class CombatTargetQuery
{
    public static EnemyPoise FindPoise(CombatActor target)
    {
        if (target == null)
            return null;

        EnemyPoise poise = target.GetComponent<EnemyPoise>();
        return poise != null ? poise : target.GetComponentInParent<EnemyPoise>();
    }

    /// <summary>所有負面狀態的層數總和，暈眩算一層</summary>
    public static int CountAfflictionStacks(CombatActor target)
    {
        if (target == null)
            return 0;

        int total = 0;
        IReadOnlyList<CombatActor.DebuffState> debuffs = target.ActiveDebuffs;
        for (int i = 0; i < debuffs.Count; i++)
        {
            if (debuffs[i] != null)
                total += debuffs[i].stacks;
        }

        EnemyPoise poise = FindPoise(target);
        if (poise != null && poise.IsStunned)
            total++;

        return total;
    }

    public static bool IsAlive(CombatActor actor)
    {
        return actor != null && !actor.IsDead && actor.currentHp > 0;
    }

    /// <summary>
    /// 目前「在場上」的敵人：一次只打一隻，依照隊伍順序還活著的第一隻就是牠。沒有敵人時是 null。
    /// 只有牠會行動、擺防禦、被玩家當成目標；後面的在等候，範圍技能還是打得到。
    /// </summary>
    public static EnemyCombatAI FrontEnemy
    {
        get
        {
            IReadOnlyList<EnemyCombatAI> active = EnemyCombatAI.Active;
            for (int i = 0; i < active.Count; i++)
            {
                if (active[i] != null && IsAlive(active[i].enemyActor))
                    return active[i];
            }

            return null;
        }
    }

    public static bool IsOnStage(CombatActor enemy)
    {
        EnemyCombatAI front = FrontEnemy;
        return front != null && front.enemyActor == enemy;
    }

    /// <summary>把存活的敵人（含等候中的）依隊伍順序填進 results（會先清空）</summary>
    public static void CollectAliveEnemies(List<CombatActor> results)
    {
        results.Clear();
        IReadOnlyList<EnemyCombatAI> active = EnemyCombatAI.Active;
        for (int i = 0; i < active.Count; i++)
        {
            if (active[i] != null && IsAlive(active[i].enemyActor))
                results.Add(active[i].enemyActor);
        }
    }

    public static int CountAliveEnemies()
    {
        int count = 0;
        IReadOnlyList<EnemyCombatAI> active = EnemyCombatAI.Active;
        for (int i = 0; i < active.Count; i++)
        {
            if (active[i] != null && IsAlive(active[i].enemyActor))
                count++;
        }

        return count;
    }
}
