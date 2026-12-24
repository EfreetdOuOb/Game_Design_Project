using UnityEngine;
using UnityEngine.UI;

/// <summary>戰鬥勝利彈窗中間的怪物圖示：用這一關在地圖上的圖示，拿不到就用普通怪。</summary>
public class VictoryIconUI : MonoBehaviour
{
    [SerializeField] private Image _icon;
    [SerializeField] private Sprite _fallback;

    private void OnEnable()
    {
        MapController map = FindFirstObjectByType<MapController>(FindObjectsInactive.Include);
        Sprite sprite = map != null ? map.CurrentBattleIcon : null;
        _icon.sprite = sprite != null ? sprite : _fallback;
    }
}
