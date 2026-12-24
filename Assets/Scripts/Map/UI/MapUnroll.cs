using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 打開地圖時卷軸從中間往左右攤開，紙和節點只露出兩支卷軸中間的部分。
/// 掛在包住地圖 Scroll View 的滿版物件上；地圖面板每次打開都重播，關閉立刻收掉、回到攤開的位置。
/// </summary>
[RequireComponent(typeof(RectMask2D), typeof(CanvasGroup))]
public class MapUnroll : MonoBehaviour
{
    [SerializeField] private RectTransform _leftScroll;
    [SerializeField] private RectTransform _rightScroll;
    [SerializeField, Min(0.01f)] private float _duration = 0.35f;

    private RectMask2D mask;
    private CanvasGroup group;
    private Vector2 leftHome;
    private Vector2 rightHome;
    private float progress = 1f;

    private void Awake()
    {
        mask = GetComponent<RectMask2D>();
        group = GetComponent<CanvasGroup>();
        leftHome = _leftScroll.anchoredPosition;
        rightHome = _rightScroll.anchoredPosition;

        // 卷軸本身不裁切；紙和節點只露到卷軸的中心線，才不會從卷軸外緣跑出來
        _leftScroll.GetComponent<MaskableGraphic>().maskable = false;
        _rightScroll.GetComponent<MaskableGraphic>().maskable = false;
    }

    private void OnEnable()
    {
        progress = 0f;
        Apply(0f);
    }

    private void OnDisable()
    {
        progress = 1f;
        Apply(1f);
    }

    private void Update()
    {
        if (progress >= 1f)
            return;

        // 不受 timeScale 影響；單幀最多算 0.05 秒，卡頓時才不會整段跳過
        progress = Mathf.Min(1f, progress + Mathf.Min(Time.unscaledDeltaTime, 0.05f) / _duration);
        float left = 1f - progress;
        Apply(1f - left * left * left);
    }

    private void Apply(float open)
    {
        float half = _leftScroll.rect.width * _leftScroll.localScale.x * 0.5f;
        float center = (leftHome.x + rightHome.x) * 0.5f;
        float leftX = Mathf.Lerp(center - half, leftHome.x, open);
        float rightX = Mathf.Lerp(center + half, rightHome.x, open);

        _leftScroll.anchoredPosition = new Vector2(leftX, leftHome.y);
        _rightScroll.anchoredPosition = new Vector2(rightX, rightHome.y);

        float width = ((RectTransform)transform).rect.width;
        mask.padding = open >= 1f
            ? Vector4.zero
            : new Vector4(Mathf.Max(0f, width * 0.5f + leftX), 0f, Mathf.Max(0f, width * 0.5f - rightX), 0f);

        // 攤開途中不能點節點
        group.blocksRaycasts = open >= 1f;
    }
}
