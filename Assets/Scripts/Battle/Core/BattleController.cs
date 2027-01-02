using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// 一場戰鬥的流程：開戰、敵人回合、勝負判定。一次只打一隻，敵人回合只有在場上的那一隻行動。
/// </summary>
public class BattleController : MonoBehaviour
{
    [SerializeField] private TurnManager _turnManager;
    [Tooltip("這回合才剛走上來的敵人要不要馬上出手。關閉時會先讓玩家看到牠的意圖，下一回合才開始行動。")]
    [SerializeField] private bool _newcomerActsImmediately = false;

    [Tooltip("毒扣血後停多久再換回合（秒）")]
    [SerializeField] private float _poisonBeat = 0.6f;

    private readonly List<EnemyDead> _enemies = new();
    private CombatActor _playerActor;
    private bool _battleEnded = false;
    private bool _isRunningEnemyTurn = false;
    private EnemyCombatAI _frontAtTurnStart;

    /// <summary>分出勝負（true = 贏），在切到勝利／失敗畫面之前</summary>
    public event System.Action<bool> OnBattleEnded;

    private void OnEnable()
    {
        if (_turnManager != null)
        {
            _turnManager.OnPlayerTurnStart += HandlePlayerTurnStart;
            _turnManager.OnEnemyTurnStart += HandleEnemyTurnStart;
        }
    }

    private void OnDisable()
    {
        UnbindPlayer();
        if (_turnManager != null)
        {
            _turnManager.OnPlayerTurnStart -= HandlePlayerTurnStart;
            _turnManager.OnEnemyTurnStart -= HandleEnemyTurnStart;
        }
    }

    public void StartBattleWithEnemies(List<EnemyDead> enemies, CombatActor playerActor)
    {
        RelicManager.Instance?.NotifyBattleStart();

        _battleEnded = false;
        _isRunningEnemyTurn = false;
        _enemies.Clear();
        BindPlayer(playerActor);
        if (playerActor != null)
            playerActor.ResetBattleBuffs();

        foreach (EnemyDead enemy in enemies)
        {
            if (enemy == null) continue;
            _enemies.Add(enemy);
            enemy.SetBattleController(this);
        }

        BattleBombManager.Instance?.ClearAllBombs();
        BoardInterference.Clear();
        BattleFormation.Instance?.Deploy(_enemies);
        BattleStageDirector.Instance?.ResetStage();

        _turnManager?.ResetBattle();
    }

    private void BindPlayer(CombatActor playerActor)
    {
        UnbindPlayer();
        _playerActor = playerActor;
        if (_playerActor != null)
        {
            _playerActor.OnDeath += HandlePlayerDeath;
        }
    }

    private void UnbindPlayer()
    {
        if (_playerActor != null)
        {
            _playerActor.OnDeath -= HandlePlayerDeath;
            _playerActor = null;
        }
    }

    public void NotifyEnemyDeath(EnemyDead deadEnemy)
    {
        if (_battleEnded) return;
        CheckBattleResult();
    }

    private void HandlePlayerDeath()
    {
        if (_battleEnded) return;

        _battleEnded = true;
        _isRunningEnemyTurn = false;
        StopAllCoroutines();

        BattleBombManager.Instance?.ClearAllBombs();
        BoardInterference.Clear();
        BattleStageDirector.Instance?.ResetStage();

        if (_turnManager != null)
        {
            _turnManager.IsBattleLocked = true;
        }

        CombatUI.Instance?.AppendBattleLog("玩家陣亡");
        OnBattleEnded?.Invoke(false);
        GameFlowController.Instance?.EnterDefeat();
    }

    private void HandlePlayerTurnStart()
    {
        _frontAtTurnStart = CombatTargetQuery.FrontEnemy;
    }

    private void HandleEnemyTurnStart()
    {
        if (_battleEnded || _isRunningEnemyTurn) return;
        if (_playerActor != null && _playerActor.IsDead) return;

        StartCoroutine(RunEnemyTurnSequence());
    }

    private IEnumerator RunEnemyTurnSequence()
    {
        _isRunningEnemyTurn = true;

        yield return WaitForFormation();

        EnemyCombatAI front = CombatTargetQuery.FrontEnemy;
        if (front != null && front.CanAct() && (_newcomerActsImmediately || front == _frontAtTurnStart))
        {
            if (BattleStageDirector.Instance != null)
                yield return BattleStageDirector.Instance.FocusAttacker(front);
            yield return front.ExecuteTurn(front == _frontAtTurnStart);
            // 敵人被反震打死時，勝利由死亡動畫播完後的 NotifyEnemyDeath 判定
            if (_battleEnded) yield break;

            yield return WaitForFormation();
        }

        if (TickPoison())
        {
            yield return new WaitForSeconds(_poisonBeat);
            yield return WaitForFormation();
        }

        // 敵人全倒下時不用收尾，等死亡動畫播完就會進入勝利畫面
        if (CombatTargetQuery.FrontEnemy != null && BattleStageDirector.Instance != null)
            yield return BattleStageDirector.Instance.ExitAction();

        _isRunningEnemyTurn = false;

        if (_turnManager != null && _turnManager.CurrentPhase == TurnPhase.EnemyTurn)
            _turnManager.EndEnemyTurn();
    }

    /// <summary>敵人回合結束時，所有中毒的敵人扣血。有人扣血回傳 true。</summary>
    private bool TickPoison()
    {
        List<CombatActor> alive = new List<CombatActor>();
        CombatTargetQuery.CollectAliveEnemies(alive);
        bool ticked = false;
        foreach (CombatActor enemy in alive)
            ticked |= enemy.TickPoison() > 0;

        return ticked;
    }

    private static IEnumerator WaitForFormation()
    {
        if (BattleFormation.Instance != null)
            yield return BattleFormation.Instance.WaitUntilReady();
    }

    public void CheckBattleResult()
    {
        if (_battleEnded) return;
        if (_enemies.Count == 0) return;

        bool allDead = _enemies.All(e => e == null || e.IsDead);
        if (!allDead) return;

        _battleEnded = true;
        _isRunningEnemyTurn = false;

        BattleBombManager.Instance?.ClearAllBombs();
        BoardInterference.Clear();
        BattleStageDirector.Instance?.ResetStage();

        _turnManager.IsBattleLocked = true;

        OnBattleEnded?.Invoke(true);
        GameFlowController.Instance.EnterVictory();
    }
}