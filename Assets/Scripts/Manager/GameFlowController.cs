using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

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
    // 測試入口開的戰鬥：打完直接回地圖，不給獎勵、不推進地圖
    private bool testBattle;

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
    [Tooltip("選一個角落變成技能槽（第一隻菁英打贏後）")]
    [SerializeField] private CornerPickPanelUI _cornerPickPanel;
    [Tooltip("勝利卡片上的說明文字；菁英戰改寫成拿到的獎勵")]
    [SerializeField] private Text _victoryMessageText;

    private bool eliteCornerGiven;
    // 這場勝利要寫在獎勵畫面上的菁英獎勵；不是菁英戰就是 null
    private string eliteRewardNote;
    private RelicDefinition eliteRelic;
    private string defaultVictoryMessage;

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

        BattleTestSession.Abort();
        testBattle = false;
        currentNodeIsBoss = nodeData.mapNodeType == MapNodeType.Boss;
        _nodeContentManager.EnterNode(nodeData);

        if (nodeData.mapNodeType is MapNodeType.Enemy or MapNodeType.Elite or MapNodeType.Boss)
        {
            EnterBattle();
        }
    }

    /// <summary>測試面板能選的戰鬥</summary>
    public IReadOnlyList<BattleEncounterDefinition> TestEncounters => _nodeContentManager.BattleEncounters;

    public List<CombatActor> StartTestBattle(BattleEncounterDefinition encounter, int layerIndex)
    {
        TutorialDirector.Instance?.End();
        testBattle = true;
        _cornerPickPanel?.Close();
        currentNodeIsBoss = false;
        _mapController?.CloseMap();
        List<CombatActor> enemies = _nodeContentManager.StartTestBattle(encounter, layerIndex);
        EnterBattle();
        return enemies;
    }

    /// <summary>教學戰：不經過地圖節點直接開打，打贏照常給獎勵。</summary>
    public List<CombatActor> StartTutorialBattle(BattleEncounterDefinition encounter)
    {
        testBattle = false;
        currentNodeIsBoss = false;
        _mapController?.CloseMap();
        List<CombatActor> enemies = _nodeContentManager.StartTestBattle(encounter, 0);
        EnterBattle();
        return enemies;
    }

    // 落敗時這一格還在處理玩家死亡事件，下一格才把玩家救回來
    private IEnumerator LeaveLostTestBattle()
    {
        yield return null;
        _nodeContentManager.ResetPlayerForNewRun();
        ReturnToMap();
    }

    public void EnterBattle()
    {
        SetActiveRoots(map: false, battle: true, victory: false, defeat: false);
        SetPhase(currentNodeIsBoss ? GamePhase.BossBattle : GamePhase.Battle);
    }

    public void EnterVictory()
    {
        if (testBattle)
        {
            testBattle = false;
            ReturnToMap();
            return;
        }

        if (_nodeContentManager != null && _nodeContentManager.TryGetCurrentBossVictoryLines(out List<DialogueLine> bossVictoryLines))
        {
            EnterBossVictory(bossVictoryLines);
            return;
        }

        // 菁英戰：金幣照常掉，另外保證一個還沒擁有的隨機遺物，技能可以選兩次
        bool elite = _nodeContentManager != null && _nodeContentManager.IsCurrentNodeElite;
        eliteRelic = null;
        eliteRewardNote = elite ? _nodeContentManager.GrantEliteRelicReward(out eliteRelic) : null;

        // 第一隻菁英先選角落再選技能：上場先變多，新技能就有機會直接上場
        if (!eliteCornerGiven && elite)
        {
            eliteCornerGiven = true;
            SetActiveRoots(map: false, battle: false, victory: false, defeat: false);
            SetPhase(GamePhase.Victory);
            if (PickSkillCorner(ShowVictoryReward))
                return;
        }

        ShowVictoryReward();
    }

    /// <summary>
    /// 讓玩家選一個角落變成技能槽，選完呼叫 done。技能槽已經滿了就回傳 false，done 不會被呼叫。
    /// 菁英獎勵和之後的必經事件（工作單 07）都走這裡。
    /// </summary>
    public bool PickSkillCorner(Action done)
    {
        return _cornerPickPanel != null && _cornerPickPanel.TryOpen(done);
    }

    // 有技能可以選就開全螢幕的獎勵畫面，技能都拿完了才顯示一般的勝利卡片
    private void ShowVictoryReward()
    {
        BattleEncounterDefinition encounter = _nodeContentManager != null ? _nodeContentManager.GetCurrentBattleEncounter() : null;
        bool rewardShown = _skillRewardPanel != null
            && _skillRewardPanel.TryOpen(
                encounter != null ? encounter.fixedSkillRewards : null,
                _nodeContentManager != null && _nodeContentManager.IsCurrentNodeElite ? 2 : 1,
                eliteRewardNote,
                eliteRelic,
                mustPick: TutorialDirector.Instance != null ? TutorialDirector.Instance.ForcedReward : null);
        if (_victoryMessageText != null)
        {
            defaultVictoryMessage ??= _victoryMessageText.text;
            _victoryMessageText.text = eliteRewardNote ?? defaultVictoryMessage;
            RelicBarUI.ShowBesideText(_victoryMessageText, eliteRelic);
        }

        SetActiveRoots(map: false, battle: false, victory: !rewardShown, defeat: false);
        if (CurrentPhase != GamePhase.Victory)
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
        if (testBattle)
        {
            testBattle = false;
            StartCoroutine(LeaveLostTestBattle());
            return;
        }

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
        BattleTestSession.Abort();
        testBattle = false;
        RunRestarting?.Invoke();
        TutorialUIControl.Instance?.ResetForNewRun();

        if (TurnManager.Instance != null)
        {
            TurnManager.Instance.IsBattleLocked = false;
        }

        _nodeContentManager?.ResetPlayerForNewRun();
        _nodeContentManager?.ResetEventHistory();
        _mapController?.ResetRun();
        CombatUI.Instance?.ClearBattleLog();
        PlayerCurrency.Instance?.ResetForNewRun();
        RelicManager.Instance?.ResetForNewRun();
        SkillUpgradeManager.Instance?.ResetForNewRun();
        eliteCornerGiven = false;
        _cornerPickPanel?.Close();
        GesturePointRegistry.Instance?.ResetForNewRun();
        PlayerSkillPool.Instance?.ResetForNewRun();
        PlayerCharge.Instance?.ResetCharge();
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
