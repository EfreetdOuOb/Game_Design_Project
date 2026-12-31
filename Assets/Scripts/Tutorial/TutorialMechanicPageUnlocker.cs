using System;
using UnityEngine;

/// <summary>
/// 手冊「干擾」章節的解鎖：炸彈、封點、移光、牆，各自遇過才看得到內容，沒遇過顯示「???」。
/// 紀錄存在 PlayerPrefs，重開遊戲、開新的一局都還在。
/// </summary>
public class TutorialMechanicPageUnlocker : MonoBehaviour
{
    [Serializable]
    public class Entry
    {
        public BoardInterference.Kind kind;
        [Tooltip("遇過之後顯示的內容")]
        public GameObject known;
        [Tooltip("還沒遇過時顯示的「???」")]
        public GameObject unknown;
    }

    private const string KeyPrefix = "TutorialPageUnlocked.TutorialReplayPanel.";

    [Header("教學書")]
    [SerializeField] private TutorialReplayPanel _tutorialPanel;
    [SerializeField] private Entry[] _entries;

    private BattleBombManager _subscribedBombManager;

    private void OnEnable()
    {
        BoardInterference.OnShown += Unlock;
        TrySubscribeToBombManager();
    }

    private void Start()
    {
        Refresh();
        TrySubscribeToBombManager();
    }

    private void OnDisable()
    {
        BoardInterference.OnShown -= Unlock;

        if (_subscribedBombManager != null)
            _subscribedBombManager.OnBombRegistered -= HandleBombRegistered;

        _subscribedBombManager = null;
    }

    public void Unlock(BoardInterference.Kind kind)
    {
        if (PlayerPrefs.GetInt(Key(kind), 0) == 1)
            return;

        PlayerPrefs.SetInt(Key(kind), 1);
        PlayerPrefs.Save();
        Refresh();
        if (_tutorialPanel != null)
            _tutorialPanel.MarkUnread();
    }

    private void Refresh()
    {
        foreach (Entry entry in _entries)
        {
            bool unlocked = PlayerPrefs.GetInt(Key(entry.kind), 0) == 1;
            entry.known.SetActive(unlocked);
            entry.unknown.SetActive(!unlocked);
        }
    }

    // 炸彈的鍵沿用舊版的 ".bomb"，之前解鎖過的不用重來
    private static string Key(BoardInterference.Kind kind) => KeyPrefix + kind.ToString().ToLowerInvariant();

    private void TrySubscribeToBombManager()
    {
        if (_subscribedBombManager != null || BattleBombManager.Instance == null)
            return;

        _subscribedBombManager = BattleBombManager.Instance;
        _subscribedBombManager.OnBombRegistered += HandleBombRegistered;
    }

    private void HandleBombRegistered(int pointId, int remainingTurns) => Unlock(BoardInterference.Kind.Bomb);
}
