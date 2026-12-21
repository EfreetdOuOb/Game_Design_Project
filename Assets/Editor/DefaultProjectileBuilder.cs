using UnityEditor;
using UnityEngine;

/// <summary>
/// 建立「共用飛行光球」prefab（Resources/Vfx/DefaultProjectile）：普攻和敵人攻擊沒填飛行特效時用。
/// 發光球 + 拖尾粒子，材質借用專案裡已有的魔法特效包。已經有了就不會覆蓋。
/// </summary>
public static class DefaultProjectileBuilder
{
    private const string PrefabPath = "Assets/Resources/Vfx/DefaultProjectile.prefab";
    private const string MaterialPath = "Assets/VFX/2/Magic effects pack/VFX 1/Materials/GlowFree1.mat";

    [MenuItem("Tools/建立共用飛行光球")]
    public static void Build()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null)
        {
            Debug.Log("[DefaultProjectileBuilder] 共用飛行光球已經存在，略過：" + PrefabPath);
            return;
        }

        Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material == null)
            Debug.LogWarning("[DefaultProjectileBuilder] 找不到材質 " + MaterialPath + "，光球會用預設材質");

        if (!AssetDatabase.IsValidFolder("Assets/Resources/Vfx"))
            AssetDatabase.CreateFolder("Assets/Resources", "Vfx");

        GameObject root = new GameObject("DefaultProjectile");

        // 光球本體：一顆會跟著物件走的粒子
        ParticleSystem orb = root.AddComponent<ParticleSystem>();
        ConfigureOrb(orb);
        ParticleSystemRenderer orbRenderer = root.GetComponent<ParticleSystemRenderer>();
        orbRenderer.sharedMaterial = material;

        // 拖尾：不斷往身後噴、留在原地慢慢消失的小粒子（世界座標）
        GameObject trailObject = new GameObject("Trail");
        trailObject.transform.SetParent(root.transform, false);
        ParticleSystem trail = trailObject.AddComponent<ParticleSystem>();
        ConfigureTrail(trail);
        trailObject.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;

        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        Debug.Log("[DefaultProjectileBuilder] 已建立 " + PrefabPath);
    }

    private static void ConfigureOrb(ParticleSystem ps)
    {
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.loop = true;
        main.duration = 1f;
        main.startLifetime = 0.3f;
        main.startSpeed = 0f;
        main.startSize = 0.45f;
        main.startColor = new Color(1f, 0.85f, 0.45f, 1f);
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.maxParticles = 8;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = 20f;

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = false;
    }

    private static void ConfigureTrail(ParticleSystem ps)
    {
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.loop = true;
        main.duration = 1f;
        main.startLifetime = 0.25f;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.25f);
        main.startColor = new Color(1f, 0.65f, 0.25f, 0.8f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 60;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.rateOverDistance = 25f;

        ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.05f;
    }
}
