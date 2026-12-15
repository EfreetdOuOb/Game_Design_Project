using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 冥想 → 技能升級面板：列出所有可升級項目，玩家挑一個升級（每次休息只能升一次）。
/// 已經升過級的項目會顯示「已強化」且不能再選。
/// </summary>
public class SkillUpgradePanelUI : MonoBehaviour
{
    [Header("顯示")]
    [Tooltip("冥想面板要開關的物件。留空的話會改為開關這個腳本自己所在的物件（不建議跟 RestNodePanelUI 共用同一個物件時留空）")]
    [SerializeField] private GameObject _panelRoot;

    [Header("升級清單")]
    [Tooltip("技能以外的強化項目（攻擊、防禦）。技能不用填，玩家擁有的技能會自動列出來。")]
    [SerializeField] private List<SkillUpgradeDefinition> _statUpgrades = new();
    [SerializeField] private SkillUpgradeSlotUI _slotPrefab;
    [SerializeField] private Transform _slotContainer;

    [Header("文字顯示")]
    [SerializeField] private Text _resultText;

    private readonly List<SkillUpgradeSlotUI> _spawnedSlots = new();
    private RestNodePanelUI _owner;
    private bool _usedThisVisit;

    public void Open(RestNodePanelUI owner)
    {
        _owner = owner;
        _usedThisVisit = false;

        SetPanelActive(true);

        if (_resultText != null)
            _resultText.text = "選擇一個技能強化";

        RebuildSlots();
    }

    public void OnClickClose()
    {
        Close();
    }

    // 給 RestNodePanelUI 在打開休息面板時呼叫，確保冥想子面板一開始是關的
    public void Close()
    {
        ClearSlots();
        SetPanelActive(false);
    }

    private void SetPanelActive(bool active)
    {
        if (_panelRoot != null)
            _panelRoot.SetActive(active);
        else
            gameObject.SetActive(active);
    }

    private void RebuildSlots()
    {
        ClearSlots();

        if (_slotPrefab == null || _slotContainer == null)
        {
            Debug.LogWarning("SkillUpgradePanelUI 缺少 Slot Prefab 或 Slot Container");
            return;
        }

        for (int i = 0; i < _statUpgrades.Count; i++)
        {
            if (_statUpgrades[i] != null)
                AddSlot(UpgradeOption.FromStat(_statUpgrades[i]));
        }

        PlayerSkillPool pool = PlayerSkillPool.Instance;
        for (int i = 0; pool != null && i < pool.Owned.Count; i++)
            AddSlot(UpgradeOption.FromSkill(pool.Owned[i]));
    }

    private void AddSlot(UpgradeOption option)
    {
        if (option == null)
            return;

        bool alreadyUpgraded = SkillUpgradeManager.Instance != null && SkillUpgradeManager.Instance.IsUpgraded(option.Id);
        SkillUpgradeSlotUI slot = Instantiate(_slotPrefab, _slotContainer);
        slot.Setup(option, alreadyUpgraded, this);
        _spawnedSlots.Add(slot);
    }


    private void ClearSlots()
    {
        for (int i = 0; i < _spawnedSlots.Count; i++)
        {
            if (_spawnedSlots[i] != null)
                Destroy(_spawnedSlots[i].gameObject);
        }

        _spawnedSlots.Clear();
    }

    public void TryUpgrade(UpgradeOption option, SkillUpgradeSlotUI slot)
    {
        if (option == null || _usedThisVisit)
            return;

        if (SkillUpgradeManager.Instance == null)
        {
            Debug.LogWarning("場景裡沒有 SkillUpgradeManager");
            return;
        }

        if (!SkillUpgradeManager.Instance.TryUpgrade(option.Id))
        {
            if (_resultText != null)
                _resultText.text = "這個技能已經強化過了";
            return;
        }

        _usedThisVisit = true;

        slot?.SetUpgraded(true);
        for (int i = 0; i < _spawnedSlots.Count; i++)
            _spawnedSlots[i]?.LockForThisVisit();

        if (_resultText != null)
            _resultText.text = $"「{option.DisplayName}」已強化";

        _owner?.NotifyMeditateUsed();
    }
}
