using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 把法陣原圖切成三層（外圈、不動的中層、內圈），連同點位外框做成白底版，
/// 顏色才能在遊戲裡依充能調亮。原圖不改。換了法陣原圖就再跑一次 Tools →「重建法陣分層」。
/// </summary>
public static class MagicCircleLayerGenerator
{
    private const string CircleSource = "Assets/Resource/UI/法鎮/魔法陣.png";
    private const string FrameSource = "Assets/Resource/UI/UI更新/法陣技能框.png";
    private const string Folder = "Assets/Resource/UI/UI更新/法陣分層";

    // 半徑的單位是匯入後原圖的像素（圓半徑約 544）
    private const float InnerRadius = 170f;
    private const float OuterRadius = 463.5f;

    [MenuItem("Tools/重建法陣分層")]
    public static void Generate()
    {
        Directory.CreateDirectory(Folder);
        Split(CircleSource, "內圈", 0f, InnerRadius, true);
        Split(CircleSource, "中層", InnerRadius, OuterRadius);
        Split(CircleSource, "外圈", OuterRadius, float.MaxValue);
        Split(FrameSource, "點位外框", 0f, float.MaxValue);
        Disc("底圓");
        AssetDatabase.SaveAssets();
    }

    /// <param name="recenter">量出圓環真正的圓心，把內容移到圖檔正中間。會轉的圈不置中，轉起來就會晃。</param>
    private static void Split(string source, string fileName, float from, float to, bool recenter = false)
    {
        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(source);
        Texture2D original = sprite.texture;

        // 原圖不一定可讀，先畫到 RenderTexture 再讀回來
        RenderTexture target = RenderTexture.GetTemporary(original.width, original.height, 0,
            RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Graphics.Blit(original, target);
        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = target;

        Rect rect = sprite.rect;
        int width = Mathf.RoundToInt(rect.width);
        int height = Mathf.RoundToInt(rect.height);
        Texture2D copy = new Texture2D(width, height, TextureFormat.RGBA32, false);
        // ReadPixels 的原點在左下，和 sprite.rect 一樣
        copy.ReadPixels(new Rect(Mathf.RoundToInt(rect.x), Mathf.RoundToInt(rect.y), width, height), 0, 0);
        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(target);

        Color32[] pixels = copy.GetPixels32();
        Vector2 center = new Vector2(width, height) * 0.5f;
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int i = y * width + x;
                float r = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), center);
                byte alpha = r >= from && r < to ? pixels[i].a : (byte)0;
                pixels[i] = new Color32(255, 255, 255, alpha);
            }
        }

        if (recenter)
        {
            pixels = Shift(pixels, width, height, RingOffset(pixels, width, height));
        }

        copy.SetPixels32(pixels);
        Save(copy, fileName);
    }

    // 圓環的圓心相對圖檔中心偏了多少：沿每個方向找最外緣的不透明像素，再用最小平方法擬合成圓
    private static Vector2 RingOffset(Color32[] pixels, int width, int height)
    {
        Vector2 center = new Vector2(width, height) * 0.5f;
        double sx = 0, sy = 0, sxx = 0, syy = 0, sxy = 0, sz = 0, sxz = 0, syz = 0;
        int count = 0;
        const int rays = 720;
        for (int k = 0; k < rays; k++)
        {
            float angle = k * Mathf.PI * 2f / rays;
            Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            float edge = -1f;
            for (float r = 0f; r < InnerRadius; r += 0.25f)
            {
                Vector2 at = center + dir * r;
                if (pixels[Mathf.FloorToInt(at.y) * width + Mathf.FloorToInt(at.x)].a > 127)
                {
                    edge = r;
                }
            }

            if (edge < 0f)
            {
                continue;
            }

            double x = dir.x * edge, y = dir.y * edge, z = x * x + y * y;
            sx += x; sy += y; sxx += x * x; syy += y * y; sxy += x * y;
            sz += z; sxz += x * z; syz += y * z;
            count++;
        }

        // 圓 x² + y² = a·x + b·y + c，圓心是 (a/2, b/2)
        Matrix4x4 matrix = Matrix4x4.identity;
        matrix.SetRow(0, new Vector4((float)(sxx / count), (float)(sxy / count), (float)(sx / count), 0f));
        matrix.SetRow(1, new Vector4((float)(sxy / count), (float)(syy / count), (float)(sy / count), 0f));
        matrix.SetRow(2, new Vector4((float)(sx / count), (float)(sy / count), 1f, 0f));
        Vector4 solved = matrix.inverse * new Vector4((float)(sxz / count), (float)(syz / count), (float)(sz / count), 0f);
        return new Vector2(solved.x, solved.y) * 0.5f;
    }

    // 把透明度整張移動 -offset（雙線性取樣，偏移不是整數也可以）
    private static Color32[] Shift(Color32[] pixels, int width, int height, Vector2 offset)
    {
        float Alpha(int x, int y) => x < 0 || y < 0 || x >= width || y >= height ? 0f : pixels[y * width + x].a;

        Color32[] result = new Color32[pixels.Length];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                float fromX = x + offset.x, fromY = y + offset.y;
                int x0 = Mathf.FloorToInt(fromX), y0 = Mathf.FloorToInt(fromY);
                float tx = fromX - x0, ty = fromY - y0;
                float alpha = Mathf.Lerp(
                    Mathf.Lerp(Alpha(x0, y0), Alpha(x0 + 1, y0), tx),
                    Mathf.Lerp(Alpha(x0, y0 + 1), Alpha(x0 + 1, y0 + 1), tx),
                    ty);
                result[y * width + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha));
            }
        }

        return result;
    }

    private static void Disc(string fileName)
    {
        const int size = 256;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color32[] pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float r = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), Vector2.one * size * 0.5f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(size * 0.5f - r) * 255f));
            }
        }

        texture.SetPixels32(pixels);
        Save(texture, fileName);
    }

    private static void Save(Texture2D texture, string fileName)
    {
        string path = Folder + "/" + fileName + ".png";
        File.WriteAllBytes(path, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path);

        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.textureCompression = TextureImporterCompression.CompressedHQ;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.SaveAndReimport();
    }
}
