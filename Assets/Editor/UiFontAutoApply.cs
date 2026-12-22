using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 在編輯器新增 UI 文字（Legacy Text）時，自動換成遊戲字型，不用每次手動指定。
/// TextMeshPro 的預設字型在 TMP Settings 裡設定。
/// </summary>
[InitializeOnLoad]
public static class UiFontAutoApply
{
    static UiFontAutoApply()
    {
        ObjectFactory.componentWasAdded += OnComponentAdded;
    }

    private static void OnComponentAdded(Component component)
    {
        if (!(component is Text text))
            return;

        // 加元件時預設字型多半已經填好，直接換；有些建立方式之後才填，所以晚一步再檢查一次
        Apply(text);
        EditorApplication.delayCall += () => Apply(text);
    }

    private static void Apply(Text text)
    {
        if (text == null)
            return;

        Font current = text.font;
        if (current != null && current.name != "LegacyRuntime" && current.name != "Arial")
            return;

        text.font = UiFonts.Regular;
        EditorUtility.SetDirty(text);
    }
}
