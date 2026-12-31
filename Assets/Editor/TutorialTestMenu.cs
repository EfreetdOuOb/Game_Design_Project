using UnityEditor;
using UnityEngine;

/// <summary>測試入口：播放中直接開一局教學（不用從標題進）。</summary>
public static class TutorialTestMenu
{
    private const string Path = "Tools/測試/開始教學";

    [MenuItem(Path)]
    private static void Begin() => TutorialDirector.Begin();

    [MenuItem(Path, true)]
    private static bool CanBegin() => Application.isPlaying;
}
