using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 破綻圈：每個玩家回合選一個點，圈上有一個缺口朝向相鄰的點。線從缺口那一側連進這個點，
/// 它的傷害、護盾和毒多加 2 倍。上場 4 個破綻技能時才有。重抽不換位置和缺口。
/// 由 <see cref="GestureCombatActionHandler"/> 自動掛在玩家身上。
/// </summary>
public class ExposeRing : MonoBehaviour
{
    /// <summary>打中時多加幾倍（跟光點、轉換用加的：單獨是 3 倍，加光點是 4 倍）</summary>
    public const float Bonus = 2f;
    /// <summary>缺口方向左右各幾度</summary>
    public const float GapHalfAngle = 45f;
    // 點位不是正八邊形，剛好 45 度的位置會差一點點
    private const float Tolerance = 1f;

    private readonly List<int> candidates = new List<int>();
    private readonly List<int> neighbours = new List<int>();
    private GestureActionRouter router;
    private LightPoint lightPoint;
    private int pointId = -1;
    private int gapPointId = -1;
    private bool needsRoll = true;

    /// <summary>這回合破綻圈在哪個點；沒有開放或抽不出來是 -1</summary>
    public int PointId
    {
        get
        {
            if ((StyleActions.Open & SkillArchetype.Expose) == 0)
                return -1;

            RollIfNeeded();
            return pointId;
        }
    }

    /// <summary>缺口朝向的點</summary>
    public int GapPointId => PointId > 0 ? gapPointId : -1;

    /// <summary>缺口朝哪個方向（法陣的本地座標，長度 1）</summary>
    public Vector2 GapDirection => Direction(PointId, gapPointId);

    /// <summary>線從 fromPointId 連進 enteredPointId，有沒有穿過缺口</summary>
    public bool Admits(int enteredPointId, int fromPointId)
    {
        if (enteredPointId <= 0 || enteredPointId != PointId)
            return false;

        return Vector2.Angle(Direction(enteredPointId, fromPointId), GapDirection) <= GapHalfAngle + Tolerance;
    }

    // Start 在所有 Awake 之後執行，此時 TurnManager.Instance 已就緒
    private void Start()
    {
        lightPoint = GetComponent<LightPoint>();
        if (TurnManager.Instance == null)
            return;

        TurnManager.Instance.OnPlayerTurnStart += MarkForRoll;
        TurnManager.Instance.OnBattleStart += MarkForRoll;
    }

    private void OnDestroy()
    {
        if (TurnManager.Instance == null)
            return;

        TurnManager.Instance.OnPlayerTurnStart -= MarkForRoll;
        TurnManager.Instance.OnBattleStart -= MarkForRoll;
    }

    private void MarkForRoll()
    {
        needsRoll = true;
        pointId = -1;
        gapPointId = -1;
    }

    /// <summary>測試和截圖用：指定這回合的位置和缺口</summary>
    public void Force(int point, int gap)
    {
        pointId = point;
        gapPointId = gap;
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

        int light = lightPoint != null ? lightPoint.PointId : -1;
        candidates.Clear();
        foreach (GesturePointRegistry.PointRule rule in registry.GetAllRules())
        {
            if (rule == null || rule.point == null || rule.isMiddlePoint || rule.pointId == light
                || !CanReach(rule.pointId) || !HasValue(rule.pointId))
                continue;

            CollectGaps(rule.pointId);
            if (neighbours.Count > 0)
                candidates.Add(rule.pointId);
        }

        if (candidates.Count == 0)
            return;

        pointId = candidates[Random.Range(0, candidates.Count)];
        CollectGaps(pointId);
        gapPointId = neighbours[Random.Range(0, neighbours.Count)];
        needsRoll = false;
    }

    // 沒被封、不是空的技能格
    private bool CanReach(int id)
    {
        if (BoardInterference.IsSealed(id))
            return false;

        return GesturePointRegistry.Instance.SlotOfPoint(id) < 0 || router.TryGetSkillIdForPoint(id, out _);
    }

    // 只有狀態、沒有傷害／護盾／毒的技能（易傷）放大不了
    private bool HasValue(int id)
    {
        if (GesturePointRegistry.Instance.SlotOfPoint(id) < 0)
            return true;

        if (!router.TryGetSkillIdForPoint(id, out string skillId))
            return false;

        SkillDefinition skill = CombatCatalog.FindSkill(skillId);
        bool upgraded = SkillUpgradeManager.Instance != null && SkillUpgradeManager.Instance.IsUpgraded(skillId);
        return skill != null && skill.UsesPointBonus(upgraded);
    }

    // 缺口可以朝向的點：相鄰、這回合連得到、中間沒有牆
    private void CollectGaps(int id)
    {
        neighbours.Clear();
        GesturePointRegistry registry = GesturePointRegistry.Instance;
        foreach ((int a, int b) in GestureBoardRules.WallSpots)
        {
            int other = a == id ? b : b == id ? a : -1;
            if (other < 0 || registry.GetPointTransformById(other) == null || !CanReach(other) || Walled(other, id))
                continue;

            neighbours.Add(other);
        }
    }

    private static bool Walled(int from, int to)
    {
        int spot = BoardInterference.WallSpot;
        if (spot < 0)
            return false;

        GestureBoardRules.WallSegment(Local(GestureBoardRules.WallSpots[spot].a), Local(GestureBoardRules.WallSpots[spot].b),
            out Vector2 wallFrom, out Vector2 wallTo);
        return GestureBoardRules.SegmentsCross(Local(from), Local(to), wallFrom, wallTo);
    }

    private static Vector2 Direction(int from, int to)
    {
        if (from <= 0 || to <= 0)
            return Vector2.zero;

        return (Local(to) - Local(from)).normalized;
    }

    // 點位都直接放在法陣底下，法陣的本地座標跟畫線用的是同一套
    private static Vector2 Local(int id)
    {
        RectTransform point = GesturePointRegistry.Instance != null
            ? GesturePointRegistry.Instance.GetPointTransformById(id) : null;
        return point != null
            ? (Vector2)point.parent.InverseTransformPoint(point.TransformPoint(point.rect.center))
            : Vector2.zero;
    }
}
