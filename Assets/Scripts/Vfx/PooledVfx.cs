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
