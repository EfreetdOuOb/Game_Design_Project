using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 敵人對盤面的干擾（不占意圖，跟炸彈一樣另外發生）：目前的狀態，和「剛發生、還沒演給玩家看」的清單。
/// 敵人行動完時登記；下一個玩家回合由 <see cref="InterferenceView"/> 演出（跳字、光飛過去），飛到才顯示效果。
/// </summary>
public static class BoardInterference
{
    public enum Kind { Bomb, Seal, LightMove, Wall }

    public sealed class Happening
    {
        public Kind kind;
        public CombatActor source;
        /// <summary>效果出現在哪個點；牆是 -1，移光要等光點抽好才知道</summary>
        public int pointId = -1;
        /// <summary>敵人頭上跳的短句</summary>
        public string shout;
    }

    private static readonly List<Happening> pending = new List<Happening>();
    private static int sealedPointId = -1;
    private static CombatActor sealSource;
    private static int wallSpot = -1;
    private static CombatActor wallSource;
    private static CombatActor lightSource;

    /// <summary>這回合被封住的點；沒有是 -1。封的敵人倒下就解除</summary>
    public static int SealedPointId => sealedPointId > 0 && CombatTargetQuery.IsAlive(sealSource) ? sealedPointId : -1;
    public static CombatActor SealSource => SealedPointId > 0 ? sealSource : null;

    public static bool IsSealed(int pointId) => pointId > 0 && pointId == SealedPointId;

    /// <summary>這回合牆擋在哪個位置（<see cref="GestureBoardRules.WallSpots"/> 的索引）；沒有是 -1。王倒下就解除</summary>
    public static int WallSpot => wallSpot >= 0 && CombatTargetQuery.IsAlive(wallSource) ? wallSpot : -1;
    public static CombatActor WallSource => WallSpot >= 0 ? wallSource : null;

    /// <summary>
    /// 這回合連過中心後光點會移到對面。不看敵人還在不在：一筆打到一半敵人倒下，
    /// 光點不能跳回去，不然跟畫線時的預覽對不起來。
    /// </summary>
    public static bool LightMoves => !ReferenceEquals(lightSource, null);
    public static CombatActor LightSource => lightSource;

    public static IReadOnlyList<Happening> Pending => pending;

    /// <summary>光飛到了，這個點的效果可以顯示了</summary>
    public static event Action<int> OnRevealed;

    /// <summary>某一種干擾演給玩家看到了（手冊解鎖用）</summary>
    public static event Action<Kind> OnShown;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Clear();
        OnRevealed = null;
        OnShown = null;
    }

    /// <summary>封住一個點，持續到下一個玩家回合結束</summary>
    public static void Seal(CombatActor source, int pointId, string shout = "封住一個點！")
    {
        sealedPointId = pointId;
        sealSource = source;
        pending.Add(new Happening { kind = Kind.Seal, source = source, pointId = pointId, shout = shout });
    }

    /// <summary>立一道牆，持續到下一個玩家回合結束</summary>
    public static void RaiseWall(CombatActor source, int spot)
    {
        wallSpot = spot;
        wallSource = source;
        pending.Add(new Happening { kind = Kind.Wall, source = source, shout = "立起一道牆！" });
    }

    /// <summary>下一個玩家回合的光點會移動</summary>
    public static void MoveLight(CombatActor source)
    {
        lightSource = source;
        pending.Add(new Happening { kind = Kind.LightMove, source = source, shout = "光點會移動！" });
    }

    /// <summary>對面的點連不到：這回合不移動，也不演</summary>
    public static void CancelLightMove(Happening happening)
    {
        lightSource = null;
        pending.Remove(happening);
    }

    /// <summary>有沒有淨化清得掉的干擾（封點、牆、移光；炸彈不算）</summary>
    public static bool CanPurify => SealedPointId > 0 || WallSpot >= 0 || LightMoves;

    /// <summary>淨化：清掉封點和牆，移光取消。炸彈不受影響</summary>
    public static void Purify()
    {
        sealedPointId = -1;
        sealSource = null;
        wallSpot = -1;
        wallSource = null;
        lightSource = null;
        pending.RemoveAll(happening => happening.kind != Kind.Bomb);
    }

    /// <summary>玩家回合結束：只持續一回合的干擾解除（炸彈另外倒數）</summary>
    public static void EndPlayerTurn()
    {
        sealedPointId = -1;
        sealSource = null;
        wallSpot = -1;
        wallSource = null;
        lightSource = null;
    }

    /// <summary>這個點上的干擾還在飛，先不要顯示</summary>
    public static bool IsPending(int pointId)
    {
        for (int i = 0; i < pending.Count; i++)
        {
            if (pending[i].pointId == pointId && (pending[i].kind == Kind.Bomb || pending[i].kind == Kind.Seal))
                return true;
        }

        return false;
    }

    /// <summary>牆、移光還在飛，先不要顯示</summary>
    public static bool IsPending(Kind kind)
    {
        for (int i = 0; i < pending.Count; i++)
        {
            if (pending[i].kind == kind)
                return true;
        }

        return false;
    }

    /// <summary>炸彈要在註冊之前先登記，圖示建立時才知道要先藏起來</summary>
    public static void QueueBomb(CombatActor source, int pointId)
    {
        pending.Add(new Happening { kind = Kind.Bomb, source = source, pointId = pointId, shout = "放置炸彈" });
    }

    public static void Reveal(Happening happening)
    {
        if (!pending.Remove(happening))
            return;

        OnRevealed?.Invoke(happening.pointId);
        OnShown?.Invoke(happening.kind);
    }

    /// <summary>換場、重新開始、陣亡、勝利：全部清掉</summary>
    public static void Clear()
    {
        pending.Clear();
        EndPlayerTurn();
    }
}
