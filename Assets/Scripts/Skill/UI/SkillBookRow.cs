using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;

/// <summary>技能書裡的一列：圖示、名稱、說明（數字紅字加大），名稱旁可以標「新」和「已強化」。</summary>
public class SkillBookRow : MonoBehaviour
{
    [SerializeField] private Image _icon;
    [SerializeField] private Text _nameText;
    [SerializeField] private Text _descriptionText;
    [SerializeField] private RectTransform _newTag;
    [SerializeField] private RectTransform _upgradedTag;
    [SerializeField] private GameObject _hitArea;
    [SerializeField] private int _fontSize = 29;
    [SerializeField] private int _minFontSize = 24;
    [SerializeField] private string _numberColor = "#741A1A";

    private static readonly Regex ColorTag = new Regex("<color=#[0-9A-Fa-f]{6,8}>(.*?)</color>", RegexOptions.Singleline);

    public void Setup(SkillBarContent content, bool isNew)
    {
        _icon.sprite = content.icon;
        _icon.enabled = content.icon != null;
        _nameText.text = content.title;
        FitDescription(content.description);
        TooltipTrigger.Attach(_hitArea, content.tooltip);

        // 標記接在名稱後面
        float x = _nameText.rectTransform.anchoredPosition.x + _nameText.preferredWidth + 18f;
        x = Place(_upgradedTag, !string.IsNullOrEmpty(content.tag), x);
        Place(_newTag, isNew, x);
    }

    private static float Place(RectTransform tag, bool show, float x)
    {
        tag.gameObject.SetActive(show);
        if (!show)
            return x;

        tag.anchoredPosition = new Vector2(x, tag.anchoredPosition.y);
        return x + tag.rect.width + 10f;
    }

    // 說明放不下就一級一級縮字
    private void FitDescription(string description)
    {
        float height = _descriptionText.rectTransform.rect.height;
        for (int size = _fontSize; size >= _minFontSize; size--)
        {
            _descriptionText.fontSize = size;
            _descriptionText.text = ColorTag.Replace(description ?? string.Empty,
                "<size=" + Mathf.RoundToInt(size * 1.2f) + "><color=" + _numberColor + ">$1</color></size>");
            if (_descriptionText.preferredHeight <= height)
                break;
        }
    }
}
