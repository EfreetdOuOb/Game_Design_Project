using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 地圖節點的互動與進度提示：
///   · 可以走的節點：後面墊底圖和紅圈，紅圈緩慢放大縮小（偷看地圖時不動）；滑鼠移上去放大，點下去彈一下
///   · 走過的節點：中央蓋上叉叉（蓋章動畫）
///   · 滑鼠移上可選的節點、過往（已完成）的節點、休息區、首領：顯示節點類型名稱（<see cref="MapNodeTooltip"/>）
/// 只讀取 <see cref="MapNode"/> 的狀態，不改任何地圖或流程資料。圖設定在節點預製物上，新的節點類型不用另外設定。
/// </summary>
[RequireComponent(typeof(MapNode))]
public class MapNodeEffects : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    [Header("可以走的提示")]
    [SerializeField] private Sprite _backingSprite;
    [SerializeField] private Sprite _ringSprite;
    [Tooltip("底圖和紅圈的圖框大小（圖本身有留白）")]
    [SerializeField] private float _ringSize = 134f;
    [Tooltip("紅圈放大縮小一輪需要的秒數")]
    [SerializeField, Min(0.1f)] private float _pulseSeconds = 1.6f;
    [SerializeField, Min(1f)] private float _ringMaxScale = 1.03f;

    [Header("滑鼠與點擊")]
    [SerializeField, Min(1f)] private float _hoverScale = 1.15f;
    [SerializeField, Min(0f)] private float _clickPunch = 0.2f;

    [Header("走過的標記")]
    [SerializeField] private Sprite _badgeSprite;
    [SerializeField] private Vector2 _badgeSize = new Vector2(68f, 70f);

    private const float BaseNodeSize = 100f;

    private MapNode node;
    private Image backingImage;
    private Image ringImage;
    private RectTransform badgeRect;
    private Image badgeImage;
    private Vector3 baseScale;
    private bool wasCompleted;

    private void Awake()
    {
        node = GetComponent<MapNode>();
        baseScale = transform.localScale;
        backingImage = BuildImage("SelectableBacking", _backingSprite, Vector2.one * _ringSize);
        ringImage = BuildImage("SelectableRing", _ringSprite, Vector2.one * _ringSize);
        badgeImage = BuildImage("CompletedBadge", _badgeSprite, _badgeSize);
        badgeRect = badgeImage.rectTransform;
    }

    private void Start()
    {
        // 節點比標準大（王）時，紅圈和叉叉跟著等比放大
        float scale = ((RectTransform)transform).sizeDelta.x / BaseNodeSize;
        backingImage.rectTransform.sizeDelta = Vector2.one * (_ringSize * scale);
        ringImage.rectTransform.sizeDelta = Vector2.one * (_ringSize * scale);
        badgeRect.sizeDelta = _badgeSize * scale;

        // 墊在圖示後面
        backingImage.transform.SetSiblingIndex(0);
        ringImage.transform.SetSiblingIndex(1);
        badgeRect.SetAsLastSibling();
    }

    private void OnDisable()
    {
        transform.DOKill();
    }

    private bool IsSelectable =>
        node != null && node.isUnlocked && !node.isCompleted && node._button != null && node._button.interactable;

    private void Update()
    {
        UpdateRing();
        UpdateBadge();
    }

    // ---- 紅圈 ----

    private void UpdateRing()
    {
        // 偷看地圖時按鈕停用，紅圈照樣在，只是不動
        bool show = node != null && node.isUnlocked && !node.isCompleted;
        backingImage.enabled = show;
        ringImage.enabled = show;
        if (!show)
            return;

        float wave = IsSelectable ? (1f - Mathf.Cos(Time.unscaledTime / _pulseSeconds * Mathf.PI * 2f)) * 0.5f : 0f;
        ringImage.rectTransform.localScale = Vector3.one * Mathf.Lerp(1f, _ringMaxScale, wave);
    }

    private Image BuildImage(string name, Sprite sprite, Vector2 size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.layer = gameObject.layer;
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(transform, false);
        rect.sizeDelta = size;

        Image image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.raycastTarget = false;
        image.enabled = false;
        return image;
    }

    // ---- 走過的標記 ----

    private void UpdateBadge()
    {
        bool completed = node != null && node.isCompleted;
        if (completed == wasCompleted)
            return;

        wasCompleted = completed;
        if (completed)
            ShowBadge();
        else
            badgeImage.enabled = false;
    }

    private void ShowBadge()
    {
        badgeImage.enabled = true;

        // 蓋章：從大一點、斜一點、全透明落下，落地後彈一下
        badgeRect.DOKill();
        badgeImage.DOKill();
        badgeRect.localScale = Vector3.one * 1.8f;
        badgeRect.localRotation = Quaternion.Euler(0f, 0f, 18f);
        badgeImage.color = new Color(1f, 1f, 1f, 0f);

        Sequence stamp = DOTween.Sequence().SetLink(badgeRect.gameObject);
        stamp.Append(badgeRect.DOScale(1f, 0.18f).SetEase(Ease.InQuad));
        stamp.Join(badgeRect.DOLocalRotate(Vector3.zero, 0.18f).SetEase(Ease.InQuad));
        stamp.Join(badgeImage.DOFade(1f, 0.18f));
        stamp.Append(badgeRect.DOPunchScale(Vector3.one * 0.12f, 0.2f, 6, 0.6f));
    }

    // ---- 滑鼠與點擊 ----

    public void OnPointerEnter(PointerEventData eventData)
    {
        // 名稱提示只給「可選的節點」與「過往（已完成）的節點」，避免提前洩漏還沒走到的內容；
        // 首領、休息區（外觀上本來就和可選節點一樣）不受這個限制
        if (IsSelectable || (node != null && (node.isCompleted || node.IsAlwaysClear || node._mapNodeType == MapNodeType.Boss)))
            MapNodeTooltip.Instance?.Show(node);

        if (IsSelectable)
        {
            transform.DOKill();
            transform.DOScale(baseScale * _hoverScale, 0.12f).SetEase(Ease.OutQuad).SetLink(gameObject);
        }
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        MapNodeTooltip.Instance?.Hide();

        transform.DOKill();
        transform.DOScale(baseScale, 0.12f).SetEase(Ease.OutQuad).SetLink(gameObject);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (!IsSelectable || _clickPunch <= 0f)
            return;

        transform.DOKill();
        transform.localScale = baseScale;
        transform.DOPunchScale(baseScale * _clickPunch, 0.25f, 6, 0.6f).SetLink(gameObject);
    }
}
