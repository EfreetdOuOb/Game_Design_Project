using System;
using UnityEngine;

/// <summary>冥想面板上一個可以強化的項目。技能由技能資產自動產生，攻擊／防禦由 SkillUpgradeDefinition 產生。</summary>
public class UpgradeOption
{
    public readonly string Id;
    public readonly string DisplayName;
    public readonly string Description;
    public readonly Sprite Icon;
    public readonly Func<TooltipContent> Tooltip;

    private UpgradeOption(string id, string displayName, string description, Sprite icon, Func<TooltipContent> tooltip)
    {
        Id = id;
        DisplayName = displayName;
        Description = description;
        Icon = icon;
        Tooltip = tooltip;
    }

    public static UpgradeOption FromStat(SkillUpgradeDefinition definition)
    {
        return new UpgradeOption(definition.skillId, definition.displayName, definition.upgradeDescription,
            definition.icon, () => CombatTooltips.ForUpgrade(definition));
    }

    /// <summary>技能沒有任何強化效果時回傳 null</summary>
    public static UpgradeOption FromSkill(SkillDefinition skill)
    {
        var lines = skill.DescribeUpgradeLines();
        return lines.Count == 0
            ? null
            : new UpgradeOption(skill.skillId, skill.displayName + "強化", string.Join("\n", lines),
                skill.icon, () => CombatTooltips.ForSkill(skill));
    }
}
