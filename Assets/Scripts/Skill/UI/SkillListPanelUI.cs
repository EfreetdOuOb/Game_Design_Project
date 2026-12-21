using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 技能一覽：列出玩家目前擁有的所有技能。內容直接讀 <see cref="PlayerSkillPool"/>，新技能不用另外登記。
/// 由 HUD 上的技能按鈕呼叫 <see cref="Open"/>；按關閉或 Esc 關掉。進場動效在同一個物件的 PanelIntroMotion。
/// </summary>
public class SkillListPanelUI : MonoBehaviour
{
    [SerializeField] private Text _countText;
    [SerializeField] private ScrollRect _scroll;
    [SerializeField] private SkillBarUI _barPrefab;
    [Tooltip("長條右邊斜切的寬度")]
    [SerializeField] private float _slant = 60f;

    public void Open()
    {
        if (PlayerSkillPool.Instance == null)
            return;

        gameObject.SetActive(true);
        transform.SetAsLastSibling();
        TutorialUIControl.Instance?.NotifySkillBookOpened();
        Rebuild(PlayerSkillPool.Instance);
    }

    public void Close()
    {
        gameObject.SetActive(false);
    }

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            Close();
    }

    private void Rebuild(PlayerSkillPool pool)
    {
        for (int i = _scroll.content.childCount - 1; i >= 0; i--)
            Destroy(_scroll.content.GetChild(i).gameObject);

        SkillUpgradeManager upgrades = SkillUpgradeManager.Instance;
        for (int i = 0; i < pool.Owned.Count; i++)
        {
            SkillDefinition skill = pool.Owned[i];
            SkillBarUI bar = Instantiate(_barPrefab, _scroll.content);
            bar.Setup(SkillBarContent.FromSkill(skill, upgrades != null && upgrades.IsUpgraded(skill.skillId)), _slant);
            bar.PlayEnter(0.1f + 0.03f * i);
        }

        _countText.text = "共 " + pool.Owned.Count + " 個，每回合隨機出現 4 個在法陣上";
        _scroll.verticalNormalizedPosition = 1f;
    }
}
