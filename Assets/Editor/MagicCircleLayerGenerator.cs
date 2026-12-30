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
        Split(CircleSource, "內圈", 0f, InnerRadius);
        Split(CircleSource, "中層", InnerRadius, OuterRadius);
        Split(CircleSource, "外圈", OuterRadius, float.MaxValue);
        Split(FrameSource, "點位外框", 0f, float.MaxValue);
        Disc("底圓");
        AssetDatabase.SaveAssets();
    }

    private static void Split(string source, string fileName, float from, float to)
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

        copy.SetPixels32(pixels);
        Save(copy, fileName);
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
