using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 光點：每個玩家回合選一個點和一個順位 N，這一筆第 N 個連到它，這個點的傷害和護盾 2 倍。
/// 中心也算一個順位。重抽不換光點。
/// 水元素的移光：這一筆第一次連過中心後，光點換到對面的點，順位不變。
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

    /// <summary>教學還沒教到光點時關掉：不顯示也不生效</summary>
    public bool Suppressed { get; set; }

    /// <summary>這回合的光點；還抽不出來或被關掉是 -1</summary>
    public int PointId
    {
        get
        {
            if (Suppressed)
                return -1;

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

    /// <summary>移光的回合，連過中心後光點在哪個點；不移動（或對面連不到）是 -1</summary>
    public int MovedPointId
    {
        get
        {
            if (!BoardInterference.LightMoves || PointId < 0)
                return -1;

            GesturePointRegistry registry = GesturePointRegistry.Instance;
            int opposite = registry != null ? registry.OppositeOf(PointId) : -1;
            return opposite >= 0 && CanConnect(registry, opposite) ? opposite : -1;
        }
    }

    // 被封的點、沒有技能的技能格連不到
    private bool CanConnect(GesturePointRegistry registry, int id)
    {
        if (BoardInterference.IsSealed(id))
            return false;

        return registry.SlotOfPoint(id) < 0 || (router != null && router.TryGetSkillIdForPoint(id, out _));
    }

    /// <summary>這一筆第 order 個連到時，光點算在哪個點</summary>
    public int PointIdAt(GestureResult gesture, int order)
    {
        if (gesture != null && gesture.hasTransform && order - 1 > gesture.transformPointIndex)
        {
            int moved = MovedPointId;
            if (moved > 0)
                return moved;
        }

        return PointId;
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

    /// <summary>教學用：這回合的光點指定在某個點、某個順位</summary>
    public void Force(int point, int order)
    {
        pointId = point;
        ordinal = order;
        needsRoll = false;
    }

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
            if (rule == null || rule.point == null || rule.isMiddlePoint || BoardInterference.IsSealed(rule.pointId))
                continue;

            // 沒有技能的空格連不到
            if (rule.pointFunction == PointFunction.Skill && !router.TryGetSkillIdForPoint(rule.pointId, out _))
                continue;

            candidates.Add(rule.pointId);
        }

        // 移光的回合只抽「對面也連得到」的點，預告過的移光才一定會發生
        if (BoardInterference.LightMoves)
        {
            List<int> movable = candidates.FindAll(id =>
            {
                int opposite = registry.OppositeOf(id);
                return opposite >= 0 && CanConnect(registry, opposite);
            });
            if (movable.Count > 0)
            {
                candidates.Clear();
                candidates.AddRange(movable);
            }
        }

        if (candidates.Count == 0)
            return;

        pointId = candidates[Random.Range(0, candidates.Count)];
        ordinal = Random.Range(MinOrdinal, MaxOrdinal + 1);
        needsRoll = false;
    }
}
