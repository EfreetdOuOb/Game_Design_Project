using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 新建的戰鬥、遺物和事件資產自動登記到 <see cref="NodeContentDatabase"/>，不用手動拖進清單。
/// 只負責登記；會不會在地圖上出現由 MapSettings 決定。由 <see cref="CombatCatalogSync"/> 一起執行。
/// </summary>
public static class NodeContentDatabaseSync
{
    /// <summary>回傳發現的問題數</summary>
    public static int Sync()
    {
        List<BattleEncounterDefinition> encounters = CombatCatalogSync.FindAll<BattleEncounterDefinition>();
        List<RelicDefinition> relics = CombatCatalogSync.FindAll<RelicDefinition>();
        List<EventDefinition> events = CombatCatalogSync.FindAll<EventDefinition>();

        foreach (NodeContentDatabase database in CombatCatalogSync.FindAll<NodeContentDatabase>())
        {
            int removed = database.battleEncounters.RemoveAll(x => x == null) + database.relics.RemoveAll(x => x == null)
                + database.eventDefinitions.RemoveAll(x => x == null);
            List<BattleEncounterDefinition> missing = encounters.Except(database.battleEncounters).ToList();
            List<RelicDefinition> missingRelics = relics.Except(database.relics).ToList();
            List<EventDefinition> missingEvents = events.Except(database.eventDefinitions).ToList();
            if (removed == 0 && missing.Count == 0 && missingRelics.Count == 0 && missingEvents.Count == 0)
                continue;

            database.battleEncounters.AddRange(missing);
            database.relics.AddRange(missingRelics);
            database.eventDefinitions.AddRange(missingEvents);
            EditorUtility.SetDirty(database);
            AssetDatabase.SaveAssetIfDirty(database);
            Debug.Log($"[關卡目錄] 已更新：新增 {missing.Count} 場戰鬥、{missingRelics.Count} 個遺物、{missingEvents.Count} 個事件，移除 {removed} 個失效項目", database);
        }

        return CombatCatalogSync.CheckIds(encounters, encounter => encounter.contentId, "戰鬥")
            + CombatCatalogSync.CheckIds(events, item => item.contentId, "事件");
    }
}
