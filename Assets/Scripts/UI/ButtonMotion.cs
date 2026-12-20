using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// 按鈕動效：游標移上去放大，按下縮小，放開彈一下。
/// 不用手動掛：<see cref="ButtonMotionInstaller"/> 會在第一次碰到按鈕時自動加上，新做的按鈕也會有。
/// 想讓某個按鈕的幅度或聲音不一樣，就自己先掛上這個元件調；關掉元件（取消勾選）就沒有動效也沒有聲音。
/// 聲音：游標移上去、按下各一聲，預設用 SoundBank 的按鈕聲。
/// </summary>
[DisallowMultipleComponent]
public class ButtonMotion : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    [SerializeField, Min(0.5f)] private float _hoverScale = 1.08f;
    [SerializeField, Min(0.1f)] private float _pressScale = 0.93f;

    [Header("聲音")]
    [Tooltip("按下的聲音；留空 = SoundBank 的預設按鈕聲")]
    [SerializeField] private SoundCue _clickSound;
    [Tooltip("勾選 = 這個按鈕不發聲（例如自己已經有特別的聲音）")]
    [SerializeField] private bool _silent;

    private Selectable selectable;
    private Vector3 homeScale;
    private bool hovered;

    private bool Usable => enabled && (selectable == null || selectable.IsInteractable());

    private void Awake()
    {
        selectable = GetComponent<Selectable>();
        homeScale = transform.localScale;

        if (selectable is Button button)
            button.onClick.AddListener(PlayClick);
    }

    private void OnDestroy()
    {
        if (selectable is Button button)
            button.onClick.RemoveListener(PlayClick);
    }

    private void PlayClick()
    {
        if (enabled && !_silent)
            GameAudio.Play(_clickSound != null ? _clickSound : GameAudio.Sounds.buttonClick);
    }

    private void OnDisable()
    {
        DOTween.Kill(this);
        hovered = false;
        transform.localScale = homeScale;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (!Usable)
            return;

        hovered = true;
        ScaleTo(_hoverScale, 0.18f, Ease.OutBack);
        if (!_silent)
            GameAudio.Play(GameAudio.Sounds.buttonHover);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        hovered = false;
        ScaleTo(1f, 0.14f, Ease.OutQuad);
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (Usable)
            ScaleTo(_pressScale, 0.06f, Ease.OutQuad);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        ScaleTo(hovered && Usable ? _hoverScale : 1f, 0.25f, Ease.OutBack);
    }

    private void ScaleTo(float scale, float duration, Ease ease)
    {
        if (!isActiveAndEnabled)
            return;

        DOTween.Kill(this);
        transform.DOScale(homeScale * scale, duration).SetEase(ease).SetUpdate(true).SetId(this).SetLink(gameObject);
    }
}

/// <summary>
/// 讓全遊戲的按鈕自動有動效：看游標下面是哪個按鈕，還沒有 <see cref="ButtonMotion"/> 就幫它掛上。
/// 開場自動建立，不用放進場景。
/// </summary>
public class ButtonMotionInstaller : MonoBehaviour
{
    // 比這還大的是「點畫面任何地方」之類的透明按鈕，放大會很奇怪
    private const float MaxWidth = 700f;
    private const float MaxHeight = 500f;

    private GameObject lastHit;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        GameObject go = new GameObject(nameof(ButtonMotionInstaller), typeof(ButtonMotionInstaller));
        DontDestroyOnLoad(go);
    }

    private void Update()
    {
        EventSystem system = EventSystem.current;
        UnityEngine.InputSystem.Pointer pointer = UnityEngine.InputSystem.Pointer.current;
        if (pointer == null || system == null || system.currentInputModule is not InputSystemUIInputModule module)
            return;

        GameObject hit = module.GetLastRaycastResult(pointer.deviceId).gameObject;
        if (hit == lastHit)
            return;

        lastHit = hit;
        Button button = hit != null ? hit.GetComponentInParent<Button>() : null;
        if (button == null || !ShouldInstall(button))
            return;

        button.gameObject.AddComponent<ButtonMotion>().OnPointerEnter(null);
    }

    private static bool ShouldInstall(Button button)
    {
        Rect rect = ((RectTransform)button.transform).rect;
        return rect.width <= MaxWidth && rect.height <= MaxHeight
            && button.GetComponent<ButtonMotion>() == null
            && button.GetComponentInParent<MapNodeEffects>() == null;   // 地圖節點有自己的動效
    }
}
