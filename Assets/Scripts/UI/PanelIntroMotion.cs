using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 面板進場動效：掛在面板最外層，每次打開時淡入並旋轉甩進來，停下來時所有東西都是正的。
/// 播完或中途關掉都會回到原本擺的位置，所以排版照平常做就好。
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(CanvasGroup))]
public class PanelIntroMotion : MonoBehaviour
{
    public enum PanelShape
    {
        [InspectorName("全螢幕：底圖微轉歸位，內容一個接一個甩進來")] FullScreen,
        [InspectorName("卡片：整張一起轉進來")] Card,
        [InspectorName("只有內容：底圖不動")] ContentOnly
    }

    [SerializeField] private PanelShape _shape = PanelShape.ContentOnly;
    [SerializeField, Min(0.01f)] private float _duration = 0.45f;

    [Header("內容")]
    [Tooltip("從差幾度的地方轉進來；負的 = 從下面往上甩，0 = 只淡入")]
    [SerializeField] private float _angle = -18f;
    [Tooltip("轉軸在面板的哪裡：(0,0) 左下角，(1,1) 右上角。放在畫面外，弧線會比較大")]
    [SerializeField] private Vector2 _center = new Vector2(-0.1f, 0.5f);
    [Tooltip("每個東西晚多久開始，做出一個接一個的感覺")]
    [SerializeField, Min(0f)] private float _stagger = 0.04f;
    [Tooltip("不要跟著甩的東西：自己有進場動效的、有捲動範圍的、固定在角落的按鈕")]
    [SerializeField] private List<RectTransform> _still = new List<RectTransform>();

    [Header("全螢幕底圖")]
    [Tooltip("底圖轉多少度歸位。會自動放大到剛好蓋滿畫面，不會露出邊角")]
    [SerializeField] private float _backgroundAngle = -7f;

    [Header("聲音")]
    [Tooltip("打開時的聲音；留空 = SoundBank 的預設面板聲")]
    [SerializeField] private SoundCue _openSound;
    [Tooltip("關掉時的聲音；留空 = SoundBank 的預設面板聲")]
    [SerializeField] private SoundCue _closeSound;
    [Tooltip("勾選 = 這個面板開關都不發聲")]
    [SerializeField] private bool _silent;

    private readonly List<UiPose> items = new List<UiPose>();
    private RectTransform panel;
    private UiPose panelPose;
    private CanvasGroup group;

    private void Awake()
    {
        panel = (RectTransform)transform;
        panelPose = new UiPose(panel);
        group = GetComponent<CanvasGroup>();

        // LayoutGroup 會一直把子物件拉回去，這種面板的內容就不動
        if (_shape == PanelShape.Card || GetComponent<LayoutGroup>() != null)
            return;

        foreach (RectTransform child in panel)
        {
            if (!_still.Contains(child))
                items.Add(new UiPose(child));
        }
    }

    private void OnEnable()
    {
        if (!_silent)
            GameAudio.Play(_openSound != null ? _openSound : GameAudio.Sounds.panelOpen);

        group.alpha = 0f;
        Play(group.DOFade(1f, _duration * 0.5f).SetUpdate(true).SetLink(gameObject));

        if (_shape == PanelShape.Card)
        {
            Play(UiSwing.In(panelPose, CenterFrom(Vector2.zero), _angle, _duration));
            return;
        }

        if (_shape == PanelShape.FullScreen)
            Play(DOVirtual.Float(_backgroundAngle, 0f, _duration, TurnBackground).SetEase(Ease.OutCubic).SetUpdate(true).SetLink(gameObject));

        int order = 0;
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i].Target != null && items[i].Target.gameObject.activeSelf)
                Play(UiSwing.In(items[i], CenterFrom(items[i].Target.localPosition), _angle, _duration, _stagger * order++));
        }
    }

    private void OnDisable()
    {
        // 只有自己被關掉才響；換場景時跟著父物件一起關掉的不算
        bool closedByItself = transform.parent == null || transform.parent.gameObject.activeInHierarchy;
        if (!_silent && closedByItself)
            GameAudio.Play(_closeSound != null ? _closeSound : GameAudio.Sounds.panelClose);

        DOTween.Kill(this);
        group.alpha = 1f;
        panelPose.Restore();
        panel.localScale = Vector3.one;
        for (int i = 0; i < items.Count; i++)
            items[i].Restore();
    }

    // 轉了之後四個角會縮進畫面裡，照角度放大到剛好蓋住
    private void TurnBackground(float angle)
    {
        Rect rect = panel.rect;
        float radians = Mathf.Abs(angle) * Mathf.Deg2Rad;
        float aspect = rect.width > 0f && rect.height > 0f
            ? Mathf.Max(rect.width / rect.height, rect.height / rect.width)
            : 16f / 9f;

        panelPose.Apply(Vector2.zero, angle);
        panel.localScale = Vector3.one * (Mathf.Cos(radians) + aspect * Mathf.Sin(radians));
    }

    private Vector2 CenterFrom(Vector2 localPosition)
    {
        return panel.rect.min + Vector2.Scale(panel.rect.size, _center) - localPosition;
    }

    private void Play(Tween tween)
    {
        tween.SetId(this);
    }
}
