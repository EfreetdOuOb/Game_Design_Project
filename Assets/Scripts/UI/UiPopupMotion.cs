using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 彈窗動效：打開時瞬間飛入（衝過頭彈回、邊框閃金光、內容晚一點淡入、法陣最後亮）；
/// 呼叫 <see cref="Close"/> 時飛出去，播完才回呼。
/// 直接 SetActive(false) 就是立刻關掉，所有東西回到原位。
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(CanvasGroup))]
public class UiPopupMotion : MonoBehaviour
{
    [Tooltip("會飛的那一塊（框和裡面的內容）")]
    [SerializeField] private RectTransform _card;
    [SerializeField] private UiPopupBase _base;
    [Tooltip("飛入時晚一點淡入的內容")]
    [SerializeField] private CanvasGroup _content;
    [Tooltip("不跟著飛、只跟著淡入淡出的東西（背景、角落按鈕）")]
    [SerializeField] private List<Graphic> _fading = new List<Graphic>();

    [Header("飛入")]
    [SerializeField, Min(0.01f)] private float _inDuration = 0.15f;
    [Tooltip("第一格離定位多遠")]
    [SerializeField] private Vector2 _inOffset = new Vector2(-170f, -80f);
    [SerializeField, Min(0.1f)] private float _inScale = 1.06f;
    [Tooltip("衝過頭的程度")]
    [SerializeField, Min(0f)] private float _overshoot = 2.6f;
    [SerializeField, Min(0.01f)] private float _flashDuration = 0.3f;
    [SerializeField, Min(0f)] private float _contentDelay = 0.1f;
    [SerializeField, Min(0.01f)] private float _contentFade = 0.14f;
    [SerializeField, Min(0f)] private float _circleDelay = 0.22f;
    [SerializeField, Min(0.01f)] private float _circleFade = 0.4f;

    [Header("飛出")]
    [SerializeField, Min(0.01f)] private float _outDuration = 0.25f;
    [Tooltip("前面多少比例用來反向縮")]
    [SerializeField, Range(0f, 0.8f)] private float _pullPart = 0.32f;
    [SerializeField] private float _pullDistance = 55f;
    [Tooltip("飛到哪裡（要飛出畫面）")]
    [SerializeField] private Vector2 _outOffset = new Vector2(1750f, 650f);
    [SerializeField] private float _outAngle = -9f;

    [Header("聲音")]
    [Tooltip("留空 = SoundBank 的預設面板聲")]
    [SerializeField] private SoundCue _openSound;
    [Tooltip("留空 = SoundBank 的預設面板聲")]
    [SerializeField] private SoundCue _closeSound;

    private readonly List<float> fadingAlpha = new List<float>();
    private CanvasGroup group;
    private Vector2 home;

    /// <summary>正在飛出（這段時間不能再點）</summary>
    public bool IsClosing { get; private set; }

    private void Awake()
    {
        group = GetComponent<CanvasGroup>();
        home = _card.anchoredPosition;

        foreach (Graphic graphic in _fading)
            fadingAlpha.Add(graphic.color.a);
    }

    private void OnEnable()
    {
        GameAudio.Play(_openSound != null ? _openSound : GameAudio.Sounds.panelOpen);

        // 第一格就擺到起點，不能先在定位閃一下
        SetContentAlpha(0f);
        _base.CircleLight = 0f;
        SetIn(0f);

        Play(DOVirtual.Float(0f, 1f, _inDuration, SetIn));
        Play(DOVirtual.Float(1f, 0f, _flashDuration, value => _base.Flash = value).SetDelay(_inDuration * 0.6f));
        Play(DOVirtual.Float(0f, 1f, _contentFade, SetContentAlpha).SetDelay(_contentDelay));
        Play(DOVirtual.Float(0f, 1f, _circleFade, value => _base.CircleLight = value).SetDelay(_circleDelay));
    }

    private void OnDisable()
    {
        // 只有自己被關掉才響；飛出時已經響過
        bool closedByItself = transform.parent == null || transform.parent.gameObject.activeInHierarchy;
        if (!IsClosing && closedByItself)
            GameAudio.Play(_closeSound != null ? _closeSound : GameAudio.Sounds.panelClose);

        DOTween.Kill(this);
        IsClosing = false;
        group.interactable = true;
        SetPose(Vector2.zero, 1f, 0f);
        SetContentAlpha(1f);
        SetFadingAlpha(1f);
        _base.Flash = 0f;
        _base.CircleLight = 1f;
    }

    /// <summary>飛出去，播完呼叫 onClosed（關面板由呼叫的人做）。飛到一半被直接關掉就不會呼叫。</summary>
    public void Close(Action onClosed)
    {
        if (IsClosing)
            return;

        IsClosing = true;
        group.interactable = false;
        DOTween.Kill(this);
        SetContentAlpha(1f);
        _base.Flash = 0f;
        _base.CircleLight = 1f;
        GameAudio.Play(_closeSound != null ? _closeSound : GameAudio.Sounds.panelClose);

        Play(DOVirtual.Float(0f, 1f, _outDuration, SetOut).OnComplete(() => onClosed?.Invoke()));
    }

    private void SetIn(float t)
    {
        float k = DOVirtual.EasedValue(0f, 1f, t, Ease.OutBack, _overshoot);
        SetPose(_inOffset * (1f - k), Mathf.LerpUnclamped(_inScale, 1f, k), 0f);
        SetFadingAlpha(t);
    }

    private void SetOut(float t)
    {
        OutPose(t, out Vector2 offset, out float scale, out float angle);
        SetPose(offset, scale, angle);
        SetFadingAlpha(1f - Mathf.InverseLerp(_pullPart, 1f, t));
    }

    // 先往反方向縮一下，再加速飛走
    private void OutPose(float t, out Vector2 offset, out float scale, out float angle)
    {
        Vector2 back = -_outOffset.normalized * _pullDistance;
        if (t < _pullPart)
        {
            float k = Mathf.Sin(t / _pullPart * Mathf.PI * 0.5f);
            offset = back * k;
            scale = 1f - 0.05f * k;
            angle = 0f;
            return;
        }

        float fly = Mathf.InverseLerp(_pullPart, 1f, t);
        float eased = fly * fly;
        offset = Vector2.Lerp(back, _outOffset, eased);
        scale = Mathf.Lerp(0.95f, 0.85f, eased);
        angle = _outAngle * eased;
    }

    private void SetPose(Vector2 offset, float scale, float angle)
    {
        _card.anchoredPosition = home + offset;
        _card.localScale = new Vector3(scale, scale, 1f);
        _card.localRotation = Quaternion.Euler(0f, 0f, angle);
    }

    private void SetContentAlpha(float alpha)
    {
        _content.alpha = alpha;
    }

    private void SetFadingAlpha(float amount)
    {
        for (int i = 0; i < _fading.Count; i++)
        {
            Color color = _fading[i].color;
            color.a = fadingAlpha[i] * amount;
            _fading[i].color = color;
        }
    }

    private void Play(Tween tween)
    {
        tween.SetUpdate(true).SetId(this).SetLink(gameObject);
    }
}
