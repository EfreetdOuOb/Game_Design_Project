using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 產生石面用的細節貼圖（可無縫接續）：
/// R＝底紋（柔和的大色塊＋細雜點，平均 0.5），G＝裂痕遮罩（0 沒有、1 裂痕中心）。
/// shader 只把裂痕畫在朝上的面。亂數種子固定，裂痕位置不會變。
/// </summary>
public static class StoneDetailGenerator
{
    private const string Path_ = "Assets/Resource/Toon/StoneDetail.png";
    private const int Size = 512;

    [MenuItem("Tools/重新產生石面細節貼圖")]
    public static void Generate()
    {
        var random = new System.Random(11);
        // 下面的取亂數順序會決定裂痕位置，不要調換
        float[,] big = Lattice(random, 4);
        float[,] mid = Lattice(random, 11);
        float[,] warp = Lattice(random, 24);
        float[,] fine = Lattice(random, 96);
        var points = new Vector2[22];
        for (int i = 0; i < points.Length; i++)
            points[i] = new Vector2((float)random.NextDouble(), (float)random.NextDouble());

        var tone = new float[Size * Size];
        var crack = new float[Size * Size];
        float mean = 0f;
        for (int y = 0; y < Size; y++)
        for (int x = 0; x < Size; x++)
        {
            float u = x / (float)Size, v = y / (float)Size;
            int i = y * Size + x;

            float m = Noise(big, u, v) * 0.65f + Noise(mid, u, v) * 0.35f;
            tone[i] = (Mathf.SmoothStep(0, 1, (m - 0.5f) * 2f + 0.5f) - 0.5f) * 0.16f
                      + (Noise(fine, u, v) - 0.5f) * 0.07f;
            mean += tone[i];

            float wu = u + (Noise(warp, u, v) - 0.5f) * 0.07f;
            float wv = v + (Noise(warp, v + 0.5f, u) - 0.5f) * 0.07f;
            float d1 = 9f, d2 = 9f;
            foreach (Vector2 p in points)
            {
                float dx = Mathf.Abs(wu - p.x); dx -= Mathf.Floor(dx); dx = Mathf.Min(dx, 1 - dx);
                float dy = Mathf.Abs(wv - p.y); dy -= Mathf.Floor(dy); dy = Mathf.Min(dy, 1 - dy);
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                if (d < d1) { d2 = d1; d1 = d; }
                else if (d < d2) d2 = d;
            }
            crack[i] = (1 - Mathf.Clamp01((d2 - d1) / 0.012f))
                       * Mathf.SmoothStep(0, 1, (Noise(mid, u + 0.21f, v + 0.63f) - 0.48f) * 8f);
        }
        mean /= tone.Length;

        var pixels = new Color32[tone.Length];
        for (int i = 0; i < pixels.Length; i++)
            pixels[i] = new Color32(ToByte(0.5f + tone[i] - mean), ToByte(crack[i]), 0, 255);

        var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
        texture.SetPixels32(pixels);
        File.WriteAllBytes(Path_, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(Path_);

        var importer = (TextureImporter)AssetImporter.GetAtPath(Path_);
        importer.sRGBTexture = false;
        importer.wrapMode = TextureWrapMode.Repeat;
        importer.anisoLevel = 8;
        // 兩個通道各存各的資料，壓縮會互相干擾
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
    }

    private static byte ToByte(float value)
    {
        return (byte)Mathf.Clamp(Mathf.RoundToInt(value * 255f), 0, 255);
    }

    private static float[,] Lattice(System.Random random, int n)
    {
        var a = new float[n, n];
        for (int i = 0; i < n; i++)
        for (int j = 0; j < n; j++)
            a[i, j] = (float)random.NextDouble();
        return a;
    }

    private static float Noise(float[,] a, float u, float v)
    {
        int n = a.GetLength(0);
        float x = u * n, y = v * n;
        int x0 = (int)Mathf.Floor(x), y0 = (int)Mathf.Floor(y);
        float fx = x - x0, fy = y - y0;
        fx = fx * fx * (3 - 2 * fx);
        fy = fy * fy * (3 - 2 * fy);
        int a0 = ((x0 % n) + n) % n, b0 = ((y0 % n) + n) % n, a1 = (a0 + 1) % n, b1 = (b0 + 1) % n;
        return Mathf.Lerp(Mathf.Lerp(a[a0, b0], a[a1, b0], fx), Mathf.Lerp(a[a0, b1], a[a1, b1], fx), fy);
    }
}
