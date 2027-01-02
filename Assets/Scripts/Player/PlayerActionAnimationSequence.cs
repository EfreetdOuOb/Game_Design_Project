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

    // 一筆最多 9 個動作：前 3 下原速，之後逐漸加快到 2 倍，連擊音一下比一下高
    private const int NormalSpeedActions = 3;
    private const float SpeedStep = 0.25f;
    private const float MaxSpeed = 2f;
    private const float PitchStep = 0.06f;
    private bool speedChanged;
    private const float StyleStepDelay = 0.25f;

    private void SetComboSpeed(int actionIndex)
    {
        Time.timeScale = Mathf.Min(MaxSpeed, 1f + SpeedStep * Mathf.Max(0, actionIndex - NormalSpeedActions + 1));
        CombatActorAudio.ComboPitch = 1f + PitchStep * actionIndex;
        speedChanged = true;
    }

    /// <summary>出招中途被關掉時也要呼叫，速度才不會停在加快的狀態</summary>
    public void ResetSpeed()
    {
        if (!speedChanged)
            return;

        speedChanged = false;
        Time.timeScale = 1f;
        CombatActorAudio.ComboPitch = 1f;
    }

    private void OnDisable()
    {
        ResetSpeed();
    }

    public IEnumerator Play(GestureResult result, GestureActionDispatcher actionDispatcher)
    {
        if (result == null || playerAnimator == null)
            yield break;

        IsPlaying = true;
        GestureCombatActionHandler combat = playerAnimator.combatActionHandler;
        combat?.BeginStroke(result);
        int actionIndex = 0;
        crackTarget = null;

        for (int i = 0; i < result.pointSnapshots.Count; i++)
        {
            GesturePointSnapshot snapshot = result.pointSnapshots[i];
            if (snapshot == null)
                continue;

            int order = i + 1;
            combat?.BeginStrokePoint(result, order);

            // ---- 流派動作：在這一點生效前 ----
            if (combat != null)
            {
                if (snapshot.crossing)
                {
                    SetComboSpeed(actionIndex++);
                    PendingStrike cross = new PendingStrike(this, () => CrossStrike(combat));
                    yield return playerAnimator.PlayAttackFirstStageAndWait(cross.Release);
                    yield return playerAnimator.PlayAttackSecondStageAndWait();
                    yield return cross.Finish();
                }

                if (snapshot.replay)
                {
                    Transform hit = playerAnimator.CurrentTargetTransform;
                    playerAnimator.PlayAttackHitEffect(hit);
                    combat.ResolveReplay();
                    yield return new WaitForSeconds(StyleStepDelay);
                }

                if (StrokeRules.HitsLightOrdinal(result, snapshot, order, combat.Light))
                    combat.ResolveLightPoise();

                if (!combat.HasValidTarget())
                {
                    if (!combat.EnsureTarget())
                        break;
                    yield return WaitForNextEnemy();
                }
            }

            if (snapshot.closing)
            {
                combat?.TouchPoint(snapshot.pointId);
                combat?.ResolveLoopShield(result);
                yield return playerAnimator.PlayDefenseFirstStageAndWait();
                yield return playerAnimator.PlayDefenseSecondStageAndWait();
            }

            if (snapshot.finalFunction == PointFunction.Transform)
            {
                if (snapshot.secondCenter)
                    BattleTestSession.RecordStyleAction(SkillArchetype.Shift);
                combat?.NotifyStrokeCenter();
                continue;
            }

            if (snapshot.finalFunction == PointFunction.None)
                continue;

            SetComboSpeed(actionIndex++);
            combat?.ApplyPointBonus(result, order);
            if (snapshot.ringHit && combat != null)
            {
                crackTarget = combat.CurrentTarget;
                BattleTestSession.RecordStyleAction(SkillArchetype.Expose);
            }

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
                // 上盾和防守特效同一格：護盾數字、上盾聲、特效一起出現
                actionDispatcher?.Dispatch(singleResult);
                yield return playerAnimator.PlayDefenseFirstStageAndWait();
                yield return playerAnimator.PlayDefenseSecondStageAndWait();
            }
            else if (snapshot.finalFunction == PointFunction.Skill)
            {
                string skillId = combat != null ? combat.ResolveSkillIdForAnimation(snapshot) : snapshot.resolvedSkillId;
                SkillDefinition skill = CombatCatalog.FindSkill(skillId);
                if (combat != null && StrokeRules.UsesStagedDamage(skill))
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

            // 沒有經過命中那一刻的點（護盾、上毒）：在這裡裂
            FlashCrack();

            // 目標倒下：還有其他敵人就等牠走上來、這一筆繼續；全部倒下才結束。
            // 死亡動畫由 EnemyDead 自己在角色死亡時播放，這裡不用等。
            if (combat == null || combat.HasValidTarget())
                continue;

            if (!combat.EnsureTarget())
                break;

            yield return WaitForNextEnemy();
        }

        ResetSpeed();
        combat?.EndStroke();
        IsPlaying = false;
    }

    // 破綻圈打中的敵人，在扣血那一刻裂開
    private CombatActor crackTarget;

    private void FlashCrack()
    {
        EnemyCrackFlash.Play(crackTarget);
        crackTarget = null;
    }

    // 下一隻走上來站定後停一下
    private IEnumerator WaitForNextEnemy()
    {
        if (BattleFormation.Instance != null)
            yield return BattleFormation.Instance.WaitUntilReady();

        yield return new WaitForSeconds(retargetDelay);
    }

    // 連擊的交叉：跟普攻同一套演出
    private IEnumerator CrossStrike(GestureCombatActionHandler combat)
    {
        Transform target = playerAnimator.CurrentTargetTransform;
        yield return playerAnimator.FlyAttack(target);

        playerAnimator.PlayAttackHitEffect(target);
        combat.ResolveCrossHit();
        yield return HitStop.Run(playerAnimator, target);
    }

    // 普攻：出手聲 + 飛行 → 命中特效 + 扣血 → 命中停頓
    private IEnumerator AttackStrike(GestureResult singleResult, GestureActionDispatcher actionDispatcher)
    {
        Transform target = playerAnimator.CurrentTargetTransform; // 出手那一刻鎖定目標
        yield return playerAnimator.FlyAttack(target);

        playerAnimator.PlayAttackHitEffect(target);
        actionDispatcher?.Dispatch(singleResult);
        FlashCrack();
        yield return HitStop.Run(playerAnimator, target);
    }

    // 技能：施放聲 +（有飛行特效才飛）→ 命中特效 + 結算傷害 → 命中停頓
    private IEnumerator SkillStrike(SkillDefinition skill, GestureCombatActionHandler combat, System.Action applyDamage)
    {
        Transform target = playerAnimator.CurrentTargetTransform;

        // 逐步跑而不是 yield return 整段：沒有飛行特效時，施放聲和命中在同一格（yield return 子流程至少會晚一格）
        IEnumerator fly = playerAnimator.FlySkill(skill, target);
        while (fly != null && fly.MoveNext())
            yield return fly.Current;

        playerAnimator.PlaySkillImpactEffect(skill, target);
        applyDamage();
        FlashCrack();
        yield return HitStop.Run(playerAnimator, target);
    }

    // 單段技能：都在動畫播到出手比例時出手。會打到敵人的走飛行 → 命中；
    // 其餘（回血等）在出手那一刻放施放特效＋聲音並生效，不飛、不停頓
    private IEnumerator PlaySingleStageSkill(
        string skillId,
        SkillDefinition skill,
        GestureResult singleResult,
        GestureActionDispatcher actionDispatcher)
    {
        if (!EffectVFX.SkillHitsEnemy(skill))
        {
            PendingStrike selfCast = new PendingStrike(this, () => SelfCast(skill, singleResult, actionDispatcher));
            yield return playerAnimator.PlaySkillAnimationAndWait(skillId, selfCast.Release);
            yield return selfCast.Finish();
            yield break;
        }

        PendingStrike strike = new PendingStrike(
            this,
            () => SkillStrike(skill, playerAnimator.combatActionHandler, () => actionDispatcher?.Dispatch(singleResult)));
        yield return playerAnimator.PlaySkillAnimationAndWait(skillId, strike.Release);
        yield return strike.Finish();
    }

    // 對自己放的技能：施放特效、施放聲、效果（回血聲、跳字）同一格
    private IEnumerator SelfCast(SkillDefinition skill, GestureResult singleResult, GestureActionDispatcher actionDispatcher)
    {
        playerAnimator.PlaySkillCastEffect(skill);
        actionDispatcher?.Dispatch(singleResult);
        yield break;
    }
}
