using System.Collections;
using UnityEngine;

public class PlayerActionAnimationSequence : MonoBehaviour
{
    [SerializeField] private PlayerAnimator playerAnimator;
    [Tooltip("前面的敵人倒下、下一隻走上來站定後，再停頓多久才繼續打（秒）")]
    [SerializeField, Min(0f)] private float retargetDelay = 0.35f;

    private void Awake()
    {
        if (playerAnimator == null)
            playerAnimator = GetComponent<PlayerAnimator>();

        if (playerAnimator == null)
            playerAnimator = GetComponentInChildren<PlayerAnimator>();

    }

    public bool IsPlaying { get; private set; }

    public IEnumerator Play(GestureResult result, GestureActionDispatcher actionDispatcher)
    {
        if (result == null || playerAnimator == null)
            yield break;

        IsPlaying = true;
        GestureCombatActionHandler combat = playerAnimator.combatActionHandler;
        combat?.BeginStroke();

        for (int i = 0; i < result.pointSnapshots.Count; i++)
        {
            GesturePointSnapshot snapshot = result.pointSnapshots[i];
            if (snapshot == null)
                continue;

            if (snapshot.finalFunction == PointFunction.Transform)
            {
                combat?.NotifyStrokeCenter();
                continue;
            }

            if (snapshot.finalFunction == PointFunction.None)
                continue;

            GestureResult singleResult = new GestureResult
            {
                resolvedFunction = snapshot.finalFunction,
                pointIds = new System.Collections.Generic.List<int> { snapshot.pointId },
                pointSnapshots = new System.Collections.Generic.List<GesturePointSnapshot> { snapshot }
            };

            if (snapshot.finalFunction == PointFunction.Attack)
            {
                // 揮到出手比例就出手：飛行 → 命中 → 扣血在背景跑，動畫照常播完
                PendingStrike strike = new PendingStrike(this, () => AttackStrike(singleResult, actionDispatcher));
                yield return playerAnimator.PlayAttackFirstStageAndWait(strike.Release);
                yield return playerAnimator.PlayAttackSecondStageAndWait();
                // 前一下飛到、扣完血，下一下才開始
                yield return strike.Finish();
            }
            else if (snapshot.finalFunction == PointFunction.Defense)
            {
                yield return playerAnimator.PlayDefenseFirstStageAndWait();
                actionDispatcher?.Dispatch(singleResult);
                yield return playerAnimator.PlayDefenseSecondStageAndWait();
            }
            else if (snapshot.finalFunction == PointFunction.Skill)
            {
                string skillId = combat != null ? combat.ResolveSkillIdForAnimation(snapshot) : snapshot.resolvedSkillId;
                SkillDefinition skill = CombatCatalog.FindSkill(skillId);
                if (combat != null && skill is DamageSkillDefinition && HasConfiguredAnimationStages(skill))
                {
                    GestureCombatActionHandler.StagedSkillAnimationExecution stagedExecution =
                        combat.BeginStagedSkillAnimation(skillId, singleResult);

                    if (stagedExecution != null)
                    {
                        // 每一段標了「結束時造成傷害」的，在那一段播到出手比例時出手（飛行 → 命中 → 扣血）
                        bool impactPlayed = false;
                        for (int stageIndex = 0; stageIndex < skill.animationStages.Count; stageIndex++)
                        {
                            SkillDefinition.AnimationStage stage = skill.animationStages[stageIndex];
                            PendingStrike strike = stage.dealDamageAtEnd
                                ? new PendingStrike(this, () => SkillStrike(skill, combat, () => combat.ApplyStagedSkillAnimationDamage(stagedExecution)))
                                : null;

                            yield return playerAnimator.PlaySkillAnimationStageAndWait(
                                skill,
                                stage,
                                stageIndex == 0,
                                strike != null ? (System.Action)strike.Release : null);
                            impactPlayed |= stage.dealDamageAtEnd;

                            if (strike != null)
                                yield return strike.Finish();
                        }

                        // 沒有任何一段標「播完扣血」時，傷害在收尾一起結算
                        if (!impactPlayed)
                            playerAnimator.PlaySkillImpactEffect(skill);

                        combat.CompleteStagedSkillAnimation(stagedExecution, singleResult);
                        actionDispatcher?.DispatchExcept(singleResult, combat);
                        playerAnimator.FinishSkillAnimation();
                    }
                    else
                    {
                        yield return PlaySingleStageSkill(skillId, skill, singleResult, actionDispatcher);
                    }
                }
                else
                {
                    yield return PlaySingleStageSkill(skillId, skill, singleResult, actionDispatcher);
                }
            }

            // 目標倒下：還有其他敵人就等牠走上來、這一筆繼續；全部倒下才結束。
            // 死亡動畫由 EnemyDead 自己在角色死亡時播放，這裡不用等。
            if (combat == null || combat.HasValidTarget())
                continue;

            if (!combat.EnsureTarget())
                break;

            if (BattleFormation.Instance != null)
                yield return BattleFormation.Instance.WaitUntilReady();

            yield return new WaitForSeconds(retargetDelay);
        }

        combat?.EndStroke();
        IsPlaying = false;
    }

    // 普攻：出手聲 + 飛行 → 命中特效 + 扣血 → 命中停頓
    private IEnumerator AttackStrike(GestureResult singleResult, GestureActionDispatcher actionDispatcher)
    {
        Transform target = playerAnimator.CurrentTargetTransform; // 出手那一刻鎖定目標
        yield return playerAnimator.FlyAttack(target);

        playerAnimator.PlayAttackHitEffect(target);
        actionDispatcher?.Dispatch(singleResult);
        yield return HitStop.Run(playerAnimator, target);
    }

    // 技能：施放聲 +（有飛行特效才飛）→ 命中特效 + 結算傷害 → 命中停頓
    private IEnumerator SkillStrike(SkillDefinition skill, GestureCombatActionHandler combat, System.Action applyDamage)
    {
        Transform target = playerAnimator.CurrentTargetTransform;
        yield return playerAnimator.FlySkill(skill, target);

        playerAnimator.PlaySkillImpactEffect(skill, target);
        applyDamage();
        yield return HitStop.Run(playerAnimator, target);
    }

    // 單段技能：會打到敵人的在動畫播到出手比例時出手；其餘（回血、上盾…）照舊播完才結算
    private IEnumerator PlaySingleStageSkill(
        string skillId,
        SkillDefinition skill,
        GestureResult singleResult,
        GestureActionDispatcher actionDispatcher)
    {
        if (!EffectVFX.SkillHitsEnemy(skill))
        {
            yield return playerAnimator.PlaySkillAnimationAndWait(skillId);
            actionDispatcher?.Dispatch(singleResult);
            yield break;
        }

        PendingStrike strike = new PendingStrike(
            this,
            () => SkillStrike(skill, playerAnimator.combatActionHandler, () => actionDispatcher?.Dispatch(singleResult)));
        yield return playerAnimator.PlaySkillAnimationAndWait(skillId, strike.Release);
        yield return strike.Finish();
    }

    private static bool HasConfiguredAnimationStages(SkillDefinition skill)
    {
        if (skill == null || !skill.useMultipleAnimationStages || skill.animationStages == null || skill.animationStages.Count < 2)
            return false;

        for (int i = 0; i < skill.animationStages.Count; i++)
        {
            if (skill.animationStages[i] == null || string.IsNullOrEmpty(skill.animationStages[i].animationStateName))
                return false;
        }

        return true;
    }
}
