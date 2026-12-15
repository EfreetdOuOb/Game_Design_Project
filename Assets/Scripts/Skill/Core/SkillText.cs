using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

/// <summary>能提供說明文字的零件（技能效果、傷害加成）：有哪些數值、沒人寫說明時預設怎麼講。</summary>
public interface ISkillTextPart
{
    /// <summary>登記說明文字可以用的數值；名稱就是說明裡的代號，例如「易傷層數」→ {易傷層數}</summary>
    void CollectTextValues(SkillTextValues values);

    /// <summary>技能沒有自己寫說明時用的句子（可以用上面登記的代號）；沒有可說的就回傳 null</summary>
    string DefaultText { get; }
}

/// <summary>一個技能目前所有可以填進說明的數值。強化、磨刃、虛弱造成的變化都已經算進去。</summary>
public class SkillTextValues
{
    public class Entry
    {
        public string name;
        public float original;
        public float current;
        public string suffix;

        public bool IsChanged => !Mathf.Approximately(original, current);

        /// <summary>沒變 = 一般數值色，比原本高 = 提升色，比原本低 = 降低色</summary>
        public string Colored => TooltipText.Value(PlainText, IsChanged ? current.CompareTo(original) : 0);
        public string ColoredOriginal => TooltipText.Value(Format(original), 0);
        public string PlainText => Format(current);

        private string Format(float value) => value.ToString("0.##") + suffix;
    }

    /// <summary>要不要算強化後的數值</summary>
    public readonly bool Upgraded;
    /// <summary>施放者；null = 只看技能本身的數值（獎勵卡片、冥想面板）</summary>
    public readonly CombatActor Caster;

    private readonly List<Entry> entries = new List<Entry>();

    public IReadOnlyList<Entry> Entries => entries;

    public SkillTextValues(bool upgraded, CombatActor caster)
    {
        Upgraded = upgraded;
        Caster = caster;
    }

    /// <param name="upgradeBonus">強化後會多多少</param>
    public void Add(string name, float value, float upgradeBonus = 0f, string suffix = "")
    {
        AddEntry(name, value, value + (Upgraded ? upgradeBonus : 0f), suffix);
    }

    /// <summary>攻擊的傷害：會另外算進施放者身上的加成（磨刃、虛弱…），公式和實際結算同一套。</summary>
    public void AddDamage(string name, int damage, int upgradeBonus, float multiplier = 1f)
    {
        int current = damage + (Upgraded ? upgradeBonus : 0);
        AddEntry(name,
            DamageCalculator.CalculateOutgoing(null, damage, multiplier),
            DamageCalculator.CalculateOutgoing(Caster, current, multiplier), string.Empty);
    }

    public Entry Find(string name)
    {
        for (int i = 0; i < entries.Count; i++)
        {
            if (entries[i].name == name)
                return entries[i];
        }

        return null;
    }

    private void AddEntry(string name, float original, float current, string suffix)
    {
        // 同一個技能掛了兩個同類零件時，第二個的代號後面加 2
        string unique = name;
        for (int i = 2; Find(unique) != null; i++)
            unique = name + i;

        entries.Add(new Entry { name = unique, original = original, current = current, suffix = suffix });
    }
}

/// <summary>把說明文字裡的 {代號} 換成上色的數值，其他字原封不動。</summary>
public static class SkillText
{
    private static readonly Regex Token = new Regex(@"\{([^{}]+)\}");

    public static string Render(string template, SkillTextValues values)
    {
        if (string.IsNullOrEmpty(template))
            return string.Empty;

        string text = Token.Replace(template, match =>
        {
            SkillTextValues.Entry entry = values.Find(match.Groups[1].Value.Trim());
            return entry != null ? entry.Colored : match.Value;
        });
        return TooltipText.NoBreakSpaces(text);
    }

    /// <summary>找出說明裡打錯、沒有對應數值的代號</summary>
    public static List<string> FindUnknownTokens(string template, SkillTextValues values)
    {
        List<string> unknown = new List<string>();
        foreach (Match match in Token.Matches(template ?? string.Empty))
        {
            if (values.Find(match.Groups[1].Value.Trim()) == null)
                unknown.Add(match.Value);
        }

        return unknown;
    }
}
