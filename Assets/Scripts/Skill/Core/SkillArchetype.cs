using System;

/// <summary>技能流派。可多選（一個技能可以同時屬於兩個流派）；Generic（通用）只出現在獎勵，不算任何流派。None = 不會出現在技能獎勵裡。</summary>
[Flags]
public enum SkillArchetype
{
    None = 0,
    [UnityEngine.InspectorName("破綻")] Expose = 1 << 0,
    [UnityEngine.InspectorName("破韌")] Break = 1 << 1,
    [UnityEngine.InspectorName("連擊")] Combo = 1 << 2,
    [UnityEngine.InspectorName("鐵壁")] Bulwark = 1 << 3,
    [UnityEngine.InspectorName("蝕毒")] Venom = 1 << 4,
    [UnityEngine.InspectorName("轉換")] Shift = 1 << 5,
    /// <summary>通用技能：刻意不放進 SkillArchetypes.All，流派動作和獎勵傾向才不會算到它</summary>
    [UnityEngine.InspectorName("通用")] Generic = 1 << 6
}

/// <summary>技能在流派裡負責的工作，用來檢查一個流派有沒有缺角色。</summary>
public enum SkillRole
{
    [UnityEngine.InspectorName("鋪墊")] Setup,
    [UnityEngine.InspectorName("放大")] Amplifier,
    [UnityEngine.InspectorName("收割")] Payoff,
    [UnityEngine.InspectorName("橋樑")] Bridge
}

public static class SkillArchetypes
{
    public static readonly SkillArchetype[] All =
    {
        SkillArchetype.Expose, SkillArchetype.Break, SkillArchetype.Combo,
        SkillArchetype.Bulwark, SkillArchetype.Venom, SkillArchetype.Shift
    };

    public static string DisplayName(SkillArchetype archetypes)
    {
        string text = string.Empty;
        for (int i = 0; i < All.Length; i++)
        {
            if ((archetypes & All[i]) == 0)
                continue;

            text += (text.Length > 0 ? "・" : string.Empty) + SingleName(All[i]);
        }

        if ((archetypes & SkillArchetype.Generic) != 0)
            text += (text.Length > 0 ? "・" : string.Empty) + "通用";

        return text;
    }

    public static string DisplayName(SkillRole role)
    {
        switch (role)
        {
            case SkillRole.Setup: return "鋪墊";
            case SkillRole.Amplifier: return "放大";
            case SkillRole.Payoff: return "收割";
            default: return "橋樑";
        }
    }

    private static string SingleName(SkillArchetype archetype)
    {
        switch (archetype)
        {
            case SkillArchetype.Expose: return "破綻";
            case SkillArchetype.Break: return "破韌";
            case SkillArchetype.Combo: return "連擊";
            case SkillArchetype.Bulwark: return "鐵壁";
            case SkillArchetype.Venom: return "蝕毒";
            case SkillArchetype.Shift: return "轉換";
            default: return string.Empty;
        }
    }
}
