using UnityEngine;
using UnityEngine.UI;

/// <summary>說話者名牌：寬度跟著名字長短變（左緣不動），沒有名字就藏起來。</summary>
public class UiNamePlate : MonoBehaviour
{
    [SerializeField] private Text _label;
    [SerializeField] private Image _plate;
    [SerializeField, Min(0f)] private float _minWidth = 230f;
    [Tooltip("名字左右各留多少")]
    [SerializeField, Min(0f)] private float _padding = 56f;

    private string shown;

    private void OnEnable()
    {
        shown = null;
        LateUpdate();
    }

    private void LateUpdate()
    {
        if (shown == _label.text)
            return;

        shown = _label.text;
        bool hasName = !string.IsNullOrEmpty(shown);
        _plate.enabled = hasName;
        if (!hasName)
            return;

        var rect = (RectTransform)transform;
        rect.sizeDelta = new Vector2(Mathf.Max(_minWidth, _label.preferredWidth + _padding * 2f), rect.sizeDelta.y);
    }
}
