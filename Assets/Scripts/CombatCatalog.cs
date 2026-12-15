using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 全遊戲技能與狀態的總目錄，也是唯一的查詢入口。
/// 清單由編輯器自動維護（見 CombatCatalogSync）：在專案任何地方新增、刪除技能或狀態資產，這裡就會跟著更新，
/// 戰鬥、法陣、獎勵、冥想強化、懸浮說明都從這裡讀，不需要再手動登記到各個地方。
/// </summary>
public class CombatCatalog : ScriptableObject
{
    public const string ResourceName = "CombatCatalog";

    [Tooltip("自動維護，不用手動編輯")]
    [SerializeField] private List<SkillDefinition> skills = new List<SkillDefinition>();
    [Tooltip("自動維護，不用手動編輯")]
    [SerializeField] private List<StatusDefinition> statuses = new List<StatusDefinition>();

    private static CombatCatalog instance;
    private Dictionary<string, SkillDefinition> skillMap;
    private Dictionary<string, StatusDefinition> statusMap;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
    }

    private static CombatCatalog Instance
    {
        get
        {
            if (instance == null)
            {
                instance = Resources.Load<CombatCatalog>(ResourceName);
                if (instance == null)
                {
                    Debug.LogError("[戰鬥目錄] 找不到 Resources/" + ResourceName + "，請執行選單「工具/戰鬥資料/重新整理並檢查」");
                    instance = CreateInstance<CombatCatalog>();
                }

                instance.BuildMaps();
            }

            return instance;
        }
    }

    public static IReadOnlyList<SkillDefinition> Skills => Instance.skills;

    public static SkillDefinition FindSkill(string skillId)
    {
        return !string.IsNullOrEmpty(skillId) && Instance.skillMap.TryGetValue(skillId, out SkillDefinition skill) ? skill : null;
    }

    /// <summary>查狀態的規則與圖示；沒有建資產的狀態會回傳一份預設值（名稱用 id、沒有上限），不會是 null。</summary>
    public static StatusDefinition GetStatus(string statusId)
    {
        string key = statusId ?? string.Empty;
        CombatCatalog catalog = Instance;
        if (catalog.statusMap.TryGetValue(key, out StatusDefinition status))
            return status;

        status = CreateInstance<StatusDefinition>();
        status.statusId = key;
        status.displayName = key;
        catalog.statusMap[key] = status;
        return status;
    }

    private void BuildMaps()
    {
        skillMap = new Dictionary<string, SkillDefinition>();
        for (int i = 0; i < skills.Count; i++)
        {
            if (skills[i] != null && !string.IsNullOrEmpty(skills[i].skillId))
                skillMap[skills[i].skillId] = skills[i];
        }

        statusMap = new Dictionary<string, StatusDefinition>();
        for (int i = 0; i < statuses.Count; i++)
        {
            if (statuses[i] != null && !string.IsNullOrEmpty(statuses[i].statusId))
                statusMap[statuses[i].statusId] = statuses[i];
        }
    }

#if UNITY_EDITOR
    /// <summary>給編輯器的自動同步用；清單有變才回傳 true。</summary>
    public bool EditorSetContents(List<SkillDefinition> newSkills, List<StatusDefinition> newStatuses)
    {
        if (Same(skills, newSkills) && Same(statuses, newStatuses))
            return false;

        skills = newSkills;
        statuses = newStatuses;
        if (instance == this)
            BuildMaps();
        return true;
    }

    private static bool Same<T>(List<T> a, List<T> b) where T : Object
    {
        if (a.Count != b.Count)
            return false;

        for (int i = 0; i < a.Count; i++)
        {
            if (a[i] != b[i])
                return false;
        }

        return true;
    }
#endif
}
