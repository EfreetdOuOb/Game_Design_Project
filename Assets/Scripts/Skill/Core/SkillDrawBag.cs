using System.Collections.Generic;

/// <summary>
/// 法陣抽技能的袋子：上場的技能全部輪過一次才會重複。
/// 剩下沒抽過的不夠填滿盤面時，先放剩下的，再重新裝滿補完。只做計算，不碰場景。
/// </summary>
public class SkillDrawBag
{
    private readonly List<string> remaining = new List<string>();
    private readonly List<string> pickable = new List<string>();
    private readonly System.Random random;

    public SkillDrawBag(System.Random random)
    {
        this.random = random;
    }

    /// <summary>重新洗牌（每場戰鬥開始時）</summary>
    public void Reset()
    {
        remaining.Clear();
    }

    /// <summary>抽一個不在 onBoard 裡的技能；上場的都已經在盤面上就回傳 null。</summary>
    public string Draw(IReadOnlyList<SkillDefinition> lineup, ICollection<string> onBoard)
    {
        // 被換下場的技能不該再抽到
        remaining.RemoveAll(id => !InLineup(lineup, id));

        CollectPickable(onBoard);
        if (pickable.Count == 0)
        {
            // 這一輪抽完了：裝回全部。還在盤面上的那幾個留在袋子裡，這一輪稍後才抽
            for (int i = 0; i < lineup.Count; i++)
            {
                if (!remaining.Contains(lineup[i].skillId))
                    remaining.Add(lineup[i].skillId);
            }

            CollectPickable(onBoard);
            if (pickable.Count == 0)
                return null;
        }

        string choice = pickable[random.Next(pickable.Count)];
        remaining.Remove(choice);
        return choice;
    }

    private void CollectPickable(ICollection<string> onBoard)
    {
        pickable.Clear();
        for (int i = 0; i < remaining.Count; i++)
        {
            if (!onBoard.Contains(remaining[i]))
                pickable.Add(remaining[i]);
        }
    }

    private static bool InLineup(IReadOnlyList<SkillDefinition> lineup, string skillId)
    {
        for (int i = 0; i < lineup.Count; i++)
        {
            if (lineup[i].skillId == skillId)
                return true;
        }

        return false;
    }
}
