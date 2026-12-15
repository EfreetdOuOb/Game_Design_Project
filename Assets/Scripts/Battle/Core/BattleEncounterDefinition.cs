using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "BattleEncounterDefinition", menuName = "Game/Node Content/Battle Encounter")]
public class BattleEncounterDefinition : ScriptableObject
{
    public string contentId;
    public MapNodeType nodeType = MapNodeType.Enemy;
    public List<GameObject> enemyPrefabs = new();

    [Header("指定技能獎勵")]
    [Tooltip("打贏這一場固定給的技能。放一個 = 直接獲得；放多個 = 玩家從裡面選一個；留空 = 一般的隨機獎勵。\n已經擁有的會跳過，全部都有了就改成隨機獎勵。Boss 戰不會出現技能獎勵。")]
    public List<SkillDefinition> fixedSkillRewards = new();

    [Header("Boss 專用：擊敗後的過場文本")]
    [Tooltip("僅 Boss 類型節點會用到。擊敗後依序顯示這些句子，留空則不會播放過場文本、直接視為一般勝利")]
    public List<DialogueLine> victoryDialogueLines = new();
}