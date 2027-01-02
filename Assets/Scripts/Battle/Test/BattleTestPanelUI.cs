using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 遊戲內的戰鬥測試面板（build 版也能用）：F1 或 ` 叫出，選流派、技能數、敵人、層數後開打。
/// 開打的規則在 <see cref="BattleTestSession"/>。畫面由程式產生，不用改場景。
/// </summary>
public class BattleTestPanelUI : MonoBehaviour
{
    private const int MaxFloor = 15;
    private const float Width = 1240f;
    private const float MinHeight = 800f;
    private const float LabelWidth = 190f;
    private const float Left = 40f;
    private const float Gap = 10f;
    private const float ChipHeight = 52f;

    private static BattleTestPanelUI instance;

    /// <summary>面板開著（懸浮說明這類直接讀游標位置的東西要自己避開）</summary>
    public static bool IsOpen => instance != null && instance.root.activeSelf;

    private int first;
    private int second;     // 0 = 不選
    private int stage;
    private int encounter;
    private int floor = 1;

    private GameObject root;
    private RectTransform box;
    private RectTransform content;
    private Text message;
    private Text floorText;
    private Button startButton;
    private readonly List<BattleEncounterDefinition> encounters = new List<BattleEncounterDefinition>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        GameObject go = new GameObject("BattleTestPanel", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        DontDestroyOnLoad(go);
        instance = go.AddComponent<BattleTestPanelUI>();
        instance.Build();
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
            return;

        if (keyboard.f1Key.wasPressedThisFrame || keyboard.backquoteKey.wasPressedThisFrame)
            Toggle();
        else if (IsOpen && keyboard.escapeKey.wasPressedThisFrame)
            Close();

        if (IsOpen)
            RefreshStartButton();
    }

    public void Toggle()
    {
        if (IsOpen)
            Close();
        else
            Open();
    }

    public void Open()
    {
        // 畫線、拖曳到一半不開：放開時那一筆還是會送到法陣
        Pointer pointer = Pointer.current;
        if (pointer != null && pointer.press.isPressed)
            return;

        // 不清掉的話，按 Enter／空白鍵會按到後面剛選過的按鈕
        EventSystem.current?.SetSelectedGameObject(null);
        root.SetActive(true);
        Rebuild();
    }

    public void Close() => root.SetActive(false);

    private void Build()
    {
        Canvas canvas = GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 31000;    // 懸浮說明（32000）以外最上層

        CanvasScaler scaler = GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        // 壓暗的背景同時擋住後面的法陣、地圖和 3D 物件
        RectTransform backdrop = NewRect("Root", transform, typeof(UiPopupBackdrop));
        Stretch(backdrop);
        backdrop.GetComponent<UiPopupBackdrop>().color = Color.black;
        root = backdrop.gameObject;

        box = NewRect("Box", backdrop, typeof(UiPanelFrame));
        box.sizeDelta = new Vector2(Width, MinHeight);
        root.SetActive(false);
    }

    // 每次打開、每次改選項都整片重畫，選中的狀態不用另外同步
    private void Rebuild()
    {
        if (content != null)
        {
            content.gameObject.SetActive(false);
            Destroy(content.gameObject);
        }

        content = NewRect("Content", box);
        Stretch(content);

        Label("Title", "戰鬥測試", Left, 24f, 400f, 56f, 40, UiPalette.Gold);
        Chip("Close", "關閉", Width - Left - 130f, 26f, 130f, false, Close);

        encounters.Clear();
        GameFlowController flow = GameFlowController.Instance;
        if (flow != null)
            encounters.AddRange(flow.TestEncounters.Where(e => e != null).OrderBy(e => e.tier).ThenBy(e => e.name));
        encounter = Mathf.Clamp(encounter, 0, Mathf.Max(0, encounters.Count - 1));

        string[] styles = SkillArchetypes.All.Select(s => SkillArchetypes.DisplayName(s)).ToArray();
        float y = 108f;
        y = Row("First", "流派", styles, first, 7, y, i => first = i);
        y = Row("Second", "第二個流派", new[] { "不選" }.Concat(styles).ToArray(), second, 7, y, i => second = i);
        y = Row("Stage", "技能數", BattleTestSession.Stages.Select(n => $"{n} 個").ToArray(), stage, 7, y, i => stage = i);
        y = Row("Enemy", "敵人", encounters.Select(EnemyLabel).ToArray(), encounter, 3, y, i => encounter = i);

        Label("FloorLabel", "層數", Left, y, LabelWidth, ChipHeight, 28, UiPalette.Cream);
        float x = Left + LabelWidth;
        Chip("FloorDown", "－", x, y, 70f, false, () => ChangeFloor(-1));
        floorText = Label("FloorValue", $"第 {floor} 層", x + 80f, y, 150f, ChipHeight, 28, UiPalette.Cream);
        floorText.alignment = TextAnchor.MiddleCenter;
        Chip("FloorUp", "＋", x + 240f, y, 70f, false, () => ChangeFloor(1));

        // 敵人變多時面板跟著長高
        float height = Mathf.Max(MinHeight, y + ChipHeight + 170f);
        box.sizeDelta = new Vector2(Width, height);

        message = Label("Message", string.Empty, Left, height - 158f, Width - Left * 2f, 36f, 24, UiPalette.Teal);
        Label("Note", "開打會換掉這一局的技能和遺物；要照正常流程玩，請重開遊戲。快捷鍵 F1 或 `",
            Left, height - 62f, Width - Left * 2f, 36f, 22, UiPalette.GoldDim);
        startButton = Chip("Start", "開打", (Width - 260f) * 0.5f, height - 118f, 260f, true, StartBattle);
        RefreshStartButton();
    }

    private float Row(string id, string title, string[] options, int selected, int columns, float y, System.Action<int> pick)
    {
        Label(id + "Label", title, Left, y, LabelWidth, ChipHeight, 28, UiPalette.Cream);
        float width = (Width - Left * 2f - LabelWidth - Gap * (columns - 1)) / columns;
        for (int i = 0; i < options.Length; i++)
        {
            int index = i;
            Chip(id + i, options[i], Left + LabelWidth + (width + Gap) * (i % columns), y + (ChipHeight + Gap) * (i / columns),
                width, i == selected, () => { pick(index); Rebuild(); });
        }

        int rows = Mathf.Max(1, (options.Length + columns - 1) / columns);
        return y + rows * (ChipHeight + Gap) + 14f;
    }

    private static string EnemyLabel(BattleEncounterDefinition definition)
    {
        IEnumerable<string> names = definition.enemyPrefabs
            .Where(p => p != null)
            .Select(p => p.GetComponent<EnemyCombatAI>() is EnemyCombatAI ai ? ai.displayName : p.name);
        string tier = definition.tier switch
        {
            BattleTier.Normal => "普通",
            BattleTier.Elite => "菁英",
            BattleTier.Boss => "Boss",
            _ => "兩隻"
        };
        return $"{string.Join("＋", names)}（{tier}）";
    }

    private void ChangeFloor(int step)
    {
        floor = Mathf.Clamp(floor + step, 1, MaxFloor);
        floorText.text = $"第 {floor} 層";
    }

    private void RefreshStartButton()
    {
        string blocked = GameFlowController.Instance == null ? "開始遊戲後才能用" : BattleTestSession.BlockedReason();
        message.text = blocked ?? string.Empty;
        startButton.interactable = blocked == null && encounters.Count > 0;
    }

    private void StartBattle()
    {
        bool started = BattleTestSession.Start(
            SkillArchetypes.All[first],
            second == 0 ? SkillArchetype.None : SkillArchetypes.All[second - 1],
            BattleTestSession.Stages[stage],
            encounters[encounter],
            floor);
        if (started)
            Close();
    }

    private Button Chip(string id, string label, float x, float y, float width, bool selected, System.Action click)
    {
        RectTransform rect = NewRect(id, content, typeof(Image), typeof(Button));
        Place(rect, x, y, width, ChipHeight);
        rect.GetComponent<Image>().color = selected ? UiPalette.Gold : UiPalette.InkLight;

        Button button = rect.GetComponent<Button>();
        ColorBlock colors = button.colors;
        colors.normalColor = new Color(0.86f, 0.86f, 0.86f, 1f);
        colors.highlightedColor = Color.white;
        colors.selectedColor = colors.normalColor;
        colors.pressedColor = new Color(0.65f, 0.65f, 0.65f, 1f);
        colors.disabledColor = new Color(0.4f, 0.4f, 0.4f, 0.6f);
        button.colors = colors;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(() => click());

        Text text = NewText("Text", rect, label, 26, selected ? UiPalette.Ink : UiPalette.Cream);
        Stretch(text.rectTransform);
        text.alignment = TextAnchor.MiddleCenter;
        return button;
    }

    private Text Label(string id, string value, float x, float y, float width, float height, int size, Color color)
    {
        Text text = NewText(id, content, value, size, color);
        Place(text.rectTransform, x, y, width, height);
        return text;
    }

    private static Text NewText(string id, Transform parent, string value, int size, Color color)
    {
        Text text = NewRect(id, parent, typeof(Text)).GetComponent<Text>();
        text.text = value;
        text.font = UiFonts.Bold;
        text.fontSize = size;
        text.color = color;
        text.alignment = TextAnchor.MiddleLeft;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        return text;
    }

    private static RectTransform NewRect(string id, Transform parent, params System.Type[] components)
    {
        GameObject go = new GameObject(id, new[] { typeof(RectTransform) }.Concat(components).ToArray());
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        return rect;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    // x、y 從面板左上角量
    private static void Place(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
    }
}
