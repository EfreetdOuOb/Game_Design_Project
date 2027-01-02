using System.Collections;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 法陣的收放動效：收起時邊轉邊縮進主角身上，放出時從主角身上轉開、回到原本的位置。
/// 掛在法陣最外層的物件上，點位、連線、炸彈圖示都會一起動。什麼時候收放由 <see cref="BattleStageDirector"/> 決定。
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform))]
public class MagicCircleMotion : MonoBehaviour
{
    private const float HiddenScale = 0.02f;

    [Header("收進主角身上")]
    [SerializeField, Min(0f)] private float _collapseDuration = 0.6f;
    [Tooltip("收起時轉幾圈")]
    [SerializeField] private float _collapseTurns = 1.25f;

    [Header("回到畫面上")]
    [SerializeField, Min(0f)] private float _restoreDuration = 0.55f;
    [Tooltip("放出時轉幾圈")]
    [SerializeField] private float _restoreTurns = 1f;

    [Header("收進身體瞬間的光圈")]
    [SerializeField] private Color _pulseColor = new Color(0.45f, 1f, 0.95f, 0.9f);
    [SerializeField, Min(0f)] private float _pulseScale = 0.42f;
    [SerializeField, Min(0f)] private float _pulseDuration = 0.4f;

    private RectTransform rect;
    private CanvasGroup group;
    private Image pulse;
    private Vector2 home;
    private Vector3 homeScale;
    private float angle;

    public bool IsCollapsed { get; private set; }

    private void Awake()
    {
        rect = (RectTransform)transform;
        home = rect.anchoredPosition;
        homeScale = rect.localScale;
        group = GetComponent<CanvasGroup>();
        if (group == null)
            group = gameObject.AddComponent<CanvasGroup>();
    }

    /// <param name="screenPoint">主角在螢幕上的位置</param>
    public IEnumerator Collapse(Vector2 screenPoint)
    {
        IsCollapsed = true;
        group.blocksRaycasts = false;
        DOTween.Kill(this);
        GameAudio.Play(GameAudio.Sounds.circleCollapse);

        Vector2 body = ToAnchored(screenPoint);
        Animate(body, homeScale * HiddenScale, -360f * _collapseTurns, _collapseDuration, Ease.InCubic, Ease.InBack);
        Play(group.DOFade(0f, _collapseDuration * 0.2f).SetDelay(_collapseDuration * 0.8f));

        yield return new WaitForSeconds(_collapseDuration);
        Pulse(body);
    }

    public IEnumerator Restore(Vector2 screenPoint)
    {
        DOTween.Kill(this);
        rect.anchoredPosition = ToAnchored(screenPoint);
        rect.localScale = homeScale * HiddenScale;
        angle = 360f * _restoreTurns;

        GameAudio.Play(GameAudio.Sounds.circleRestore);
        Play(group.DOFade(1f, _restoreDuration * 0.25f));
        Animate(home, homeScale, 0f, _restoreDuration, Ease.OutCubic, Ease.OutBack);
        yield return new WaitForSeconds(_restoreDuration);
        ShowImmediately();
    }

    /// <summary>不播動畫直接藏起來（王的進場）</summary>
    public void HideImmediately()
    {
        DOTween.Kill(this);
        group.alpha = 0f;
        group.blocksRaycasts = false;
        IsCollapsed = true;
    }

    /// <summary>不播動畫直接回到原位（換場、重新開始時用）</summary>
    public void ShowImmediately()
    {
        DOTween.Kill(this);
        rect.anchoredPosition = home;
        rect.localScale = homeScale;
        rect.localEulerAngles = Vector3.zero;
        angle = 0f;
        if (pulse != null)
            pulse.gameObject.SetActive(false);
        group.alpha = 1f;
        group.blocksRaycasts = true;
        IsCollapsed = false;
    }

    private void Animate(Vector2 position, Vector3 scale, float endAngle, float duration, Ease move, Ease resize)
    {
        Play(rect.DOAnchorPos(position, duration).SetEase(move));
        Play(rect.DOScale(scale, duration).SetEase(resize, 1.1f));
        Play(DOTween.To(() => angle, value =>
        {
            angle = value;
            rect.localEulerAngles = new Vector3(0f, 0f, value);
        }, endAngle, duration).SetEase(move));
    }

    // 縮進身體時往外散開的一圈光，沿用法陣自己的圖
    private void Pulse(Vector2 position)
    {
        if (_pulseDuration <= 0f)
            return;

        if (pulse == null)
        {
            GameObject go = new GameObject("MagicCirclePulse", typeof(RectTransform), typeof(Image));
            go.layer = gameObject.layer;
            go.transform.SetParent(rect.parent, false);
            pulse = go.GetComponent<Image>();
            pulse.sprite = GetComponent<Image>()?.sprite;
            pulse.raycastTarget = false;
            pulse.rectTransform.sizeDelta = rect.sizeDelta;
        }

        pulse.gameObject.SetActive(true);
        pulse.rectTransform.anchoredPosition = position;
        pulse.rectTransform.localScale = Vector3.zero;
        pulse.color = _pulseColor;
        Play(pulse.rectTransform.DOScale(_pulseScale, _pulseDuration).SetEase(Ease.OutCubic));
        Play(pulse.DOFade(0f, _pulseDuration).SetEase(Ease.InQuad).OnComplete(() => pulse.gameObject.SetActive(false)));
    }

    private Vector2 ToAnchored(Vector2 screenPoint)
    {
        Canvas canvas = GetComponentInParent<Canvas>().rootCanvas;
        Camera cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        RectTransform parent = (RectTransform)rect.parent;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screenPoint, cam, out Vector2 local);

        Vector2 anchor = (rect.anchorMin + rect.anchorMax) * 0.5f;
        return local - (parent.rect.min + Vector2.Scale(parent.rect.size, anchor));
    }

    private void Play(Tween tween)
    {
        tween.SetId(this).SetLink(gameObject);
    }
}
