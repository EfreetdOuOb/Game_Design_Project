using System.Collections.Generic;

/// <summary>流派動作：上場 4 個同流派就開放（同屬兩派的兩派都算），湊滿幾派就能用幾派。</summary>
public static class StyleActions
{
    public const int Required = 4;
    /// <summary>蝕毒：一筆最多引爆幾段舊線</summary>
    public const int MaxReplays = 2;
    /// <summary>鐵壁：連回起點時，連到的每個點給幾護盾</summary>
    public const int LoopShieldPerPoint = 2;
    /// <summary>鐵壁：至少連幾個不同的點才圍得起來</summary>
    public const int MinLoopPoints = 3;

    /// <summary>目前開放的流派。每次都重算，換掉技能後立刻關閉。</summary>
    public static SkillArchetype Open
    {
        get
        {
            SkillArchetype open = SkillArchetype.None;
            PlayerSkillPool pool = PlayerSkillPool.Instance;
            if (pool == null)
                return open;

            foreach (SkillArchetype style in SkillArchetypes.All)
            {
                int count = 0;
                for (int i = 0; i < pool.Lineup.Count; i++)
                {
                    if ((pool.Lineup[i].archetype & style) != 0)
                        count++;
                }

                if (count >= Required)
                    open |= style;
            }

            return open;
        }
    }

    /// <summary>多帶這個技能就會開放哪些流派動作。上場已滿（只會進備用）時沒有。</summary>
    public static SkillArchetype OpenedBy(SkillDefinition skill)
    {
        SkillArchetype opened = SkillArchetype.None;
        PlayerSkillPool pool = PlayerSkillPool.Instance;
        if (skill == null || pool == null || pool.Lineup.Count >= pool.LineupLimit || pool.Contains(skill.skillId))
            return opened;

        foreach (SkillArchetype style in SkillArchetypes.All)
        {
            if ((skill.archetype & style) == 0)
                continue;

            int count = 0;
            for (int i = 0; i < pool.Lineup.Count; i++)
            {
                if ((pool.Lineup[i].archetype & style) != 0)
                    count++;
            }

            if (count == Required - 1)
                opened |= style;
        }

        return opened;
    }

    /// <summary>懸浮說明用的規則文字</summary>
    public static string Rule(SkillArchetype style)
    {
        switch (style)
        {
            case SkillArchetype.Combo: return "每一筆的線可以交叉 1 次。連完交叉的那一段時，多打 1 下，傷害和攻擊點相同。";
            case SkillArchetype.Expose: return "每回合有一個點出現破綻圈。\n若從圈的缺口那一側連到它，它的傷害、護盾和毒變 3 倍。";
            case SkillArchetype.Break: return "畫線前，可以選光點數字的前一個或後一個，連對任一個都算。\n在對的順序連到光點時，敵人韌性再 -1。";
            case SkillArchetype.Shift: return "每一筆可以過中心 2 次。第二次過中心後，防禦點變回攻擊點，傷害 2 倍。\n兩次之間至少要連 2 個點。";
            case SkillArchetype.Bulwark: return "連過 " + MinLoopPoints + " 個以上不同的點後，可以連回起點收尾。這一筆每連到 1 個不同的點，獲得 " + LoopShieldPerPoint + " 點護盾。";
            case SkillArchetype.Venom: return "法陣會留著你上回合畫的線。重畫其中一段，造成等同目標毒層數的傷害，毒不會減少。\n每一筆最多 " + MaxReplays + " 段。";
            default: return string.Empty;
        }
    }
}
