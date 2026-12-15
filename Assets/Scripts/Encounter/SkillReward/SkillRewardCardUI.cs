using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>技能獎勵的一張卡片：只負責顯示，點擊交回給 <see cref="SkillRewardPanelUI"/> 處理。</summary>
public class SkillRewardCardUI : MonoBehaviour
{
    [SerializeField] private Image _icon;
    [SerializeField] private Text _nameText;
    [SerializeField] private Text _archetypeText;
    [SerializeField] private Text _descriptionText;
    [SerializeField] private Text _ownedText;
    [SerializeField] private Button _chooseButton;
    [SerializeField] private Text _buttonLabel;
    [SerializeField] private CanvasGroup _group;

    public SkillDefinition Skill { get; private set; }

    public void Setup(SkillDefinition skill, int ownedInArchetype, Action<SkillRewardCardUI> onChoose)
    {
        Skill = skill;

        _icon.sprite = skill.icon;
        _icon.gameObject.SetActive(skill.icon != null);
        _nameText.text = skill.displayName;
        _archetypeText.text = SkillArchetypes.DisplayName(skill.archetype) + "流・" + SkillArchetypes.DisplayName(skill.role);
        _descriptionText.text = string.Join("\n", skill.DescribeLines(false));
        _ownedText.text = "已有同流派技能 " + ownedInArchetype + " 個";

        _chooseButton.onClick.RemoveAllListeners();
        _chooseButton.onClick.AddListener(() => onChoose(this));
        TooltipTrigger.Attach(gameObject, () => CombatTooltips.ForSkill(skill));
    }

    public void ShowResult(bool isChosen)
    {
        _chooseButton.interactable = false;
        _buttonLabel.text = isChosen ? "已獲得" : "未選擇";
        _group.alpha = isChosen ? 1f : 0.45f;
    }
}
