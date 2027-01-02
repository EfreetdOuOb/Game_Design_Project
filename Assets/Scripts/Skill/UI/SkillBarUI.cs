using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 一條技能長條（圖示、名稱、說明），右邊可以嵌一個三角形按鈕。
/// 戰鬥獎勵、技能一覽、冥想共用；只負責顯示和動效，按下按鈕後做什麼由開啟它的畫面決定。
/// 最外層的位置和大小交給外面排，動效只動裡面的 Content。
/// </summary>
public class SkillBarUI : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    [SerializeField] private RectTransform _content;
    [SerializeField] private CanvasGroup _group;
    [SerializeField] private SlantedGraphic _body;
    [SerializeField] private Image _icon;
    [SerializeField] private Text _nameText;
    [SerializeField] private Text _descriptionText;
    [SerializeField] private Text _tagText;

    [Header("三角形按鈕")]
    [SerializeField] private RectTransform _buttonRoot;
    [SerializeField] private Button _button;
    [SerializeField] private SlantedGraphic _buttonShape;
    [SerializeField] private Text _buttonLabel;
    [Tooltip("長條和三角形之間的縫")]
    [SerializeField, Min(0f)] private float _gap = 14f;

    [Header("動效")]
    [SerializeField, Min(1f)] private float _hoverScale = 1.015f;
    [Tooltip("進場時從差幾度的地方轉進來；負的 = 從下面往上甩")]
    [SerializeField] private float _enterAngle = -14f;
    [Tooltip("轉軸在長條中心左邊多遠（像素），越遠弧線越大")]
    [SerializeField, Min(0f)] private float _enterRadius = 800f;

    private readonly object hoverTweens = new object();
    private bool locked;
    private bool selected;
    private string idleLabel;
    private float highlight;
    private float restAlpha = 1f;
    private UiPose home;
    private Action clickAction;

    private void Awake()
    {
        home = new UiPose(_content);
    }

    private void OnDisable()
    {
        DOTween.Kill(this);
        home.Restore();
    }

    /// <param name="slant">右邊斜切的寬度（像素）</param>
    /// <param name="buttonText">三角形按鈕上的字</param>
    /// <param name="onClick">按下按鈕時呼叫；null = 純顯示，不會有按鈕</param>
    public void Setup(SkillBarContent content, float slant, string buttonText = null, Action onClick = null)
    {
        _icon.sprite = content.icon;
        _icon.enabled = content.icon != null;
        _nameText.text = content.title;
        _descriptionText.text = content.description;
        _tagText.text = content.tag;
        TooltipTrigger.Attach(_body.gameObject, content.tooltip);

        _body.SetInsets(0f, slant, 0f, 0f);
        SetHighlight(0f);

        // 說明文字避開斜切的地方
        RectTransform text = _descriptionText.rectTransform;
        text.offsetMax = new Vector2(-slant * 0.5f - 8f, text.offsetMax.y);

        // 三角形的斜邊和長條的斜邊平行，中間留一條縫，剛好補滿右上角
        _buttonRoot.gameObject.SetActive(onClick != null);
        _buttonRoot.sizeDelta = new Vector2(slant, _buttonRoot.sizeDelta.y);
        _buttonRoot.anchoredPosition = new Vector2(_gap, 0f);
        _buttonShape.SetInsets(0f, 0f, 0f, slant);
        _buttonLabel.text = buttonText;
        idleLabel = buttonText;

        clickAction = onClick;
        _button.onClick.RemoveAllListeners();
        if (onClick != null)
            _button.onClick.AddListener(() => onClick());
    }

    /// <summary>點長條的任何地方都等於按下右邊的三角形按鈕（三角形本身的點擊由 Button 處理，不會重複觸發）</summary>
    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left)
            return;

        if (clickAction == null || locked || !_button.IsInteractable())
            return;

        clickAction();
    }

    /// <summary>
    /// 說明太長時縮字到放得下。內建的 Best Fit 把整段中文當一個單字，會縮得太小。
    /// 長條的大小要先定好才能呼叫。
    /// </summary>
    public void FitDescription()
    {
        _descriptionText.resizeTextForBestFit = false;
        int size = _descriptionText.fontSize;
        while (size > 18 && _descriptionText.preferredHeight > _descriptionText.rectTransform.rect.height)
            _descriptionText.fontSize = --size;
    }

    public void PlayEnter(float delay)
    {
        _group.alpha = 0f;
        Play(_group.DOFade(restAlpha, 0.2f).SetDelay(delay));
        Play(UiSwing.In(home, Vector2.left * _enterRadius, _enterAngle, 0.45f, delay));
    }

    /// <summary>先點選的狀態：保持亮著，還可以改選別條</summary>
    public void SetSelected(bool on)
    {
        if (locked || selected == on)
            return;

        selected = on;
        _buttonLabel.text = on ? "已選" : idleLabel;
        DOTween.Kill(hoverTweens);
        Play(DOTween.To(() => highlight, SetHighlight, on ? 1f : 0f, 0.15f), hoverTweens);
        Play(_content.DOScale(on ? _hoverScale : 1f, 0.18f).SetEase(Ease.OutQuad), hoverTweens);
    }

    /// <summary>選了這一條：亮起來，按鈕換成結果文字</summary>
    public void ShowChosen(string result)
    {
        Lock();
        _buttonLabel.text = result;
        _group.alpha = 1f;
        SetHighlight(1f);
        Play(_content.DOPunchScale(Vector3.one * 0.03f, 0.35f, 5, 0.6f));
    }

    /// <summary>選了別條：淡到剩多少透明度，0 = 整條消失</summary>
    public void ShowRejected(float alpha)
    {
        Lock();
        Play(_group.DOFade(alpha, 0.3f));
        Play(DOTween.To(() => highlight, SetHighlight, 0f, 0.2f));
    }

    /// <summary>不能選、但還是要列出來給玩家看的項目；在 <see cref="PlayEnter"/> 之前呼叫</summary>
    public void SetDimmed()
    {
        restAlpha = 0.55f;
        _group.alpha = restAlpha;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        Hover(true);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        Hover(false);
    }

    private void Hover(bool on)
    {
        if (locked || selected || !_buttonRoot.gameObject.activeSelf)
            return;

        DOTween.Kill(hoverTweens);
        Play(DOTween.To(() => highlight, SetHighlight, on ? 1f : 0f, 0.15f), hoverTweens);
        Play(_content.DOScale(on ? _hoverScale : 1f, 0.18f).SetEase(Ease.OutQuad), hoverTweens);
    }

    private void SetHighlight(float value)
    {
        highlight = value;
        _body.LineColor = Color.Lerp(UiPalette.GoldDim, UiPalette.Gold, value);
        _body.color = Color.Lerp(UiPalette.Ink, UiPalette.InkLight, value);
    }

    private void Lock()
    {
        locked = true;
        _button.interactable = false;
        DOTween.Kill(this);
        DOTween.Kill(hoverTweens);
        _content.localScale = Vector3.one;
        home.Restore();
    }

    private void Play(Tween tween, object id = null)
    {
        tween.SetUpdate(true).SetId(id ?? this).SetLink(gameObject);
    }
}
