using System.Collections.Generic;
using UnityEngine;

/// <summary>多怪同一回合共用的額度。某一隻抽招時問「這招還能不能出」，抽到後扣掉。</summary>
public sealed class EnemyTurnBudget
{
    /// <summary>同一回合所有敵人攻擊傷害的合計上限（沒算虛弱、易傷和護盾）</summary>
    public const int MaxTotalDamage = 30;

    private int attackersLeft;
    private int damageLeft = MaxTotalDamage;
    private bool heavyTaken;
    private bool interferenceTaken;

    /// <summary>這一隻一定要攻擊（第一回合被選中的那隻）</summary>
    public bool MustAttack { get; set; }

    /// <summary>這一隻有防禦招就出防禦（第一回合沒輪到攻擊的那幾隻）</summary>
    public bool PreferDefense { get; set; }

    public EnemyTurnBudget(int attackers)
    {
        attackersLeft = attackers;
    }

    public bool Allows(EnemyActionStep step, int damage)
    {
        if (damage > 0 ? attackersLeft <= 0 || damage > damageLeft : MustAttack)
            return false;

        return !IsHeavy(step) || !heavyTaken;
    }

    public void Take(EnemyActionStep step, int damage)
    {
        heavyTaken |= IsHeavy(step);
        if (damage <= 0)
            return;

        attackersLeft--;
        damageLeft -= damage;
    }

    /// <summary>搶這回合唯一的干擾名額；已經有別隻要用就回傳 false</summary>
    public bool TryTakeInterference()
    {
        if (interferenceTaken)
            return false;

        interferenceTaken = true;
        return true;
    }

    // 蓄力的下一回合一定重擊，所以和重擊共用一個名額
    private static bool IsHeavy(EnemyActionStep step) =>
        step.actionType == EnemyActionType.HeavyAttack || step.actionType == EnemyActionType.Charge;
}

/// <summary>
/// 多怪戰排下一回合：第一回合只有一隻攻擊、其他的能防禦就防禦；每回合最多一隻重擊、一隻用干擾，總傷害有上限。
/// 只剩一隻時照單怪的抽法，沒有限制。
/// </summary>
public static class EnemyGroupPlanner
{
    private static readonly List<EnemyCombatAI> order = new List<EnemyCombatAI>();

    public static void PlanFirstTurn(IReadOnlyList<EnemyCombatAI> enemies)
    {
        Shuffle(enemies);
        // 沒有防禦招的排最前面去攻擊，另一隻才能擺防禦
        int attacker = order.FindIndex(enemy => !enemy.HasDefense);
        if (attacker > 0)
            (order[0], order[attacker]) = (order[attacker], order[0]);
        EnemyTurnBudget budget = new EnemyTurnBudget(1) { MustAttack = true };
        foreach (EnemyCombatAI enemy in order)
        {
            enemy.ResetPlan();
            enemy.PlanNextTurn(budget);
            budget.MustAttack = false;
            budget.PreferDefense = true;
        }
    }

    public static void PlanNextTurn(IReadOnlyList<EnemyCombatAI> enemies)
    {
        if (enemies.Count == 1)
        {
            enemies[0].PlanNextTurn();
            return;
        }

        Shuffle(enemies);
        EnemyTurnBudget budget = new EnemyTurnBudget(int.MaxValue);
        // 不能換招的先排，額度才留得住
        foreach (EnemyCombatAI enemy in order)
        {
            if (enemy.NextActionIsFixed)
                enemy.PlanNextTurn(budget);
        }

        foreach (EnemyCombatAI enemy in order)
        {
            if (!enemy.HasPlan)
                enemy.PlanNextTurn(budget);
        }
    }

    // 順序打亂，額度才不會每次都被排最前面的那隻用掉
    private static void Shuffle(IReadOnlyList<EnemyCombatAI> enemies)
    {
        order.Clear();
        order.AddRange(enemies);
        for (int i = order.Count - 1; i > 0; i--)
        {
            int other = Random.Range(0, i + 1);
            (order[i], order[other]) = (order[other], order[i]);
        }
    }
}
