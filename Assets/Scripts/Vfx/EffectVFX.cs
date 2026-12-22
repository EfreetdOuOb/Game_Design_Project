using System;
using System.Collections;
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


    /// <summary>會從出手的人飛向目標的特效（殺戮尖塔式：揮出去 → 飛行 → 命中）</summary>
    [Serializable]
    public class ProjectilePrefab : EffectPrefab
    {
        [Tooltip("飛行時間（秒），距離遠近都一樣；0 = 用預設 0.25 秒")]
        [Min(0f)] public float flightSeconds;
    }

    public const float DefaultFlightSeconds = 0.25f;

    // 角色原點在腳底：飛行物從胸口飛到胸口
    private const float BodyHeight = 1f;
    // 手上發出的刀波停在敵人身前：飛到中心的話，扣血前就整個鑽進身體看不見
    private const float WaveStopShort = 1.3f;

    [Serializable]
    public class ActionEffectBinding
    {
        public EnemyActionType actionType;
        public EffectPrefab effect = new EffectPrefab();
    }

    [Serializable]
    public class ActorEffects
    {
        [Header("攻擊特效（命中時出現在目標身上）")]
        public EffectPrefab attackEffect = new EffectPrefab();
        [Header("攻擊飛行特效（出手後飛向目標；沒填就用共用光球）")]
        public ProjectilePrefab projectileEffect = new ProjectilePrefab();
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

    // ---- 出手 → 飛行 → 命中 ----
    // 出手聲、飛行物在出手那一刻；命中特效（PlayAttackEffect / PlayActionEffect）在飛到、扣血的那一格。

    private static GameObject defaultProjectile;

    /// <summary>沒填飛行特效時用的共用光球（Resources/Vfx/DefaultProjectile）</summary>
    public static GameObject DefaultProjectile
    {
        get
        {
            if (defaultProjectile == null)
                defaultProjectile = Resources.Load<GameObject>("Vfx/DefaultProjectile");
            return defaultProjectile;
        }
    }

    /// <summary>
    /// 普攻／敵人攻擊出手：放出手聲，再讓飛行物飛到目標。飛到才結束，呼叫的人接著放命中特效和扣血。
    /// </summary>
    /// <param name="startPosition">從哪裡飛出去；沒給就從特效出現點（玩家普攻給右手位置）</param>
    public IEnumerator FlyAttack(Transform target, float soundPitch = 1f, Vector3? startPosition = null)
    {
        GameAudio.Play(actorSide == ActorSide.Player ? GameAudio.Sounds.playerAttack : GameAudio.Sounds.enemyAttack, soundPitch);

        ProjectilePrefab projectile = ActiveEffects != null ? ActiveEffects.projectileEffect : null;
        GameObject prefab = projectile != null && projectile.prefab != null ? projectile.prefab : DefaultProjectile;
        yield return Fly(prefab, projectile, target, startPosition);
    }

    /// <summary>技能出手：放施放聲，技能有填飛行特效就飛過去，沒填就直接結束（出手瞬間命中）。</summary>
    public IEnumerator FlySkill(SkillDefinition skill, Transform target)
    {
        if (skill == null)
            yield break;

        GameAudio.Play(skill.castSound != null ? skill.castSound : GameAudio.Sounds.skillCast);

        if (skill.flightEffect != null && skill.flightEffect.prefab != null)
            yield return Fly(skill.flightEffect.prefab, skill.flightEffect, target);
    }

    private IEnumerator Fly(GameObject prefab, ProjectilePrefab settings, Transform target, Vector3? startPosition = null)
    {
        if (prefab == null || target == null)
            yield break;

        float seconds = settings != null && settings.flightSeconds > 0f ? settings.flightSeconds : DefaultFlightSeconds;
        Transform end = OriginOf(target);
        Vector3 start = startPosition
            ?? (settings != null ? EffectOrigin.TransformPoint(settings.localPositionOffset) : EffectOrigin.position)
                + Vector3.up * BodyHeight;
        // 從手上發出的刀波保持手的高度水平飛
        Vector3 endPosition = end.position + Vector3.up * BodyHeight;
        Vector3 stopShort = Vector3.zero;
        if (startPosition.HasValue)
        {
            endPosition.y = start.y;
            stopShort = Vector3.ProjectOnPlane(endPosition - start, Vector3.up).normalized * WaveStopShort;
            endPosition -= stopShort;
        }

        Vector3 direction = endPosition - start;
        Quaternion rotation = direction.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(direction) : EffectOrigin.rotation;
        PooledVfx vfx = VfxPool.Play(prefab, start, rotation, seconds + 1f);

        float elapsed = 0f;
        while (elapsed < seconds)
        {
            elapsed += Time.deltaTime;

            // 出手時鎖定的是「打誰」；目標自己動了（或被銷毀）就飛向最後的位置
            if (end != null)
            {
                endPosition = end.position + Vector3.up * BodyHeight;
                if (startPosition.HasValue)
                {
                    endPosition.y = start.y;
                    endPosition -= stopShort;
                }
            }

            if (vfx != null)
                vfx.transform.position = Vector3.Lerp(start, endPosition, Mathf.Clamp01(elapsed / seconds));

            yield return null;
        }

        if (vfx != null)
            vfx.Release();
    }

    /// <summary>命中特效：飛到的那一格，出現在目標身前。</summary>
    /// <param name="target">打誰。有指定時特效出現在目標身前，沒有就出現在自己前方（特效設定的位移）</param>
    public void PlayAttackEffect(Transform target = null)
    {
        if (ActiveEffects == null)
            return;

        SpawnAtTarget(ActiveEffects.attackEffect, target);
    }

    private void SpawnAtTarget(EffectPrefab effect, Transform target)
    {
        if (target == null || effect == null || effect.prefab == null)
        {
            SpawnEffect(effect);
            return;
        }

        Vector3 hitPoint = OriginOf(target).position + AuthoredHeight(effect.prefab);
        Vector3 towardSelf = Vector3.ProjectOnPlane(EffectOrigin.position - hitPoint, Vector3.up).normalized;
        Quaternion rotation = EffectOrigin.rotation * Quaternion.Euler(effect.localEulerAnglesOffset);
        VfxPool.Play(effect.prefab, hitPoint + towardSelf * attackEffectGap, rotation, Mathf.Max(0.1f, effect.lifetime));
    }

    public void PlayDefenseEffect()
    {
        if (ActiveEffects != null)
            SpawnEffect(ActiveEffects.defenseEffect);
    }

    /// <param name="target">攻擊類招式打誰；命中特效出現在目標身前</param>
    public void PlayActionEffect(EnemyActionType actionType, Transform target = null)
    {
        if (actorSide != ActorSide.Enemy || ActiveEffects == null)
            return;

        bool isAttack = actionType == EnemyActionType.Attack
            || actionType == EnemyActionType.HeavyAttack
            || actionType == EnemyActionType.Combo;

        List<ActionEffectBinding> bindings = ActiveEffects.actionEffects;
        for (int i = 0; bindings != null && i < bindings.Count; i++)
        {
            ActionEffectBinding binding = bindings[i];
            if (binding != null && binding.actionType == actionType)
            {
                if (isAttack)
                    SpawnAtTarget(binding.effect, target);
                else
                    SpawnEffect(binding.effect);
                return;
            }
        }

        if (isAttack)
        {
            SpawnAtTarget(ActiveEffects.attackEffect, target);
        }
        else if (actionType == EnemyActionType.Defense)
        {
            SpawnEffect(ActiveEffects.defenseEffect);
        }
    }

    // 技能特效設定寫在技能資產上（SkillDefinition 的「演出」）。
    // 施放和命中分開呼叫：放在敵人身上的特效要等到結算傷害那一格，才會跟對方的受擊動畫同步。

    /// <summary>
    /// 放在自己身上的特效；不打敵人的技能也在這裡放施放聲。
    /// 會打到敵人的技能在動畫開始時呼叫，施放聲等到出手那一刻才放（<see cref="FlySkill"/>）；
    /// 不打敵人的技能在出手那一刻呼叫，和效果（回血聲、跳字）同一格。
    /// </summary>
    public void PlaySkillCastEffect(SkillDefinition skill)
    {
        if (skill == null)
            return;

        if (!SkillHitsEnemy(skill))
            GameAudio.Play(skill.castSound != null ? skill.castSound : GameAudio.Sounds.skillCast);

        // 不打敵人的技能（回血等）特效一律放在自己身上，不管資產上填的是誰
        if (skill.castEffectTarget == SkillEffectTarget.Self || !SkillHitsEnemy(skill))
            SpawnEffect(skill.castEffect);
    }

    /// <summary>技能結算傷害那一格：放在敵人身上的特效。</summary>
    public void PlaySkillImpactEffect(SkillDefinition skill, Transform enemyTarget)
    {
        if (skill == null || skill.castEffectTarget != SkillEffectTarget.Enemy || enemyTarget == null)
            return;

        SpawnEffect(skill.castEffect, OriginOf(enemyTarget));
    }

    /// <summary>會打到敵人的技能走「出手 → 飛行 → 命中」；其餘（回血等）在出手那一刻對自己生效。見 <see cref="SkillDefinition.HitsEnemy"/>。</summary>
    public static bool SkillHitsEnemy(SkillDefinition skill)
    {
        return skill != null && skill.HitsEnemy;
    }

    // 特效素材自己擺的離地高度（打擊類在身體高度、法陣類貼地）；播放時位置會被覆蓋，所以要加回來
    private static Vector3 AuthoredHeight(GameObject prefab) => Vector3.up * prefab.transform.localPosition.y;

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
        Vector3 position = origin.TransformPoint(effect.localPositionOffset) + AuthoredHeight(effect.prefab);
        Quaternion rotation = origin.rotation * Quaternion.Euler(effect.localEulerAnglesOffset);
        VfxPool.Play(effect.prefab, position, rotation, Mathf.Max(0.1f, effect.lifetime));
    }
}
