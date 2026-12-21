using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 特效的物件池：每種特效 prefab 各一池，播完收回來重複用，不用每次命中都生成再銷毀。
/// </summary>
public static class VfxPool
{
    private static readonly Dictionary<GameObject, Stack<PooledVfx>> Pools = new Dictionary<GameObject, Stack<PooledVfx>>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetPools()
    {
        Pools.Clear();
    }

    public static PooledVfx Play(GameObject prefab, Vector3 position, Quaternion rotation, float lifetime)
    {
        if (prefab == null)
            return null;

        if (!Pools.TryGetValue(prefab, out Stack<PooledVfx> pool))
            Pools[prefab] = pool = new Stack<PooledVfx>();

        // 換場景時池子裡的物件會被一起銷毀，取到已銷毀的就丟掉
        PooledVfx instance = null;
        while (instance == null && pool.Count > 0)
            instance = pool.Pop();

        if (instance == null)
        {
            instance = Object.Instantiate(prefab).AddComponent<PooledVfx>();
            instance.Initialize(pool);
        }

        instance.Play(position, rotation, lifetime);
        return instance;
    }
}
