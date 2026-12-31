using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>測試用：選流派、階段、敵人、層數直接開打。規則在 <see cref="BattleTestSession"/>。</summary>
public class BattleTestWindow : EditorWindow
{
    private const string Path = "Tools/測試/戰鬥測試";

    [SerializeField] private int first;
    [SerializeField] private int second;    // 0 = 不選
    [SerializeField] private int stage;
    [SerializeField] private BattleEncounterDefinition encounter;
    [SerializeField] private int floor = 1;

    [MenuItem(Path)]
    private static void Open()
    {
        GetWindow<BattleTestWindow>("戰鬥測試").minSize = new Vector2(280f, 180f);
    }

    private void OnGUI()
    {
        string[] styles = SkillArchetypes.All.Select(s => SkillArchetypes.DisplayName(s)).ToArray();
        first = EditorGUILayout.Popup("流派", first, styles);
        second = EditorGUILayout.Popup("第二個流派", second, new[] { "（不選）" }.Concat(styles).ToArray());
        stage = EditorGUILayout.Popup("階段", stage, BattleTestSession.Stages.Select(n => $"{n} 個技能").ToArray());

        List<BattleEncounterDefinition> encounters = AssetDatabase.FindAssets("t:BattleEncounterDefinition")
            .Select(guid => AssetDatabase.LoadAssetAtPath<BattleEncounterDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
            .Where(e => e != null)
            .OrderBy(e => e.name)
            .ToList();
        int index = Mathf.Max(0, encounters.IndexOf(encounter));
        index = EditorGUILayout.Popup("敵人", index, encounters.Select(e => e.name).ToArray());
        encounter = index < encounters.Count ? encounters[index] : null;
        floor = EditorGUILayout.IntSlider("層數", floor, 1, 15);

        EditorGUILayout.Space();
        string blocked = BattleTestSession.BlockedReason();
        using (new EditorGUI.DisabledScope(blocked != null))
        {
            if (GUILayout.Button("開打", GUILayout.Height(30f)))
            {
                BattleTestSession.Start(
                    SkillArchetypes.All[first],
                    second == 0 ? SkillArchetype.None : SkillArchetypes.All[second - 1],
                    BattleTestSession.Stages[stage],
                    encounter,
                    floor);
            }
        }

        if (blocked != null)
            EditorGUILayout.HelpBox(blocked, MessageType.Info);
    }

    private void OnInspectorUpdate() => Repaint();
}
