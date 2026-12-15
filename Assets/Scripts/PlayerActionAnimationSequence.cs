using System.Collections;
using UnityEngine;

public class PlayerActionAnimationSequence : MonoBehaviour
{
    [SerializeField] private PlayerAnimator playerAnimator;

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

            if (snapshot.finalFunction == PointFunction.Attack ||
                snapshot.finalFunction == PointFunction.Defense)
            {
                yield return playerAnimator.PlayActionAnimationAndWait(snapshot);
            }
            else if (snapshot.finalFunction == PointFunction.Skill)
            {
                string skillId = combat != null ? combat.ResolveSkillIdForAnimation(snapshot) : snapshot.resolvedSkillId;
                yield return playerAnimator.PlaySkillAnimationAndWait(skillId);
            }

            actionDispatcher?.Dispatch(singleResult);

            // 目標倒下就結束這一筆。死亡動畫由 EnemyDead 自己在角色死亡時播放，這裡不用等。
            if (combat != null && !combat.HasValidTarget())
                break;
        }

        combat?.EndStroke();
        IsPlaying = false;
    }
}
