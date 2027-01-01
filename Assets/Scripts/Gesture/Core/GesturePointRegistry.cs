using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>這一局對角落做的選擇（第 5 層石碑問一次）</summary>
public enum CornerChoice { None, Swap, Keep }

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

    // ---- 點位 <-> 技能槽：前 4 格固定是點 5～8；這一局選了「換」就多第 5 格，每回合落在隨機一個角落 ----

    public const int BaseSkillSlots = 4;
    public const int MaxSkillSlots = 5;
    /// <summary>選「不換」時，角落每下攻擊和每次護盾多多少</summary>
    public const int KeptCornerBonus = 1;
    private const int FirstSkillPoint = 5;
    private const int LastCornerPoint = 4;

    // 這回合是技能格的角落；沒有是 0
    private int skillCorner;
    private int pinnedCorner;

    public CornerChoice Choice { get; private set; }
    public int SkillSlotCount => Choice == CornerChoice.Swap ? MaxSkillSlots : BaseSkillSlots;

    /// <summary>技能格變多、換到別的角落，或開新的一局改回來</summary>
    public event Action OnSkillSlotsChanged;

    /// <summary>這個點是第幾個技能槽；不是技能槽回傳 -1</summary>
    public int SlotOfPoint(int pointId)
    {
        if (pointId >= FirstSkillPoint && pointId < FirstSkillPoint + BaseSkillSlots)
            return pointId - FirstSkillPoint;

        return skillCorner > 0 && pointId == skillCorner ? BaseSkillSlots : -1;
    }

    public int PointOfSlot(int slot)
    {
        if (slot < 0 || slot >= SkillSlotCount)
            return -1;

        return slot < BaseSkillSlots ? FirstSkillPoint + slot : skillCorner;
    }

    /// <summary>整局只能選一次，不能改回來</summary>
    public bool TryChooseCorner(CornerChoice choice)
    {
        if (Choice != CornerChoice.None || choice == CornerChoice.None)
            return false;

        Choice = choice;
        if (choice == CornerChoice.Swap)
            MoveSkillCorner(pinnedCorner > 0 ? pinnedCorner : UnityEngine.Random.Range(1, LastCornerPoint + 1));
        return true;
    }

    /// <summary>
    /// 回合開始時抽這回合的技能角落。由 <see cref="TurnManager"/> 在通知其他人之前呼叫，重抽技能和光點才看得到新的位置。
    /// </summary>
    public void RollSkillCorner()
    {
        if (Choice == CornerChoice.Swap)
            MoveSkillCorner(pinnedCorner > 0 ? pinnedCorner : UnityEngine.Random.Range(1, LastCornerPoint + 1));
    }

    /// <summary>教學用：技能角落固定在這個點；0 = 恢復每回合隨機</summary>
    public void PinSkillCorner(int pointId)
    {
        pinnedCorner = pointId;
        if (Choice == CornerChoice.Swap && pointId > 0)
            MoveSkillCorner(pointId);
    }

    public void ResetForNewRun()
    {
        pinnedCorner = 0;
        if (Choice == CornerChoice.None)
            return;

        Choice = CornerChoice.None;
        if (skillCorner > 0)
            SetFunction(skillCorner, PointFunction.Attack);
        skillCorner = 0;
        OnSkillSlotsChanged?.Invoke();
    }

    // 換過去的角落不再是攻擊，過了中心也不變防禦
    private void MoveSkillCorner(int pointId)
    {
        if (pointId == skillCorner)
            return;

        if (skillCorner > 0)
            SetFunction(skillCorner, PointFunction.Attack);
        skillCorner = pointId;
        SetFunction(pointId, PointFunction.Skill);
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