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
                yield return playerAnimator.PlayAttackFirstStageAndWait();
                actionDispatcher?.Dispatch(singleResult);
                yield return playerAnimator.PlayAttackSecondStageAndWait();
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
                        // 每一段結算傷害時都放一次命中特效，跟那一下的扣血同一格
                        bool impactPlayed = false;
                        for (int stageIndex = 0; stageIndex < skill.animationStages.Count; stageIndex++)
                        {
                            SkillDefinition.AnimationStage stage = skill.animationStages[stageIndex];
                            yield return playerAnimator.PlaySkillAnimationStageAndWait(
                                skill,
                                stage,
                                stageIndex == 0,
                                stage.dealDamageAtEnd);
                            impactPlayed |= stage.dealDamageAtEnd;

                            if (stage.dealDamageAtEnd)
                                combat.ApplyStagedSkillAnimationDamage(stagedExecution);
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
                        yield return playerAnimator.PlaySkillAnimationAndWait(skillId);
                        actionDispatcher?.Dispatch(singleResult);
                    }
                }
                else
                {
                    yield return playerAnimator.PlaySkillAnimationAndWait(skillId);
                    actionDispatcher?.Dispatch(singleResult);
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
