using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 彈窗共用的底層（跟內容無關）：慢轉的法陣、邊框金光。
/// 掛在會飛的那一塊上；內容（文字、圖示、按鈕）放在另一個子物件，換彈窗只換內容。
/// </summary>
public class UiPopupBase : MonoBehaviour
{
    [Tooltip("疊在框上的金光，跟框同一張圖")]
    [SerializeField] private Image _flashImage;
    [SerializeField] private Graphic _circle;
    [Tooltip("法陣轉一圈幾秒")]
    [SerializeField, Min(1f)] private float _secondsPerTurn = 60f;
    [SerializeField] private Color _flashColor = new Color(1f, 0.86f, 0.5f, 1f);

    private Material flashMaterial;
    private float circleAlpha;
    private float circleLight = 1f;
    private float flash;
    private bool ready;

    /// <summary>邊框金光 0～1</summary>
    public float Flash
    {
        get => flash;
        set
        {
            flash = value;
            Color color = _flashColor;
            color.a *= Mathf.Clamp01(value);
            _flashImage.color = color;
            _flashImage.enabled = color.a > 0f;
        }
    }

    /// <summary>法陣的亮度 0～1</summary>
    public float CircleLight
    {
        get => circleLight;
        set
        {
            Remember();
            circleLight = value;
            SetAlpha(_circle, circleAlpha * value);
        }
    }

    private void Awake()
    {
        Remember();
        flashMaterial = CreateLineMaterial();
        _flashImage.material = flashMaterial;
        Flash = 0f;
    }

    private void Update()
    {
        _circle.rectTransform.Rotate(0f, 0f, -360f / _secondsPerTurn * Time.unscaledDeltaTime);
    }

    private void OnDestroy()
    {
        if (flashMaterial != null)
            Destroy(flashMaterial);
    }

    // 只畫框線的材質
    private static Material CreateLineMaterial()
    {
        Shader shader = Resources.Load<Shader>("Ui/PopupLines");
        if (shader == null)
            return null;

        return new Material(shader) { hideFlags = HideFlags.DontSave };
    }

    // 記住場景裡調好的濃度；可能在自己的 Awake 之前就被呼叫
    private void Remember()
    {
        if (ready)
            return;

        ready = true;
        circleAlpha = _circle.color.a;
    }

    private static void SetAlpha(Graphic graphic, float alpha)
    {
        Color color = graphic.color;
        color.a = alpha;
        graphic.color = color;
    }
}
