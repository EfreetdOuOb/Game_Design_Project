using System;
using System.Collections.Generic;
using UnityEngine;

public class EffectVFX : MonoBehaviour
{
    public enum ActorSide
    {
        Player,
        Enemy
    }

    public enum SkillEffectTarget
    {
        Self,
        Enemy
    }

    [Serializable]
    public class EffectPrefab
    {
        public GameObject prefab;
        [Min(0.1f)] public float lifetime = 2f;
        public Vector3 localPositionOffset;
        public Vector3 localEulerAnglesOffset;
    }


    [Serializable]
    public class ActionEffectBinding
    {
        public EnemyActionType actionType;
        public EffectPrefab effect = new EffectPrefab();
    }

    [Serializable]
    public class ActorEffects
    {
        [Header("攻擊特效")]
        public EffectPrefab attackEffect = new EffectPrefab();
        [Header("防禦特效")]
        public EffectPrefab defenseEffect = new EffectPrefab();
        [Header("受擊特效")]
        public EffectPrefab hitEffect = new EffectPrefab();

        [Header("敵人行動特效")]
        public List<ActionEffectBinding> actionEffects = new List<ActionEffectBinding>();
    }

    [SerializeField] private ActorSide actorSide = ActorSide.Player;
    [SerializeField] private ActorEffects playerEffects = new ActorEffects();
    [SerializeField] private ActorEffects enemyEffects = new ActorEffects();
    [SerializeField] private Transform effectSpawnPoint;
    [Tooltip("攻擊特效打在目標身上時，離目標中心多遠（公尺，往攻擊者這邊）")]
    [SerializeField, Min(0f)] private float attackEffectGap = 0.5f;

    private CombatActor combatActor;

    private ActorEffects ActiveEffects =>
        actorSide == ActorSide.Player ? playerEffects : enemyEffects;

    private void Awake()
    {
        FindCombatActor();
    }

    private void OnEnable()
    {
        if (combatActor == null)
            FindCombatActor();
        
        if (combatActor != null)
            combatActor.OnDamaged += HandleDamaged;
    }

    private void OnDisable()
    {
        if (combatActor != null)
            combatActor.OnDamaged -= HandleDamaged;
    }

    /// <param name="target">打誰。有指定時特效出現在目標身前，沒有就出現在自己前方（特效設定的位移）</param>
    public void PlayAttackEffect(Transform target = null)
    {
        GameAudio.Play(actorSide == ActorSide.Player ? GameAudio.Sounds.playerAttack : GameAudio.Sounds.enemyAttack);

        if (ActiveEffects == null)
            return;

        EffectPrefab effect = ActiveEffects.attackEffect;
        if (target == null || effect == null || effect.prefab == null)
        {
            SpawnEffect(effect);
            return;
        }

        Vector3 hitPoint = OriginOf(target).position;
        Vector3 towardSelf = Vector3.ProjectOnPlane(EffectOrigin.position - hitPoint, Vector3.up).normalized;
        Quaternion rotation = EffectOrigin.rotation * Quaternion.Euler(effect.localEulerAnglesOffset);
        VfxPool.Play(effect.prefab, hitPoint + towardSelf * attackEffectGap, rotation, Mathf.Max(0.1f, effect.lifetime));
    }

    public void PlayDefenseEffect()
    {
        if (ActiveEffects != null)
            SpawnEffect(ActiveEffects.defenseEffect);
    }

    public void PlayActionEffect(EnemyActionType actionType)
    {
        if (actorSide != ActorSide.Enemy || ActiveEffects == null)
            return;

        if (actionType == EnemyActionType.Attack
            || actionType == EnemyActionType.HeavyAttack
            || actionType == EnemyActionType.Combo)
        {
            GameAudio.Play(GameAudio.Sounds.enemyAttack, actionType == EnemyActionType.HeavyAttack ? 0.85f : 1f);
        }

        List<ActionEffectBinding> bindings = ActiveEffects.actionEffects;
        for (int i = 0; bindings != null && i < bindings.Count; i++)
        {
            ActionEffectBinding binding = bindings[i];
            if (binding != null && binding.actionType == actionType)
            {
                SpawnEffect(binding.effect);
                return;
            }
        }

        if (actionType == EnemyActionType.Attack
            || actionType == EnemyActionType.HeavyAttack
            || actionType == EnemyActionType.Combo)
        {
            SpawnEffect(ActiveEffects.attackEffect);
        }
        else if (actionType == EnemyActionType.Defense)
        {
            SpawnEffect(ActiveEffects.defenseEffect);
        }
    }

    // 技能特效設定寫在技能資產上（SkillDefinition 的「演出」）。
    // 施放和命中分開呼叫：放在敵人身上的特效要等到結算傷害那一格，才會跟對方的受擊動畫同步。

    /// <summary>技能開始施放時：施放聲，以及放在自己身上的特效。</summary>
    public void PlaySkillCastEffect(SkillDefinition skill)
    {
        if (skill == null)
            return;

        GameAudio.Play(skill.castSound != null ? skill.castSound : GameAudio.Sounds.skillCast);

        if (skill.castEffectTarget == SkillEffectTarget.Self)
            SpawnEffect(skill.castEffect);
    }

    /// <summary>技能結算傷害那一格：放在敵人身上的特效。</summary>
    public void PlaySkillImpactEffect(SkillDefinition skill, Transform enemyTarget)
    {
        if (skill == null || skill.castEffectTarget != SkillEffectTarget.Enemy || enemyTarget == null)
            return;

        SpawnEffect(skill.castEffect, OriginOf(enemyTarget));
    }

    private static Transform OriginOf(Transform target)
    {
        EffectVFX targetVfx = target.GetComponentInParent<EffectVFX>();
        return targetVfx != null ? targetVfx.EffectOrigin : target;
    }

    private Transform EffectOrigin => effectSpawnPoint != null ? effectSpawnPoint : transform;

    private void FindCombatActor()
    {
        combatActor = GetComponent<CombatActor>();
        if (combatActor == null)
            combatActor = GetComponentInParent<CombatActor>();
        if (combatActor == null)
            combatActor = GetComponentInChildren<CombatActor>();
    }

    private void HandleDamaged(int damage)
    {
        if (ActiveEffects != null)
            SpawnEffect(ActiveEffects.hitEffect);
    }

    private void SpawnEffect(EffectPrefab effect, Transform originOverride = null)
    {
        if (effect == null || effect.prefab == null)
            return;

        Transform origin = originOverride != null ? originOverride : EffectOrigin;
        Vector3 position = origin.TransformPoint(effect.localPositionOffset);
        Quaternion rotation = origin.rotation * Quaternion.Euler(effect.localEulerAnglesOffset);
        VfxPool.Play(effect.prefab, position, rotation, Mathf.Max(0.1f, effect.lifetime));
    }
}
