using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// 一場戰鬥的流程：開戰、敵人回合、勝負判定。存活的敵人依隊伍順序輪流行動。
/// </summary>
public class BattleController : MonoBehaviour
{
    [SerializeField] private TurnManager _turnManager;
    [Tooltip("毒扣血後停多久再換回合（秒）")]
    [SerializeField] private float _poisonBeat = 0.6f;

    private readonly List<EnemyDead> _enemies = new();
    private CombatActor _playerActor;
    private bool _battleEnded = false;
    private bool _isRunningEnemyTurn = false;
    private readonly List<EnemyCombatAI> _acting = new();

    /// <summary>分出勝負（true = 贏），在切到勝利／失敗畫面之前</summary>
    public event System.Action<bool> OnBattleEnded;

    private void OnEnable()
    {
        if (_turnManager != null)
        {
            _turnManager.OnEnemyTurnStart += HandleEnemyTurnStart;
        }
    }

    private void OnDisable()
    {
        UnbindPlayer();
        if (_turnManager != null)
        {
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
        InterferenceHint.BeginBattle();
        FirstTimeHint.BeginBattle();
        BattleFormation.Instance?.Deploy(_enemies);
        BattleStageDirector.Instance?.ResetStage();

        // 多怪：第一回合的意圖要在玩家回合開始前就照限制排好
        CollectLiving(_acting);
        // 教學的兩隻敵人照固定招式兩隻都攻擊，不套「第一回合只有一隻攻擊」
        if (_acting.Count > 1 && !TutorialDirector.IsRunning)
            EnemyGroupPlanner.PlanFirstTurn(_acting);

        // 王先演進場，演完才開始第一回合
        BossEncounter boss = null;
        foreach (EnemyDead enemy in _enemies)
            boss ??= enemy.GetComponent<BossEncounter>();

        if (boss != null && _turnManager != null)
        {
            _turnManager.IsBattleLocked = true;
            boss.PrepareIntro(_turnManager.ResetBattle);
            return;
        }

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

        CollectLiving(_acting);
        bool group = _acting.Count > 1;
        // 這一筆打到半血：先演第二階段，王才出手
        yield return PlayPhaseChanges(_acting);
        foreach (EnemyCombatAI enemy in _acting)
        {
            if (enemy == null || !enemy.CanAct())
                continue;

            if (BattleStageDirector.Instance != null)
                yield return BattleStageDirector.Instance.FocusAttacker(enemy);
            yield return enemy.ExecuteTurn();
            // 敵人被反震打死時，勝利由死亡動畫播完後的 NotifyEnemyDeath 判定
            if (_battleEnded) yield break;

            // 這回合出完招才加強，給玩家看過的意圖數字才不會中途變大
            BossEncounter boss = enemy.GetComponent<BossEncounter>();
            if (boss != null)
            {
                yield return boss.PlayEnrage();
                boss.ApplyEnrage();
            }

            if (!group)
                enemy.PlanNextTurn();

            yield return WaitForFormation();
        }

        if (TickPoison())
        {
            yield return new WaitForSeconds(_poisonBeat);
            yield return WaitForFormation();

            // 毒扣到半血：下一回合已經排好，加強時干擾會重骰
            CollectLiving(_acting);
            foreach (EnemyCombatAI enemy in _acting)
            {
                BossEncounter boss = enemy.GetComponent<BossEncounter>();
                if (boss == null)
                    continue;

                yield return boss.PlayEnrage();
                boss.ApplyEnrage();
            }
        }

        // 多怪：毒扣完血、確定誰還活著，才一起排下一回合
        if (group)
        {
            CollectLiving(_acting);
            EnemyGroupPlanner.PlanNextTurn(_acting);
        }

        // 敵人全倒下時不用收尾，等死亡動畫播完就會進入勝利畫面
        if (CombatTargetQuery.FrontEnemy != null && BattleStageDirector.Instance != null)
            yield return BattleStageDirector.Instance.ExitAction();

        _isRunningEnemyTurn = false;

        if (_turnManager != null && _turnManager.CurrentPhase == TurnPhase.EnemyTurn)
            _turnManager.EndEnemyTurn();
    }

    private static IEnumerator PlayPhaseChanges(List<EnemyCombatAI> enemies)
    {
        foreach (EnemyCombatAI enemy in enemies)
        {
            if (enemy != null && enemy.TryGetComponent(out BossEncounter boss))
                yield return boss.PlayEnrage();
        }
    }

    private static void CollectLiving(List<EnemyCombatAI> results)
    {
        results.Clear();
        foreach (EnemyCombatAI enemy in EnemyCombatAI.Active)
        {
            if (enemy != null && CombatTargetQuery.IsAlive(enemy.enemyActor))
                results.Add(enemy);
        }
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