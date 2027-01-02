using DG.Tweening;
using UnityEngine;

/// <summary>
/// 破綻圈打中時，敵人身上裂開一道裂痕、閃一下就消失。圖是程式畫的，放在資訊圖層（不會被模型蓋住）。
/// </summary>
public static class EnemyCrackFlash
{
    private const int Size = 256;
    private static Sprite sprite;

    public static void Play(CombatActor enemy)
    {
        Camera cam = Camera.main;
        if (enemy == null || cam == null)
            return;

        // 裂在身體上：整個模型的外框把武器也算進去會偏掉，取最大的那一塊
        Renderer body = null;
        foreach (Renderer part in enemy.GetComponentsInChildren<Renderer>())
        {
            if ((part is SkinnedMeshRenderer || part is MeshRenderer)
                && (body == null || part.bounds.size.sqrMagnitude > body.bounds.size.sqrMagnitude))
                body = part;
        }

        float height = body != null ? Mathf.Max(0.1f, body.bounds.size.y) : 1f;
        Vector3 center = body != null ? body.bounds.center : enemy.transform.position + Vector3.up * 0.5f;

        GameObject go = new GameObject("CrackFlash", typeof(SpriteRenderer));
        SpriteRenderer renderer = go.GetComponent<SpriteRenderer>();
        renderer.sprite = sprite != null ? sprite : sprite = BuildSprite();
        renderer.sortingOrder = 390;
        WorldInfoLayer.Apply(go);

        Transform t = go.transform;
        t.SetPositionAndRotation(center, cam.transform.rotation);
        float full = height * 0.85f / renderer.sprite.bounds.size.y;

        // 猛地裂開 → 停一下 → 淡掉
        t.localScale = Vector3.one * full * 0.55f;
        DOTween.Sequence()
            .Append(t.DOScale(full * 1.1f, 0.09f).SetEase(Ease.OutQuad))
            .Append(t.DOScale(full, 0.06f))
            .AppendInterval(0.2f)
            .Append(DOTween.To(() => 1f, a => renderer.color = new Color(1f, 1f, 1f, a), 0f, 0.25f))
            .SetLink(go)
            .OnComplete(() => Object.Destroy(go));
    }

    // 從中間往外裂的幾條折線：外面一圈深色描邊、裡面亮色
    private static Sprite BuildSprite()
    {
        Vector2[][] cracks =
        {
            new[] { V(128, 132), V(108, 168), V(118, 196), V(92, 246) },
            new[] { V(128, 132), V(160, 158), V(170, 196), V(206, 220) },
            new[] { V(128, 132), V(166, 118), V(192, 126), V(248, 100) },
            new[] { V(128, 132), V(140, 92), V(122, 66), V(142, 8) },
            new[] { V(128, 132), V(92, 112), V(72, 74), V(34, 56) },
            new[] { V(128, 132), V(88, 142), V(58, 134), V(8, 158) },
            new[] { V(118, 196), V(150, 228) },
            new[] { V(192, 126), V(214, 158) },
            new[] { V(122, 66), V(90, 38) },
            new[] { V(58, 134), V(44, 104) },
        };

        Color32 core = new Color32(0xFF, 0xF1, 0xFB, 0xFF);
        Color32 edge = new Color32(0xE8, 0x4F, 0xC6, 0xFF);
        Color32 outline = new Color32(0x2A, 0x06, 0x22, 0xFF);
        Color32[] pixels = new Color32[Size * Size];

        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                Vector2 p = new Vector2(x, y);
                // 離「裂痕邊緣」多遠：裂痕越往外越細
                float depth = float.MinValue;
                foreach (Vector2[] line in cracks)
                {
                    for (int i = 1; i < line.Length; i++)
                    {
                        float distance = GestureBoardRules.DistanceToSegment(p, line[i - 1], line[i]);
                        float width = Mathf.Lerp(6f, 1.2f, Vector2.Distance(p, V(128, 132)) / 125f);
                        depth = Mathf.Max(depth, width - distance);
                    }
                }

                Color32 color = depth > 0f ? Color32.Lerp(edge, core, depth / 2.5f) : outline;
                color.a = (byte)(Mathf.Clamp01(depth + 4f) * 255f);
                pixels[y * Size + x] = color;
            }
        }

        Texture2D texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        texture.SetPixels32(pixels);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0f, 0f, Size, Size), new Vector2(0.5f, 0.5f), 100f);
    }

    private static Vector2 V(float x, float y) => new Vector2(x, y);
}
