using UnityEngine;

/// <summary>
/// 全遊戲的文字字型（地城風格：思源宋體繁中）。程式產生的文字一律從這裡拿字型，
/// 想換字型只要換 Resources/Fonts 裡的檔案或改下面的路徑。
/// 場景和 prefab 裡手動放的文字，新增時由 Editor/UiFontAutoApply 自動套上。
/// </summary>
public static class UiFonts
{
    public const string RegularPath = "Fonts/NotoSerifTC-Medium";
    public const string BoldPath = "Fonts/NotoSerifTC-Bold";

    private static Font regular;
    private static Font bold;

    public static Font Regular => regular != null ? regular : regular = Load(RegularPath);

    public static Font Bold => bold != null ? bold : bold = Load(BoldPath);

    private static Font Load(string path)
    {
        Font font = Resources.Load<Font>(path);
        return font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }
}
