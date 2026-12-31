using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 腳下的暗影：在地板上放一片柔邊的橢圓，讓角色和物件看起來踩在地上。
/// 大小和位置從模型最底部的頂點自動算出來；怪物由 <see cref="EnemyDead"/> 生成時自動加上，不用逐隻設定。
/// 暗影是獨立的物件（不掛在角色底下，免得被疊色、外框、外框範圍計算當成模型的一部分），
/// 跟著角色身體左右前後移動（倒下、撲出去時身體會離開原位，所以跟的是骨架不是物件本身）、
/// 高度固定在地板上，角色消失或被刪掉時一起消失。
/// </summary>
[DisallowMultipleComponent]
public class FootShadow : MonoBehaviour
{
    private const string ShaderPath = "Vfx/FootShadow";

    [Tooltip("用哪些模型算腳底範圍。留空 = 底下所有模型（帳篷的營繩拉很遠，要只指定帳篷本體）")]
    [SerializeField] private Renderer[] _footprintRenderers = new Renderer[0];
    [Tooltip("暗影是腳底範圍的幾倍大")]
    [SerializeField, Min(0.1f)] private float _size = 1.6f;
    [Tooltip("暗影跟著骨架的根骨頭移動。寶箱要關掉：根骨頭是蓋子，開箱時暗影會跟著跑")]
    [SerializeField] private bool _followSkeleton = true;

    // 模型最底下這一段（佔身高的比例）算是「腳底」
    private const float FootBand = 0.35f;
    // 敵人站位點就放在地板上，暗影比它高一點點，避免和地板互相穿插
    private const float FloorLift = 0.02f;

    private static Material material;
    private static Mesh quad;

    private Transform shadow;
    private Transform anchor;       // 有骨架就跟骨架的根骨頭，沒有就跟自己
    private Vector3 centerOffset;   // 腳底中心相對於 anchor，以朝向（只看左右轉）為準
    private float floorY;

    /// <summary>沒有的話幫它加上</summary>
    public static FootShadow Ensure(GameObject target)
    {
        FootShadow existing = target.GetComponent<FootShadow>();
        return existing != null ? existing : target.AddComponent<FootShadow>();
    }

    private void OnEnable()
    {
        if (shadow != null)
            shadow.gameObject.SetActive(true);
    }

    private void OnDisable()
    {
        if (shadow != null)
            shadow.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (shadow != null)
            Destroy(shadow.gameObject);
    }

    // 第一次放在 LateUpdate：這時動畫已經擺好姿勢、敵人也排到站位上了
    private void LateUpdate()
    {
        if (shadow == null && !Build())
        {
            enabled = false;
            return;
        }

        Vector3 center = (anchor != null ? anchor.position : transform.position) + Yaw() * centerOffset;
        shadow.SetPositionAndRotation(new Vector3(center.x, floorY, center.z), Yaw());
    }

    private Quaternion Yaw() => Quaternion.Euler(0f, transform.eulerAngles.y, 0f);

    private bool Build()
    {
        List<Vector3> points = CollectVertices();
        if (points.Count == 0 || !EnsureAssets())
            return false;

        float minY = float.MaxValue;
        float maxY = float.MinValue;
        foreach (Vector3 p in points)
        {
            minY = Mathf.Min(minY, p.y);
            maxY = Mathf.Max(maxY, p.y);
        }

        float top = minY + Mathf.Max((maxY - minY) * FootBand, 0.05f);
        Quaternion inverseYaw = Quaternion.Inverse(Yaw());
        Vector3 min = Vector3.one * float.MaxValue;
        Vector3 max = Vector3.one * float.MinValue;
        foreach (Vector3 p in points)
        {
            if (p.y > top)
                continue;

            Vector3 local = inverseYaw * (p - transform.position);
            min = Vector3.Min(min, local);
            max = Vector3.Max(max, local);
        }

        anchor = FindAnchor();
        Vector3 footCenter = transform.position + Yaw() * new Vector3((min.x + max.x) * 0.5f, 0f, (min.z + max.z) * 0.5f);
        centerOffset = inverseYaw * (footCenter - anchor.position);
        centerOffset.y = 0f;
        floorY = FloorHeight(minY);

        GameObject go = new GameObject(name + "_FootShadow");
        // 跟角色放在同一個場景
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, gameObject.scene);
        go.AddComponent<MeshFilter>().sharedMesh = quad;
        MeshRenderer renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        shadow = go.transform;
        shadow.localScale = new Vector3((max.x - min.x) * _size, 1f, (max.z - min.z) * _size);
        return true;
    }

    private Transform FindAnchor()
    {
        if (!_followSkeleton)
            return transform;

        foreach (SkinnedMeshRenderer skinned in GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (skinned.rootBone != null)
                return skinned.rootBone;
        }

        return transform;
    }

    // 地板高度以敵人的第一個站位為準（地板模型沒有碰撞體，執行時量不到）
    private static float FloorHeight(float fallback)
    {
        BattleFormation formation = BattleFormation.Instance != null
            ? BattleFormation.Instance
            : FindFirstObjectByType<BattleFormation>(FindObjectsInactive.Include);
        return (formation != null ? formation.GetSlotPosition(0).y : fallback) + FloorLift;
    }

    // 所有模型目前姿勢的頂點（世界座標）
    private List<Vector3> CollectVertices()
    {
        Renderer[] renderers = _footprintRenderers != null && _footprintRenderers.Length > 0
            ? _footprintRenderers
            : GetComponentsInChildren<Renderer>();

        List<Vector3> points = new List<Vector3>();
        List<Vector3> vertices = new List<Vector3>();
        foreach (Renderer r in renderers)
        {
            // 骨架的控制器之類沒有大小的模型不算
            if (r == null || !r.enabled || !r.gameObject.activeInHierarchy || r.bounds.size.sqrMagnitude < 0.0001f)
                continue;

            if (r is SkinnedMeshRenderer skinned && skinned.sharedMesh != null)
            {
                Mesh baked = new Mesh();
                skinned.BakeMesh(baked, true);
                baked.GetVertices(vertices);
                Destroy(baked);
            }
            else if (r is MeshRenderer && r.TryGetComponent(out MeshFilter filter) && filter.sharedMesh != null
                     && filter.sharedMesh.isReadable)
            {
                filter.sharedMesh.GetVertices(vertices);
            }
            else if (r is MeshRenderer)
            {
                // 沒開 Read/Write 的模型讀不到頂點，改用外框的八個角
                Bounds b = r.bounds;
                for (int i = 0; i < 8; i++)
                {
                    points.Add(b.center + Vector3.Scale(b.extents,
                        new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                }

                continue;
            }
            else
            {
                continue;
            }

            Matrix4x4 toWorld = r.transform.localToWorldMatrix;
            foreach (Vector3 v in vertices)
                points.Add(toWorld.MultiplyPoint3x4(v));
        }

        return points;
    }

    private static bool EnsureAssets()
    {
        if (material == null)
        {
            Shader shader = Resources.Load<Shader>(ShaderPath);
            if (shader == null)
            {
                Debug.LogWarning($"[FootShadow] 找不到 Resources/{ShaderPath}");
                return false;
            }

            material = new Material(shader) { hideFlags = HideFlags.DontSave };
        }

        if (quad == null)
        {
            // 邊長 1、平躺在地上的方片
            quad = new Mesh { name = "FootShadowQuad", hideFlags = HideFlags.DontSave };
            quad.vertices = new[]
            {
                new Vector3(-0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f),
                new Vector3(0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, -0.5f)
            };
            quad.uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) };
            quad.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            quad.RecalculateBounds();
        }

        return true;
    }
}
