using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 金幣下方的遺物欄：往下排，一欄滿 7 個才開右邊第二欄；沒有遺物就什麼都不顯示。
/// 內容直接讀 <see cref="RelicManager.OwnedRelics"/>，新遺物不用另外登記。移上去顯示名稱和效果。
/// 掛在鋪滿整個畫面的物件上，座標照 1920×1080 定稿圖。
/// </summary>
public class RelicBarUI : MonoBehaviour
{
    private const int PerColumn = 7;
    private const float Size = 56f;
    private const float Gap = 6f;
    // 放在文字旁邊的比遺物欄小一點，才不會碰到下面的內容
    private const float BesideTextSize = 46f;

    [Tooltip("第一個遺物的左上角，離畫面左上角多遠")]
    [SerializeField] private Vector2 _origin = new Vector2(57f, 385f);

    private readonly List<RectTransform> icons = new List<RectTransform>();
    private RelicManager manager;

    private void OnEnable()
    {
        Subscribe();
        Rebuild();
    }

    private void Update()
    {
        // RelicManager 可能比這個物件晚才出現，沒訂閱到就每幀補訂
        if (manager == null && Subscribe())
            Rebuild();
    }

    private void OnDisable()
    {
        if (manager != null)
        {
            manager.OnRelicAcquired -= HandleAcquired;
            manager.OnRelicsReset -= Rebuild;
        }

        manager = null;
    }

    private bool Subscribe()
    {
        if (manager != null || RelicManager.Instance == null)
            return false;

        manager = RelicManager.Instance;
        manager.OnRelicAcquired += HandleAcquired;
        manager.OnRelicsReset += Rebuild;
        return true;
    }

    private void HandleAcquired(RelicDefinition relic)
    {
        Rebuild();
        if (icons.Count == 0)
            return;

        RectTransform icon = icons[icons.Count - 1];
        icon.DOPunchScale(Vector3.one * 0.45f, 0.45f, 6, 0.6f).SetUpdate(true).SetLink(icon.gameObject);
    }

    private void Rebuild()
    {
        for (int i = 0; i < icons.Count; i++)
        {
            icons[i].gameObject.SetActive(false);
            Destroy(icons[i].gameObject);
        }

        icons.Clear();
        if (manager == null)
            return;

        for (int i = 0; i < manager.OwnedRelics.Count; i++)
            icons.Add(Build(manager.OwnedRelics[i], i));
    }

    private RectTransform Build(RelicDefinition relic, int index)
    {
        Vector2 topLeft = _origin + new Vector2(index / PerColumn, index % PerColumn) * (Size + Gap);
        RectTransform rect = CreateIcon(relic, transform, Size);
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(topLeft.x + Size * 0.5f, -(topLeft.y + Size * 0.5f));
        return rect;
    }

    /// <summary>
    /// 在一行置中或靠左右的文字後面放遺物圖示（菁英獎勵用），移上去的說明跟遺物欄同一套。
    /// relic 是 null 時只把上次放的收掉。
    /// </summary>
    public static void ShowBesideText(Text text, RelicDefinition relic)
    {
        const string name = "RelicBesideText";
        Transform old = text.transform.Find(name);
        if (old != null)
        {
            // Destroy 要到這一格結束才生效，先改名，同一格再呼叫才不會又找到它
            old.name = name + "_Removed";
            old.gameObject.SetActive(false);
            Destroy(old.gameObject);
        }

        if (relic == null)
            return;

        RectTransform icon = CreateIcon(relic, text.transform, BesideTextSize);
        icon.name = name;

        // 文字右緣離文字框中心多遠，看對齊方式
        Rect box = text.rectTransform.rect;
        float width = Mathf.Min(text.preferredWidth, box.width);
        int column = (int)text.alignment % 3;   // 0 靠左、1 置中、2 靠右
        float textRight = column == 0 ? box.xMin + width
            : column == 1 ? box.center.x + width * 0.5f
            : box.xMax;
        icon.anchoredPosition = new Vector2(textRight - box.center.x + Gap * 2f + BesideTextSize * 0.5f, 0f);
    }

    // 底框、圖示和懸浮說明；位置由呼叫的人決定
    private static RectTransform CreateIcon(RelicDefinition relic, Transform parent, float size)
    {
        RectTransform rect = UiPaint.Node("Relic_" + relic.relicId, parent, Vector2.zero, new Vector2(size, size));

        // 接滑鼠用的透明底，要在掛說明之前
        rect.gameObject.AddComponent<Image>().color = Color.clear;

        UiShape frame = UiShape.Create("Frame", rect);
        Vector2[] outline = UiShape.Rounded(new[]
        {
            new Vector2(-size, -size) * 0.5f, new Vector2(size, -size) * 0.5f,
            new Vector2(size, size) * 0.5f, new Vector2(-size, size) * 0.5f
        }, 10f);
        UiShape.Band fill = new UiShape.Band(UiPaint.Hex(0x1C100A, 0.88f));
        frame.Set(outline, new UiShape.Band(UiPaint.Hex(0x8C6A3C), 2f), fill);

        RectTransform iconRect = UiPaint.Node("Icon", rect, Vector2.zero, new Vector2(size - 12f, size - 12f));
        Image image = iconRect.gameObject.AddComponent<Image>();
        image.sprite = relic.icon;
        image.enabled = relic.icon != null;
        image.preserveAspect = true;
        image.raycastTarget = false;

        // 移上去時框亮起來
        EventTrigger hover = rect.gameObject.AddComponent<EventTrigger>();
        On(hover, EventTriggerType.PointerEnter, () => frame.Paint(new UiShape.Band(UiPaint.Hex(0xFFC82E), 3f), fill));
        On(hover, EventTriggerType.PointerExit, () => frame.Paint(new UiShape.Band(UiPaint.Hex(0x8C6A3C), 2f), fill));

        TooltipTrigger.Attach(rect.gameObject, () => new TooltipContent(relic.displayName).Line(relic.effectDescription));
        return rect;
    }

    private static void On(EventTrigger trigger, EventTriggerType type, System.Action action)
    {
        EventTrigger.Entry entry = new EventTrigger.Entry { eventID = type };
        entry.callback.AddListener(_ => action());
        trigger.triggers.Add(entry);
    }
}
