using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 統一樣式的文字按鈕。新按鈕直接拖 `UI更新/按鈕/` 的預製物來用，改大小、改字就好。
/// 換圖由 Button 的 Sprite Swap 做；這裡管字色、字的位置、按下時字跟著動，以及尖角不隨大小變形。
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
[RequireComponent(typeof(Button), typeof(Image))]
public class UiStyledButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{
    [SerializeField] private Text _label;
    [SerializeField] private Color _textColor = new Color32(0xF7, 0xE6, 0xCC, 0xFF);
    [SerializeField] private Color _disabledTextColor = new Color32(0x8B, 0x81, 0x72, 0xFF);
    [Tooltip("字的中心偏移（按鈕高度的幾倍）：底圖右下是陰影，所以字略偏左上")]
    [SerializeField] private Vector2 _labelOffset = new Vector2(-0.016f, 0.04f);
    [Tooltip("按下時字往右下移多少（按鈕高度的幾倍）")]
    [SerializeField] private Vector2 _pressOffset = new Vector2(0.02f, -0.03f);

    private Button button;
    private Image image;
    private bool pressed;
    private bool released;
    private bool looksDisabled;
    private Sprite normalSprite;
    private SpriteState normalStates;

    /// <summary>看起來不能按但照樣點得到（例如金幣不足，點下去要跳提示）。</summary>
    public void SetLooksDisabled(bool value)
    {
        if (value == looksDisabled)
            return;

        Button target = GetComponent<Button>();
        Image graphic = GetComponent<Image>();
        looksDisabled = value;

        if (!value)
        {
            graphic.sprite = normalSprite;
            target.spriteState = normalStates;
            return;
        }

        normalSprite = graphic.sprite;
        normalStates = target.spriteState;
        Sprite disabled = normalStates.disabledSprite;
        graphic.sprite = disabled;
        target.spriteState = new SpriteState
        {
            highlightedSprite = disabled,
            pressedSprite = disabled,
            selectedSprite = disabled,
            disabledSprite = disabled
        };
    }

    private void OnEnable()
    {
        button = GetComponent<Button>();
        image = GetComponent<Image>();
        pressed = false;
        released = false;
        Apply();
    }

    private void LateUpdate()
    {
        Apply();

        // 點完不要停在「已選取」，不然滑鼠再移上去不會亮
        if (released)
        {
            released = false;
            EventSystem system = EventSystem.current;
            if (system != null && system.currentSelectedGameObject == gameObject)
                system.SetSelectedGameObject(null);
        }
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        pressed = button.IsInteractable();
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        pressed = false;
        released = true;
    }

    private void Apply()
    {
        float height = ((RectTransform)transform).rect.height;
        if (height <= 0f)
            return;

        // 只橫向拉長：左右尖角跟著高度等比縮放
        if (image.type == Image.Type.Sliced && image.sprite != null)
        {
            float multiplier = image.sprite.rect.height / height;
            if (!Mathf.Approximately(image.pixelsPerUnitMultiplier, multiplier))
            {
                image.pixelsPerUnitMultiplier = multiplier;
                image.SetVerticesDirty();
            }
        }

        if (_label == null)
            return;

        Color color = button.IsInteractable() && !looksDisabled ? _textColor : _disabledTextColor;
        if (_label.color != color)
            _label.color = color;

        Vector2 position = (_labelOffset + (pressed ? _pressOffset : Vector2.zero)) * height;
        if (_label.rectTransform.anchoredPosition != position)
            _label.rectTransform.anchoredPosition = position;
    }
}
