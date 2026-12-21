using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(EffectVFX))]
[CanEditMultipleObjects]
public class EffectVFXEditor : Editor
{
    private SerializedProperty actorSide;
    private SerializedProperty playerEffects;
    private SerializedProperty enemyEffects;
    private SerializedProperty effectSpawnPoint;
    private SerializedProperty attackEffectGap;

    private void OnEnable()
    {
        actorSide = serializedObject.FindProperty("actorSide");
        playerEffects = serializedObject.FindProperty("playerEffects");
        enemyEffects = serializedObject.FindProperty("enemyEffects");
        effectSpawnPoint = serializedObject.FindProperty("effectSpawnPoint");
        attackEffectGap = serializedObject.FindProperty("attackEffectGap");
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        EditorGUILayout.PropertyField(actorSide);

        if (actorSide.hasMultipleDifferentValues)
        {
            EditorGUILayout.HelpBox("多選物件的角色類型不同，以下同時顯示兩邊設定。", MessageType.Info);
            DrawPlayerEffects();
            DrawEnemyEffects();
        }
        else if (actorSide.enumValueIndex == (int)EffectVFX.ActorSide.Player)
        {
            DrawPlayerEffects();
        }
        else
        {
            DrawEnemyEffects();
        }

        EditorGUILayout.Space();
        EditorGUILayout.PropertyField(effectSpawnPoint);
        serializedObject.ApplyModifiedProperties();
    }

    private void DrawPlayerEffects()
    {
        EditorGUILayout.LabelField("玩家特效", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(playerEffects.FindPropertyRelative("attackEffect"), true);
        EditorGUILayout.PropertyField(playerEffects.FindPropertyRelative("projectileEffect"), true);
        EditorGUILayout.PropertyField(attackEffectGap);
        EditorGUILayout.PropertyField(playerEffects.FindPropertyRelative("defenseEffect"), true);
        EditorGUILayout.PropertyField(playerEffects.FindPropertyRelative("hitEffect"), true);
        EditorGUILayout.HelpBox("技能特效設定在各個技能資產的「演出」欄位。", MessageType.Info);
    }

    private void DrawEnemyEffects()
    {
        EditorGUILayout.LabelField("敵人特效", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(enemyEffects.FindPropertyRelative("projectileEffect"), true);
        EditorGUILayout.PropertyField(enemyEffects.FindPropertyRelative("hitEffect"), true);
        EditorGUILayout.PropertyField(enemyEffects.FindPropertyRelative("actionEffects"), true);
    }
}
