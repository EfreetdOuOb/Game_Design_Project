using UnityEngine;

/// <summary>
/// 角色身上發生的事的聲音：受傷、被護盾擋下、獲得護盾、回血、被上負面狀態、強化、韌性被削、暈眩、倒下。
/// 只聽 <see cref="CombatActor"/>（與 EnemyPoise）的事件。CombatActor 會自動掛上，不用手動加；
/// 想讓某種敵人有自己的受擊或倒下聲，在 prefab 上自己掛這個元件並填下面的欄位。
/// </summary>
[RequireComponent(typeof(CombatActor))]
[DisallowMultipleComponent]
public class CombatActorAudio : MonoBehaviour
{
    [Tooltip("留空 = 用 SoundBank 的預設受擊聲")]
    [SerializeField] private SoundCue _hitSound;
    [Tooltip("留空 = 用 SoundBank 的預設倒下聲（玩家倒下另外有失敗旋律）")]
    [SerializeField] private SoundCue _deathSound;

    /// <summary>一筆連擊時逐下升高的音高</summary>
    public static float ComboPitch = 1f;

    private CombatActor actor;
    private EnemyPoise poise;
    private bool isPlayer;

    private static SoundBank Sounds => GameAudio.Sounds;

    private void Awake()
    {
        actor = GetComponent<CombatActor>();
        poise = GetComponent<EnemyPoise>();
        isPlayer = GetComponent<EnemyDead>() == null;
    }

    private void OnEnable()
    {
        actor.OnDamageResolved += HandleDamage;
        actor.OnHealed += HandleHealed;
        actor.OnShieldGained += HandleShieldGained;
        actor.OnDebuffApplied += HandleDebuff;
        actor.OnAttackBuffed += HandleAttackBuffed;
        actor.OnDeath += HandleDeath;

        if (poise != null)
        {
            poise.OnPoiseReduced += HandlePoiseReduced;
            poise.OnStunApplied += HandleStunned;
        }
    }

    private void OnDisable()
    {
        actor.OnDamageResolved -= HandleDamage;
        actor.OnHealed -= HandleHealed;
        actor.OnShieldGained -= HandleShieldGained;
        actor.OnDebuffApplied -= HandleDebuff;
        actor.OnAttackBuffed -= HandleAttackBuffed;
        actor.OnDeath -= HandleDeath;

        if (poise != null)
        {
            poise.OnPoiseReduced -= HandlePoiseReduced;
            poise.OnStunApplied -= HandleStunned;
        }
    }

    private void HandleDamage(DamageResult result)
    {
        if (result.FullyBlocked)
            GameAudio.Play(Sounds.blocked, ComboPitch);
        else if (result.HpLoss > 0)
            GameAudio.Play(_hitSound != null ? _hitSound : isPlayer ? Sounds.hitPlayer : Sounds.hitEnemy, ComboPitch);
    }

    private void HandleHealed(int amount) => GameAudio.Play(Sounds.healed);
    private void HandleShieldGained(int amount) => GameAudio.Play(Sounds.shieldGained, ComboPitch);
    private void HandleDebuff(string debuffId, int stacks, int turns) => GameAudio.Play(Sounds.debuffed);
    private void HandleAttackBuffed(int amount) => GameAudio.Play(Sounds.enemyEmpower);
    private void HandlePoiseReduced(int amount) => GameAudio.Play(Sounds.poiseHit);
    private void HandleStunned(StunCause cause) => GameAudio.Play(Sounds.stunned);

    private void HandleDeath()
    {
        // 玩家倒下的聲音和失敗旋律一起放（見 GameAudioDirector），這裡只處理敵人
        if (!isPlayer)
            GameAudio.Play(_deathSound != null ? _deathSound : Sounds.enemyDeath);
    }
}
