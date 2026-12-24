using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 技能書：列出玩家目前擁有的所有技能，左右兩頁各 3 個，超過就翻頁。內容直接讀 <see cref="PlayerSkillPool"/>，新技能不用另外登記。
/// 由 HUD 上的技能按鈕呼叫 <see cref="Open"/>。
/// 關閉：右上角 X、點書外面、Esc。翻頁：箭頭、點左右半邊書頁、滾輪、左右方向鍵。進場動效在同一個物件的 PanelIntroMotion。
/// </summary>
public class SkillListPanelUI : MonoBehaviour, IPointerClickHandler, IScrollHandler
{
    [SerializeField] private Text _countText;
    [SerializeField] private SkillBookRow _rowPrefab;
    [Tooltip("每一列擺放的位置，左頁 3 個再右頁 3 個")]
    [SerializeField] private RectTransform[] _slots;
    [SerializeField] private Button _previousButton;
    [SerializeField] private Button _nextButton;
    [SerializeField] private Text _pageText;
    [Tooltip("書本在畫面上的範圍；點在外面就關閉")]
    [SerializeField] private RectTransform _bookArea;

    private readonly List<SkillBookRow> rows = new List<SkillBookRow>();
    private readonly HashSet<string> newSkills = new HashSet<string>();
    private int page;

    private void Awake()
    {
        _previousButton.onClick.AddListener(() => ShowPage(page - 1));
        _nextButton.onClick.AddListener(() => ShowPage(page + 1));
    }

    public void Open()
    {
        PlayerSkillPool pool = PlayerSkillPool.Instance;
        if (pool == null)
            return;

        gameObject.SetActive(true);
        transform.SetAsLastSibling();
        TutorialUIControl.Instance?.NotifySkillBookOpened();

        // 這次打開期間「新」都留著；紅點現在就熄
        newSkills.Clear();
        int firstNew = -1;
        for (int i = 0; i < pool.Owned.Count; i++)
        {
            if (!pool.IsUnseen(pool.Owned[i].skillId))
                continue;

            newSkills.Add(pool.Owned[i].skillId);
            if (firstNew < 0)
                firstNew = i;
        }

        pool.MarkAllSeen();
        ShowPage(firstNew < 0 ? 0 : firstNew / _slots.Length);
    }

    public void Close()
    {
        gameObject.SetActive(false);
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
            return;

        if (keyboard.escapeKey.wasPressedThisFrame)
            Close();
        else if (keyboard.leftArrowKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame)
            ShowPage(page - 1);
        else if (keyboard.rightArrowKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame)
            ShowPage(page + 1);
    }

    // 書裡的列和空白處沒有自己的按鈕，點擊都會傳到這裡
    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left)
            return;

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_bookArea, eventData.position,
                eventData.pressEventCamera, out Vector2 point) || !_bookArea.rect.Contains(point))
        {
            Close();
            return;
        }

        ShowPage(point.x < _bookArea.rect.center.x ? page - 1 : page + 1);
    }

    public void OnScroll(PointerEventData eventData)
    {
        if (eventData.scrollDelta.y != 0f)
            ShowPage(eventData.scrollDelta.y > 0f ? page - 1 : page + 1);
    }

    private void ShowPage(int index)
    {
        PlayerSkillPool pool = PlayerSkillPool.Instance;
        int pageCount = Mathf.Max(1, Mathf.CeilToInt(pool.Owned.Count / (float)_slots.Length));
        page = Mathf.Clamp(index, 0, pageCount - 1);

        while (rows.Count < _slots.Length)
            rows.Add(Instantiate(_rowPrefab, _slots[rows.Count]));

        SkillUpgradeManager upgrades = SkillUpgradeManager.Instance;
        for (int i = 0; i < rows.Count; i++)
        {
            int skillIndex = page * _slots.Length + i;
            bool used = skillIndex < pool.Owned.Count;
            rows[i].gameObject.SetActive(used);
            if (!used)
                continue;

            SkillDefinition skill = pool.Owned[skillIndex];
            rows[i].Setup(SkillBarContent.FromSkill(skill, upgrades != null && upgrades.IsUpgraded(skill.skillId)),
                newSkills.Contains(skill.skillId));
        }

        _countText.text = "共 " + pool.Owned.Count + " 個";
        bool paged = pageCount > 1;
        _previousButton.gameObject.SetActive(paged && page > 0);
        _nextButton.gameObject.SetActive(paged && page < pageCount - 1);
        _pageText.gameObject.SetActive(paged);
        _pageText.text = (page + 1) + " / " + pageCount;
    }
}
