using System.Collections;
using UnityEngine;

public class EnemyHitAnimator : MonoBehaviour
{
    [SerializeField] private Animator animator;
    [Header("Hit Animation")]
    public string hitAnimationStateName = "Armature|受擊";
    public string idleAnimationStateName = "Armature|idle";
    public float hitAnimationDuration = 0.3f;

    private CombatActor combatActor;
    private bool attackAnimationPlaying;
    private bool hitAnimationPlaying;
    private bool hitAnimationPending;

    private void Awake()
    {
        if (animator == null)
            animator = GetComponent<Animator>();

        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        if (animator == null)
            animator = GetComponentInParent<Animator>();

        combatActor = GetComponent<CombatActor>();
        if (combatActor == null)
            combatActor = GetComponentInParent<CombatActor>();
    }

    private void OnEnable()
    {
        if (combatActor != null)
            combatActor.OnDamaged += HandleDamaged;
    }

    private void OnDisable()
    {
        if (combatActor != null)
            combatActor.OnDamaged -= HandleDamaged;
    }

    // 每次播受擊動畫加 1；舊的受擊流程發現自己被新的接手，就安靜結束，不切回待機
    private int hitPlayId;

    private void HandleDamaged(int damage)
    {
        // 自己正在出招：等招式播完再受擊（不打斷攻擊動畫）
        if (attackAnimationPlaying)
        {
            hitAnimationPending = true;
            return;
        }

        // 受擊動畫還沒播完又被打：直接從頭重播，不排隊，受擊才會跟扣血在同一格
        StartCoroutine(PlayHitAnimationAndWait());
    }

    public IEnumerator PlayHitAnimationAndWait()
    {
        while (attackAnimationPlaying)
            yield return null;

        if (animator == null || !animator.isActiveAndEnabled)
            yield break;

        int playId = ++hitPlayId;
        hitAnimationPlaying = true;

        if (!string.IsNullOrEmpty(hitAnimationStateName))
        {
            animator.Play(hitAnimationStateName, 0, 0f);
            yield return null;
            if (playId != hitPlayId)
                yield break;

            float hitLength = hitAnimationDuration;
            yield return AnimatorTiming.ReadLength(animator, hitAnimationStateName, hitAnimationDuration, v => hitLength = v);
            if (playId != hitPlayId)
                yield break;

            yield return new WaitForSeconds(hitLength);
        }

        if (playId != hitPlayId)
            yield break;

        PlayIdleAnimation();
        hitAnimationPlaying = false;

        if (hitAnimationPending)
        {
            hitAnimationPending = false;
            yield return PlayHitAnimationAndWait();
        }
    }

    public IEnumerator PlayAttackAnimationAndWait(
        string attackStateName,
        float fallbackDuration,
        bool returnToIdle = true,
        float releaseRatio = 1f,
        System.Action onRelease = null)
    {
        while (hitAnimationPlaying)
            yield return null;

        if (animator == null || !animator.isActiveAndEnabled)
            yield break;

        attackAnimationPlaying = true;

        float length = fallbackDuration;
        if (!string.IsNullOrEmpty(attackStateName))
        {
            animator.Play(attackStateName, 0, 0f);
            yield return null;
            yield return AnimatorTiming.ReadLength(animator, attackStateName, fallbackDuration, v => length = v);
        }

        if (onRelease == null)
        {
            yield return new WaitForSeconds(length);
        }
        else
        {
            // 播到出手比例就出手（飛行、扣血在呼叫的人那邊接手），動畫照常播完
            float releaseAt = length * Mathf.Clamp01(releaseRatio);
            yield return new WaitForSeconds(releaseAt);
            onRelease();
            yield return new WaitForSeconds(length - releaseAt);
        }

        if (returnToIdle)
            PlayIdleAnimation();

        attackAnimationPlaying = false;

        if (hitAnimationPending)
        {
            hitAnimationPending = false;
            yield return PlayHitAnimationAndWait();
        }
    }

    private void PlayIdleAnimation()
    {
        if (animator == null || !animator.isActiveAndEnabled || string.IsNullOrEmpty(idleAnimationStateName))
            return;

        animator.Play(idleAnimationStateName, 0, 0f);
    }

    public void ReturnToIdle()
    {
        PlayIdleAnimation();
    }
}
