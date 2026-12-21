using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// 一次「出手 → 飛行 → 命中」的流程。動畫播到出手比例時呼叫 <see cref="Release"/>，
/// 流程在背景跑（飛行、扣血、命中停頓）；動畫播完後 <see cref="Finish"/> 會等流程跑完，
/// 前一下沒扣完血，下一下就不會開始。
/// </summary>
public sealed class PendingStrike
{
    private readonly MonoBehaviour host;
    private readonly Func<IEnumerator> flow;
    private bool started;

    public bool IsDone { get; private set; }

    /// <summary>流程是否真的打中了（敵人用來數「打完幾下」）</summary>
    public bool Hit;

    public PendingStrike(MonoBehaviour host, Func<IEnumerator> flow)
    {
        this.host = host;
        this.flow = flow;
    }

    /// <summary>出手。重複呼叫只會出手一次。</summary>
    public void Release()
    {
        if (started)
            return;

        started = true;
        host.StartCoroutine(Run());
    }

    /// <summary>動畫播完後呼叫：還沒出手就現在出手，然後等到命中結束。</summary>
    public IEnumerator Finish()
    {
        Release();
        while (!IsDone)
            yield return null;
    }

    private IEnumerator Run()
    {
        try
        {
            yield return flow();
        }
        finally
        {
            IsDone = true;
        }
    }
}

/// <summary>
/// 讀剛播下去的動畫狀態長度。命中停頓期間 Animator.speed 是 0，這時 state.length 會是無限大，
/// 直接拿去 WaitForSeconds 會永遠卡住，所以等停頓結束、動畫開始跑了再讀。
/// </summary>
public static class AnimatorTiming
{
    /// <summary>呼叫前要先 Play 並等過一個 frame。讀不到就回傳 fallback。</summary>
    public static IEnumerator ReadLength(Animator animator, string stateName, float fallback, System.Action<float> onLength)
    {
        int runningFrames = 0;
        for (int i = 0; i < 60; i++)
        {
            if (animator == null)
                break;

            if (animator.speed > 0f)
            {
                AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
                if (state.IsName(stateName) && state.length > 0f && !float.IsInfinity(state.length))
                {
                    onLength(state.length);
                    yield break;
                }

                // 跑起來之後給兩個 frame 讓狀態切過去；還是不對就用備用值
                if (++runningFrames > 2)
                    break;
            }

            yield return null;
        }

        onLength(fallback);
    }
}

/// <summary>命中停頓：只凍結雙方的 Animator 一下，不動 Time.timeScale（跳字、介面、其他敵人照常）。</summary>
public static class HitStop
{
    public const float Seconds = 0.06f;

    public static IEnumerator Run(Component attacker, Component victim)
    {
        Animator a = AnimatorOf(attacker);
        Animator b = AnimatorOf(victim);
        if (a == null && b == null)
            yield break;

        float speedA = a != null ? a.speed : 1f;
        float speedB = b != null && b != a ? b.speed : 1f;
        if (a != null) a.speed = 0f;
        if (b != null && b != a) b.speed = 0f;

        try
        {
            yield return new WaitForSeconds(Seconds);
        }
        finally
        {
            if (a != null) a.speed = speedA;
            if (b != null && b != a) b.speed = speedB;
        }
    }

    private static Animator AnimatorOf(Component c)
    {
        if (c == null)
            return null;

        Animator animator = c.GetComponentInChildren<Animator>();
        return animator != null ? animator : c.GetComponentInParent<Animator>();
    }
}
