using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 光點：每個玩家回合選一個點和一個順位 N，這一筆第 N 個連到它，這個點的傷害和護盾 2 倍。
/// 中心和被跳過的點都算一個順位。重抽不換光點。
/// 由 <see cref="GestureCombatActionHandler"/> 自動掛在玩家身上。
/// </summary>
public class LightPoint : MonoBehaviour
{
    public const int MinOrdinal = 2;
    public const int MaxOrdinal = 6;
    /// <summary>命中時多加幾倍（跟其他「單一個點」的倍率用加的：兩個疊起來是 3 倍）</summary>
    public const float Bonus = 1f;

    private readonly List<int> candidates = new List<int>();
    private GestureActionRouter router;
    private int pointId = -1;
    private int ordinal;
    private bool needsRoll = true;

    /// <summary>這回合的光點；還抽不出來是 -1</summary>
    public int PointId
    {
        get
        {
            RollIfNeeded();
            return pointId;
        }
    }

    public int Ordinal
    {
        get
        {
            RollIfNeeded();
            return ordinal;
        }
    }

    /// <summary>這個點在這一筆的第 order 個（從 1 開始）連到時，多加幾倍</summary>
    public float BonusFor(int linkedPointId, int order)
    {
        return linkedPointId == PointId && order == Ordinal ? Bonus : 0f;
    }

    // Start 在所有 Awake 之後執行，此時 TurnManager.Instance 已就緒
    private void Start()
    {
        if (TurnManager.Instance != null)
            TurnManager.Instance.OnPlayerTurnStart += MarkForRoll;
    }

    private void OnDestroy()
    {
        if (TurnManager.Instance != null)
            TurnManager.Instance.OnPlayerTurnStart -= MarkForRoll;
    }

    private void MarkForRoll() => needsRoll = true;

    // 第一次有人問的時候才抽：回合開始的當下技能格可能還沒抽好
    private void RollIfNeeded()
    {
        if (!needsRoll)
            return;

        if (router == null)
            router = FindAnyObjectByType<GestureActionRouter>();

        GesturePointRegistry registry = GesturePointRegistry.Instance;
        if (registry == null || router == null || router.ShownSkills.Count == 0)
            return;

        candidates.Clear();
        foreach (GesturePointRegistry.PointRule rule in registry.GetAllRules())
        {
            if (rule == null || rule.point == null || rule.isMiddlePoint)
                continue;

            // 沒有技能的空格連不到
            if (rule.pointFunction == PointFunction.Skill && !router.TryGetSkillIdForPoint(rule.pointId, out _))
                continue;

            candidates.Add(rule.pointId);
        }

        if (candidates.Count == 0)
            return;

        pointId = candidates[Random.Range(0, candidates.Count)];
        ordinal = Random.Range(MinOrdinal, MaxOrdinal + 1);
        needsRoll = false;
    }
}
