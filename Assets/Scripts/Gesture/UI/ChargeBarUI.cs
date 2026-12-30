using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 法陣下緣的重抽、充能格、加倍（暫時外觀，之後換成正式的圖）。由 <see cref="ui_thread"/> 自動掛上。
/// </summary>
public class ChargeBarUI : MonoBehaviour
{
    private const float BarY = -470f;
    private const float BarHeight = 69f;
    private const float HintSeconds = 5f;

    private static readonly Color Panel = new Color32(0x2A, 0x10, 0x06, 0xF0);
    private static readonly Color Armed = new Color32(0xC8, 0x8A, 0x1E, 0xFF);
    private static readonly Color Disabled = new Color32(0x4A, 0x42, 0x36, 0xF0);
    private static readonly Color Ink = new Color32(0xF7, 0xE6, 0xCC, 0xFF);
    private static readonly Color DimInk = new Color32(0x8B, 0x81, 0x72, 0xFF);
    private static readonly Color Gem = new Color32(0xB0, 0x6C, 0xE8, 0xFF);

    private ui_thread input;
    private PlayerCharge charge;
    private Button rerollButton;
    private Button boostButton;
    private readonly Image[] gems = new Image[PlayerCharge.Max];
    private GameObject hint;
    private float hintUntil;

    public void Bind(ui_thread owner, PlayerCharge playerCharge)
    {
        input = owner;
        charge = playerCharge;

        rerollButton = CreateButton("RerollButton", -182f, 143f, "重抽", () => input.TryReroll());
        Image meter = CreateBox("ChargeMeter", 0f, 161f);
        for (int i = 0; i < gems.Length; i++)
            gems[i] = CreateGem(meter.rectTransform, (i - 1) * 45f);
        boostButton = CreateButton("BoostButton", 181f, 143f, "加倍", () => input.TryToggleBoost());

        charge.OnFirstFull += ShowFullHint;
    }

    private void OnDestroy()
    {
        if (charge != null)
            charge.OnFirstFull -= ShowFullHint;
    }

    private void Update()
    {
        if (charge == null)
            return;

        bool usable = input.CanUseCharge;
        Paint(rerollButton, usable && charge.Current >= PlayerCharge.RerollCost, false);
        Paint(boostButton, usable && charge.Current >= PlayerCharge.BoostCost, charge.BoostArmed);

        for (int i = 0; i < gems.Length; i++)
            gems[i].color = i < charge.Current ? Gem : Disabled;

        if (hint != null && hint.activeSelf && Time.unscaledTime >= hintUntil)
            hint.SetActive(false);
    }

    private static void Paint(Button button, bool enabled, bool armed)
    {
        button.interactable = enabled;
        button.image.color = armed ? Armed : enabled ? Panel : Disabled;
        button.GetComponentInChildren<Text>().color = enabled || armed ? Ink : DimInk;
    }

    private void ShowFullHint()
    {
        if (hint == null)
        {
            Image box = CreateBox("ChargeFullHint", 0f, 620f);
            box.rectTransform.anchoredPosition = new Vector2(0f, BarY + 85f);
            box.raycastTarget = false;
            CreateText(box.rectTransform, "充能滿了！按下去，這一筆的傷害和護盾變成 2 倍", 26);
            hint = box.gameObject;
        }

        hint.SetActive(true);
        hint.transform.SetAsLastSibling();
        hintUntil = Time.unscaledTime + HintSeconds;
    }

    private Image CreateBox(string boxName, float x, float width)
    {
        GameObject go = new GameObject(boxName, typeof(RectTransform), typeof(Image));
        go.layer = gameObject.layer;
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(transform, false);
        rect.sizeDelta = new Vector2(width, BarHeight);
        rect.anchoredPosition = new Vector2(x, BarY);
        Image image = go.GetComponent<Image>();
        image.color = Panel;
        return image;
    }

    private Button CreateButton(string buttonName, float x, float width, string text, UnityEngine.Events.UnityAction onClick)
    {
        Image image = CreateBox(buttonName, x, width);
        Button button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(onClick);
        CreateText(image.rectTransform, text, 30);
        return button;
    }

    private static void CreateText(RectTransform parent, string value, int size)
    {
        GameObject go = new GameObject("Text", typeof(RectTransform), typeof(Text));
        go.layer = parent.gameObject.layer;
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;

        Text text = go.GetComponent<Text>();
        text.font = UiFonts.Bold;
        text.fontSize = size;
        text.text = value;
        text.color = Ink;
        text.alignment = TextAnchor.MiddleCenter;
        text.raycastTarget = false;
    }

    private static Image CreateGem(RectTransform parent, float x)
    {
        GameObject go = new GameObject("Gem", typeof(RectTransform), typeof(Image));
        go.layer = parent.gameObject.layer;
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.sizeDelta = new Vector2(27f, 27f);
        rect.anchoredPosition = new Vector2(x, 0f);
        rect.localEulerAngles = new Vector3(0f, 0f, 45f);
        Image image = go.GetComponent<Image>();
        image.raycastTarget = false;
        return image;
    }
}
