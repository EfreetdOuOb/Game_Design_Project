using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 單一彈出教學頁的內容：標題、內文、可選圖片。
/// 版面（暗色遮罩 + 卡片 + 標題 + 內文 + 底部提示）在第一次顯示時用程式建立，
/// 所有文字都在 Inspector 編輯，不用手動排 UI；之後想換成自己做的圖片，
/// 只要在 Image 欄位放圖，圖片會顯示在卡片左側、文字移到右側。
/// 「第幾頁／共幾頁」由 TutorialUIControl 顯示時透過 <see cref="SetProgress"/> 帶入。
/// </summary>
[DisallowMultipleComponent]
public class TutorialPageContent : MonoBehaviour
{
    public enum PageLayout
    {
        Auto,        // 這頁的 Image 有放自己的圖就只顯示圖，沒放圖就顯示文字卡片
        TextCard,    // 一律顯示文字卡片（標題 + 內文，可選左側小圖）
        PictureOnly  // 只顯示這頁 Image 上的圖，不加遮罩、不畫卡片、不改顏色
    }

    [Header("版面")]
    [Tooltip("Auto：這頁的 Image 有放自己的圖就只顯示圖，沒放圖就顯示文字卡片。TextCard / PictureOnly 可強制指定。")]
    [SerializeField] private PageLayout _layout = PageLayout.Auto;
    [Tooltip("只顯示圖片時，是否在畫面底部疊上「點擊畫面任意處繼續 1 / 2」。圖片本身已經有提示的話可以關掉。")]
    [SerializeField] private bool _showHintOnPicture = true;

    [Header("內容")]
    [SerializeField] private string _title;
    [SerializeField, TextArea(4, 12)] private string _body;
    [Tooltip("選填：有圖片時顯示在卡片左側，文字移到右側。")]
    [SerializeField] private Sprite _image;

    [Header("外觀")]
    [Tooltip("舊版頁面預設的圓角底圖；頁面自己的 Image 放的是它時，仍當作文字卡片頁")]
    [SerializeField] private Sprite _cardSprite;
    [SerializeField] private Color _dimColor = new Color(0f, 0f, 0f, 0.6f);
    [SerializeField] private int _hintFontSize = 30;
    [Tooltip("留空 = 全遊戲字型")]
    [SerializeField] private Font _font;

    // 版面座標照 1920×1080 的定稿圖（左上角為原點）
    private const float SheetWidth = 1920f;
    private const float SheetHeight = 1080f;
    private const float TextLeft = 900f;
    private const float TextRight = 1650f;
    private const float WideLeft = 300f;
    private const float WideRight = 1620f;
    private const float BodyTop = 372f;
    private const float BodyHeight = 448f;
    private const float LinePitch = 1.52f;
    private const int TitleCapSize = 102;
    private const int TitleSize = 61;
    private const int BodySize = 38;
    private const int MinBodySize = 28;

    private static readonly Color32 Ink = new Color32(0x2A, 0x1D, 0x0E, 0xFF);
    private static readonly Color32 DividerColor = new Color32(0xC9, 0xA8, 0x77, 0xFF);
    private static readonly Color32 HintColor = new Color32(0x7D, 0x56, 0x30, 0xFF);

    private Text _hintText;
    private RectTransform _motionRoot;
    private bool _built;
    private int _pageIndex = 1;
    private int _pageTotal = 1;

    public RectTransform MotionRoot
    {
        get
        {
            EnsureBuilt();
            return _motionRoot;
        }
    }

    private void OnEnable()
    {
        EnsureBuilt();
        GameAudio.Play(GameAudio.Sounds.tutorialPopup);
    }

    public void SetProgress(int pageIndex, int pageTotal)
    {
        _pageIndex = Mathf.Max(1, pageIndex);
        _pageTotal = Mathf.Max(1, pageTotal);

        EnsureBuilt();
        RefreshHint();
    }

    private void RefreshHint()
    {
        if (_hintText == null)
            return;

        bool isLastPage = _pageIndex >= _pageTotal;
        string action = isLastPage ? "關閉" : "繼續";
        _hintText.text = _pageTotal > 1
            ? $"點擊畫面任意處{action}　{_pageIndex} / {_pageTotal}"
            : $"點擊畫面任意處{action}";
    }

    private void EnsureBuilt()
    {
        if (_built)
            return;

        _built = true;

        Image pageImage = GetComponent<Image>();
        Font font = _font != null ? _font : UiFonts.Regular;
        _motionRoot = CreateRect("MotionRoot", transform);
        SetStretch(_motionRoot);

        if (IsPictureMode(pageImage))
        {
            BuildPictureContent(pageImage, font);
            return;
        }

        // 文字卡片模式：這個物件本身的 Image 當作全螢幕暗色遮罩，同時負責擋住底下的點擊
        if (pageImage == null)
            pageImage = gameObject.AddComponent<Image>();

        pageImage.sprite = null;
        pageImage.color = _dimColor;

        BuildCard(font);
        RefreshHint();
    }

    private bool IsPictureMode(Image pageImage)
    {
        switch (_layout)
        {
            case PageLayout.TextCard:
                return false;
            case PageLayout.PictureOnly:
                return true;
            default:
                return pageImage != null && !IsPlaceholderSprite(pageImage.sprite);
        }
    }

    // 頁面原本的 Image 預設是 Unity 內建的 Background 底圖（綠色佔位用），不算「自己的圖」
    private bool IsPlaceholderSprite(Sprite sprite)
    {
        return sprite == null || sprite == _cardSprite || sprite.name == "Background";
    }

    private void BuildPictureContent(Image pageImage, Font font)
    {
        if (pageImage == null)
            pageImage = gameObject.AddComponent<Image>();

        Sprite pageSprite = pageImage.sprite;
        Color pageColor = pageImage.color;
        Image.Type pageImageType = pageImage.type;
        bool preserveAspect = pageImage.preserveAspect;
        bool fillCenter = pageImage.fillCenter;
        Image.FillMethod fillMethod = pageImage.fillMethod;
        float fillAmount = pageImage.fillAmount;
        bool fillClockwise = pageImage.fillClockwise;
        int fillOrigin = pageImage.fillOrigin;
        float pixelsPerUnitMultiplier = pageImage.pixelsPerUnitMultiplier;
        Material pageMaterial = pageImage.material;

        pageImage.sprite = null;
        pageImage.color = _dimColor;
        pageImage.type = Image.Type.Simple;
        pageImage.raycastTarget = true;

        if (pageSprite != null)
        {
            RectTransform artworkRect = CreateRect("Artwork", _motionRoot);
            SetStretch(artworkRect);

            Image artwork = artworkRect.gameObject.AddComponent<Image>();
            artwork.sprite = pageSprite;
            artwork.color = pageColor;
            artwork.type = pageImageType;
            artwork.preserveAspect = preserveAspect;
            artwork.fillCenter = fillCenter;
            artwork.fillMethod = fillMethod;
            artwork.fillAmount = fillAmount;
            artwork.fillClockwise = fillClockwise;
            artwork.fillOrigin = fillOrigin;
            artwork.pixelsPerUnitMultiplier = pixelsPerUnitMultiplier;
            artwork.material = pageMaterial;
            artwork.raycastTarget = false;
        }

        BuildPictureHint(font, _motionRoot);
    }

    // 圖片模式：圖片和提示文字一起移動，頁面根物件則保持為固定遮罩。
    private void BuildPictureHint(Font font, Transform parent)
    {
        if (!_showHintOnPicture)
            return;

        _hintText = CreateText("Hint", parent, string.Empty, _hintFontSize,
            TextAnchor.LowerCenter, Color.white, font);
        _hintText.fontStyle = FontStyle.Bold;

        Outline outline = _hintText.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.9f);
        outline.effectDistance = new Vector2(2f, -2f);

        RectTransform hintRect = _hintText.rectTransform;
        hintRect.anchorMin = new Vector2(0.5f, 0f);
        hintRect.anchorMax = new Vector2(0.5f, 0f);
        hintRect.pivot = new Vector2(0.5f, 0f);
        hintRect.anchoredPosition = new Vector2(0f, 24f);
        hintRect.sizeDelta = new Vector2(900f, 50f);

        RefreshHint();
    }

    // 紙張滿版、左邊相片、右邊標題和內文；沒有圖的頁文字用整張紙的寬度
    private void BuildCard(Font font)
    {
        RectTransform sheet = CreateRect("Sheet", _motionRoot);
        SetCentered(sheet, new Vector2(SheetWidth, SheetHeight));
        CreateImage("Paper", sheet, Resources.Load<Sprite>("Ui/Tutorial/教學紙"), new Vector2(SheetWidth, SheetHeight));

        float left = WideLeft;
        float right = WideRight;
        if (_image != null)
        {
            left = TextLeft;
            right = TextRight;

            RectTransform photo = CreateImage("Photo", sheet,
                Resources.Load<Sprite>("Ui/Tutorial/教學相片紙"), new Vector2(600f, 486f));
            photo.anchoredPosition = new Vector2(-397f, 16f);
            photo.localRotation = Quaternion.Euler(0f, 0f, 1.3f);

            RectTransform picture = CreateImage("Image", photo, _image, new Vector2(524f, 393f));
            picture.anchoredPosition = new Vector2(-3f, 6f);
            picture.GetComponent<Image>().preserveAspect = true;
        }

        BuildTitle(sheet, left, right);

        RectTransform divider = CreateImage("Divider", sheet, null, Vector2.zero);
        divider.GetComponent<Image>().color = DividerColor;
        PlaceTopLeft(divider, left - 4f, 344f, Mathf.Min(right, 1616f) - left + 4f, 3f);

        BuildBody(sheet, _font != null ? _font : UiFonts.Bold, left, right - left);

        _hintText = CreateText("Hint", sheet, string.Empty, _hintFontSize, TextAnchor.MiddleCenter, HintColor, font);
        PlaceTopLeft(_hintText.rectTransform, 460f, 835f, 1000f, 50f);
    }

    private void BuildTitle(RectTransform sheet, float left, float right)
    {
        string content = _title ?? string.Empty;
        Font font = UiFonts.Bold;

        // 標題太長就整行等比縮小
        float width = content.Length == 0
            ? 0f
            : Measure(font, content.Substring(0, 1), TitleCapSize) + Measure(font, content.Substring(1), TitleSize);
        float scale = Mathf.Min(1f, (right - left) / Mathf.Max(1f, width));
        int capSize = Mathf.FloorToInt(TitleCapSize * scale);
        int size = Mathf.FloorToInt(TitleSize * scale);

        string rich = content.Length == 0
            ? string.Empty
            : $"<size={capSize}><color=#741A1A>{content.Substring(0, 1)}</color></size>{content.Substring(1)}";

        Text title = CreateText("Title", sheet, rich, size, TextAnchor.LowerLeft, Ink, font);
        PlaceTopLeft(title.rectTransform, left, 200f, right - left, 138f);
    }

    private void BuildBody(RectTransform sheet, Font font, float left, float width)
    {
        string[] paragraphs = (_body ?? string.Empty).Replace("\r", string.Empty).Split('\n');
        var lines = new List<string>();
        int size = BodySize;

        // 放不下、或再小一點就能不必折行時，字縮小（最小 28）
        for (; size >= MinBodySize; size--)
        {
            lines.Clear();
            bool avoidableWrap = false;
            foreach (string paragraph in paragraphs)
            {
                float natural = Measure(font, paragraph, size);
                avoidableWrap |= natural > width && natural * MinBodySize / size <= width;
                Wrap(font, paragraph, size, width, lines);
            }

            if (size == MinBodySize || (!avoidableWrap && lines.Count * size * LinePitch <= BodyHeight))
                break;
        }

        Text body = CreateText("Body", sheet, string.Join("\n", lines), size, TextAnchor.UpperLeft, Ink, font);
        body.lineSpacing = LinePitch * font.fontSize / Mathf.Max(1f, font.lineHeight);
        PlaceTopLeft(body.rectTransform, left, BodyTop, width, BodyHeight);
    }

    // 自己斷行：標點不會跑到行首
    private static void Wrap(Font font, string paragraph, int size, float width, List<string> result)
    {
        var line = new StringBuilder();
        float used = 0f;

        foreach (string token in UiDropCapText.Tokens(paragraph))
        {
            float tokenWidth = Measure(font, token, size);
            if (line.Length > 0 && used + tokenWidth > width)
            {
                result.Add(line.ToString().TrimEnd());
                line.Length = 0;
                used = 0f;
            }

            line.Append(token);
            used += tokenWidth;
        }

        result.Add(line.ToString().TrimEnd());
    }

    private static float Measure(Font font, string text, int size)
    {
        font.RequestCharactersInTexture(text, size);

        float width = 0f;
        foreach (char c in text)
        {
            if (font.GetCharacterInfo(c, out CharacterInfo info, size))
                width += info.advance;
        }

        return width;
    }

    private RectTransform CreateRect(string objectName, Transform parent)
    {
        GameObject go = new GameObject(objectName, typeof(RectTransform));
        go.layer = gameObject.layer;
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        return rect;
    }

    private RectTransform CreateImage(string objectName, Transform parent, Sprite sprite, Vector2 size)
    {
        RectTransform rect = CreateRect(objectName, parent);
        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.raycastTarget = false;
        SetCentered(rect, size);
        return rect;
    }

    private Text CreateText(string objectName, Transform parent, string content, int fontSize,
        TextAnchor alignment, Color color, Font font)
    {
        RectTransform rect = CreateRect(objectName, parent);
        Text text = rect.gameObject.AddComponent<Text>();
        text.font = font;
        text.text = content;
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.color = color;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        return text;
    }

    private static void PlaceTopLeft(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
    }

    private static void SetCentered(RectTransform rect, Vector2 size)
    {
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = size;
    }

    private static void SetStretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = Vector2.zero;
    }
}
