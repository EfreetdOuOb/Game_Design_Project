using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

/// <summary>
/// <see cref="GameAudio"/> 背後實際發聲的物件：一組音效喇叭輪流使用，加上兩支交叉淡入淡出的音樂喇叭。
/// 由 GameAudio 自動建立，不要自己放進場景。
/// </summary>
[AddComponentMenu("")]
public class GameAudioHost : MonoBehaviour
{
    private const int SfxVoices = 24;

    private readonly List<AudioSource> voices = new List<AudioSource>();
    private readonly Dictionary<SoundCue, float> lastPlayed = new Dictionary<SoundCue, float>();
    private readonly AudioSource[] music = new AudioSource[2];
    private int activeMusic;
    private int nextVoice;
    private SoundCue currentMusic;

    public static GameAudioHost Create()
    {
        GameObject go = new GameObject("[GameAudio]");
        DontDestroyOnLoad(go);
        GameAudioHost host = go.AddComponent<GameAudioHost>();
        go.AddComponent<GameAudioDirector>();
        return host;
    }

    private void Awake()
    {
        for (int i = 0; i < SfxVoices; i++)
            voices.Add(AddSource(false));

        for (int i = 0; i < music.Length; i++)
            music[i] = AddSource(true);
    }

    public void PlaySfx(SoundCue cue, float pitchScale)
    {
        float now = Time.unscaledTime;
        if (lastPlayed.TryGetValue(cue, out float last) && now - last < cue.minInterval)
            return;

        AudioClip clip = cue.PickClip();
        if (clip == null)
            return;

        lastPlayed[cue] = now;
        AudioSource voice = FreeVoice();
        voice.clip = clip;
        voice.volume = cue.volume * GameAudio.SfxVolume;
        voice.pitch = cue.RandomPitch() * pitchScale;
        voice.Play();
    }

    public void PlayMusic(SoundCue cue, float fadeSeconds)
    {
        if (cue == currentMusic)
            return;

        currentMusic = cue;
        AudioSource from = music[activeMusic];
        from.DOKill();
        if (from.isPlaying)
            from.DOFade(0f, fadeSeconds).SetUpdate(true).OnComplete(from.Stop);

        AudioClip clip = cue != null ? cue.PickClip() : null;
        if (clip == null)
            return;

        activeMusic = 1 - activeMusic;
        AudioSource to = music[activeMusic];
        to.DOKill();
        to.clip = clip;
        to.volume = 0f;
        to.pitch = cue.pitch;
        // 同一首只是換速度（王的第二階段）：從原本播到的地方接下去
        to.time = from.clip == clip && from.isPlaying ? from.time : 0f;
        to.Play();
        to.DOFade(MusicTargetVolume, fadeSeconds).SetUpdate(true);
    }

    public void ApplyMusicVolume()
    {
        AudioSource current = music[activeMusic];
        if (!current.isPlaying)
            return;

        current.DOKill();
        current.volume = MusicTargetVolume;
    }

    private float MusicTargetVolume => currentMusic != null ? currentMusic.volume * GameAudio.MusicVolume : 0f;

    private AudioSource FreeVoice()
    {
        for (int i = 0; i < voices.Count; i++)
        {
            int index = (nextVoice + i) % voices.Count;
            if (!voices[index].isPlaying)
            {
                nextVoice = index + 1;
                return voices[index];
            }
        }

        // 全部都在響：搶最早開始的那一支
        AudioSource oldest = voices[nextVoice % voices.Count];
        nextVoice++;
        return oldest;
    }

    private AudioSource AddSource(bool loop)
    {
        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = loop;
        source.spatialBlend = 0f;
        source.ignoreListenerPause = true;
        return source;
    }
}
