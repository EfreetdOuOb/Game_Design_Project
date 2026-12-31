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

    /// <summary>懸浮說明用的規則文字</summary>
    public static string Rule(SkillArchetype style)
    {
        switch (style)
        {
            case SkillArchetype.Combo: return "線可以交叉 1 次，交叉的那一段連到時多打 1 下。";
            case SkillArchetype.Expose: return "連到一個點後，把線拖開再拖回同一點：這點不生效，換下一點 2 倍。再做一次取消。一筆限一次，中心不能用。";
            case SkillArchetype.Break: return "畫之前可以選光點數字的前一個或後一個，兩個順位都算。照順位連到光點時，韌性再 -1。";
            case SkillArchetype.Shift: return "中心可以過兩次。第二次之後換回攻擊，攻擊點 2 倍。";
            case SkillArchetype.Bulwark: return "最後連回起點，連到的每個點給 " + LoopShieldPerPoint + " 護盾。";
            case SkillArchetype.Venom: return "上回合的線留著。重走同一段，造成等於目前毒層數的傷害，毒不消耗，一筆最多 " + MaxReplays + " 段。";
            default: return string.Empty;
        }
    }
}
