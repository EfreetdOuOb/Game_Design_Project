using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class CombatUI : MonoBehaviour
{
    public static CombatUI Instance { get; private set; }

    [Header("角色來源")]
    public CombatActor playerActor;
    public CombatActor enemyActor;

    [Header("技能來源")]

    [Header("玩家 UI")]
    public Text playerHpText;
    // 可以留著攻擊、防禦欄位，也可以不顯示
    public Text playerAttackText;
    public Text playerDefenseText;
    public Text playerTempDefenseText;

    [Header("敵人 UI")]
    public Text enemyHpText;
    public Text enemyAttackText;
    public Text enemyDefenseText;
    public Text enemyTempDefenseText;

    [Header("技能 UI")]

    [Header("戰鬥記錄")]
    public Text battleLogText;
    public int maxBattleLogLines = 6;
    private readonly List<string> battleLog = new List<string>();

    [Header("回合 UI")]
    public Text turnText;
    public Text phaseText;

    public float refreshInterval = 0.1f;
    private float timer;

    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        RefreshUI();
        timer = refreshInterval;
    }

    private void Update()
    {
        timer -= Time.deltaTime;
        if (timer <= 0f)
        {
            timer = refreshInterval;
            RefreshUI();
        }
    }

    private void RefreshUI()
    {
        RefreshActorUI(playerActor,
            playerHpText, playerAttackText, playerDefenseText, playerTempDefenseText);

        RefreshActorUI(enemyActor,
            enemyHpText, enemyAttackText, enemyDefenseText, enemyTempDefenseText);

        RefreshTurnUI();
        RefreshBattleLog();
    }

    private void RefreshActorUI(
        CombatActor actor,
        Text hpText,
        Text attackText,
        Text defenseText,
        Text tempDefenseText)
    {
        if (actor == null) return;

        if (hpText != null)
            hpText.text = $"血量：{actor.currentHp}/{actor.maxHp}";
        if (attackText != null)
            attackText.text = $"攻擊：{actor.EffectiveAttackPower}";
        if (defenseText != null)
            defenseText.text = $"防禦：{actor.EffectiveDefensePower}";
        if (tempDefenseText != null)
            tempDefenseText.text = $"護盾：{actor.shield}";
    }

    private void RefreshTurnUI()
    {
        if (turnText != null)
            turnText.text = TurnManager.Instance != null
                ? $"回合: {TurnManager.Instance.TurnNumber}"
                : "回合: -";

        if (phaseText != null)
            phaseText.text = TurnManager.Instance != null
                ? TurnManager.Instance.CurrentPhase.ToString()
                : "階段: -";
    }

    private void RefreshBattleLog()
    {
        if (battleLogText == null) return;
        battleLogText.text = string.Join("\n", battleLog);
    }

    /// <summary>預覽（影子角色結算）期間關掉戰報</summary>
    public static bool Muted;

    public void AppendBattleLog(string line)
    {
        if (Muted || string.IsNullOrWhiteSpace(line)) return;

        battleLog.Add(line);
        if (battleLog.Count > maxBattleLogLines)
            battleLog.RemoveAt(0);

        RefreshBattleLog();
    }

    public void ClearBattleLog()
    {
        battleLog.Clear();
        RefreshBattleLog();
    }
}