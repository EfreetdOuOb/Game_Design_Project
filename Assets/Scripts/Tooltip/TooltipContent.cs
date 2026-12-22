using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 一個懸浮說明的內容：標題 + 若干行說明（可用 &lt;color&gt;、&lt;b&gt; 等富文字標籤）。
/// 只是純資料，跟畫面怎麼畫無關；由 <see cref="TooltipSystem"/> 負責顯示。
/// </summary>
public class TooltipContent
{
    /// <summary>說明框的預設配色：標題米白、內文淡金</summary>
    public static readonly Color TitleColor = new Color(0.95f, 0.92f, 0.84f, 1f);
    public static readonly Color BodyColor = new Color(0.91f, 0.84f, 0.63f, 1f);

    public string title;
    public Color titleColor = TitleColor;
    public readonly List<string> lines = new List<string>();

    public TooltipContent(string title)
    {
        this.title = title;
    }

    public TooltipContent Line(string text)
    {
        if (!string.IsNullOrEmpty(text))
            lines.Add(text);
        return this;
    }

    /// <summary>空一行，把說明分成不同段落</summary>
    public TooltipContent Gap()
    {
        if (lines.Count > 0 && lines[lines.Count - 1] != string.Empty)
            lines.Add(string.Empty);
        return this;
    }

    public TooltipContent Lines(IEnumerable<string> texts)
    {
        if (texts == null)
            return this;

        foreach (string text in texts)
            Line(text);
        return this;
    }

    public string Body => TooltipText.NoBreakSpaces(string.Join("\n", lines));

    /// <summary>內容是否有變（給 TooltipSystem 判斷要不要重排版）</summary>
    public bool SameAs(TooltipContent other)
    {
        return other != null && title == other.title && Body == other.Body;
    }
}

/// <summary>懸浮說明的富文字配色：數字、關鍵字用固定顏色，全遊戲看起來一致。</summary>
public static class TooltipText
{
    public static string Damage(object value) => Colored(value, CombatPalette.Damage);
    public static string Shield(object value) => Colored(value, CombatPalette.Shield);
    public static string Heal(object value) => Colored(value, CombatPalette.Heal);
    public static string Keyword(object value) => Colored(value, CombatPalette.Keyword);
    public static string Dim(object value) => Colored(value, CombatPalette.Dim);

    /// <param name="trend">0 = 沒變，大於 0 = 比原本高，小於 0 = 比原本低</param>
    public static string Value(object value, int trend)
    {
        return Colored(value, trend > 0 ? CombatPalette.Raised : trend < 0 ? CombatPalette.Lowered : CombatPalette.Keyword);
    }

    /// <summary>
    /// 內建 Text 看到空白就優先在那裡換行，中文句子夾數字時會斷在奇怪的地方。
    /// 換成「不換行空白」看起來一樣，但每一行會排滿才換。
    /// </summary>
    public static string NoBreakSpaces(string text)
    {
        return text.Replace(' ', '\u00A0');
    }

    private static string Colored(object value, Color color)
    {
        return "<color=#" + CombatPalette.Hex(color) + "><b>" + value + "</b></color>";
    }
}
