using UnityEngine;

/// <summary>
/// 冥想面板上「技能以外」的可升級項目（攻擊、防禦）的顯示資料。
/// skillId 填 SkillUpgradeManager.AttackUpgradeId / DefenseUpgradeId。
/// 一般技能不需要這個資產，強化內容直接取自技能資產。
/// </summary>
[CreateAssetMenu(menuName = "Game/Skill Upgrade", fileName = "SkillUpgrade_")]
public class SkillUpgradeDefinition : ScriptableObject
{
    [Tooltip("對應 SkillUpgradeManager 的旗標 id")]
    public string skillId;

    public string displayName;

    [Tooltip("升級效果說明，給玩家看")]
    [TextArea(2, 4)]
    public string upgradeDescription;

    public Sprite icon;
}
