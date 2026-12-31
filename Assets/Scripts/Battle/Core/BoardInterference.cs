using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 敵人對盤面的干擾（不占意圖，跟炸彈一樣另外發生）：目前的狀態，和「剛發生、還沒演給玩家看」的清單。
/// 敵人行動完時登記；下一個玩家回合由 <see cref="InterferenceView"/> 演出（跳字、光飛過去），飛到才顯示效果。
/// </summary>
public static class BoardInterference
{
    public sealed class Happening
    {
        public CombatActor source;
        public int pointId;
        /// <summary>敵人頭上跳的短句</summary>
        public string shout;
    }

    private static readonly List<Happening> pending = new List<Happening>();

    public static IReadOnlyList<Happening> Pending => pending;

    /// <summary>光飛到了，這個點的效果可以顯示了</summary>
    public static event Action<int> OnRevealed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        pending.Clear();
        OnRevealed = null;
    }

    /// <summary>這個點上的干擾還在飛，先不要顯示</summary>
    public static bool IsPending(int pointId)
    {
        for (int i = 0; i < pending.Count; i++)
        {
            if (pending[i].pointId == pointId)
                return true;
        }

        return false;
    }

    /// <summary>炸彈要在註冊之前先登記，圖示建立時才知道要先藏起來</summary>
    public static void QueueBomb(CombatActor source, int pointId)
    {
        pending.Add(new Happening { source = source, pointId = pointId, shout = "放置炸彈" });
    }

    public static void Reveal(Happening happening)
    {
        if (pending.Remove(happening))
            OnRevealed?.Invoke(happening.pointId);
    }

    /// <summary>換場、重新開始、陣亡、勝利：全部清掉</summary>
    public static void Clear()
    {
        pending.Clear();
    }
}
