using System.Collections.Generic;

/// <summary>
/// 抽隨機事件：固定比例抽「有效果的」或「純文字的」，同一局不重複；
/// 抽到的那一類抽完了就抽另一類，兩類都抽完才清掉紀錄重新抽。只做計算。
/// </summary>
public class EventPicker
{
    private readonly HashSet<EventDefinition> seen = new HashSet<EventDefinition>();
    private readonly List<EventDefinition> effects = new List<EventDefinition>();
    private readonly List<EventDefinition> texts = new List<EventDefinition>();

    public void Reset() => seen.Clear();

    public EventDefinition Pick(IReadOnlyList<EventDefinition> all, float effectChance, System.Random random)
    {
        Collect(all);
        if (effects.Count == 0 && texts.Count == 0)
        {
            seen.Clear();
            Collect(all);
        }

        bool wantEffect = random.NextDouble() < effectChance;
        List<EventDefinition> source = wantEffect ? effects : texts;
        if (source.Count == 0)
            source = wantEffect ? texts : effects;

        if (source.Count == 0)
            return null;

        EventDefinition choice = source[random.Next(source.Count)];
        seen.Add(choice);
        return choice;
    }

    private void Collect(IReadOnlyList<EventDefinition> all)
    {
        effects.Clear();
        texts.Clear();
        for (int i = 0; all != null && i < all.Count; i++)
        {
            EventDefinition item = all[i];
            if (item == null || item.mandatory || seen.Contains(item))
                continue;

            (item.HasEffect ? effects : texts).Add(item);
        }
    }
}
