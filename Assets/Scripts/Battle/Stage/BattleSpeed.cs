using System;
using UnityEngine;

/// <summary>
/// 出招速度。整個專案只有這裡改 <see cref="Time.timeScale"/>。
/// 只有演出招的期間（<see cref="BattleStageDirector"/> 收起法陣到放回法陣）才加速，其餘時間一律原速。
/// 玩家的 1 倍／2 倍選擇存在 PlayerPrefs，預設 2 倍。
/// </summary>
public static class BattleSpeed
{
    private const string FastKey = "BattleSpeedFast";
    private const float FastSpeed = 2f;
    private const float MaxSpeed = 2.5f;
    // 一筆的前 3 下是 2 倍，之後每下加快，第 7 下起 2.5 倍
    private const int SteadyActions = 3;
    private const float ComboStep = 0.125f;

    private static bool playing;
    private static bool tutorialHold;
    private static bool cinematicHold;
    private static int comboIndex;

    /// <summary>是否演出中、是否鎖原速、玩家的選擇，任一項改變時通知</summary>
    public static event Action Changed;

    public static bool IsFast
    {
        get => PlayerPrefs.GetInt(FastKey, 1) == 1;
        set
        {
            PlayerPrefs.SetInt(FastKey, value ? 1 : 0);
            PlayerPrefs.Save();
            Apply();
        }
    }

    /// <summary>現在按開關有作用：正在演出招，而且這一段沒有鎖原速</summary>
    public static bool Adjustable => playing && !tutorialHold && !cinematicHold;

    public static void SetPlaying(bool value)
    {
        playing = value;
        if (!value)
        {
            comboIndex = 0;
            cinematicHold = false;   // 演出被打斷時協程不會走到收尾
        }

        Apply();
    }

    /// <summary>一筆裡的第幾下（從 0 起算），連很多下時加快</summary>
    public static void SetCombo(int actionIndex)
    {
        comboIndex = actionIndex;
        Apply();
    }

    /// <summary>教學的第一筆維持原速</summary>
    public static void HoldForTutorial(bool hold)
    {
        tutorialHold = hold;
        Apply();
    }

    /// <summary>王的演出維持原速，字才讀得完</summary>
    public static void HoldForCinematic(bool hold)
    {
        cinematicHold = hold;
        Apply();
    }

    private static void Apply()
    {
        float speed = 1f;
        if (Adjustable && IsFast)
            speed = Mathf.Min(MaxSpeed, FastSpeed + ComboStep * Mathf.Max(0, comboIndex - SteadyActions + 1));

        Time.timeScale = speed;
        Changed?.Invoke();
    }
}
