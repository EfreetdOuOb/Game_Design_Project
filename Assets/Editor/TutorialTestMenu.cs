using UnityEditor;
using UnityEngine;

/// <summary>測試入口：播放中直接開教學戰一（第 4 段接上標題畫面前用這個試）。</summary>
public static class TutorialTestMenu
{
    private const string Path = "Tools/測試/教學戰一";

    [MenuItem(Path)]
    private static void BeginBattleOne() => TutorialDirector.BeginBattleOne();

    [MenuItem(Path, true)]
    private static bool CanBegin() => Application.isPlaying;
}
