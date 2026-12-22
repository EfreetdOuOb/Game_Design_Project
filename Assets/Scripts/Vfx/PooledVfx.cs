using System.Collections.Generic;
using UnityEngine;

/// <summary>物件池裡的一個特效實例：播放、計時、時間到自己回池。由 <see cref="VfxPool"/> 建立。</summary>
public class PooledVfx : MonoBehaviour
{
    private ParticleSystem[] particles;
    private Stack<PooledVfx> pool;
    private float remaining;

    public void Initialize(Stack<PooledVfx> ownerPool)
    {
        pool = ownerPool;
        particles = GetComponentsInChildren<ParticleSystem>(true);

        // 素材多半設成循環：回收時間剛好等於或超過一輪時，打擊特效會再噴一次。
        // 一次噴完型（只有 burst）的只播一輪；持續冒粒子的（光球、法陣火花）照樣循環。
        for (int i = 0; i < particles.Length; i++)
        {
            ParticleSystem.EmissionModule emission = particles[i].emission;
            if (emission.burstCount > 0
                && emission.rateOverTime.constantMax <= 0f
                && emission.rateOverDistance.constantMax <= 0f)
            {
                ParticleSystem.MainModule main = particles[i].main;
                main.loop = false;
            }
        }
    }

    public void Play(Vector3 position, Quaternion rotation, float lifetime)
    {
        transform.SetPositionAndRotation(position, rotation);
        remaining = lifetime;
        gameObject.SetActive(true);

        for (int i = 0; i < particles.Length; i++)
        {
            particles[i].Clear(false);
            particles[i].Play(false);
        }
    }

    /// <summary>提早收回池子（飛行特效飛到時用）</summary>
    public void Release()
    {
        if (!gameObject.activeSelf)
            return;

        remaining = 0f;
        gameObject.SetActive(false);
        pool.Push(this);
    }

    private void Update()
    {
        remaining -= Time.deltaTime;
        if (remaining > 0f)
            return;

        gameObject.SetActive(false);
        pool.Push(this);
    }
}
