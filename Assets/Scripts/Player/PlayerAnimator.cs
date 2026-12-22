using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Serialization;

public class PlayerAnimator : MonoBehaviour
{
    [SerializeField] private Animator animator;
    [Header("Skill Animations")]
    [Tooltip("技能動畫設定在各個技能資產的「演出」欄位；技能沒有指定時播這個")]
    public string defaultSkillAnimationStateName = "try";
    [Header("Basic Animations")]
    [FormerlySerializedAs("attackAnimationStateName")]
    public string attackFirstAnimationStateName = "Attack1";
    public string attackSecondAnimationStateName = "Attack2";
    [FormerlySerializedAs("defenseAnimationStateName")]
    public string defenseFirstAnimationStateName = "上盾1";
    public string defenseSecondAnimationStateName = "上盾2";
    public string hitAnimationStateName = "Hit";
    public string idleAnimationStateName = "rig|idle";
    public GestureCombatActionHandler combatActionHandler;
    public float attackAnimationDuration = 0.3f;
    public float defenseAnimationDuration = 0.3f;
    public float hitAnimationDuration = 0.3f;
    public float animationDelay = 0.4f;
    public float skillAnimationDuration = 0.4f;
    [Header("出手時機")]
    [Tooltip("普攻、技能動畫播到幾成時出手（特效飛出去）。技能資產可以個別覆寫。")]
    [Range(0.05f, 1f)] public float attackReleaseRatio = 0.6f;
    [Tooltip("只有普攻用：播到幾成時刀波從手上飛出去")]
    [Range(0.05f, 1f)] public float basicAttackReleaseRatio = 0.7f;
    [Tooltip("普攻時光球停在哪根骨頭上，刀波也從這裡出發")]
    [SerializeField] private Transform attackHand;

    private CombatActor combatActor;
    private EffectVFX effectVFX;
    private PooledVfx handOrb; // 普攻出手前停在手上的光球

    private void Awake()
    {
        // 先嘗試在同一個 GameObject 上找
        if (animator == null)
            animator = GetComponent<Animator>();
        
        // 如果找不到，嘗試在子物件中找
        if (animator == null)
            animator = GetComponentInChildren<Animator>();
        
        // 如果還是找不到，嘗試在父物件中找
        if (animator == null)
            animator = GetComponentInParent<Animator>();
        
        combatActionHandler = GetComponent<GestureCombatActionHandler>();
        combatActor = GetComponent<CombatActor>();
        if (combatActor == null)
            combatActor = GetComponentInParent<CombatActor>();

        effectVFX = GetComponent<EffectVFX>();
        if (effectVFX == null)
            effectVFX = GetComponentInChildren<EffectVFX>();
        if (effectVFX == null)
            effectVFX = GetComponentInParent<EffectVFX>();

        if (animator == null)
            Debug.LogError("[PlayerAnimator] 找不到 Animator 組件，請在 Inspector 中手動設置或確保 Animator 在同一/子/父物件");
        if (combatActionHandler == null)
            Debug.LogError("[PlayerAnimator] 找不到 GestureCombatActionHandler 組件");
    }

    private void OnEnable()
    {
        if (combatActionHandler != null)
        {
            // OnGestureResolved 會在攻擊時被調用
            Debug.Log("[PlayerAnimator] 已訂閱 GestureCombatActionHandler");
        }

        if (combatActor != null)
        {
            combatActor.OnDamaged += HandleDamaged;
            combatActor.OnDeath += HideHandOrb;
        }
    }

    private void OnDisable()
    {
        if (combatActor != null)
        {
            combatActor.OnDamaged -= HandleDamaged;
            combatActor.OnDeath -= HideHandOrb;
        }

        HideHandOrb();
    }

    // 動畫更新完才移動，光球才不會落後手一格
    private void LateUpdate()
    {
        if (handOrb != null && attackHand != null)
            handOrb.transform.position = attackHand.position;
    }

    private void ShowHandOrb()
    {
        HideHandOrb();
        if (attackHand == null)
            return;

        // 不掛成骨頭的子物件（池子會重複使用），每格跟著走；秒數只是保險，正常在出手時收掉
        handOrb = VfxPool.Play(EffectVFX.DefaultProjectile, attackHand.position, attackHand.rotation, 10f);
    }

    private void HideHandOrb()
    {
        if (handOrb != null)
            handOrb.Release();
        handOrb = null;
    }

    // 由 GestureCombatActionHandler 的 ExecuteAttack 直接調用
    public void OnPlayerAttack()
    {
        StartCoroutine(PlayAttackAnimationAndWait());
    }

    public IEnumerator PlayAttackAnimationAndWait()
    {
        yield return PlayAttackFirstStageAndWait();
        yield return PlayAttackSecondStageAndWait();
    }

    /// <summary>
    /// 揮出去的那一段。播到出手比例時呼叫 <paramref name="onRelease"/>（飛行、命中、扣血在那邊接手），
    /// 這段動畫不等特效，照常播完。
    /// </summary>
    public IEnumerator PlayAttackFirstStageAndWait(Action onRelease = null)
    {
        ShowHandOrb();
        yield return PlayAnimationStateAndWait(attackFirstAnimationStateName, attackAnimationDuration, basicAttackReleaseRatio, () =>
        {
            onRelease?.Invoke(); // 刀波在這裡生出來，同一格收掉手上的光球
            HideHandOrb();
        });
        HideHandOrb();
    }

    /// <summary>目前打的敵人（出手那一刻鎖定用）</summary>
    public Transform CurrentTargetTransform => CurrentEnemy;

    /// <summary>普攻出手：出手聲、飛行物飛到目標才結束。</summary>
    public IEnumerator FlyAttack(Transform target)
    {
        if (effectVFX != null)
            yield return effectVFX.FlyAttack(target, startPosition: attackHand != null ? attackHand.position : (Vector3?)null);
    }

    /// <summary>放在自己身上的施放特效（不打敵人的技能還有施放聲）</summary>
    public void PlaySkillCastEffect(SkillDefinition skill)
    {
        if (effectVFX != null)
            effectVFX.PlaySkillCastEffect(skill);
    }

    /// <summary>普攻命中特效（飛到的那一格）。</summary>
    public void PlayAttackHitEffect(Transform target)
    {
        if (effectVFX != null)
            effectVFX.PlayAttackEffect(target);
    }

    /// <summary>
    /// 技能出手：施放聲，有飛行特效就飛到目標才結束。
    /// 直接回傳 EffectVFX 的流程（不多包一層），呼叫的人用 MoveNext 逐步跑時，沒有飛行就不會多等一格。
    /// </summary>
    public IEnumerator FlySkill(SkillDefinition skill, Transform target)
    {
        return effectVFX != null ? effectVFX.FlySkill(skill, target) : null;
    }

    public float SkillReleaseRatio(SkillDefinition skill)
    {
        return skill != null && skill.releaseNormalizedTime > 0f ? skill.releaseNormalizedTime : attackReleaseRatio;
    }

    public IEnumerator PlayAttackSecondStageAndWait()
    {
        yield return PlayAnimationStateAndWait(attackSecondAnimationStateName, attackAnimationDuration);
        PlayIdleAnimation();
    }

    public IEnumerator PlayActionAnimationAndWait(GesturePointSnapshot snapshot)
    {
        if (snapshot == null)
            yield break;

        if (snapshot.finalFunction == PointFunction.Attack)
            yield return PlayAttackAnimationAndWait();
        else if (snapshot.finalFunction == PointFunction.Defense)
            yield return PlayDefenseAnimationAndWait();
        else if (snapshot.finalFunction == PointFunction.Skill)
            yield return PlaySkillAnimationAndWait(snapshot.resolvedSkillId);
    }

    public IEnumerator PlayDefenseAnimationAndWait()
    {
        yield return PlayDefenseFirstStageAndWait();
        yield return PlayDefenseSecondStageAndWait();
    }

    public IEnumerator PlayDefenseFirstStageAndWait()
    {
        if (effectVFX != null)
            effectVFX.PlayDefenseEffect();

        yield return PlayAnimationStateAndWait(defenseFirstAnimationStateName, defenseAnimationDuration);
    }

    public IEnumerator PlayDefenseSecondStageAndWait()
    {
        yield return PlayAnimationStateAndWait(defenseSecondAnimationStateName, defenseAnimationDuration);
        PlayIdleAnimation();
    }

    /// <summary>
    /// 單段技能動畫。放在自己身上的特效在開始時出現。
    /// <paramref name="onRelease"/> 有給：播到出手比例時呼叫它（飛行、命中、結算傷害在那邊接手）；
    /// 沒給：照舊，打在敵人身上的特效等動畫播完才放，呼叫的人接著結算傷害。
    /// </summary>
    public IEnumerator PlaySkillAnimationAndWait(string skillId, Action onRelease = null)
    {
        SkillDefinition skill = CombatCatalog.FindSkill(skillId);
        if (skill == null)
            yield break;

        // 不打敵人的技能（回血等）有給出手回呼時，施放特效和聲音由呼叫的人在出手那一刻放，和效果同一格
        if (effectVFX != null && (onRelease == null || EffectVFX.SkillHitsEnemy(skill)))
            effectVFX.PlaySkillCastEffect(skill);

        string stateName = string.IsNullOrEmpty(skill.animationStateName) ? defaultSkillAnimationStateName : skill.animationStateName;
        if (animator != null && animator.isActiveAndEnabled && !string.IsNullOrEmpty(stateName))
        {
            yield return PlayAnimationStateAndWait(stateName, skillAnimationDuration, SkillReleaseRatio(skill), onRelease);
            PlayIdleAnimation();
        }

        if (onRelease == null)
            PlaySkillImpactEffect(skill);
    }

    /// <param name="isFirstStage">第一段：放放在自己身上的特效</param>
    /// <param name="onRelease">這段要結算傷害時給：播到出手比例就呼叫它；不給 = 這段不結算</param>
    public IEnumerator PlaySkillAnimationStageAndWait(
        SkillDefinition skill,
        SkillDefinition.AnimationStage stage,
        bool isFirstStage,
        Action onRelease)
    {
        if (skill == null || stage == null)
            yield break;

        if (isFirstStage && effectVFX != null)
            effectVFX.PlaySkillCastEffect(skill);

        string stateName = string.IsNullOrEmpty(stage.animationStateName)
            ? skill.animationStateName
            : stage.animationStateName;
        if (string.IsNullOrEmpty(stateName))
            stateName = defaultSkillAnimationStateName;

        yield return PlayAnimationStateAndWait(stateName, skillAnimationDuration, SkillReleaseRatio(skill), onRelease);
    }

    /// <summary>技能打在敵人身上的特效；在結算傷害的那一格呼叫。</summary>
    public void PlaySkillImpactEffect(SkillDefinition skill, Transform target = null)
    {
        if (effectVFX != null)
            effectVFX.PlaySkillImpactEffect(skill, target != null ? target : CurrentEnemy);
    }

    public void FinishSkillAnimation()
    {
        PlayIdleAnimation();
    }

    private Transform CurrentEnemy => combatActionHandler != null && combatActionHandler.CurrentTarget != null
        ? combatActionHandler.CurrentTarget.transform
        : null;

    private void PlayIdleAnimation()
    {
        if (animator == null || !animator.isActiveAndEnabled || string.IsNullOrEmpty(idleAnimationStateName))
            return;

        animator.Play(idleAnimationStateName, 0, 0f);
    }

    /// <param name="onRelease">有給就在播到 releaseRatio 時呼叫一次；動畫照常播完</param>
    private IEnumerator PlayAnimationStateAndWait(
        string stateName,
        float fallbackDuration,
        float releaseRatio = 1f,
        Action onRelease = null)
    {
        if (animator == null || !animator.isActiveAndEnabled)
            yield break;

        float length = fallbackDuration;
        if (!string.IsNullOrEmpty(stateName))
        {
            animator.Play(stateName, 0, 0f);
            yield return null;
            yield return AnimatorTiming.ReadLength(animator, stateName, fallbackDuration, v => length = v);
        }

        if (onRelease == null)
        {
            yield return new WaitForSeconds(length);
            yield break;
        }

        float releaseAt = length * Mathf.Clamp01(releaseRatio);
        yield return new WaitForSeconds(releaseAt);
        onRelease();
        yield return new WaitForSeconds(length - releaseAt);
    }

    private void HandleDamaged(int damage)
    {
        HideHandOrb(); // 受擊動畫打斷了普攻
        StartCoroutine(PlayHitAnimationAndWait());
    }

    // 每次播受擊動畫加 1；連續被打時，舊的受擊流程不會把新的受擊動畫切回待機
    private int hitPlayId;

    private IEnumerator PlayHitAnimationAndWait()
    {
        if (animator == null || !animator.isActiveAndEnabled)
            yield break;

        int playId = ++hitPlayId;
        float wait = hitAnimationDuration;

        if (!string.IsNullOrEmpty(hitAnimationStateName))
        {
            animator.Play(hitAnimationStateName, 0, 0f);
            yield return null;
            yield return AnimatorTiming.ReadLength(animator, hitAnimationStateName, hitAnimationDuration, v => wait = v);
        }

        yield return new WaitForSeconds(wait);
        if (playId == hitPlayId)
            PlayIdleAnimation();
    }

}
