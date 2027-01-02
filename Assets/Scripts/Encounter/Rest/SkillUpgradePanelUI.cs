using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 冥想頁：列出攻擊、防禦和玩家擁有的所有技能，挑一個強化（每次休息只能強化一次）。
/// 技能清單直接讀 <see cref="PlayerSkillPool"/>，新技能會自己出現；已經強化過的排在最後、變淡。
/// 掛在冥想頁最外層的物件上，進場動效在同一個物件的 PanelIntroMotion。
/// </summary>
public class SkillUpgradePanelUI : MonoBehaviour
{
    [Tooltip("技能以外的強化項目（攻擊、防禦）。技能不用填，玩家擁有的技能會自動列出來。")]
    [SerializeField] private List<SkillUpgradeDefinition> _statUpgrades = new();
    [SerializeField] private SkillBarUI _barPrefab;
    [SerializeField] private ScrollRect _scroll;
    [Tooltip("長條右邊斜切的寬度，也是三角形按鈕的寬度")]
    [SerializeField] private float _slant = 130f;
    [SerializeField] private Text _hintText;
    [Tooltip("「返回」按鈕；確定按鈕照它複製")]
    [SerializeField] private Button _backButton;

    private readonly List<SkillBarUI> bars = new();
    private RestNodePanelUI owner;
    private bool usedThisVisit;
    private UiConfirmPair confirm;
    private UpgradeOption selectedOption;
    private SkillBarUI selectedBar;

    public void Open(RestNodePanelUI restPanel)
    {
        owner = restPanel;
        usedThisVisit = false;
        _hintText.text = "靜下心來，選擇一項強化（每次休息一次）";
        gameObject.SetActive(true);
        confirm ??= new UiConfirmPair(_backButton, Confirm);
        selectedOption = null;
        selectedBar = null;
        confirm.Set(true, false);
        Rebuild();
        FirstTimeHint.TryShowUpgrade(_scroll.viewport != null ? _scroll.viewport : (RectTransform)_scroll.transform);
    }

    public void Close()
    {
        FirstTimeHint.Close();
        Clear();
        gameObject.SetActive(false);
    }

    private void Rebuild()
    {
        Clear();

        List<UpgradeOption> options = CollectOptions();
        for (int i = 0; i < options.Count; i++)
        {
            UpgradeOption option = options[i];
            bool upgraded = IsUpgraded(option);
            SkillBarUI bar = Instantiate(_barPrefab, _scroll.content);
            if (upgraded)
            {
                bar.Setup(option.ToBarContent("已強化"), _slant);
                bar.SetDimmed();
            }
            else
            {
                bar.Setup(option.ToBarContent(), _slant, "選擇", () => Select(option, bar));
            }

            bar.PlayEnter(0.1f + 0.03f * i);
            bars.Add(bar);
        }

        _scroll.verticalNormalizedPosition = 1f;
    }

    private List<UpgradeOption> CollectOptions()
    {
        List<UpgradeOption> available = new();
        List<UpgradeOption> finished = new();

        void Add(UpgradeOption option)
        {
            if (option != null)
                (IsUpgraded(option) ? finished : available).Add(option);
        }

        foreach (SkillUpgradeDefinition definition in _statUpgrades)
        {
            if (definition != null)
                Add(UpgradeOption.FromStat(definition));
        }

        PlayerSkillPool pool = PlayerSkillPool.Instance;
        for (int i = 0; pool != null && i < pool.Owned.Count; i++)
            Add(UpgradeOption.FromSkill(pool.Owned[i]));

        available.AddRange(finished);
        return available;
    }

    private static bool IsUpgraded(UpgradeOption option)
    {
        return SkillUpgradeManager.Instance != null && SkillUpgradeManager.Instance.IsUpgraded(option.Id);
    }

    private void Select(UpgradeOption option, SkillBarUI bar)
    {
        if (usedThisVisit)
            return;

        selectedOption = option;
        selectedBar = bar;
        for (int i = 0; i < bars.Count; i++)
            bars[i].SetSelected(bars[i] == bar);
        confirm.Set(true, true);
    }

    private void Confirm()
    {
        if (selectedOption != null)
            Upgrade(selectedOption, selectedBar);
    }

    private void Upgrade(UpgradeOption option, SkillBarUI chosenBar)
    {
        if (usedThisVisit || SkillUpgradeManager.Instance == null || !SkillUpgradeManager.Instance.TryUpgrade(option.Id))
            return;

        usedThisVisit = true;
        confirm.Set(false, false);
        for (int i = 0; i < bars.Count; i++)
        {
            if (bars[i] == chosenBar)
                bars[i].ShowChosen("完成");
            else
                bars[i].ShowRejected(0.4f);
        }

        _hintText.text = "冥想完成：" + option.DisplayName;
        owner?.NotifyMeditateUsed();
    }

    private void Clear()
    {
        for (int i = 0; i < bars.Count; i++)
        {
            if (bars[i] != null)
                Destroy(bars[i].gameObject);
        }

        bars.Clear();
    }
}
