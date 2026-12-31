using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 事件頁：文字和圖、右上角的生命與金幣、底下的選項紙條。
/// 選完之後原地換成一句結果，只剩「關閉」；面板被藏起來（偷看地圖）再打開不會重置。
/// </summary>
public class EventEncounterPanelUI : MonoBehaviour
{
    [SerializeField] private NodeContentManager _nodeContentManager;

    [Header("事件內容顯示")]
    [SerializeField] private UiDropCapText _eventText;
    [Tooltip("事件圖自帶白框；這裡只取框裡的畫，範圍在元件的 UV Rect")]
    [SerializeField] private RawImage _eventIcon;

    [Header("按鈕")]
    [Tooltip("只剩一顆按鈕時用的「關閉」")]
    [SerializeField] private Button _closeButton;
    [Tooltip("選項用的紙條（亮）")]
    [SerializeField] private Button _choicePrefab;
    [Tooltip("「離開」用的紙條（暗）")]
    [SerializeField] private Button _leavePrefab;

    [Header("骰子")]
    [SerializeField] private SoundCue _diceStopSound;

    private const float RowY = -309f;
    private const float RowCenterX = 100f;
    private const float ChoiceWidth = 600f;
    private const float LeaveWidth = 260f;
    private const float ButtonGap = 36f;
    private static readonly Vector2 StatusPosition = new Vector2(770f, 352f);
    private static readonly Color32 Ink = new Color32(0x2A, 0x1D, 0x0E, 0xFF);

    private readonly List<GameObject> row = new List<GameObject>();
    private Text status;
    private Text photoLabel;
    private EventDiceView dice;
    // 骰子贏了但金幣還沒飛到
    private int pendingGold;

    /// <summary>教學高亮用：事件的文字、圖和第一個選項；沒有選項可按時是空的</summary>
    public IEnumerable<RectTransform> TutorialRects()
    {
        if (row.Count == 0)
            yield break;

        yield return (RectTransform)_eventText.transform;
        yield return _eventIcon.rectTransform;
        yield return (RectTransform)row[0].transform;
    }

    /// <param name="textGold">純文字事件給的金幣，寫在結尾；0 就不寫</param>
    public void Display(EventDefinition definition, int textGold)
    {
        if (definition == null)
            return;

        Build();
        ClearRow();
        dice.Clear();
        _eventText.gameObject.SetActive(true);

        _eventIcon.texture = definition.icon != null ? definition.icon.texture : null;
        _eventIcon.enabled = definition.icon != null;
        photoLabel.text = definition.icon != null ? string.Empty : definition.photoLabel;

        RefreshStatus();

        if (definition.mandatory && !CanPickCorner())
        {
            ShowOutcome("石碑沒有反應。");
            return;
        }

        string content = definition.eventText;
        if (textGold > 0)
            content = content.TrimEnd() + "\n獲得 " + textGold + " 金幣";

        _eventText.SetText(content);

        if (!definition.HasEffect)
        {
            _closeButton.gameObject.SetActive(true);
            return;
        }

        BuildRow(definition);
    }

    public void OnClickNextStep()
    {
        _nodeContentManager?.CloseEventPanel();
    }

    public void OnClickViewMap()
    {
        // 擲到一半去看地圖：先結清，回來停在結果上
        if (dice != null)
            dice.Skip();

        _nodeContentManager?.OnClickViewMap();
    }

    private static bool CanPickCorner()
    {
        GesturePointRegistry registry = GesturePointRegistry.Instance;
        return registry != null && registry.SkillSlotCount < GesturePointRegistry.MaxSkillSlots;
    }

    private void BuildRow(EventDefinition definition)
    {
        _closeButton.gameObject.SetActive(false);

        float total = definition.choices.Count * (ChoiceWidth + ButtonGap) - ButtonGap
            + (definition.mandatory ? 0f : ButtonGap + LeaveWidth);
        float x = RowCenterX - total * 0.5f;

        foreach (EventChoice choice in definition.choices)
        {
            string blocked = _nodeContentManager.GetEventChoiceBlockReason(choice);
            string label = blocked == null
                ? choice.buttonText
                // 紙條只放得下兩行小字；顏色自己指定，停用的灰字在紙條上看不清楚
                : "<size=32><color=#3A2E22>" + choice.buttonText + "</color></size>\n<size=26><color=#7A140E>" + blocked + "</color></size>";

            EventChoice picked = choice;
            Button button = AddButton(_choicePrefab, label, x, ChoiceWidth, () => Choose(picked));
            button.interactable = blocked == null;
            x += ChoiceWidth + ButtonGap;
        }

        if (!definition.mandatory)
            AddButton(_leavePrefab, "離開", x, LeaveWidth, OnClickNextStep);
    }

    private Button AddButton(Button prefab, string label, float left, float width, UnityEngine.Events.UnityAction onClick)
    {
        Button button = Instantiate(prefab, _closeButton.transform.parent);
        RectTransform rect = (RectTransform)button.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(width, 120f);
        rect.anchoredPosition = new Vector2(left + width * 0.5f, RowY);

        Text text = button.GetComponentInChildren<Text>(true);
        text.text = label;
        text.fontSize = 40;
        text.lineSpacing = 0.8f;
        text.supportRichText = true;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;

        button.onClick.AddListener(onClick);
        row.Add(button.gameObject);
        return button;
    }

    private void ClearRow()
    {
        foreach (GameObject item in row)
        {
            item.SetActive(false);
            Destroy(item);
        }

        row.Clear();
    }

    private void Choose(EventChoice choice)
    {
        if (row.Count == 0 || !_nodeContentManager.TryPayEventChoice(choice))
            return;

        ClearRow();

        switch (choice.reward)
        {
            case EventRewardType.Heal:
                _nodeContentManager.HealFromEvent(choice.amount);
                RefreshStatus();
                ShowOutcome(choice.resultText);
                break;

            case EventRewardType.LearnSkill:
                _nodeContentManager.LearnSkillFromEvent();
                break;

            case EventRewardType.Dice:
                RefreshStatus();
                RollDice(choice);
                break;

            case EventRewardType.PickCorner:
                _nodeContentManager.PickCornerFromEvent();
                break;
        }
    }

    // 三顆各自擲；輸贏和金幣在這裡就決定，動畫只是演給玩家看
    private void RollDice(EventChoice choice)
    {
        int[] results = { Random.Range(1, 7), Random.Range(1, 7), Random.Range(1, 7) };
        bool won = results[0] + results[1] + results[2] >= choice.diceWinTotal;
        pendingGold = won ? choice.amount : 0;

        _eventText.gameObject.SetActive(false);
        RectTransform diceRect = (RectTransform)dice.transform;
        Vector2 goldPosition = diceRect.InverseTransformPoint(status.transform.position);
        goldPosition.x -= 60f;

        dice.Roll(results, won, goldPosition, _diceStopSound, () =>
        {
            if (pendingGold > 0)
                PlayerCurrency.Instance?.AddGold(pendingGold);

            pendingGold = 0;
            RefreshStatus();
            ShowOutcome(won ? choice.resultText : choice.loseText);
        });
    }

    private void ShowOutcome(string content)
    {
        _eventText.gameObject.SetActive(true);
        _eventText.SetText(content);
        _closeButton.gameObject.SetActive(true);
    }

    private void RefreshStatus()
    {
        CombatActor player = _nodeContentManager != null ? _nodeContentManager.PlayerActor : null;
        int gold = PlayerCurrency.Instance != null ? PlayerCurrency.Instance.CurrentGold : 0;
        status.text = (player != null ? "生命 " + player.currentHp + "／" + player.maxHp + "　" : string.Empty)
            + "金幣 " + gold;
    }

    private void Build()
    {
        if (status != null)
            return;

        RectTransform statusRect = UiPaint.Node("Status", transform, StatusPosition, new Vector2(700f, 60f));
        statusRect.pivot = new Vector2(1f, 0.5f);
        statusRect.anchoredPosition = StatusPosition;
        status = AddText(statusRect.gameObject, 36, TextAnchor.MiddleRight);

        // 放在相片紙上、事件圖的位置
        RectTransform iconRect = _eventIcon.rectTransform;
        RectTransform labelRect = UiPaint.Node("PhotoLabel", iconRect.parent, iconRect.anchoredPosition, iconRect.sizeDelta);
        photoLabel = AddText(labelRect.gameObject, 88, TextAnchor.MiddleCenter);

        RectTransform diceRect = UiPaint.Node("Dice", transform);
        diceRect.gameObject.SetActive(false);
        dice = diceRect.gameObject.AddComponent<EventDiceView>();
    }

    private static Text AddText(GameObject target, int size, TextAnchor alignment)
    {
        Text text = target.AddComponent<Text>();
        text.font = UiFonts.Bold;
        text.fontSize = size;
        text.color = Ink;
        text.alignment = alignment;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        return text;
    }
}
