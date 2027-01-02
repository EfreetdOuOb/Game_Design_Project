using System.Collections.Generic;
using System.Text.RegularExpressions;
using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 技能書（編排頁）：左頁是上場的技能和流派進度，右頁是備用的技能和選中技能的說明。
/// 拖曳把備用和上場交換；戰鬥中只能看。內容直接讀 <see cref="PlayerSkillPool"/>，新技能不用另外登記。
/// 由 HUD 上的技能按鈕呼叫 <see cref="Open()"/>。
/// 關閉：右上角 X、點書外面、Esc。備用超過 8 個時翻頁：箭頭、滾輪、左右方向鍵。進場動效在同一個物件的 PanelIntroMotion。
/// </summary>
public class SkillListPanelUI : MonoBehaviour, IPointerClickHandler, IScrollHandler
{
    [Tooltip("照 1920×1080 定稿圖排版的那一塊；內容用程式建在這裡面")]
    [SerializeField] private RectTransform _book;
    [SerializeField] private Button _previousButton;
    [SerializeField] private Button _nextButton;
    [SerializeField] private Text _pageText;
    [Tooltip("書本在畫面上的範圍；點在外面就關閉")]
    [SerializeField] private RectTransform _bookArea;

    public static readonly Color InkColor = new Color32(0x2A, 0x1D, 0x0E, 0xFF);
    public static readonly Color BrownColor = new Color32(0x7A, 0x5A, 0x3A, 0xFF);
    private static readonly Color RedColor = new Color32(0x74, 0x1A, 0x1A, 0xFF);
    private static readonly Color HintColor = new Color32(0xC1, 0x0E, 0x1A, 0xFF);
    private static readonly Color LineColor = new Color32(0xC9, 0xA8, 0x77, 0xFF);
    private static readonly Regex ColorTag = new Regex("<color=#[0-9A-Fa-f]{6,8}>(.*?)</color>", RegexOptions.Singleline);

    private const int ReservePerPage = 8;
    private const int ArchetypeBars = 4;

    private readonly HashSet<string> newSkills = new HashSet<string>();
    private readonly List<SkillBookTile> tiles = new List<SkillBookTile>();
    private PlayerSkillPool pool;
    private RectTransform content;
    private RectTransform detail;   // 選中技能的說明和提示，換選取時只重畫這一塊
    private string selectedId;
    private int page;

    // 拖曳中的狀態
    private SkillBookTile dragSource;
    private SkillBookTile dragTarget;
    private SkillBookEmptySlot dragSlot;
    private SkillBookEmptySlot firstEmptySlot;
    private RectTransform ghost;
    private int dragPointerId;

    private static bool InBattle
    {
        get
        {
            GameFlowController flow = GameFlowController.Instance;
            return flow != null && (flow.CurrentPhase == GamePhase.Battle || flow.CurrentPhase == GamePhase.BossBattle);
        }
    }

    private void Awake()
    {
        _previousButton.onClick.AddListener(() => ShowPage(page - 1));
        _nextButton.onClick.AddListener(() => ShowPage(page + 1));
    }

    public void Open()
    {
        Open(null);
    }

    /// <summary>打開並先選中指定的技能</summary>
    public void Open(string selectSkillId)
    {
        pool = PlayerSkillPool.Instance;
        if (pool == null)
            return;

        gameObject.SetActive(true);
        transform.SetAsLastSibling();

        // 這次打開期間「新」都留著；紅點現在就熄
        newSkills.Clear();
        string firstNew = null;
        for (int i = 0; i < pool.Owned.Count; i++)
        {
            string id = pool.Owned[i].skillId;
            if (!pool.IsUnseen(id))
                continue;

            newSkills.Add(id);
            if (firstNew == null)
                firstNew = id;
        }

        pool.MarkAllSeen();

        selectedId = selectSkillId ?? firstNew;
        if (selectedId == null || !pool.Contains(selectedId))
            selectedId = pool.Lineup.Count > 0 ? pool.Lineup[0].skillId : null;

        int reserveIndex = pool.GetReserve().FindIndex(s => s.skillId == selectedId);
        page = reserveIndex < 0 ? 0 : reserveIndex / ReservePerPage;

        pool.OnLineupChanged -= Refresh;
        pool.OnLineupChanged += Refresh;
        Refresh();
    }

    /// <summary>教學高亮用：某個技能的那一格；沒有是 null</summary>
    public RectTransform TileRect(string skillId)
    {
        foreach (SkillBookTile tile in tiles)
        {
            if (tile.SkillId == skillId)
                return (RectTransform)tile.transform.Find("Icon");
        }

        return null;
    }

    /// <summary>教學高亮用：上場的第一個空格；沒有是 null</summary>
    public RectTransform FirstEmptySlot => firstEmptySlot != null ? (RectTransform)firstEmptySlot.transform : null;

    public void Close()
    {
        gameObject.SetActive(false);
    }

    private void OnDisable()
    {
        CancelDrag();
        if (pool != null)
            pool.OnLineupChanged -= Refresh;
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

    // 書裡的空白處沒有自己的按鈕，點擊會傳到這裡。按下和放開都在書外面才關，拖出去放開不算
    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left || dragSource != null)
            return;

        if (!InBook(eventData.position, eventData.pressEventCamera) && !InBook(eventData.pressPosition, eventData.pressEventCamera))
            Close();
    }

    public void OnScroll(PointerEventData eventData)
    {
        if (eventData.scrollDelta.y != 0f)
            ShowPage(eventData.scrollDelta.y > 0f ? page - 1 : page + 1);
    }

    public void Select(string skillId)
    {
        selectedId = skillId;
        foreach (SkillBookTile tile in tiles)
            tile.SetRing(tile.SkillId == selectedId);
        BuildDetail();
    }

    private void ShowPage(int index)
    {
        if (dragSource != null || pool == null)
            return;

        int pageCount = PageCount(pool.GetReserve().Count);
        index = Mathf.Clamp(index, 0, pageCount - 1);
        if (index == page)
            return;

        page = index;
        Refresh();
    }

    private static int PageCount(int reserveCount)
    {
        return Mathf.Max(1, Mathf.CeilToInt(reserveCount / (float)ReservePerPage));
    }

    private bool InBook(Vector2 screenPoint, Camera eventCamera)
    {
        return RectTransformUtility.ScreenPointToLocalPointInRectangle(_bookArea, screenPoint, eventCamera, out Vector2 point)
            && _bookArea.rect.Contains(point);
    }

    // ---- 畫面 ----

    private void Refresh()
    {
        CancelDrag();
        if (content != null)
        {
            content.gameObject.SetActive(false);
            Destroy(content.gameObject);
        }

        tiles.Clear();
        detail = null;
        firstEmptySlot = null;
        content = Fill("Content", _book);
        content.SetSiblingIndex(1);   // 蓋在書的底圖上、翻頁鈕和 X 下面

        BuildLineup();
        BuildArchetypes();
        BuildReserve(pool.GetReserve());
        Line(content, 1052f, 641f, 640f);
        BuildDetail();
    }

    private void BuildLineup()
    {
        Header(332f, "上場", 906f, pool.Lineup.Count + "／" + pool.LineupLimit);
        Line(content, 326f, 201f, 580f);

        bool wide = pool.LineupLimit > PlayerSkillPool.DefaultLineupLimit;
        int columns = wide ? 5 : 4;
        float left = wide ? 376f : 392f;
        float step = wide ? 119f : 147f;
        float diameter = wide ? 92f : 104f;

        for (int i = 0; i < pool.LineupLimit; i++)
        {
            Vector2 position = new Vector2(left + step * (i % columns), -(284f + 196f * (i / columns)));
            if (i < pool.Lineup.Count)
                AddTile(pool.Lineup[i], true, position, step, diameter);
            else
                EmptySlot(position, diameter * 0.5f);
        }
    }

    private void BuildArchetypes()
    {
        Line(content, 326f, 641f, 580f);
        Label("ArchetypeTitle", content, new Vector2(331f, -675f), 26, InkColor, TextAnchor.MiddleLeft, "流派");

        // 只列上場裡有的流派，多的在前；同樣多的照固定順序
        List<KeyValuePair<SkillArchetype, int>> counts = new List<KeyValuePair<SkillArchetype, int>>();
        foreach (SkillArchetype archetype in SkillArchetypes.All)
        {
            int count = 0;
            for (int i = 0; i < pool.Lineup.Count; i++)
            {
                if ((pool.Lineup[i].archetype & archetype) != 0)
                    count++;
            }

            if (count == 0)
                continue;

            int at = counts.Count;
            while (at > 0 && counts[at - 1].Value < count)
                at--;
            counts.Insert(at, new KeyValuePair<SkillArchetype, int>(archetype, count));
        }

        for (int i = 0; i < counts.Count; i++)
        {
            float x = i % 2 == 0 ? 331f : 626f;
            float y = 721f + 52f * (i / 2);
            Label("Archetype_" + counts[i].Key, content, new Vector2(x, -y), 25, InkColor, TextAnchor.MiddleLeft,
                SkillArchetypes.DisplayName(counts[i].Key));
            Bars(new Vector2(x + 62f, -y), counts[i].Value);
        }

        Label("ArchetypeHint", content, new Vector2(331f, -880f), 22, BrownColor, TextAnchor.MiddleLeft,
            "上場 " + StyleActions.Required + " 個同流派，開放流派動作");
    }

    private void Bars(Vector2 position, int lit)
    {
        RectTransform node = Node("Bars" + lit, content, position, new Vector2(ArchetypeBars * 36f, 16f));
        UiPaint paint = node.gameObject.AddComponent<UiPaint>();
        paint.raycastTarget = false;
        float left = -node.sizeDelta.x * 0.5f;
        node.anchoredPosition += new Vector2(node.sizeDelta.x * 0.5f, 0f);
        paint.Paint = p =>
        {
            for (int i = 0; i < ArchetypeBars; i++)
            {
                float x = left + 36f * i;
                Vector2[] shape = { new Vector2(x, -8f), new Vector2(x + 8f, 8f), new Vector2(x + 34f, 8f), new Vector2(x + 26f, -8f) };
                if (i < lit)
                    p.Fill((Color32)RedColor, shape);
                else
                    p.Line((Color32)RedColor, 2.5f, shape, true);
            }
        };
        paint.SetVerticesDirty();
    }

    private void BuildReserve(List<SkillDefinition> reserve)
    {
        Header(1056f, "備用", 1690f, reserve.Count + " 個");
        Line(content, 1052f, 201f, 640f);

        int pageCount = PageCount(reserve.Count);
        page = Mathf.Clamp(page, 0, pageCount - 1);
        for (int i = page * ReservePerPage; i < reserve.Count && i < (page + 1) * ReservePerPage; i++)
        {
            int cell = i - page * ReservePerPage;
            AddTile(reserve[i], false, new Vector2(1126f + 160f * (cell % 4), -(284f + 196f * (cell / 4))), 160f, 104f);
        }

        bool paged = pageCount > 1;
        _previousButton.gameObject.SetActive(paged && page > 0);
        _nextButton.gameObject.SetActive(paged && page < pageCount - 1);
        _pageText.gameObject.SetActive(paged);
        _pageText.text = (page + 1) + " / " + pageCount;
    }

    private void BuildDetail()
    {
        if (detail != null)
        {
            detail.gameObject.SetActive(false);
            Destroy(detail.gameObject);
        }

        detail = Fill("Detail", content);
        SkillDefinition skill = selectedId != null ? pool.Find(selectedId) : null;
        if (skill != null)
        {
            Text title = Label("DetailName", detail, new Vector2(1056f, -683f), 36, InkColor, TextAnchor.MiddleLeft, skill.displayName);
            Label("DetailArchetype", detail, new Vector2(1056f + title.preferredWidth + 14f, -686f), 26, BrownColor,
                TextAnchor.MiddleLeft, SkillArchetypes.DisplayName(skill.archetype) + "｜" + skill.PositionName);

            SkillUpgradeManager upgrades = SkillUpgradeManager.Instance;
            string description = skill.GetDescription(upgrades != null && upgrades.IsUpgraded(skill.skillId));
            RectTransform box = Node("DetailDesc", detail, new Vector2(1374f, -777f), new Vector2(636f, 130f));
            Text text = box.gameObject.AddComponent<Text>();
            text.font = UiFonts.Bold;
            text.color = InkColor;
            text.alignment = TextAnchor.UpperLeft;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.lineSpacing = 1.05f;
            FitDescription(text, description);
            TooltipTrigger.Attach(box.gameObject, () => CombatTooltips.ForSkill(skill));
        }

        string hint = InBattle ? "戰鬥中不能編排" : pool.GetReserve().Count == 0 ? null
            : pool.Lineup.Count < pool.LineupLimit ? "拖至上場的空格即可上場" : "拖至上場的技能上即可交換";
        if (hint != null)
            Label("Hint", detail, new Vector2(1056f, -870f), 26, HintColor, TextAnchor.MiddleLeft, hint);
    }

    // 說明放不下就一級一級縮字；數字紅字加大
    private static void FitDescription(Text text, string description)
    {
        float height = text.rectTransform.rect.height;
        for (int size = 28; size >= 20; size--)
        {
            text.fontSize = size;
            text.text = ColorTag.Replace(description ?? string.Empty,
                "<size=" + Mathf.RoundToInt(size * 1.2f) + "><color=#741A1A>$1</color></size>");
            if (text.preferredHeight <= height)
                break;
        }
    }

    private void AddTile(SkillDefinition skill, bool inLineup, Vector2 position, float width, float diameter)
    {
        SkillUpgradeManager upgrades = SkillUpgradeManager.Instance;
        SkillBookTile tile = SkillBookTile.Create(this, content, position, width, diameter, skill, inLineup,
            newSkills.Contains(skill.skillId), upgrades != null && upgrades.IsUpgraded(skill.skillId));
        tile.SetRing(skill.skillId == selectedId);
        tiles.Add(tile);
    }

    private void Header(float x, string title, float countRight, string count)
    {
        Label("Title_" + title, content, new Vector2(x, -166f), 46, RedColor, TextAnchor.MiddleLeft, title);
        Label("Count_" + title, content, new Vector2(countRight, -170f), 28, BrownColor, TextAnchor.MiddleRight, count);
    }

    private static void Line(Transform parent, float x, float y, float width)
    {
        RectTransform rect = Node("Line", parent, new Vector2(x + width * 0.5f, -y), new Vector2(width, 3f));
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = LineColor;
        image.raycastTarget = false;
    }

    // 空格可以接住從備用拖來的技能；有備用時第一個空格寫出做法
    private void EmptySlot(Vector2 position, float radius)
    {
        RectTransform node = DashedCircle(position, radius);
        Image hit = node.gameObject.AddComponent<Image>();
        hit.color = Color.clear;
        SkillBookEmptySlot slot = SkillBookEmptySlot.Attach(node, radius);
        if (firstEmptySlot != null)
            return;

        firstEmptySlot = slot;
        if (pool.GetReserve().Count > 0 && !InBattle)
        {
            Text label = Label("DropHint", node, Vector2.zero, 18, BrownColor, TextAnchor.MiddleCenter, "將技能拖至\n此處上場", true);
            label.rectTransform.sizeDelta = new Vector2(radius * 2f, radius * 2f);
        }
    }

    private RectTransform DashedCircle(Vector2 position, float radius)
    {
        RectTransform node = Node("Empty", content, position, new Vector2(radius * 2f, radius * 2f));
        // 虛線畫在子物件上：同一個物件只能有一個圖形，母物件要留給接拖曳的範圍
        RectTransform ring = LocalNode("Dashes", node, Vector2.zero, node.sizeDelta);
        UiPaint paint = ring.gameObject.AddComponent<UiPaint>();
        paint.raycastTarget = false;
        paint.Paint = p =>
        {
            for (int i = 0; i < 16; i++)
                p.Line(UiPaint.Hex(0x7A5A3A, 0.4f), 3f, UiPaint.Arc(Vector2.zero, radius - 3f, i * 22.5f, i * 22.5f + 12f), false, false);
        };
        paint.SetVerticesDirty();
        return node;
    }

    // ---- 拖曳交換 ----

    public void BeginDrag(SkillBookTile source, PointerEventData eventData)
    {
        if (dragSource != null || eventData.button != PointerEventData.InputButton.Left
            || InBattle || pool.GetReserve().Count == 0)
            return;

        Select(source.SkillId);
        dragSource = source;
        dragPointerId = eventData.pointerId;
        dragSource.SetRing(false);
        dragSource.SetFaded(true);

        float size = source.Diameter * 1.1f;
        ghost = Node("Ghost", _book, dragSource.GetComponent<RectTransform>().anchoredPosition, new Vector2(size, size));
        UiShape shadow = UiShape.Create("Shadow", ghost);
        shadow.Set(UiShape.Circle(size * 0.5f, new Vector2(7f, -8f)), new UiShape.Band(new Color32(0x2A, 0x1D, 0x0E, 0x55)));
        RectTransform iconRect = LocalNode("Icon", ghost, Vector2.zero, new Vector2(size, size));
        Image image = iconRect.gameObject.AddComponent<Image>();
        image.sprite = dragSource.Icon;
        image.preserveAspect = true;
        image.raycastTarget = false;
        MoveGhost(eventData);
    }

    public void Drag(SkillBookTile source, PointerEventData eventData)
    {
        if (dragSource == null || eventData.pointerId != dragPointerId)
            return;

        MoveGhost(eventData);
        SetDragTarget(TargetAt(eventData));
        SetDragSlot(SlotAt(eventData));
    }

    public void EndDrag(SkillBookTile source, PointerEventData eventData)
    {
        if (dragSource == null || eventData.pointerId != dragPointerId)
            return;

        if (SlotAt(eventData) != null)
        {
            string placedId = dragSource.SkillId;
            CancelDrag();
            if (pool.TryPlace(placedId))   // 放完會自動重畫
            {
                foreach (SkillBookTile tile in tiles)
                {
                    if (tile.SkillId == placedId)
                        tile.Punch();
                }
            }

            return;
        }

        SkillBookTile target = TargetAt(eventData);
        if (target == null)
        {
            SnapBack();
            return;
        }

        string lineupId = dragSource.InLineup ? dragSource.SkillId : target.SkillId;
        string reserveId = dragSource.InLineup ? target.SkillId : dragSource.SkillId;
        CancelDrag();
        if (pool.TrySwap(lineupId, reserveId))   // 換完會自動重畫
        {
            foreach (SkillBookTile tile in tiles)
            {
                if (tile.SkillId == lineupId || tile.SkillId == reserveId)
                    tile.Punch();
            }
        }
    }

    // 只有另一頁的技能能交換
    private SkillBookTile TargetAt(PointerEventData eventData)
    {
        GameObject hit = eventData.pointerCurrentRaycast.gameObject;
        SkillBookTile tile = hit != null ? hit.GetComponentInParent<SkillBookTile>() : null;
        return tile != null && tile.InLineup != dragSource.InLineup ? tile : null;
    }

    // 只有備用的技能能放進空格
    private SkillBookEmptySlot SlotAt(PointerEventData eventData)
    {
        GameObject hit = eventData.pointerCurrentRaycast.gameObject;
        return hit != null && !dragSource.InLineup ? hit.GetComponentInParent<SkillBookEmptySlot>() : null;
    }

    private void SetDragSlot(SkillBookEmptySlot slot)
    {
        if (dragSlot == slot)
            return;

        if (dragSlot != null)
            dragSlot.SetRing(false);
        dragSlot = slot;
        if (dragSlot != null)
            dragSlot.SetRing(true);
    }

    private void SetDragTarget(SkillBookTile target)
    {
        if (dragTarget == target)
            return;

        if (dragTarget != null)
            dragTarget.SetRing(false);
        dragTarget = target;
        if (dragTarget != null)
            dragTarget.SetRing(true);
    }

    private void MoveGhost(PointerEventData eventData)
    {
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_book, eventData.position, eventData.pressEventCamera, out Vector2 local))
            ghost.localPosition = local;
    }

    private void SnapBack()
    {
        SetDragTarget(null);
        SetDragSlot(null);
        SkillBookTile source = dragSource;
        RectTransform flying = ghost;
        dragSource = null;
        ghost = null;
        flying.DOAnchorPos(source.GetComponent<RectTransform>().anchoredPosition, 0.18f).SetEase(Ease.OutCubic).SetUpdate(true)
            .SetLink(flying.gameObject)
            .OnComplete(() =>
            {
                Destroy(flying.gameObject);
                if (source != null)
                {
                    source.SetFaded(false);
                    source.SetRing(source.SkillId == selectedId);
                }
            });
    }

    private void CancelDrag()
    {
        SetDragTarget(null);
        SetDragSlot(null);
        if (dragSource != null)
            dragSource.SetFaded(false);
        dragSource = null;
        if (ghost != null)
            Destroy(ghost.gameObject);
        ghost = null;
    }

    // ---- 建物件 ----

    /// <summary>座標用定稿圖的：原點在父物件左上角，往下是負的</summary>
    public static RectTransform Node(string nodeName, Transform parent, Vector2 position, Vector2 size)
    {
        RectTransform rect = LocalNode(nodeName, parent, position, size);
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        rect.anchoredPosition = position;
        return rect;
    }

    // 鋪滿父物件的空節點
    private static RectTransform Fill(string nodeName, Transform parent)
    {
        RectTransform rect = LocalNode(nodeName, parent, Vector2.zero, Vector2.zero);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect;
    }

    /// <summary>座標以父物件中心為原點</summary>
    public static RectTransform LocalNode(string nodeName, Transform parent, Vector2 position, Vector2 size)
    {
        return UiPaint.Node(nodeName, parent, position, size);
    }

    /// <summary>一行字；centered = 座標以父物件中心為原點</summary>
    public static Text Label(string labelName, Transform parent, Vector2 position, int size, Color color,
        TextAnchor alignment, string value, bool centered = false)
    {
        Vector2 box = new Vector2(10f, size * 1.6f);
        RectTransform rect = centered ? LocalNode(labelName, parent, position, box) : Node(labelName, parent, position, box);
        float x = alignment == TextAnchor.MiddleLeft ? 0f : alignment == TextAnchor.MiddleRight ? 1f : 0.5f;
        rect.pivot = new Vector2(x, 0.5f);
        rect.anchoredPosition = position;

        Text text = rect.gameObject.AddComponent<Text>();
        text.font = UiFonts.Bold;
        text.fontSize = size;
        text.color = color;
        text.alignment = alignment;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        text.text = value;
        return text;
    }
}
