using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PlayerAnimator : MonoBehaviour
{
    [System.Serializable]
    public class SkillAnimationBinding
    {
        public List<string> skillIds = new List<string>();
        public string animationStateName;

        [HideInInspector]
        public string skillId;
    }

    [SerializeField] private Animator animator;
    [Header("Skill Animations")]
    [Tooltip("Add one or more skill IDs that should use the assigned Animator state.")]
    public List<SkillAnimationBinding> skillAnimations = new List<SkillAnimationBinding>();
    [Header("Basic Animations")]
    public string attackAnimationStateName = "rig|攻擊";
    public string defenseAnimationStateName = "";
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
        if (effectVFX != null)
            effectVFX.PlayAttackEffect();

        if (animator == null || !animator.isActiveAndEnabled)
            yield break;

        if (!string.IsNullOrEmpty(attackAnimationStateName))
        {
            animator.Play(attackAnimationStateName, 0, 0f);
            yield return null;

            AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
            if (state.IsName(attackAnimationStateName) && state.length > 0f)
            {
                yield return new WaitForSeconds(state.length);
            }
            else
            {
                yield return new WaitForSeconds(attackAnimationDuration);
            }

            PlayIdleAnimation();
            yield break;
        }

        yield return new WaitForSeconds(attackAnimationDuration);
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
        if (effectVFX != null)
            effectVFX.PlayDefenseEffect();

        if (animator == null || !animator.isActiveAndEnabled)
            yield break;

        if (!string.IsNullOrEmpty(defenseAnimationStateName))
        {
            animator.Play(defenseAnimationStateName, 0, 0f);
            yield return null;

            AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
            if (state.IsName(defenseAnimationStateName) && state.length > 0f)
            {
                yield return new WaitForSeconds(state.length);
            }
            else
            {
                yield return new WaitForSeconds(defenseAnimationDuration);
            }

            PlayIdleAnimation();
            yield break;
        }

        yield return new WaitForSeconds(defenseAnimationDuration);
        PlayIdleAnimation();
    }

    public IEnumerator PlaySkillAnimationAndWait(string skillId)
    {
        if (string.IsNullOrEmpty(skillId))
            yield break;

        if (effectVFX != null)
        {
            Transform enemyTarget = combatActionHandler != null && combatActionHandler.CurrentTarget != null
                ? combatActionHandler.CurrentTarget.transform
                : null;
            effectVFX.PlaySkillEffect(skillId, enemyTarget);
        }

        if (animator == null || !animator.isActiveAndEnabled)
            yield break;

        string stateName = FindSkillAnimationState(skillId);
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

    private string FindSkillAnimationState(string skillId)
    {
        for (int i = 0; i < skillAnimations.Count; i++)
        {
            SkillAnimationBinding binding = skillAnimations[i];
            if (binding == null)
                continue;

            if (binding.skillId == skillId)
                return binding.animationStateName;

            for (int j = 0; binding.skillIds != null && j < binding.skillIds.Count; j++)
            {
                if (binding.skillIds[j] == skillId)
                    return binding.animationStateName;
            }
        }

        Debug.LogWarning($"[PlayerAnimator] 找不到技能動畫對應：{skillId}");
        return string.Empty;
    }

    private void PlayIdleAnimation()
    {
        if (animator == null || !animator.isActiveAndEnabled || string.IsNullOrEmpty(idleAnimationStateName))
            return;

        animator.Play(idleAnimationStateName, 0, 0f);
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
