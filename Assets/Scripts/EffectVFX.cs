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
    public class SkillEffectBinding
    {
        public List<string> skillIds = new List<string>();
        public SkillEffectTarget target = SkillEffectTarget.Self;
        public EffectPrefab effect = new EffectPrefab();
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
        [Header("技能特效")]
        public List<SkillEffectBinding> skillEffects = new List<SkillEffectBinding>();
        [Header("敵人行動特效")]
        public List<ActionEffectBinding> actionEffects = new List<ActionEffectBinding>();
    }

    [SerializeField] private ActorSide actorSide = ActorSide.Player;
    [SerializeField] private ActorEffects playerEffects = new ActorEffects();
    [SerializeField] private ActorEffects enemyEffects = new ActorEffects();
    [SerializeField] private Transform effectSpawnPoint;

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

    public void PlayAttackEffect()
    {
        if (ActiveEffects != null)
            SpawnEffect(ActiveEffects.attackEffect);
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

    public void PlaySkillEffect(string skillId, Transform enemyTarget = null)
    {
        if (string.IsNullOrEmpty(skillId) || ActiveEffects == null)
            return;

        List<SkillEffectBinding> bindings = ActiveEffects.skillEffects;
        for (int i = 0; bindings != null && i < bindings.Count; i++)
        {
            SkillEffectBinding binding = bindings[i];
            if (binding == null || binding.skillIds == null)
                continue;

            for (int j = 0; j < binding.skillIds.Count; j++)
            {
                if (binding.skillIds[j] == skillId)
                {
                    Transform origin = transform;
                    if (binding.target == SkillEffectTarget.Enemy)
                    {
                        if (enemyTarget == null)
                        {
                            Debug.LogWarning($"[EffectVFX] 技能 {skillId} 設為敵方目標，但沒有有效目標，略過特效。", this);
                            return;
                        }

                        EffectVFX targetVfx = enemyTarget.GetComponent<EffectVFX>();
                        if (targetVfx == null)
                            targetVfx = enemyTarget.GetComponentInParent<EffectVFX>();

                        origin = targetVfx != null ? targetVfx.EffectOrigin : enemyTarget;
                    }
                    else
                    {
                        origin = EffectOrigin;
                    }

                    SpawnEffect(binding.effect, origin);
                    return;
                }
            }
        }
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
        GameObject instance = Instantiate(effect.prefab, position, rotation);

        ParticleSystem[] particleSystems = instance.GetComponentsInChildren<ParticleSystem>(true);
        for (int i = 0; i < particleSystems.Length; i++)
            particleSystems[i].Play(true);

        Destroy(instance, Mathf.Max(0.1f, effect.lifetime));
    }
}
