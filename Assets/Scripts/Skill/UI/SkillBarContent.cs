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
        string description = skill.GetDescription(upgraded);
        SkillArchetype opened = StyleActions.OpenedBy(skill);
        if (opened != SkillArchetype.None)
        {
            string styles = string.Empty;
            foreach (SkillArchetype style in SkillArchetypes.All)
            {
                if ((opened & style) != 0)
                    styles += "「" + SkillArchetypes.DisplayName(style) + "」";
            }

            description += "\n<color=#FFC21A><b>選了就開放" + styles + "動作</b></color>";
        }

        string tag = SkillArchetypes.DisplayName(skill.archetype) + "｜" + skill.PositionName;
        return new SkillBarContent
        {
            icon = skill.icon,
            title = skill.displayName,
            tag = upgraded ? tag + "｜已強化" : tag,
            description = description,
            tooltip = () => CombatTooltips.ForSkill(skill)
        };
    }
}
