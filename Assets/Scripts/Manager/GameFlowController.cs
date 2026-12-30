using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>遊戲目前在哪個階段（背景音樂之類的表現用）</summary>
public enum GamePhase
{
    Map,
    Battle,
    BossBattle,
    Victory,
    BossVictory,
    Defeat
}

public class GameFlowController : MonoBehaviour
{
    public static GameFlowController Instance { get; private set; }

    /// <summary>換階段時通知（地圖、戰鬥、Boss 戰、勝利、失敗）</summary>
    public event Action<GamePhase> PhaseChanged;
    /// <summary>重新開始一輪、各系統還沒重設之前通知</summary>
    public event Action RunRestarting;

    public GamePhase CurrentPhase { get; private set; } = GamePhase.Map;

    private bool currentNodeIsBoss;

    [Header("Scene Roots")]
    [SerializeField] private GameObject _mapRoot;
    [SerializeField] private GameObject _battleRoot;
    [SerializeField] private GameObject _victoryRoot;
    [SerializeField] private GameObject _defeatRoot;
    [Tooltip("Boss 專屬的勝利流程根物件（過場文本 + 回標題提示）")]
    [SerializeField] private GameObject _bossVictoryRoot;

    [Header("Managers")]
    [SerializeField] private NodeContentManager _nodeContentManager;
    [SerializeField] private MapController _mapController;
    [SerializeField] private BossVictoryFlowController _bossVictoryFlowController;
    [Tooltip("一般戰鬥勝利後的技能獎勵畫面（Boss 戰不會出現）")]
    [SerializeField] private SkillRewardPanelUI _skillRewardPanel;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        if (_mapController == null)
        {
            _mapController = FindAnyObjectByType<MapController>();
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    public void StartNode(MapNodeData nodeData)
    {
        if (nodeData == null)
        {
            Debug.LogWarning("StartNode 失敗：nodeData 是 null");
            return;
        }

        if (_nodeContentManager == null)
        {
            Debug.LogWarning("GameFlowController 缺少 NodeContentManager");
            return;
        }

        currentNodeIsBoss = nodeData.mapNodeType == MapNodeType.Boss;
        _nodeContentManager.EnterNode(nodeData);

        if (nodeData.mapNodeType is MapNodeType.Enemy or MapNodeType.Elite or MapNodeType.Boss)
        {
            EnterBattle();
        }
    }

    public void EnterBattle()
    {
        SetActiveRoots(map: false, battle: true, victory: false, defeat: false);
        SetPhase(currentNodeIsBoss ? GamePhase.BossBattle : GamePhase.Battle);
    }

    public void EnterVictory()
    {
        if (_nodeContentManager != null && _nodeContentManager.TryGetCurrentBossVictoryLines(out List<DialogueLine> bossVictoryLines))
        {
            EnterBossVictory(bossVictoryLines);
            return;
        }

        // 菁英戰：技能、金幣照常，另外保證一個還沒擁有的隨機遺物
        if (_nodeContentManager != null && _nodeContentManager.IsCurrentNodeElite)
            _nodeContentManager.GrantEliteRelicReward();

        // 有技能可以選就開全螢幕的獎勵畫面，技能都拿完了才顯示一般的勝利卡片
        BattleEncounterDefinition encounter = _nodeContentManager != null ? _nodeContentManager.GetCurrentBattleEncounter() : null;
        bool rewardShown = _skillRewardPanel != null
            && _skillRewardPanel.TryOpen(encounter != null ? encounter.fixedSkillRewards : null);
        SetActiveRoots(map: false, battle: false, victory: !rewardShown, defeat: false);
        SetPhase(GamePhase.Victory);
    }

    private void EnterBossVictory(List<DialogueLine> lines)
    {
        SetActiveRoots(map: false, battle: false, victory: false, defeat: false, bossVictory: true);
        _bossVictoryFlowController?.Play(lines);
        SetPhase(GamePhase.BossVictory);
    }

    public void EnterDefeat()
    {
        _nodeContentManager?.ClearCurrentContent();
        SetActiveRoots(map: false, battle: false, victory: false, defeat: true);
        SetPhase(GamePhase.Defeat);
    }

    public void ReturnToMap()
    {
        if (_nodeContentManager != null)
        {
            _nodeContentManager.ClearCurrentContent();
        }

        SetActiveRoots(map: true, battle: false, victory: false, defeat: false);
        SetPhase(GamePhase.Map);
    }

    public void ProceedAfterVictory()
    {
        _mapController?.CompleteCurrentNode();
        ReturnToMap();
    }

    public void CompleteCurrentNodeAndReturnToMap()
    {
        _mapController?.CompleteCurrentNode();
        ReturnToMap();
    }

    public void RestartRun()
    {
        RunRestarting?.Invoke();
        TutorialUIControl.Instance?.ResetForNewRun();

        if (TurnManager.Instance != null)
        {
            TurnManager.Instance.IsBattleLocked = false;
        }

        _nodeContentManager?.ResetPlayerForNewRun();
        _mapController?.ResetRun();
        CombatUI.Instance?.ClearBattleLog();
        PlayerCurrency.Instance?.ResetForNewRun();
        RelicManager.Instance?.ResetForNewRun();
        SkillUpgradeManager.Instance?.ResetForNewRun();
        PlayerSkillPool.Instance?.ResetForNewRun();
        PlayerCharge.Instance?.ResetForNewRun();
        ReturnToMap();
    }

    private void SetPhase(GamePhase phase)
    {
        CurrentPhase = phase;
        PhaseChanged?.Invoke(phase);
    }

    private void SetActiveRoots(bool map, bool battle, bool victory, bool defeat, bool bossVictory = false)
    {
        if (_mapRoot != null) _mapRoot.SetActive(map);
        if (_battleRoot != null) _battleRoot.SetActive(battle);
        if (_victoryRoot != null) _victoryRoot.SetActive(victory);
        if (_defeatRoot != null) _defeatRoot.SetActive(defeat);
        if (_bossVictoryRoot != null) _bossVictoryRoot.SetActive(bossVictory);
    }
}
