using UnityEngine;
using UnityEngine.Events;
using System.Collections.Generic;

public class GestureActionRouter : MonoBehaviour, IGestureActionHandler, IGestureRuntimeActionHandler, ISkillSlotProvider
{
    [Header("Actions")]
    public UnityEvent onAttack;
    public UnityEvent onDefense;
    public UnityEvent onSkill;
    public UnityEvent onTransform;

    [Header("Skill Pool")]
    [Tooltip("玩家擁有的技能。留空時自動使用場景裡的 PlayerSkillPool。")]
    [SerializeField] private PlayerSkillPool skillPool;
    [Tooltip("法陣每一格有多少機率指定從玩家傾向的流派抽（傾向看獎勵選了什麼、強化了什麼）。0 = 完全平均。")]
    [SerializeField, Range(0f, 1f)] private float leaningChance = 0.25f;
    [SerializeField] private List<string> shownSkills = new List<string>();
    public bool enableDebugLogs = false;
    [Tooltip("過中心重抽：手勢經過轉換點時，重抽還沒連到的技能格（舊規則，留著比較用）")]
    [SerializeField] private bool _rerollOnTransform = false;

    public IReadOnlyList<string> ShownSkills => shownSkills;
    
    private bool subscribedToTurnManager;
    private readonly System.Random random = new System.Random();

    private void OnEnable()
    {
        if (!Application.isPlaying)
        {
            return;
        }

        EnsureShownSkillsInitialized();
    }

    private void Start()
    {
        // Start 在所有 Awake 之後執行，此時 TurnManager.Instance 已就緒
        SubscribeToTurnManager();
    }

    private void OnDisable()
    {
        if (!Application.isPlaying)
        {
            return;
        }

        UnsubscribeFromTurnManager();
    }

    private void OnDestroy()
    {
        UnsubscribeFromTurnManager();
    }

    private void SubscribeToTurnManager()
    {
        if (subscribedToTurnManager)
        {
            return;
        }

        if (TurnManager.Instance == null)
        {
            Debug.LogWarning("[GestureActionRouter] 找不到 TurnManager，無法訂閱 OnPlayerTurnStart");
            return;
        }

        TurnManager.Instance.OnPlayerTurnStart += OnPlayerTurnStart;
        subscribedToTurnManager = true;
    }

    private void UnsubscribeFromTurnManager()
    {
        if (!subscribedToTurnManager || TurnManager.Instance == null)
        {
            return;
        }

        TurnManager.Instance.OnPlayerTurnStart -= OnPlayerTurnStart;
        subscribedToTurnManager = false;
    }

    private void OnPlayerTurnStart()
    {
        Debug.Log("玩家回合開始");
        UnlockAllSlots();
        RerollShownSkills();
    }

// 鎖定哪些槽位（index 對應 shownSkills 的位置）
private readonly HashSet<int> lockedSlots = new HashSet<int>();

// 外部呼叫：鎖定 / 解鎖某個槽位
public void LockSlot(int slotIndex)
{
    if (slotIndex >= 0 && slotIndex < shownSkills.Count)
        lockedSlots.Add(slotIndex);
}

public void UnlockSlot(int slotIndex) => lockedSlots.Remove(slotIndex);

public void UnlockAllSlots() => lockedSlots.Clear();

public bool IsSlotLocked(int slotIndex) => lockedSlots.Contains(slotIndex);

    public void OnGestureResolved(GestureResult result)
    {
        if (Application.isPlaying)
        {
            SubscribeToTurnManager();
        }

        EnsureShownSkillsInitialized();
        ApplyTransformedSkills(result);
        LogResolvedSkills(result);

        switch (result.resolvedFunction)
        {
            case PointFunction.Attack:
                onAttack?.Invoke();
                break;
            case PointFunction.Defense:
                onDefense?.Invoke();
                break;
            case PointFunction.Skill:
                onSkill?.Invoke();
                break;
            case PointFunction.Transform:
                if (_rerollOnTransform)
                    RerollShownSkills();
                onTransform?.Invoke();
                break;

        }
    }

    /// <summary>花充能重抽：整盤換掉</summary>
    public void RerollAll()
    {
        UnlockAllSlots();
        RerollShownSkills();
    }

    public void OnTransformActivated(GestureResult previewResult)
    {
        if (!_rerollOnTransform)
        {
            onTransform?.Invoke();
            return;
        }

        if (previewResult.transformPointIndex > 0)
        {
            foreach (var snap in previewResult.pointSnapshots)
            {
                if (snap.lockedBeforeTransform && snap.baseFunction == PointFunction.Skill)
                {
                    int slotIndex = snap.pointId - 5;
                    LockSlot(slotIndex);
                }
            }
            RerollShownSkills();
            onTransform?.Invoke();
            UnlockAllSlots();
        }
        else if (previewResult.transformPointIndex == 0)
        {
            // 起手就是轉換點：前面沒有走過任何技能點，沒有要鎖定的槽位，直接全部重抽
            RerollShownSkills();
            onTransform?.Invoke();
        }
    }

    private void EnsureShownSkillsInitialized()
    {
        if (shownSkills.Count == 0)
        {
            RerollShownSkills();
        }
    }

    private void RerollShownSkills()
{
    // 先把鎖定的技能記下來
    Dictionary<int, string> preserved = new Dictionary<int, string>();
    foreach (int lockedIdx in lockedSlots)
    {
        if (lockedIdx < shownSkills.Count)
            preserved[lockedIdx] = shownSkills[lockedIdx];
    }

    shownSkills.Clear();

    // 先填 4 個空位（null 代表待抽）
    for (int i = 0; i < 4; i++)
        shownSkills.Add(string.Empty);

    // 把鎖定的技能放回原位
    foreach (var kv in preserved)
        shownSkills[kv.Key] = kv.Value;

    // 候選池排除已鎖定的技能（避免重複抽到同一張）
    if (skillPool == null)
        skillPool = PlayerSkillPool.Instance;

    List<SkillDefinition> candidates = new List<SkillDefinition>();
    if (skillPool != null)
        candidates.AddRange(skillPool.Owned);
    else
        Debug.LogWarning("[GestureActionRouter] 找不到 PlayerSkillPool，抽不到技能");

    foreach (var kv in preserved)
        candidates.RemoveAll(skill => skill.skillId == kv.Value);

    SkillArchetype leaning = ArchetypeLeaning.Resolve(skillPool);

    // 只抽沒被鎖定的空槽
    for (int i = 0; i < shownSkills.Count; i++)
    {
        if (lockedSlots.Contains(i)) continue;    // 鎖定的跳過
        if (candidates.Count == 0) break;

        shownSkills[i] = LeaningSkillPicker.Take(candidates, leaning, leaningChance, random).skillId;
    }
}

    private void ApplyTransformedSkills(GestureResult result)
    {
        for (int i = 0; i < result.pointSnapshots.Count; i++)
        {
            GesturePointSnapshot point = result.pointSnapshots[i];
            if (point.finalFunction != PointFunction.Skill)
            {
                continue;
            }

            int slotIndex = point.pointId - 5;
            if (slotIndex < 0 || slotIndex >= shownSkills.Count)
            {
                continue;
            }

            point.resolvedSkillId = shownSkills[slotIndex];
        }
    }

    private void LogResolvedSkills(GestureResult result)
    {
        if (!enableDebugLogs || result == null)
        {
            return;
        }

        for (int i = 0; i < result.pointSnapshots.Count; i++)
        {
            GesturePointSnapshot point = result.pointSnapshots[i];
            if (point.finalFunction != PointFunction.Skill)
            {
                continue;
            }

            string skill = string.IsNullOrEmpty(point.resolvedSkillId) ? "(not assigned)" : point.resolvedSkillId;
            Debug.Log($"[手勢][技能] 點位={point.pointId}，最終功能={point.finalFunction}，技能={skill}");
        }
    }

    public bool TryGetSkillIdForPoint(int pointId, out string skillId)
    {
        int slotIndex = pointId - 5;
        if (slotIndex < 0 || slotIndex >= shownSkills.Count)
        {
            skillId = string.Empty;
            return false;
        }

        skillId = shownSkills[slotIndex];
        return !string.IsNullOrEmpty(skillId);
    }
}
