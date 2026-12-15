using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>技能資產的 Inspector：最上面直接預覽玩家會看到的說明，並列出可以用的 {代號}。</summary>
[CustomEditor(typeof(SkillDefinition), true)]
public class SkillDefinitionEditor : Editor
{
    private GUIStyle previewStyle;

    public override void OnInspectorGUI()
    {
        DrawTextTools((SkillDefinition)target);
        EditorGUILayout.Space();
        DrawDefaultInspector();
    }

    private void DrawTextTools(SkillDefinition skill)
    {
        previewStyle ??= new GUIStyle(EditorStyles.wordWrappedLabel) { richText = true, fontSize = 13 };

        SkillTextValues values = skill.GetTextValues(false);
        SkillTextValues upgradedValues = skill.GetTextValues(true);

        EditorGUILayout.LabelField("遊戲中的說明（預覽）", EditorStyles.boldLabel);
        DrawPreview(skill.GetDescription(false));

        string upgrade = skill.GetUpgradeSummary();
        if (upgrade.Length > 0)
        {
            EditorGUILayout.LabelField("強化後", EditorStyles.miniBoldLabel);
            DrawPreview(upgrade);
        }

        List<string> unknown = SkillText.FindUnknownTokens(skill.description + skill.upgradedDescription, values);
        if (unknown.Count > 0)
            EditorGUILayout.HelpBox("這些代號不存在：" + string.Join("、", unknown), MessageType.Warning);

        EditorGUILayout.LabelField("可以用的代號（點一下複製，貼到下面的 Description）", EditorStyles.miniBoldLabel);
        for (int i = 0; i < values.Entries.Count; i++)
        {
            SkillTextValues.Entry entry = values.Entries[i];
            string token = "{" + entry.name + "}";
            string label = token + "  =  " + entry.PlainText;
            SkillTextValues.Entry upgraded = upgradedValues.Find(entry.name);
            if (upgraded != null && upgraded.IsChanged)
                label += "（強化後 " + upgraded.PlainText + "）";

            if (GUILayout.Button(label, EditorStyles.miniButton))
                EditorGUIUtility.systemCopyBuffer = token;
        }

        if (string.IsNullOrWhiteSpace(skill.description) && GUILayout.Button("把自動產生的說明填進 Description 再修改"))
        {
            Undo.RecordObject(skill, "填入預設說明");
            skill.description = skill.GetTextTemplate(false);
            EditorUtility.SetDirty(skill);
            GUI.FocusControl(null);
        }
    }

    private void DrawPreview(string text)
    {
        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            EditorGUILayout.LabelField(text, previewStyle);
    }
}
