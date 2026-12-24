using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 首字放大佔兩行的內文。自己斷行：標點不會出現在行首，保留文字裡原本的換行。
/// 物件左上角是內文區的左上角，寬度就是最寬能排到哪裡。第一個字是標點或引號時不放大。
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class UiDropCapText : MonoBehaviour
{
    [Tooltip("放大的首字")]
    [SerializeField] private Text _cap;
    [Tooltip("一行的樣子（字型、大小、顏色）；執行時照它複製出其他行")]
    [SerializeField] private Text _line;
    [SerializeField, Min(1f)] private float _lineHeight = 74f;
    [Tooltip("首字旁邊那兩行往右縮多少")]
    [SerializeField, Min(0f)] private float _indent = 152f;
    [Tooltip("超過這麼多行，整段往上挪，不壓到下面的按鈕")]
    [SerializeField, Min(1)] private int _linesBeforeShift = 5;

    private const int CapLines = 2;
    private const string NoLineStart = "，。、？！：；」』）】》…—～,.?!:;)]}%";
    private const string NoLineEnd = "「『（【《([{";

    private readonly List<Text> lines = new List<Text>();

    public void SetText(string content)
    {
        content = (content ?? string.Empty).Replace("\r", string.Empty).Trim();

        bool hasCap = content.Length > 0 && char.IsLetterOrDigit(content[0]);
        _cap.gameObject.SetActive(hasCap);
        if (hasCap)
        {
            _cap.text = content.Substring(0, 1);
            content = content.Substring(1);
        }

        var wrapped = new List<string>();
        float width = ((RectTransform)transform).rect.width;
        foreach (string paragraph in content.Split('\n'))
            Wrap(paragraph, hasCap, width, wrapped);

        if (lines.Count == 0)
            lines.Add(_line);
        while (lines.Count < wrapped.Count)
            lines.Add(Instantiate(_line, _line.transform.parent));

        float shift = Mathf.Max(0, wrapped.Count - _linesBeforeShift) * _lineHeight;
        for (int i = 0; i < lines.Count; i++)
        {
            bool used = i < wrapped.Count;
            lines[i].gameObject.SetActive(used);
            if (!used)
                continue;

            lines[i].text = wrapped[i];
            float x = hasCap && i < CapLines ? _indent : 0f;
            lines[i].rectTransform.anchoredPosition = new Vector2(x, shift - (i + 0.5f) * _lineHeight);
        }

        if (hasCap)
        {
            Vector2 position = _cap.rectTransform.anchoredPosition;
            position.y = shift - _lineHeight * CapLines * 0.5f;
            _cap.rectTransform.anchoredPosition = position;
        }
    }

    private void Wrap(string paragraph, bool hasCap, float width, List<string> result)
    {
        var line = new StringBuilder();
        float used = 0f;

        foreach (string token in Tokens(paragraph))
        {
            float limit = width - (hasCap && result.Count < CapLines ? _indent : 0f);
            float size = Measure(token);

            if (line.Length > 0 && used + size > limit)
            {
                result.Add(line.ToString().TrimEnd());
                line.Length = 0;
                used = 0f;
            }

            if (line.Length == 0 && token.Trim().Length == 0)
                continue;

            line.Append(token);
            used += size;
        }

        result.Add(line.ToString().TrimEnd());
    }

    // 不能拆開的單位：一個中文字或一串英數字，加上黏著它的標點
    internal static IEnumerable<string> Tokens(string text)
    {
        var token = new StringBuilder();
        for (int i = 0; i < text.Length; i++)
        {
            token.Append(text[i]);

            if (i + 1 < text.Length)
            {
                char next = text[i + 1];
                bool word = text[i] < 128 && next < 128 && char.IsLetterOrDigit(text[i]) && char.IsLetterOrDigit(next);
                if (word || NoLineEnd.IndexOf(text[i]) >= 0 || NoLineStart.IndexOf(next) >= 0)
                    continue;
            }

            yield return token.ToString();
            token.Length = 0;
        }
    }

    private float Measure(string text)
    {
        Font font = _line.font;
        font.RequestCharactersInTexture(text, _line.fontSize, _line.fontStyle);

        float width = 0f;
        foreach (char c in text)
        {
            if (font.GetCharacterInfo(c, out CharacterInfo info, _line.fontSize, _line.fontStyle))
                width += info.advance;
        }

        return width;
    }
}
