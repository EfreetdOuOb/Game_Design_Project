using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static TutorialSpotlight;

/// <summary>
/// 四種干擾（炸彈、封點、移光、牆）出現在盤面上時用高亮說明：只亮被影響的點和那隻怪，點一下繼續。
/// 一回合最多跳一種，沒輪到的下次遇到再說。同一場戰鬥同一種只說一次；
/// 勾了「不再提示」才記到 PlayerPrefs，以後都不跳，開始教學時清掉重來。
/// 由 <see cref="InterferenceView"/> 在輪到玩家、光都飛到之後呼叫。
/// </summary>
public static class InterferenceHint
{
    private const string KeyPrefix = "FirstHint.";

    // 一次有好幾種時，照這個順序挑
    private static readonly BoardInterference.Kind[] Order =
    {
        BoardInterference.Kind.Seal, BoardInterference.Kind.Wall,
        BoardInterference.Kind.LightMove, BoardInterference.Kind.Bomb
    };

    private static TutorialSpotlight spotlight;
    /// <summary>干擾說明正在畫面上</summary>
    public static bool IsShowing => spotlight != null;
    private static readonly HashSet<BoardInterference.Kind> shownThisBattle = new HashSet<BoardInterference.Kind>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        spotlight = null;
        shownThisBattle.Clear();
    }

    /// <summary>開戰時呼叫：沒勾「不再提示」的，這一場可以再說一次</summary>
    public static void BeginBattle() => shownThisBattle.Clear();

    /// <summary>玩家選了看教學：四種說明全部重新提示</summary>
    public static void ForgetAll()
    {
        foreach (BoardInterference.Kind kind in Order)
            PlayerPrefs.DeleteKey(KeyPrefix + kind);

        PlayerPrefs.Save();
        shownThisBattle.Clear();
    }

    public static void TryShow(ui_thread board, InterferenceView view)
    {
        if (spotlight != null || TutorialDirector.IsRunning)
            return;

        foreach (BoardInterference.Kind kind in Order)
        {
            if (shownThisBattle.Contains(kind) || PlayerPrefs.GetInt(KeyPrefix + kind, 0) == 1)
                continue;

            List<Target> lit = Targets(kind, board, view);
            if (lit.Count == 0)
                continue;

            spotlight = TutorialSpotlight.Create();
            spotlight.Show(lit, Text(kind), Side.Below, Close, nearFirst: true);
            spotlight.ShowCheckbox("不再提示", never =>
            {
                PlayerPrefs.SetInt(KeyPrefix + kind, never ? 1 : 0);
                PlayerPrefs.Save();
            });
            shownThisBattle.Add(kind);
            return;
        }
    }

    /// <summary>收掉（點了繼續、換場、重新開始）</summary>
    public static void Close()
    {
        if (spotlight == null)
            return;

        spotlight.Hide();
        Object.Destroy(spotlight.gameObject);
        spotlight = null;
    }

    private static string Text(BoardInterference.Kind kind)
    {
        switch (kind)
        {
            case BoardInterference.Kind.Seal:
                return $"此點遭到{Key("封印")}，\n本回合無法連接。";
            case BoardInterference.Kind.Wall:
                return $"敵人築起{Key("牆")}，\n本回合連線無法穿越。";
            case BoardInterference.Kind.LightMove:
                return $"過中心後，{Key("光點")}移至\n虛線圈位置。";
            default:
                int delay = BattleBombManager.Instance != null ? BattleBombManager.Instance.DelayOnTouch : 2;
                return $"{Key("炸彈")}倒數歸零時爆炸。\n連接此點可延後 {delay} 回合。";
        }
    }

    // 第一個目標是被影響的點，小字框靠著它擺
    private static List<Target> Targets(BoardInterference.Kind kind, ui_thread board, InterferenceView view)
    {
        var lit = new List<Target>();
        var sources = new List<CombatActor>();
        switch (kind)
        {
            case BoardInterference.Kind.Seal:
                AddPoint(lit, board, BoardInterference.SealedPointId, 18f);
                sources.Add(BoardInterference.SealSource);
                break;

            case BoardInterference.Kind.Wall:
                lit.AddRange(view.WallAnchors().Select(anchor => Target.Circle(anchor, 8f)));
                sources.Add(BoardInterference.WallSource);
                break;

            case BoardInterference.Kind.LightMove:
                LightPoint light = board.Light;
                if (!BoardInterference.LightMoves || light == null || light.MovedPointId <= 0)
                    break;

                AddPoint(lit, board, light.PointId, 36f);
                AddPoint(lit, board, light.MovedPointId, 36f);
                sources.Add(BoardInterference.LightSource);
                break;

            default:
                BattleBombManager bombs = BattleBombManager.Instance;
                if (bombs == null)
                    break;

                // 只說明敵人放的；玩家自己的埋雷不算干擾
                foreach (int pointId in bombs.ActiveBombPointIds)
                {
                    CombatActor owner = bombs.OwnerOf(pointId);
                    if (owner == null)
                        continue;

                    AddPoint(lit, board, pointId, 44f);
                    sources.Add(owner);
                }
                break;
        }

        if (lit.Count == 0)
            return lit;

        foreach (CombatActor source in sources.Distinct())
        {
            if (CombatTargetQuery.IsAlive(source))
                lit.Add(Target.World(source.transform, 8f));
        }

        return lit;
    }

    private static void AddPoint(List<Target> lit, ui_thread board, int pointId, float padding)
    {
        RectTransform point = pointId > 0 ? board.pointRegistry.GetPointTransformById(pointId) : null;
        if (point != null)
            lit.Add(Target.Circle(point, padding));
    }
}
