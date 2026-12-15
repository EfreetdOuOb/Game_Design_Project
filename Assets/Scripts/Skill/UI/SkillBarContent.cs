using System;
using UnityEngine;

/// <summary>技能長條要顯示的內容。技能、強化項目都轉成這個，長條本身不用知道內容從哪裡來。</summary>
public class SkillBarContent
{
    public Sprite icon;
    public string title = string.Empty;
    public string tag = string.Empty;
    public string description = string.Empty;
    public Func<TooltipContent> tooltip;

    public static SkillBarContent FromSkill(SkillDefinition skill, bool upgraded = false)
    {
        return new SkillBarContent
        {
            icon = skill.icon,
            title = skill.displayName,
            tag = upgraded ? "已強化" : string.Empty,
            description = skill.GetDescription(upgraded),
            tooltip = () => CombatTooltips.ForSkill(skill)
        };
    }
}
