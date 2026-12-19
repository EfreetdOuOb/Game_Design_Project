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

    private CombatActor combatActor;
    private EffectVFX effectVFX;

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
            combatActor.OnDamaged += HandleDamaged;
    }

    private void OnDisable()
    {
        if (combatActor != null)
            combatActor.OnDamaged -= HandleDamaged;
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

    public IEnumerator PlayAttackFirstStageAndWait()
    {
        if (effectVFX != null)
            effectVFX.PlayAttackEffect(CurrentEnemy);

        yield return PlayAnimationStateAndWait(attackFirstAnimationStateName, attackAnimationDuration);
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

    public IEnumerator PlaySkillAnimationAndWait(string skillId)
    {
        SkillDefinition skill = CombatCatalog.FindSkill(skillId);
        if (skill == null)
            yield break;

        if (effectVFX != null)
            effectVFX.PlaySkillEffect(skill, CurrentEnemy);

        if (animator == null || !animator.isActiveAndEnabled)
            yield break;

        string stateName = string.IsNullOrEmpty(skill.animationStateName) ? defaultSkillAnimationStateName : skill.animationStateName;
        if (string.IsNullOrEmpty(stateName))
            yield break;

        animator.Play(stateName, 0, 0f);
        yield return null;

        AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
        if (state.IsName(stateName) && state.length > 0f)
        {
            yield return new WaitForSeconds(state.length);
        }
        else
        {
            yield return new WaitForSeconds(skillAnimationDuration);
        }

        PlayIdleAnimation();
    }

    public IEnumerator PlaySkillAnimationStageAndWait(
        SkillDefinition skill,
        SkillDefinition.AnimationStage stage,
        bool isFirstStage)
    {
        if (skill == null || stage == null)
            yield break;

        if (isFirstStage && effectVFX != null)
            effectVFX.PlaySkillEffect(skill, CurrentEnemy);

        string stateName = string.IsNullOrEmpty(stage.animationStateName)
            ? skill.animationStateName
            : stage.animationStateName;
        if (string.IsNullOrEmpty(stateName))
            stateName = defaultSkillAnimationStateName;

        yield return PlayAnimationStateAndWait(stateName, skillAnimationDuration);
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

    private IEnumerator PlayAnimationStateAndWait(string stateName, float fallbackDuration)
    {
        if (animator == null || !animator.isActiveAndEnabled)
            yield break;

        if (!string.IsNullOrEmpty(stateName))
        {
            animator.Play(stateName, 0, 0f);
            yield return null;

            AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
            if (state.IsName(stateName) && state.length > 0f)
            {
                yield return new WaitForSeconds(state.length);
                yield break;
            }
        }

        yield return new WaitForSeconds(fallbackDuration);
    }

    private void HandleDamaged(int damage)
    {
        StartCoroutine(PlayHitAnimationAndWait());
    }

    private IEnumerator PlayHitAnimationAndWait()
    {
        if (animator == null || !animator.isActiveAndEnabled)
            yield break;

        if (!string.IsNullOrEmpty(hitAnimationStateName))
        {
            animator.Play(hitAnimationStateName, 0, 0f);
            yield return null;

            AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
            if (state.IsName(hitAnimationStateName) && state.length > 0f)
            {
                yield return new WaitForSeconds(state.length);
                PlayIdleAnimation();
                yield break;
            }
        }

        yield return new WaitForSeconds(hitAnimationDuration);
        PlayIdleAnimation();
    }

}
