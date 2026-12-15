using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 自動維護 <see cref="CombatCatalog"/>：專案裡新增、刪除、搬移任何資產時，重新掃描所有技能與狀態並更新目錄，
/// 同時檢查會讓遊戲出錯的設定（id 空白或重複）。完整檢查可從選單「工具/戰鬥資料/重新整理並檢查」執行。
/// </summary>
public class CombatCatalogSync : AssetPostprocessor
{
    private const string CatalogPath = "Assets/Resources/" + CombatCatalog.ResourceName + ".asset";
    private static bool scheduled;

    private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
    {
        bool relevant = imported.Concat(deleted).Concat(moved).Any(path => path.EndsWith(".asset") && path != CatalogPath);
        if (!relevant || scheduled)
            return;

        // 匯入途中不能存資產，等這一輪匯入結束再做
        scheduled = true;
        EditorApplication.delayCall += () =>
        {
            scheduled = false;
            if (!EditorApplication.isPlayingOrWillChangePlaymode)
                Sync(false);
        };
    }

    [MenuItem("工具/戰鬥資料/重新整理並檢查")]
    private static void SyncFromMenu()
    {
        int problems = Sync(true);
        Debug.Log(problems == 0 ? "[戰鬥目錄] 檢查完成，沒有問題" : $"[戰鬥目錄] 檢查完成，有 {problems} 個項目要注意（見上方訊息）");
    }

    /// <summary>更新目錄並檢查資料，回傳發現的問題數。fullCheck = 連設計面的提醒也列出來。</summary>
    public static int Sync(bool fullCheck)
    {
        List<SkillDefinition> skills = FindAll<SkillDefinition>();
        List<StatusDefinition> statuses = FindAll<StatusDefinition>();

        CombatCatalog catalog = AssetDatabase.LoadAssetAtPath<CombatCatalog>(CatalogPath);
        if (catalog == null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(CatalogPath));
            catalog = ScriptableObject.CreateInstance<CombatCatalog>();
            AssetDatabase.CreateAsset(catalog, CatalogPath);
        }

        if (catalog.EditorSetContents(skills, statuses))
        {
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssetIfDirty(catalog);
            Debug.Log($"[戰鬥目錄] 已更新：{skills.Count} 個技能、{statuses.Count} 個狀態");
        }

        int problems = CheckIds(skills, skill => skill.skillId, "技能") + CheckIds(statuses, status => status.statusId, "狀態")
            + CheckTexts(skills) + NodeContentDatabaseSync.Sync();
        return fullCheck ? problems + CheckDesign(skills) : problems;
    }

    internal static List<T> FindAll<T>() where T : ScriptableObject
    {
        return AssetDatabase.FindAssets("t:" + typeof(T).Name)
            .Select(AssetDatabase.GUIDToAssetPath)
            .OrderBy(path => path, System.StringComparer.Ordinal)
            .Select(AssetDatabase.LoadAssetAtPath<T>)
            .Where(asset => asset != null)
            .ToList();
    }

    internal static int CheckIds<T>(List<T> assets, System.Func<T, string> getId, string label) where T : ScriptableObject
    {
        int problems = 0;
        Dictionary<string, T> seen = new Dictionary<string, T>();
        foreach (T asset in assets)
        {
            string id = getId(asset);
            if (string.IsNullOrEmpty(id))
            {
                Debug.LogError($"[戰鬥目錄] {label}資產「{asset.name}」沒有填 id，遊戲裡不會出現", asset);
                problems++;
            }
            else if (seen.TryGetValue(id, out T other))
            {
                Debug.LogError($"[戰鬥目錄] {label} id「{id}」重複：{other.name} 和 {asset.name}", asset);
                problems++;
            }
            else
            {
                seen[id] = asset;
            }
        }

        return problems;
    }

    /// <summary>說明文字裡的 {代號} 有沒有打錯</summary>
    private static int CheckTexts(List<SkillDefinition> skills)
    {
        int problems = 0;
        foreach (SkillDefinition skill in skills)
        {
            List<string> unknown = SkillText.FindUnknownTokens(
                skill.description + skill.upgradedDescription, skill.GetTextValues(false));
            if (unknown.Count == 0)
                continue;

            Debug.LogWarning($"[戰鬥目錄] 「{skill.displayName}」的說明用了不存在的代號：{string.Join("、", unknown)}", skill);
            problems++;
        }

        return problems;
    }

    private static int CheckDesign(List<SkillDefinition> skills)
    {
        int problems = 0;
        foreach (SkillDefinition skill in skills.Where(s => s.archetype != SkillArchetype.None))
        {
            if (string.IsNullOrWhiteSpace(skill.designPurpose))
            {
                Debug.LogWarning($"[戰鬥目錄] 「{skill.displayName}」還沒寫設計目的", skill);
                problems++;
            }

            if (skill.icon == null)
                Debug.Log($"[戰鬥目錄] 「{skill.displayName}」還沒有圖示，遊戲裡會先顯示名稱", skill);
        }

        foreach (SkillArchetype archetype in SkillArchetypes.All)
        {
            List<SkillDefinition> members = skills.Where(s => (s.archetype & archetype) != 0).ToList();
            Debug.Log($"[戰鬥目錄] {SkillArchetypes.DisplayName(archetype)}流 {members.Count} 個：" +
                string.Join("、", members.Select(s => s.displayName + "(" + SkillArchetypes.DisplayName(s.role) + ")")));
        }

        return problems;
    }
}
