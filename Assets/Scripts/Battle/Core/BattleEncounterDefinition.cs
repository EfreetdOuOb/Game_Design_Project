using System.Collections.Generic;
using UnityEngine;

/// <summary>戰鬥設定的分級：決定地圖會把它放在哪一種節點、能不能被自動挑到</summary>
public enum BattleTier
{
    [InspectorName("普通")] Normal,
    [InspectorName("菁英")] Elite,
    [InspectorName("Boss")] Boss,
    [InspectorName("測試（不出現在地圖）")] Test
}

[CreateAssetMenu(fileName = "BattleEncounterDefinition", menuName = "Game/Node Content/Battle Encounter")]
public class BattleEncounterDefinition : ScriptableObject
{
    public string contentId;

    [Header("分級與出現層數")]
    [Tooltip("普通＝一般戰鬥節點會挑的怪；菁英＝菁英節點會挑的怪；Boss＝最後一層；測試＝不會自動出現，只能被「指定某一層的戰鬥」用到。\n新增的戰鬥設定檔會自動登記，地圖直接依這個欄位挑，不用改任何清單。")]
    public BattleTier tier = BattleTier.Normal;
    [Tooltip("最早從第幾層開始會被挑到（第一層是 0）。只對普通／菁英有用。")]
    [Min(0)] public int minLayer = 0;
    [Tooltip("最晚到第幾層還會被挑到（含）。填大一點（例如 99）＝不設上限。")]
    [Min(0)] public int maxLayer = 99;

    public List<GameObject> enemyPrefabs = new();

    [Tooltip("這場每隻敵人的血量、護盾、回血量是單隻時的幾倍（再乘上層數加強）。多怪戰用，不用另外做 prefab。")]
    [Min(0f)] public float bodyMultiplier = 1f;
    [Tooltip("這場每隻敵人的攻擊力是單隻時的幾倍（再乘上層數加強）。")]
    [Min(0f)] public float attackMultiplier = 1f;

    public bool IsGroup => enemyPrefabs.Count > 1;

    [Header("指定技能獎勵")]
    [Tooltip("打贏這一場固定給的技能。放一個 = 直接獲得；放多個 = 玩家從裡面選一個；留空 = 一般的隨機獎勵。\n已經擁有的會跳過，全部都有了就改成隨機獎勵。Boss 戰不會出現技能獎勵。")]
    public List<SkillDefinition> fixedSkillRewards = new();

    [Header("Boss 專用：擊敗後的過場文本")]
    [Tooltip("僅 Boss 類型節點會用到。擊敗後依序顯示這些句子，留空則不會播放過場文本、直接視為一般勝利")]
    public List<DialogueLine> victoryDialogueLines = new();

    /// <summary>這場戰鬥在地圖上用哪一種節點（由分級決定）</summary>
    public MapNodeType NodeType => tier switch
    {
        BattleTier.Elite => MapNodeType.Elite,
        BattleTier.Boss => MapNodeType.Boss,
        _ => MapNodeType.Enemy
    };

    public bool IsAvailableAt(int layerIndex)
    {
        return layerIndex >= minLayer && layerIndex <= maxLayer;
    }
}
