using UnityEngine;

/// <summary>
/// 敵人頭上資訊的淡出，和多怪戰沒被選中時的變暗。倒下後血條再留一下才消失，讓玩家看到扣到 0。
/// 由 <see cref="EnemyHealthBarUI"/> 自動掛上。
/// </summary>
[DisallowMultipleComponent]
public class EnemyInfoFade : MonoBehaviour
{
    private static readonly Color DimTint = new Color(0.16f, 0.2f, 0.3f, 1f);
    private const float UnselectedDim = 0.3f;

    [SerializeField, Min(0.1f)] private float _fadeSpeed = 6f;
    [Tooltip("被打倒後血條再留多久（秒）；太久會和往前補位的下一隻重疊")]
    [SerializeField, Min(0f)] private float _showAfterDeath = 0.6f;

    private CombatActor actor;
    private EnemyTintController tint;
    private CanvasGroup group;
    private GestureCombatActionHandler handler;
    private float showUntil;
    private float tintAmount = -1f;
    private bool initialized;

    public void Bind(EnemyCombatAI enemy, Canvas infoCanvas)
    {
        actor = enemy.enemyActor;
        tint = GetComponent<EnemyTintController>();
        group = infoCanvas.GetComponent<CanvasGroup>();
        if (group == null)
            group = infoCanvas.gameObject.AddComponent<CanvasGroup>();
    }

    private void Update()
    {
        if (actor == null || group == null)
            return;

        bool alive = CombatTargetQuery.IsAlive(actor);
        if (alive)
            showUntil = Time.time + _showAfterDeath;

        float target = Time.time < showUntil ? 1f : 0f;
        group.alpha = initialized ? Mathf.MoveTowards(group.alpha, target, _fadeSpeed * Time.deltaTime) : target;

        if (tint != null)
            UpdateTint(alive);

        initialized = true;
    }

    private void UpdateTint(bool alive)
    {
        float target = 0f;
        if (alive && BattleFormation.Instance != null && BattleFormation.Instance.TryGetSpot(actor, out _))
        {
            if (handler == null)
                handler = FindAnyObjectByType<GestureCombatActionHandler>();
            target = handler != null && handler.CurrentTarget != actor ? UnselectedDim : 0f;
        }

        float next = initialized ? Mathf.MoveTowards(tintAmount, target, 2.5f * Time.deltaTime) : target;
        if (Mathf.Approximately(next, tintAmount))
            return;

        tintAmount = next;
        tint.SetChannel(TintChannel.Waiting, DimTint, tintAmount);
    }
}
