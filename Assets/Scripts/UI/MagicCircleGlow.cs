using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 充能越多，整個法陣和點位外框一起亮一階。圖本身設成最亮那一階的顏色，
/// 這裡只用 CanvasRenderer 往下壓，不動 Graphic.color。
/// </summary>
public class MagicCircleGlow : MonoBehaviour
{
    [SerializeField] private Graphic[] _graphics;
    [Tooltip("充能 0～3 格時法陣的顏色，最後一個是最亮的")]
    [SerializeField] private Color[] _levels =
    {
        new Color32(0x24, 0x94, 0x93, 0xFF), new Color32(0x2E, 0xA6, 0xA4, 0xFF),
        new Color32(0x3E, 0xBC, 0xB8, 0xFF), new Color32(0x58, 0xDA, 0xD4, 0xFF)
    };

    private int shown = -1;

    private void OnEnable()
    {
        shown = -1;
    }

    private void Update()
    {
        int charge = PlayerCharge.Instance != null ? PlayerCharge.Instance.Current : 0;
        int level = Mathf.Clamp(charge, 0, _levels.Length - 1);
        if (level == shown)
            return;

        shown = level;
        Color top = _levels[_levels.Length - 1];
        Color tint = new Color(_levels[level].r / top.r, _levels[level].g / top.g, _levels[level].b / top.b, 1f);
        foreach (Graphic graphic in _graphics)
        {
            if (graphic != null)
                graphic.canvasRenderer.SetColor(tint);
        }
    }
}
