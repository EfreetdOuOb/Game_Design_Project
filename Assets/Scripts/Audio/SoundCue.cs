using UnityEngine;

/// <summary>
/// 一個音效：可以放好幾個檔案隨機挑一個，連續播放比較不單調。
/// 音量、音高、隨機音高的幅度都在這裡調，所有用到它的地方一起生效。
/// </summary>
[CreateAssetMenu(menuName = "GestureCombat/Audio/Sound Cue", fileName = "SFX_")]
public class SoundCue : ScriptableObject
{
    [Tooltip("放多個會隨機挑一個")]
    public AudioClip[] clips = new AudioClip[0];

    [Range(0f, 1f)] public float volume = 1f;
    [Range(0.25f, 3f)] public float pitch = 1f;

    [Tooltip("每次播放時音高隨機上下多少（0.05 = ±5%），聽起來比較自然")]
    [Range(0f, 0.5f)] public float pitchVariation = 0.04f;

    [Tooltip("同一個音效最短間隔幾秒。一次很多下同時發生時，才不會疊成爆音")]
    [Min(0f)] public float minInterval = 0.04f;

    [System.NonSerialized] private int lastIndex = -1;

    public bool HasClip => clips != null && System.Array.Exists(clips, clip => clip != null);

    /// <summary>隨機挑一個，盡量不要連續兩次一樣</summary>
    public AudioClip PickClip()
    {
        if (clips == null || clips.Length == 0)
            return null;

        int index = Random.Range(0, clips.Length);
        if (clips.Length > 1 && index == lastIndex)
            index = (index + 1) % clips.Length;

        lastIndex = index;
        return clips[index];
    }

    public float RandomPitch()
    {
        return pitch * (1f + Random.Range(-pitchVariation, pitchVariation));
    }
}
