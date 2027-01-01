using UnityEngine;

public class BombPoiseBridge : MonoBehaviour
{
    private EnemyPoise enemyPoise;
    private CombatActor enemyActor;

    private void Awake()
    {
        enemyPoise = GetComponent<EnemyPoise>();
        enemyActor = GetComponent<CombatActor>();
    }

    private void OnEnable()
    {
        if (enemyPoise != null)
            enemyPoise.OnStunApplied += HandleStunned;
    }

    private void OnDisable()
    {
        if (enemyPoise != null)
            enemyPoise.OnStunApplied -= HandleStunned;
    }

    // 任何暈眩（韌性歸零、麻痺滿層）都返還炸彈；預覽（StrokeForecast）聽同一個事件
    private void HandleStunned(StunCause cause)
    {
        BattleBombManager.Instance?.ConsumeAllBombsForDamage(enemyActor);
    }
}