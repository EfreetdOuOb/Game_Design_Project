using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 產生帳篷布料的細節貼圖（灰階，0.5＝原色）：編織紋、很淡的污漬，加一條橫向縫線。
/// </summary>
public static class FabricDetailGenerator
{
    private const string Path_ = "Assets/Resource/scene/休息物件/FabricDetail.png";
    private const int Size = 512;

    private const float BlotchStrength = 0.12f;  // 大塊污漬
    private const float MidStrength = 0.06f;     // 中塊污漬
    private const int SeamRow = 250;             // 縫線高度（像素）

    [MenuItem("Tools/重新產生帳篷布料貼圖")]
    public static void Generate()
    {
        var random = new System.Random(7);
        float[,] blotch = Lattice(random, 5);
        float[,] mid = Lattice(random, 16);
        float[,] fine = Lattice(random, 128);
        float[,] thread = Lattice(random, 64);

        var texture = new Texture2D(Size, Size, TextureFormat.RGB24, false);
        for (int x = 0; x < Size; x++)
        for (int y = 0; y < Size; y++)
        {
            float u = x / (float)Size, v = y / (float)Size;
            float g = 0.5f + (Noise(blotch, u, v) - 0.5f) * BlotchStrength + (Noise(mid, u, v) - 0.5f) * MidStrength;

            // 8 像素一格的編織紋
            bool over = ((x / 8 + y / 8) & 1) == 0;
            float t = over ? (x % 8) / 7f : (y % 8) / 7f;
            g += (Mathf.Sin(t * Mathf.PI) - 0.6f) * 0.16f + (over ? 0.025f : -0.025f);
            g += (Noise(thread, u * 0.15f, v) - 0.5f) * 0.09f + (Noise(thread, u, v * 0.15f) - 0.5f) * 0.09f
                 + (Noise(fine, u, v) - 0.5f) * 0.08f;

            // 縫線：一條暗線、兩側亮邊，旁邊一排虛線針腳
            float dy = Mathf.Abs(y - SeamRow + (Noise(mid, u, v) - 0.5f) * 6f);
            if (dy < 4) g -= 0.16f;
            else if (dy < 7) g += 0.07f;
            if (dy > 9 && dy < 14 && x % 32 < 18) g += 0.20f;

            g = Mathf.Clamp01(g);
            texture.SetPixel(x, y, new Color(g, g, g));
        }
        File.WriteAllBytes(Path_, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(Path_);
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
