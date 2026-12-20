using UnityEngine;

/// <summary>
/// 全遊戲的聲音入口：播音效、換背景音樂、調音量（會記住）。
/// 不用放進場景，開場會自動建立。預設用哪些聲音看 Resources/SoundBank。
/// </summary>
public static class GameAudio
{
    private const string MusicVolumeKey = "audio.music";
    private const string SfxVolumeKey = "audio.sfx";
    private const float DefaultMusicVolume = 0.6f;
    private const float DefaultSfxVolume = 0.8f;

    private static GameAudioHost host;
    private static SoundBank sounds;
    private static bool quitting;

    /// <summary>音量被調整時通知（設定畫面用）</summary>
    public static event System.Action VolumeChanged;

    /// <summary>預設音效表；找不到資產時給一張空的，什麼都不播但不會出錯</summary>
    public static SoundBank Sounds
    {
        get
        {
            if (sounds == null)
                sounds = Resources.Load<SoundBank>(SoundBank.ResourceName);
            if (sounds == null)
                sounds = ScriptableObject.CreateInstance<SoundBank>();
            return sounds;
        }
    }

    public static float MusicVolume
    {
        get => PlayerPrefs.GetFloat(MusicVolumeKey, DefaultMusicVolume);
        set => SetVolume(MusicVolumeKey, value);
    }

    public static float SfxVolume
    {
        get => PlayerPrefs.GetFloat(SfxVolumeKey, DefaultSfxVolume);
        set => SetVolume(SfxVolumeKey, value);
    }

    /// <param name="pitchScale">再乘上去的音高，例如法陣越後面的點音越高</param>
    public static void Play(SoundCue cue, float pitchScale = 1f)
    {
        if (cue != null && CanPlay)
            Host.PlaySfx(cue, pitchScale);
    }

    /// <summary>換背景音樂，舊的淡出、新的淡入；已經在播同一首就不動</summary>
    public static void PlayMusic(SoundCue cue, float fadeSeconds = 1f)
    {
        if (CanPlay)
            Host.PlayMusic(cue, fadeSeconds);
    }

    public static void StopMusic(float fadeSeconds = 0.5f)
    {
        PlayMusic(null, fadeSeconds);
    }

    // 編輯模式不發聲；關閉遊戲時各面板會一起關掉，這時不要再建立發聲物件
    private static bool CanPlay => Application.isPlaying && !quitting;

    private static void SetVolume(string key, float value)
    {
        PlayerPrefs.SetFloat(key, Mathf.Clamp01(value));
        if (host != null)
            host.ApplyMusicVolume();
        VolumeChanged?.Invoke();
    }

    private static GameAudioHost Host
    {
        get
        {
            if (host == null)
                host = GameAudioHost.Create();
            return host;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        host = null;
        sounds = null;
        quitting = false;
        VolumeChanged = null;
        Application.quitting -= MarkQuitting;
        Application.quitting += MarkQuitting;
    }

    private static void MarkQuitting()
    {
        quitting = true;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        _ = Host;
    }
}
