using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Cinemachine;

public class NodeContentManager : MonoBehaviour
{
    [Header("Battle References")]
    [SerializeField] private NodeContentDatabase _database;
    [SerializeField] private Transform _enemySpawnRoot;
    [SerializeField] private BattleController _battleController;
    [SerializeField] private CombatActor _playerActor;
    [SerializeField] private GestureCombatActionHandler _playerGestureHandler;

    [Header("Shared References")]
    [SerializeField] private MapController _mapController;
    [Tooltip("常駐的地圖切換按鈕（會跟各節點面板自己的「觀看當前地圖」按鈕重複），節點面板開啟時自動隱藏")]
    [SerializeField] private GameObject _mapToggleButtonRoot;

    [Header("Event Encounter")]
    [SerializeField] private GameObject _eventPanelRoot;
    [SerializeField] private EventEncounterPanelUI _eventPanelUI;
    [Tooltip("事件裡「學一個技能」用的技能獎勵畫面")]
    [SerializeField] private SkillRewardPanelUI _skillRewardPanel;
    [Tooltip("抽到有效果事件的機率，其餘抽純文字事件")]
    [Range(0f, 1f)] [SerializeField] private float _effectEventChance = 0.7f;
    [Tooltip("純文字事件給的金幣")]
    [Min(0)] [SerializeField] private int _textEventGold = 15;

    [Header("Treasure Encounter")]
    [SerializeField] private CinemachineCamera _playerFollowCamera;
    [SerializeField] private CinemachineCamera _treasureCamera;
    [SerializeField] private int _activeCameraPriority = 20;
    [SerializeField] private int _inactiveCameraPriority = 10;
    [SerializeField] private TreasureChestSelectable _treasureChestSelectable;
    [SerializeField] private Animator _treasureChestAnimator;
    [SerializeField] private TreasureRewardPanelUI _treasureRewardPanelUI;
    [SerializeField] private GameObject _magicTownPanel;

    [Header("菁英獎勵")]
    [Tooltip("遺物全部都有了的時候，菁英改給多少金幣")]
    [SerializeField] private int _eliteRelicFallbackGold = 50;

    [Header("Rest Encounter")]
    [SerializeField] private RestNodePanelUI _restPanelUI;
    [Tooltip("休息點回復的生命值比例（依玩家最大生命值計算）")]
    [Range(0f, 1f)] [SerializeField] private float _restHealPercent = 0.5f;

    [Header("Shop Encounter")]
    [SerializeField] private ShopNodePanelUI _shopPanelUI;

    private readonly List<GameObject> _spawnedObjects = new();

    private const float ChestOpenTimeout = 3f;
    private Coroutine _chestOpening;

    private MapNodeData _currentNodeData;
    private EventDefinition _currentEventDefinition;
    private readonly EventPicker _eventPicker = new();
    private readonly System.Random _eventRandom = new();
    private bool _learningSkill;
    private bool _eventEncounterActive;
    private bool _treasureEncounterActive;
    private bool _treasureOpened;
    private bool _restEncounterActive;
    private bool _shopEncounterActive;
    private bool _battleEncounterActive;

    private bool _isPeekingMap;
    private GameObject _panelHiddenForMapPeek;

    public void EnterNode(MapNodeData nodeData)
    {
        if (nodeData == null)
        {
            Debug.LogWarning("EnterNode 失敗：nodeData 是 null");
            return;
        }

        ClearCurrentContent();
        _currentNodeData = nodeData;

        switch (nodeData.mapNodeType)
        {
            case MapNodeType.Enemy:
            case MapNodeType.Elite:
            case MapNodeType.Boss:
                EnterBattleNode(nodeData.contentId);
                break;

            case MapNodeType.Event:
                EnterEventNode(nodeData.contentId);
                break;

            case MapNodeType.Shop:
                EnterShopNode(nodeData.contentId);
                break;

            case MapNodeType.Rest:
                EnterRestNode(nodeData.contentId);
                break;

            case MapNodeType.Treasure:
                EnterTreasureNode(nodeData.contentId);
                break;

            default:
                Debug.LogWarning($"未處理的節點類型：{nodeData.mapNodeType}");
                break;
        }
    }

    private void EnterBattleNode(string contentId)
    {
        if (_database == null)
        {
            Debug.LogWarning("NodeContentManager 缺少 NodeContentDatabase");
            return;
        }

        BattleEncounterDefinition encounter = _database.GetBattleEncounter(contentId);
        if (encounter == null)
        {
            Debug.LogWarning($"找不到 BattleEncounterDefinition: {contentId}");
            return;
        }

        if (_battleController == null)
        {
            Debug.LogWarning("NodeContentManager 缺少 BattleController");
            return;
        }

        SpawnBattle(encounter, _currentNodeData.layerIndex);
    }

    /// <summary>測試入口用：不經過地圖節點直接開打，玩家回到滿血。回傳生出來的敵人。</summary>
    /// <summary>目錄裡全部的戰鬥</summary>
    public IReadOnlyList<BattleEncounterDefinition> BattleEncounters =>
        _database != null ? _database.battleEncounters : System.Array.Empty<BattleEncounterDefinition>();

    public List<CombatActor> StartTestBattle(BattleEncounterDefinition encounter, int layerIndex)
    {
        // 中途換場時舊敵人要到這一格結束才真的銷毀，先停用才不會被當成目標
        foreach (GameObject spawned in _spawnedObjects)
        {
            if (spawned != null)
                spawned.SetActive(false);
        }

        _playerGestureHandler?.ClearTarget();
        ResetPlayerForNewRun();
        List<CombatActor> actors = new();
        foreach (EnemyDead enemy in SpawnBattle(encounter, layerIndex))
            actors.Add(enemy.GetComponent<CombatActor>());

        return actors;
    }

    private List<EnemyDead> SpawnBattle(BattleEncounterDefinition encounter, int layerIndex)
    {
        List<EnemyDead> spawnedEnemies = new();
        // 教學戰的血量和攻擊照表上的數字，不套層數加強
        EnemyScalingStep scaling = _database != null && !TutorialRoute.IsTutorialBattle(encounter.contentId)
            ? EnemyScaling.Find(_database.enemyScaling, encounter.tier, layerIndex)
            : null;

        // 站位由 BattleFormation 排
        for (int i = 0; i < encounter.enemyPrefabs.Count; i++)
        {
            if (encounter.enemyPrefabs[i] == null)
                continue;

            GameObject enemyObj = Instantiate(
                encounter.enemyPrefabs[i],
                _enemySpawnRoot.position,
                Quaternion.identity,
                _enemySpawnRoot
            );

            _spawnedObjects.Add(enemyObj);
            EnemyScaling.Apply(enemyObj, scaling, encounter);

            EnemyCombatAI ai = enemyObj.GetComponent<EnemyCombatAI>();
            if (ai != null)
            {
                ai.playerActor = _playerActor;
            }

            EnemyDead enemyDead = enemyObj.GetComponent<EnemyDead>();
            if (enemyDead != null)
            {
                // 多怪的金幣合計和打一隻一樣
                enemyDead.ScaleGold(1f / encounter.enemyPrefabs.Count);
                spawnedEnemies.Add(enemyDead);
            }

            EnemyTargetSelectable selectable = enemyObj.GetComponentInChildren<EnemyTargetSelectable>();
            if (selectable != null)
            {
                selectable.Setup(_playerGestureHandler);
            }
        }

        _battleEncounterActive = true;
        _battleController.StartBattleWithEnemies(spawnedEnemies, _playerActor);
        return spawnedEnemies;
    }

    /// <summary>目前的節點是不是菁英戰</summary>
    public bool IsCurrentNodeElite => _currentNodeData != null && _currentNodeData.mapNodeType == MapNodeType.Elite;

    /// <summary>
    /// 菁英戰的保證獎勵：一個還沒擁有的隨機遺物，全部都有了就改給金幣。回傳給獎勵畫面顯示的文字。
    /// </summary>
    /// <param name="granted">這次拿到的遺物；改給金幣時是 null</param>
    public string GrantEliteRelicReward(out RelicDefinition granted)
    {
        granted = null;
        RelicDefinition relic = _database != null ? _database.GetRandomUnownedRelic() : null;
        if (relic != null)
        {
            if (RelicManager.Instance == null || !RelicManager.Instance.TryAcquireRelic(relic))
                return null;

            granted = relic;
            return $"獲得遺物「{relic.displayName}」";
        }

        PlayerCurrency.Instance?.AddGold(_eliteRelicFallbackGold);
        return $"遺物已全部擁有，改得 {_eliteRelicFallbackGold} 金幣";
    }

    /// <summary>目前所在戰鬥節點的設定；不在戰鬥節點時是 null</summary>
    public BattleEncounterDefinition GetCurrentBattleEncounter()
    {
        return _database != null && _currentNodeData != null
            ? _database.GetBattleEncounter(_currentNodeData.contentId)
            : null;
    }

    // 給 GameFlowController 判斷本次勝利是否為 Boss 戰、以及要播放的擊敗文本。
    // 直接複用 EnterBattleNode 已經在用的 NodeContentDatabase 查詢方式，不另外建資料庫。
    public bool TryGetCurrentBossVictoryLines(out List<DialogueLine> lines)
    {
        lines = null;

        if (_currentNodeData == null || _currentNodeData.mapNodeType != MapNodeType.Boss)
            return false;

        BattleEncounterDefinition encounter = GetCurrentBattleEncounter();
        if (encounter == null || encounter.victoryDialogueLines == null || encounter.victoryDialogueLines.Count == 0)
            return false;

        lines = encounter.victoryDialogueLines;
        return true;
    }

    public void ResetPlayerForNewRun()
    {
        ClearCurrentContent();
        _currentNodeData = null;
        _playerActor?.ResetToDefaultStats();
    }

    private void EnterEventNode(string contentId)
    {
        if (_mapController != null)
        {
            _mapController.CloseMap();
        }

        _eventEncounterActive = true;
        SetMapToggleButtonVisible(false);

        _currentEventDefinition = null;
        if (_database != null)
        {
            _currentEventDefinition = _database.GetMandatoryEvent(contentId)
                ?? _eventPicker.Pick(_database.eventDefinitions, _effectEventChance, _eventRandom);
        }

        if (_eventPanelRoot != null)
        {
            _eventPanelRoot.SetActive(true);
        }
        else
        {
            Debug.LogWarning("Event Panel Root 未指定");
        }

        if (_currentEventDefinition != null)
            ShowEvent(_currentEventDefinition);
        else
            Debug.LogWarning("NodeContentDatabase 裡沒有設定任何 EventDefinition，事件面板不會顯示對應的文本/圖示");

        Debug.Log($"事件節點開啟：節點 contentId = {contentId}，抽到的事件 = {(_currentEventDefinition != null ? _currentEventDefinition.contentId : "無")}");
    }

    private void ShowEvent(EventDefinition definition)
    {
        // 純文字事件進來就給金幣，結尾寫出來
        if (!definition.HasEffect)
        {
            PlayerCurrency.Instance?.AddGold(_textEventGold);
            _eventPanelUI?.Display(definition, _textEventGold);
            return;
        }

        _eventPanelUI?.Display(definition, 0);
    }

    /// <summary>重新開始一局：事件可以重新抽到</summary>
    public void ResetEventHistory() => _eventPicker.Reset();

    public CombatActor PlayerActor => _playerActor;

    // 教學要知道目前這一格做到哪了
    /// <summary>目前有的全部遺物（目錄自動維護），商店上架用</summary>
    public IReadOnlyList<RelicDefinition> Relics =>
        _database != null ? _database.relics : (IReadOnlyList<RelicDefinition>)System.Array.Empty<RelicDefinition>();

    public TreasureChestSelectable TreasureChest => _treasureChestSelectable;
    public bool TreasureOpened => _treasureOpened;
    public bool InTreasure => _treasureEncounterActive;
    public bool InShop => _shopEncounterActive;
    public bool InRest => _restEncounterActive;

    /// <summary>事件選項現在能不能選；不能的話回傳要寫給玩家看的原因</summary>
    public string GetEventChoiceBlockReason(EventChoice choice)
    {
        int gold = PlayerCurrency.Instance != null ? PlayerCurrency.Instance.CurrentGold : 0;
        if (gold < choice.goldCost)
            return "金幣不足";

        if (_playerActor != null && choice.hpCost > 0 && _playerActor.currentHp <= choice.hpCost)
            return "生命不足";

        if (choice.reward == EventRewardType.Heal && _playerActor != null && _playerActor.currentHp >= _playerActor.maxHp)
            return "生命已滿";

        if (choice.reward == EventRewardType.LearnSkill
            && (PlayerSkillPool.Instance == null
                || SkillRewardGenerator.Candidates(CombatCatalog.Skills, PlayerSkillPool.Instance).Count == 0))
            return "沒有可學習的技能";

        return null;
    }

    /// <summary>付掉代價。現在不能選就什麼都不扣、回傳 false。</summary>
    public bool TryPayEventChoice(EventChoice choice)
    {
        if (!_eventEncounterActive || GetEventChoiceBlockReason(choice) != null)
            return false;

        if (choice.goldCost > 0 && !PlayerCurrency.Instance.TrySpendGold(choice.goldCost))
            return false;

        if (choice.hpCost > 0)
            _playerActor?.ApplyHpLoss(choice.hpCost);

        return true;
    }

    public void HealFromEvent(int amount) => _playerActor?.Heal(amount);

    /// <summary>開技能三選一；選完（或略過）照戰鬥獎勵的「繼續」回地圖、節點完成</summary>
    public void LearnSkillFromEvent()
    {
        _learningSkill = _skillRewardPanel != null
            && _skillRewardPanel.TryOpen(null, title: "學習一個技能", viewMap: OnClickViewMap);

        if (_learningSkill && _eventPanelRoot != null)
            _eventPanelRoot.SetActive(false);
        else if (!_learningSkill)
            CloseEventPanel();
    }

    /// <summary>必經事件：選一個角落，選完直接回地圖</summary>
    public void PickCornerFromEvent()
    {
        if (GameFlowController.Instance == null || !GameFlowController.Instance.ChooseCorner(CloseEventPanel))
        {
            CloseEventPanel();
            return;
        }

        // 事件紙張會蓋住法陣
        if (_eventPanelRoot != null)
            _eventPanelRoot.SetActive(false);
    }

    // Event / Treasure 共用：依 contentId 查表發放固定金幣獎勵，查不到或獎勵是 0 就什麼都不做
    private int GrantNodeGoldReward(string contentId)
    {
        NodeRewardDefinition reward = _database != null ? _database.GetNodeReward(contentId) : null;
        if (reward != null && reward.goldReward > 0)
        {
            PlayerCurrency.Instance?.AddGold(reward.goldReward);
            return reward.goldReward;
        }

        return 0;
    }

    public string ResolveCurrentEvent()
    {
        if (!_eventEncounterActive)
            return string.Empty;

        if (_currentNodeData == null)
            return string.Empty;

        if (_currentNodeData.mapNodeType != MapNodeType.Event)
            return string.Empty;

        return _currentEventDefinition != null ? _currentEventDefinition.contentId : _currentNodeData.contentId;
    }

    public void CloseEventPanel()
    {
        if (!_eventEncounterActive)
            return;

        if (_eventPanelRoot != null)
        {
            _eventPanelRoot.SetActive(false);
        }

        _eventEncounterActive = false;
        _currentEventDefinition = null;

        _mapController?.CompleteCurrentNode();
        GameFlowController.Instance?.ReturnToMap();
    }

    private void EnterTreasureNode(string contentId)
    {
        if (_mapController != null)
        {
            _mapController.CloseMap();
        }

        _treasureEncounterActive = true;
        _treasureOpened = false;

        if (_treasureRewardPanelUI != null)
        {
            _treasureRewardPanelUI.gameObject.SetActive(false);
        }

        if (_magicTownPanel != null)
        {
            _magicTownPanel.SetActive(false);
        }

        if (_treasureChestSelectable != null)
        {
            _treasureChestSelectable.Setup(this);
            _treasureChestSelectable.SetInteractable(true);
        }
        else
        {
            Debug.LogWarning("TreasureChestSelectable 未指定");
        }

        // 場景裡只有一個寶箱，上次開過的話還停在打開的姿勢，重置回蓋著
        if (_treasureChestAnimator != null)
        {
            _treasureChestAnimator.Rebind();
            _treasureChestAnimator.Update(0f);
        }

        SetTreasureCameraActive(true);

        Debug.Log($"寶箱節點開啟：contentId = {contentId}");
    }

    public string ResolveCurrentTreasure()
    {
        if (!_treasureEncounterActive)
            return string.Empty;

        if (_currentNodeData == null)
            return string.Empty;

        if (_currentNodeData.mapNodeType != MapNodeType.Treasure)
            return string.Empty;

        return _currentNodeData.contentId;
    }

    public void OpenTreasureChest()
    {
        if (!_treasureEncounterActive || _treasureOpened)
            return;

        _treasureOpened = true;

        if (_treasureChestSelectable != null)
        {
            _treasureChestSelectable.SetInteractable(false);
        }

        // 開箱到面板出現之前不能切去看地圖，不然面板會蓋在地圖上
        SetMapToggleButtonVisible(false);
        _chestOpening = StartCoroutine(OpenChestThenReward());
    }

    // 先看完打開的動畫再給獎勵；等待中再點一下畫面就直接跳出來
    private IEnumerator OpenChestThenReward()
    {
        if (_treasureChestAnimator != null)
        {
            int closedState = _treasureChestAnimator.GetCurrentAnimatorStateInfo(0).fullPathHash;
            _treasureChestAnimator.SetTrigger("Open");

            // 保底時間：動畫狀態機之後被改掉時，面板還是會出現
            for (float waited = 0f; waited < ChestOpenTimeout; waited += Time.deltaTime)
            {
                yield return null;

                if (Pointer.current != null && Pointer.current.press.wasPressedThisFrame)
                    break;

                AnimatorStateInfo state = _treasureChestAnimator.GetCurrentAnimatorStateInfo(0);
                if (state.fullPathHash != closedState && state.normalizedTime >= 1f
                    && !_treasureChestAnimator.IsInTransition(0))
                    break;
            }
        }

        _chestOpening = null;
        ShowTreasureReward();
    }

    private void ShowTreasureReward()
    {
        // 金幣和面板同一刻出現（音效、跳字跟著金幣走）
        int gold = GrantNodeGoldReward(_currentNodeData?.contentId);

        if (_treasureRewardPanelUI != null)
        {
            _treasureRewardPanelUI.ShowGold(gold);
        }
        else
        {
            Debug.LogWarning("TreasureRewardPanelUI 未指定");
        }
    }

    public void CloseTreasureReward()
    {
        if (!_treasureEncounterActive)
            return;

        // 有彈窗動效就先飛出去，播完才真的關；飛到一半重複按不理會
        UiPopupMotion motion = _treasureRewardPanelUI != null
            ? _treasureRewardPanelUI.GetComponent<UiPopupMotion>()
            : null;

        if (motion != null && motion.isActiveAndEnabled)
        {
            motion.Close(FinishTreasureReward);
            return;
        }

        FinishTreasureReward();
    }

    private bool IsTreasurePanelClosing =>
        _treasureRewardPanelUI != null
        && _treasureRewardPanelUI.TryGetComponent(out UiPopupMotion motion)
        && motion.IsClosing;

    private void FinishTreasureReward()
    {
        if (_treasureRewardPanelUI != null)
        {
            _treasureRewardPanelUI.gameObject.SetActive(false);
        }

        if (_magicTownPanel != null)
        {
            _magicTownPanel.SetActive(true);
        }

        SetTreasureCameraActive(false);

        _treasureEncounterActive = false;
        _treasureOpened = false;

        _mapController?.CompleteCurrentNode();
        GameFlowController.Instance?.ReturnToMap();
    }

    // 節點面板自己就有「觀看當前地圖」按鈕了，常駐按鈕留著會變成畫面上兩顆功能重複的按鈕，
    // 而且面板開著時常駐按鈕本來就點不到（被面板蓋住），所以節點面板開啟時直接隱藏它。
    private void SetMapToggleButtonVisible(bool visible)
    {
        if (_mapToggleButtonRoot != null)
        {
            _mapToggleButtonRoot.SetActive(visible);
        }
    }

    private void SetTreasureCameraActive(bool active)
    {
        if (_playerFollowCamera != null)
        {
            _playerFollowCamera.Priority = active ? _inactiveCameraPriority : _activeCameraPriority;
        }

        if (_treasureCamera != null)
        {
            _treasureCamera.Priority = active ? _activeCameraPriority : _inactiveCameraPriority;
        }
    }

    private void EnterRestNode(string contentId)
    {
        if (_mapController != null)
        {
            _mapController.CloseMap();
        }

        _restEncounterActive = true;
        SetMapToggleButtonVisible(false);

        // 休息區要露出 3D 場景讓玩家點營火、帳棚，所以把戰鬥用的法陣收起來（離開時 ClearCurrentContent 會放回來）
        if (_magicTownPanel != null)
            _magicTownPanel.SetActive(false);

        if (_restPanelUI != null)
        {
            _restPanelUI.Show();
        }
        else
        {
            Debug.LogWarning("Rest Panel UI 未指定");
        }

        Debug.Log($"休息節點開啟：contentId = {contentId}");
    }

    /// <summary>休息點回復最大生命的比例（0～1），給休息區的文字提示用</summary>
    public float RestHealPercent => _restHealPercent;

    // 回傳實際回復的生命值，讓 UI 可以顯示結果文字
    public int RestHealPlayer()
    {
        if (!_restEncounterActive || _playerActor == null)
            return 0;

        int healAmount = Mathf.RoundToInt(_playerActor.maxHp * _restHealPercent);
        int actualHealed = _playerActor.Heal(healAmount);
        CombatUI.Instance?.AppendBattleLog($"{_playerActor.actorId} 在休息點回復了 {actualHealed} 點生命");
        return actualHealed;
    }

    public void CloseRestPanel()
    {
        if (!_restEncounterActive)
            return;

        if (_restPanelUI != null)
        {
            _restPanelUI.gameObject.SetActive(false);
        }

        _restEncounterActive = false;

        _mapController?.CompleteCurrentNode();
        GameFlowController.Instance?.ReturnToMap();
    }

    private void EnterShopNode(string contentId)
    {
        if (_mapController != null)
        {
            _mapController.CloseMap();
        }

        _shopEncounterActive = true;
        SetMapToggleButtonVisible(false);

        if (_shopPanelUI != null)
        {
            _shopPanelUI.Show();
        }
        else
        {
            Debug.LogWarning("Shop Panel UI 未指定");
        }

        Debug.Log($"商店節點開啟：contentId = {contentId}");
    }

    public void CloseShopPanel()
    {
        if (!_shopEncounterActive)
            return;

        if (_shopPanelUI != null)
        {
            _shopPanelUI.gameObject.SetActive(false);
        }

        _shopEncounterActive = false;

        _mapController?.CompleteCurrentNode();
        GameFlowController.Instance?.ReturnToMap();
    }

    // 給 Event / Treasure / Rest / Shop 面板的「觀看當前地圖」按鈕共用：
    // 暫時隱藏目前面板、顯示地圖，並鎖住節點按鈕互動，避免玩家在偷看地圖時誤觸目前節點。
    public void OnClickViewMap()
    {
        if (_isPeekingMap || _mapController == null || IsTreasurePanelClosing)
            return;

        _panelHiddenForMapPeek = GetActiveNodePanelRoot();
        if (_panelHiddenForMapPeek != null)
            _panelHiddenForMapPeek.SetActive(false);

        _mapController.SetNodeInteractionEnabled(false);
        _mapController.OpenMap();
        _isPeekingMap = true;
    }

    public void OnClickCloseMapPeek()
    {
        if (!_isPeekingMap || _mapController == null)
            return;

        _mapController.CloseMap();
        _mapController.SetNodeInteractionEnabled(true);

        if (_panelHiddenForMapPeek != null)
            _panelHiddenForMapPeek.SetActive(true);

        _panelHiddenForMapPeek = null;
        _isPeekingMap = false;
    }

    // 給場景裡既有的常駐「地圖切換」按鈕用，取代直接呼叫 MapController.ToggleMap()。
    // 直接呼叫 ToggleMap 在有節點面板開著時會跟偷看地圖流程互相打架
    // （例如偷看地圖時誤按到它，地圖跟面板會一起消失變成空白畫面），
    // 所以統一導向這裡判斷目前狀態，該走偷看流程就走偷看流程，其餘情況才維持原本的單純開關行為。
    public void OnClickToggleMap()
    {
        if (_isPeekingMap)
        {
            OnClickCloseMapPeek();
            return;
        }

        // 戰鬥中開地圖也走偷看流程（沒有面板要藏，只鎖節點）：
        // 不然目前的戰鬥節點還是「已解鎖、未完成」，點下去會重新生成怪物、血量回滿
        if (GetActiveNodePanelRoot() != null || _battleEncounterActive)
        {
            OnClickViewMap();
            return;
        }

        _mapController?.ToggleMap();
    }

    private GameObject GetActiveNodePanelRoot()
    {
        if (_eventEncounterActive && _learningSkill)
            return _skillRewardPanel.gameObject;

        if (_eventEncounterActive && _eventPanelRoot != null)
            return _eventPanelRoot;

        if (_treasureEncounterActive && _treasureOpened && _treasureRewardPanelUI != null)
            return _treasureRewardPanelUI.gameObject;

        if (_restEncounterActive && _restPanelUI != null)
            return _restPanelUI.gameObject;

        if (_shopEncounterActive && _shopPanelUI != null)
            return _shopPanelUI.gameObject;

        return null;
    }

    public void ClearCurrentContent()
    {
        if (_chestOpening != null)
        {
            StopCoroutine(_chestOpening);
            _chestOpening = null;
        }

        if (_eventPanelRoot != null)
        {
            _eventPanelRoot.SetActive(false);
        }

        if (_treasureRewardPanelUI != null)
        {
            _treasureRewardPanelUI.gameObject.SetActive(false);
        }

        if (_restPanelUI != null)
        {
            _restPanelUI.gameObject.SetActive(false);
        }

        if (_shopPanelUI != null)
        {
            _shopPanelUI.gameObject.SetActive(false);
        }

        if (_magicTownPanel != null)
        {
            _magicTownPanel.SetActive(true);
        }

        SetTreasureCameraActive(false);
        SetMapToggleButtonVisible(true);

        if (_isPeekingMap && _mapController != null)
        {
            _mapController.SetNodeInteractionEnabled(true);
        }

        if (_learningSkill)
            _skillRewardPanel.Close();

        _learningSkill = false;
        _eventEncounterActive = false;
        _currentEventDefinition = null;
        _treasureEncounterActive = false;
        _treasureOpened = false;
        _restEncounterActive = false;
        _shopEncounterActive = false;
        _battleEncounterActive = false;
        _isPeekingMap = false;
        _panelHiddenForMapPeek = null;

        for (int i = 0; i < _spawnedObjects.Count; i++)
        {
            if (_spawnedObjects[i] != null)
            {
                Destroy(_spawnedObjects[i]);
            }
        }

        _spawnedObjects.Clear();
    }
}