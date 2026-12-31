using System;
using System.Collections.Generic;
using UnityEngine;

public class GesturePointRegistry : MonoBehaviour
{
    public static GesturePointRegistry Instance { get; private set; }

    [Serializable]
    public class PointRule
    {
        public RectTransform point;
        [Range(1, 9)] public int pointId=1;
        public bool isMiddlePoint;
        public PointFunction pointFunction = PointFunction.None;
    }

    [Header("Point Rules (1~9)")]
    public PointRule[] pointRules = new PointRule[9];

    private readonly Dictionary<RectTransform, PointRule> ruleMap = new Dictionary<RectTransform, PointRule>();

    // ---- 點位 <-> 技能槽：前 4 格固定是點 5～8，之後是這一局變成技能的角落（照選的順序） ----

    public const int BaseSkillSlots = 4;
    public const int MaxSkillSlots = 6;
    private const int FirstSkillPoint = 5;
    private const int LastCornerPoint = 4;

    private readonly List<int> skillCorners = new List<int>();

    public int SkillSlotCount => BaseSkillSlots + skillCorners.Count;

    /// <summary>技能槽變多，或開新的一局改回來</summary>
    public event Action OnSkillSlotsChanged;

    /// <summary>這個點是第幾個技能槽；不是技能槽回傳 -1</summary>
    public int SlotOfPoint(int pointId)
    {
        if (pointId >= FirstSkillPoint && pointId < FirstSkillPoint + BaseSkillSlots)
            return pointId - FirstSkillPoint;

        int corner = skillCorners.IndexOf(pointId);
        return corner < 0 ? -1 : BaseSkillSlots + corner;
    }

    public int PointOfSlot(int slot)
    {
        if (slot < 0 || slot >= SkillSlotCount)
            return -1;

        return slot < BaseSkillSlots ? FirstSkillPoint + slot : skillCorners[slot - BaseSkillSlots];
    }

    /// <summary>還能不能選這個角落當技能槽</summary>
    public bool CanConvertCorner(int pointId)
    {
        return pointId >= 1 && pointId <= LastCornerPoint && SkillSlotCount < MaxSkillSlots && !skillCorners.Contains(pointId);
    }

    /// <summary>把角落變成技能槽：不再是攻擊，過了中心也不變防禦。這一局不能改回來。</summary>
    public bool TryConvertCorner(int pointId)
    {
        if (!CanConvertCorner(pointId))
            return false;

        skillCorners.Add(pointId);
        SetFunction(pointId, PointFunction.Skill);
        ApplySkillSlotCount();
        return true;
    }

    public void ResetForNewRun()
    {
        if (skillCorners.Count == 0)
            return;

        for (int i = 0; i < skillCorners.Count; i++)
            SetFunction(skillCorners[i], PointFunction.Attack);
        skillCorners.Clear();
        ApplySkillSlotCount();
    }

    // 上場上限看技能槽總數，要先改好，訂閱者才抽得到新名單
    private void ApplySkillSlotCount()
    {
        PlayerSkillPool.Instance?.SetLineupLimit(SkillSlotCount >= MaxSkillSlots
            ? PlayerSkillPool.ExpandedLineupLimit
            : PlayerSkillPool.DefaultLineupLimit);
        OnSkillSlotsChanged?.Invoke();
    }

    private void SetFunction(int pointId, PointFunction function)
    {
        for (int i = 0; i < pointRules.Length; i++)
        {
            if (pointRules[i] != null && pointRules[i].pointId == pointId)
                pointRules[i].pointFunction = function;
        }
    }

    private void Awake()
    {
        Instance = this;
        Rebuild();
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    public void Rebuild()
    {
        ruleMap.Clear();

        if (pointRules == null)
        {
            return;
        }

        for (int i = 0; i < pointRules.Length; i++)
        {
            PointRule rule = pointRules[i];
            if (rule == null || rule.point == null)
            {
                continue;
            }

            if (!ruleMap.ContainsKey(rule.point))
            {
                ruleMap.Add(rule.point, rule);
            }
        }
    }

    public bool IsMiddlePoint(RectTransform point)
    {
        return TryGetRule(point, out PointRule rule) && rule.isMiddlePoint;
    }

    public int GetPointId(RectTransform point)
    {
        return TryGetRule(point, out PointRule rule) ? rule.pointId : -1;
    }

    public PointFunction GetPointFunction(RectTransform point)
    {
        return TryGetRule(point, out PointRule rule) ? rule.pointFunction : PointFunction.None;
    }

    public IReadOnlyList<PointRule> GetAllRules()
    {
        return pointRules;
    }

    public RectTransform GetPointTransformById(int pointId)
    {
        if (pointRules == null)
        {
            return null;
        }

        for (int i = 0; i < pointRules.Length; i++)
        {
            PointRule rule = pointRules[i];
            if (rule != null && rule.pointId == pointId)
            {
                return rule.point;
            }
        }

        return null;
    }

    /// <summary>法陣上隔著中心的那一點（角落對角落、技能點對技能點）；中心回傳 -1</summary>
    public int OppositeOf(int pointId)
    {
        RectTransform point = GetPointTransformById(pointId);
        RectTransform middle = null;
        foreach (PointRule rule in pointRules)
        {
            if (rule != null && rule.isMiddlePoint)
                middle = rule.point;
        }

        if (point == null || middle == null || point == middle)
            return -1;

        Vector3 mirrored = middle.position * 2f - point.position;
        int best = -1;
        float bestDistance = float.MaxValue;
        foreach (PointRule rule in pointRules)
        {
            if (rule == null || rule.point == null || rule.isMiddlePoint)
                continue;

            float distance = (rule.point.position - mirrored).sqrMagnitude;
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = rule.pointId;
            }
        }

        return best;
    }

    private bool TryGetRule(RectTransform point, out PointRule rule)
    {
        if (point == null)
        {
            rule = null;
            return false;
        }

        return ruleMap.TryGetValue(point, out rule);
    }
}