using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 出招速度開關：只在演出招時出現，按一下切換 1 倍／2 倍。
/// 物件本身一直開著，用 <see cref="CanvasGroup"/> 顯示和隱藏。
/// </summary>
[RequireComponent(typeof(Button), typeof(CanvasGroup))]
public class BattleSpeedToggle : MonoBehaviour
{
    [SerializeField] private Text _label;

    private CanvasGroup group;

    private void Awake()
    {
        group = GetComponent<CanvasGroup>();
        GetComponent<Button>().onClick.AddListener(Toggle);
        if (_label != null)
            _label.font = UiFonts.Bold;
        BattleSpeed.Changed += Refresh;
        Refresh();
    }

    private void OnDestroy()
    {
        BattleSpeed.Changed -= Refresh;
    }

    private void Toggle()
    {
        BattleSpeed.IsFast = !BattleSpeed.IsFast;
    }

    private void Refresh()
    {
        bool shown = BattleSpeed.Adjustable;
        group.alpha = shown ? 1f : 0f;
        group.interactable = shown;
        group.blocksRaycasts = shown;

        if (_label != null)
            _label.text = BattleSpeed.IsFast ? "×2" : "×1";
    }
}
