using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 敵人頭上的資訊：意圖圓框和數字牌、左端挖圓弧的血條、平行四邊形韌性、護盾藍框和護盾數字。
/// 只讀取資料、不改戰鬥。由 <see cref="EnemyHealthBarUI"/> 自動掛上，prefab 上原本的 Slider 只拿來找畫布和位置。
/// 座標用示意圖的單位（意圖圓心是原點，1 單位＝世界 0.01）。
/// </summary>
[DisallowMultipleComponent]
public class EnemyHudView : MonoBehaviour
{
    private const float Unit = 0.01f;

    // 血條：刻度起點（圓弧最凹處）到右端
    private const float Zero = 32.5f;
    private const float Right = 243f;
    private const float Cut = 32.5f;          // 左端圓弧半徑＝意圖圓框 27 + 縫 5.5
    private const float BarTop = 20.5f;
    private const float BarBottom = -3.5f;
    private const float PoiseTop = -10.5f;
    private const float PoiseBottom = -20.5f;
    private const float PoiseStart = 30f;
    private const float Edge = 1.8f;          // 每個零件的深色邊

    // 護盾藍框：離血條 3.4、粗 2.6
    private const float FrameGap = 3.4f;
    private const float FrameWidth = 2.6f;
    private const float FrameTop = BarTop + FrameGap + FrameWidth * 0.5f;
    private const float FrameBottom = BarBottom - FrameGap - FrameWidth * 0.5f;
    private const float FrameRight = Right + FrameGap + FrameWidth * 0.5f;
    private const float FrameStartTop = 28f;
    private const float FrameStartBottom = 35f;
    private const float ShieldRowY = 36f;

    private const float HudLeft = -30f;       // 整組的左右邊
    private const float HudRight = 250f;

    // 干擾小標籤：直排在意圖圓框左邊，不擋意圖數字和血條
    private const float TagX = -58f;
    private const float TagTop = 12f;
    private const float TagWidth = 48f;
    private const float TagHeight = 22f;
    private const float TagSpacing = 26f;

    // 負面狀態：固定 6 格排得進血條寬度
    private const int DebuffCount = 6;
    private const float DebuffSize = 40f;
    private const float DebuffSpacing = 4f;

    private static readonly Color32 Dark = UiPaint.Hex(0x170F2E);
    private static readonly Color32 ShadowInk = UiPaint.Hex(0x120C2B, 0.34f);
    private static readonly Color32 Red = UiPaint.Hex(0xC62A28);
    private static readonly Color32 RedLight = UiPaint.Hex(0xE05848);
    private static readonly Color32 RedEmpty = UiPaint.Hex(0x4A1420);
    private static readonly Color32 RedLoss = UiPaint.Hex(0x6E1A24);
    private static readonly Color32 Cream = UiPaint.Hex(0xF7E6CC);
    private static readonly Color32 Gold = UiPaint.Hex(0xDDB52A);
    private static readonly Color32 GoldLight = UiPaint.Hex(0xF2D566);
    private static readonly Color32 PoiseEmpty = UiPaint.Hex(0x3B3140);
    private static readonly Color32 Blue = UiPaint.Hex(0x7FC0FF);
    private static readonly Color32 Bronze = UiPaint.Hex(0xD9A45F);
    private static readonly Color32 BronzeDeep = UiPaint.Hex(0x5A3C1C);
    private static readonly Color32 PlateFill = UiPaint.Hex(0x2A1006);

    public static readonly List<EnemyHudView> Active = new List<EnemyHudView>();

    private EnemyHealthBarUI bar;
    private CombatActor actor;
    private EnemyPoise poise;
    private EnemyCombatAI ai;

    private RectTransform root;
    private Vector2 homePosition;   // 沒有讓位時的位置
    private UiPaint back;       // 血條、韌性、護盾框
    private UiPaint intent;     // 意圖圓框
    private UiPaint plate;      // 數字牌（蓋在圖示下緣）
    private UiPaint top;        // 碎片
    private RectTransform iconSlot;
    private Text hpText;
    private Text shieldText;
    private Text intentText;
    private Text forecastText;
    private GameObject shieldArea;
    private GameObject textIntentArea;  // 沒有圖示、只用文字的意圖（圖示還沒做好的蓄力）

    private float shownHp;
    private int lossPreview;
    private int poisePreview;
    private float plateWidth = 46f;
    private bool intentVisible;

    private int lastShield;
    private float shownShield;      // 藍框目前代表的護盾量
    private float shieldFrom;
    private float hitTime = 9f;     // 被打掉護盾後過了幾秒
    private float expireTime = 9f;  // 回合結束自然清掉後過了幾秒
    private bool expired;

    private int stateHash;

    private class Tag
    {
        public GameObject root;
        public Text text;
        public System.Func<TooltipContent> content;
    }

    private readonly List<Tag> tags = new List<Tag>();
    private readonly List<(string label, System.Func<TooltipContent> content)> wantedTags = new List<(string, System.Func<TooltipContent>)>();

    /// <summary>血條含護盾數字的範圍，目標箭頭要排在它上面</summary>
    public RectTransform Bounds { get; private set; }

    public CombatActor Actor => actor;
    /// <summary>意圖圖示和數字佔的範圍（教學高亮用）</summary>
    public RectTransform IntentRect => textIntentArea != null ? (RectTransform)textIntentArea.transform : null;
    /// <summary>血條、韌性格（教學高亮用）；沒有韌性的敵人 PoiseRect 是 null</summary>
    public RectTransform HpRect { get; private set; }
    public RectTransform PoiseRect { get; private set; }

    public void Bind(EnemyHealthBarUI source)
    {
        bar = source;
        actor = source.enemyActor;
        poise = GetComponent<EnemyPoise>();
        ai = GetComponent<EnemyCombatAI>();
        if (ai == null)
            ai = GetComponentInParent<EnemyCombatAI>();

        Build();
        actor.OnShieldExpired += HandleShieldExpired;
        lastShield = actor.shield;
        shownShield = lastShield;
        shownHp = actor.currentHp;
    }

    private void OnEnable()
    {
        Active.Add(this);
    }

    private void OnDisable()
    {
        Active.Remove(this);
    }

    private void OnDestroy()
    {
        if (actor != null)
            actor.OnShieldExpired -= HandleShieldExpired;
    }

    private void HandleShieldExpired(int amount)
    {
        expired = true;
    }

    /// <summary>畫線預覽：這一筆放開後會掉的血和削掉的韌性</summary>
    public void SetForecast(int hpLoss, int poiseLoss)
    {
        lossPreview = Mathf.Max(0, hpLoss);
        poisePreview = Mathf.Max(0, poiseLoss);
        if (forecastText == null)
            return;

        forecastText.gameObject.SetActive(lossPreview > 0);
        forecastText.text = "-" + lossPreview;
        forecastText.color = CombatPalette.Damage;
    }

    // ---- 建立 ----

    private void Build()
    {
        RectTransform barRect = (RectTransform)bar.hpSlider.transform;
        Canvas canvas = barRect.GetComponentInParent<Canvas>();
        CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
        if (scaler != null)
            scaler.dynamicPixelsPerUnit = 1f;

        root = UiPaint.Node("Hud", canvas.transform);
        root.anchoredPosition = barRect.anchoredPosition + new Vector2(-1.08f, -0.07f);
        root.localScale = Vector3.one * Unit;
        homePosition = root.anchoredPosition;

        back = UiPaint.Create("Bars", root, DrawBars);
        hpText = UiPaint.Label("Hp", root, new Vector2((Zero + Right) * 0.5f, (BarTop + BarBottom) * 0.5f), 21f,
            UiPaint.Hex(0xF7E6CC), UiPaint.Hex(0x2A1238));
        shieldText = UiPaint.Label("Shield", root, new Vector2(43f, ShieldRowY), 19f,
            UiPaint.Hex(0xBFE0FF), Dark, TextAnchor.MiddleLeft);
        forecastText = UiPaint.Label("Forecast", root, new Vector2(Right, ShieldRowY + 2f), 25f,
            CombatPalette.Damage, Dark, TextAnchor.MiddleRight);
        forecastText.gameObject.SetActive(false);

        intent = UiPaint.Create("Intent", root, DrawIntent);
        BuildIcons();
        plate = UiPaint.Create("Plate", root, DrawPlate);
        intentText = UiPaint.Label("IntentNumber", root, new Vector2(0f, -28.5f), 19f, CombatPalette.Damage, PlateFill);
        top = UiPaint.Create("Shards", root, DrawShards);

        // 懸浮說明的範圍
        HpRect = (RectTransform)Area("HpArea", new Vector2((Zero + Right) * 0.5f, (BarTop + BarBottom) * 0.5f), new Vector2(Right - Zero, BarTop - BarBottom),
            () => ai != null ? CombatTooltips.ForEnemyOverview(ai) : null).transform;
        GameObject poiseArea = Area("PoiseArea", new Vector2((PoiseStart + Right) * 0.5f, (PoiseTop + PoiseBottom) * 0.5f), new Vector2(Right - PoiseStart, PoiseTop - PoiseBottom + 4f),
            () => CombatTooltips.ForPoise(poise));
        PoiseRect = poise != null ? (RectTransform)poiseArea.transform : null;
        shieldArea = Area("ShieldArea", new Vector2(52f, ShieldRowY), new Vector2(52f, 22f), () => CombatTooltips.ForShield(actor));

        textIntentArea = Area("TextIntentArea", new Vector2(0f, -6f), new Vector2(58f, 68f),
            () => ai != null ? CombatTooltips.ForIntent(ai, ai.CurrentAction) : null);
        textIntentArea.SetActive(false);

        Bounds = UiPaint.Node("Bounds", root, new Vector2((Right - 29f) * 0.5f, 10f), new Vector2(Right + 29f, 78f));

        PlaceDebuffs(canvas);

        bar.hpSlider.gameObject.SetActive(false);
        if (bar.poiseSlider != null)
            bar.poiseSlider.gameObject.SetActive(false);
    }

    private GameObject Area(string name, Vector2 position, Vector2 size, System.Func<TooltipContent> content)
    {
        RectTransform rect = UiPaint.Node(name, root, position, size);
        TooltipTrigger.Attach(rect.gameObject, content);
        return rect.gameObject;
    }

    // 意圖圖示收進圓形遮罩裡；素材自帶的青色外圈剛好被裁掉，外框改用程式畫的古銅圈
    private void BuildIcons()
    {
        UiPaint mask = UiPaint.Create("IconMask", root, paint => paint.Disc(UiPaint.Hex(0x64211C), Vector2.zero, 23f));
        iconSlot = mask.rectTransform;
        iconSlot.sizeDelta = new Vector2(46f, 46f);
        mask.gameObject.AddComponent<Mask>().showMaskGraphic = true;

        List<GameObject> icons = new List<GameObject> { bar.attackIntent, bar.protectIntent };
        if (ai != null && ai.actionSequence != null)
        {
            foreach (EnemyActionStep step in ai.actionSequence)
            {
                if (step == null || step.intentIcon == null)
                    continue;

                icons.Add(step.intentIcon);
                EnemyActionStep captured = step;
                TooltipTrigger.Attach(step.intentIcon, () => CombatTooltips.ForIntent(ai, captured));
            }
        }

        foreach (GameObject icon in icons)
        {
            if (icon == null || !(icon.transform is RectTransform rect))
                continue;

            rect.SetParent(iconSlot, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(54f, 54f);
            rect.localScale = Vector3.one;
            rect.localRotation = Quaternion.identity;
        }
    }

    // 整排左緣對齊血條左端、排在韌性下面；固定大小，加新的狀態時原本的不會移動
    private void PlaceDebuffs(Canvas canvas)
    {
        if (!(bar.debuffContainer is RectTransform container))
            return;

        float width = DebuffCount * DebuffSize + (DebuffCount - 1) * DebuffSpacing;
        float scale = (Right - Zero) / width;
        container.SetParent(root, false);
        container.anchorMin = container.anchorMax = new Vector2(0.5f, 0.5f);
        container.pivot = new Vector2(0f, 1f);
        container.sizeDelta = new Vector2(width, DebuffSize + 1f);
        container.localScale = Vector3.one * scale;
        container.anchoredPosition = new Vector2(Zero, PoiseBottom - 5f);
    }

    // ---- 更新 ----

    private void LateUpdate()
    {
        if (actor == null || root == null)
            return;

        shownHp = Mathf.MoveTowards(shownHp, actor.currentHp, Mathf.Max(bar.smoothSpeed, actor.maxHp * 0.8f) * Time.deltaTime);
        hpText.text = actor.currentHp + "/" + actor.maxHp;

        UpdateShield();
        UpdateIntent();
        UpdateTags();
        AvoidOverlap();

        int poiseNow = poise != null ? poise.CurrentPoise : 0;
        int poiseMax = poise != null ? poise.MaxPoise : 0;
        int hash = System.HashCode.Combine(shownHp, actor.maxHp, poiseNow, poiseMax, lossPreview, poisePreview, shownShield, expireTime);
        if (hash != stateHash || hitTime < 0.6f)
        {
            stateHash = hash;
            back.SetVerticesDirty();
            top.SetVerticesDirty();
        }
    }

    private void UpdateShield()
    {
        int shield = actor.shield;
        hitTime += Time.deltaTime;
        expireTime = Mathf.Min(9f, expireTime + Time.deltaTime);

        if (shield != lastShield)
        {
            if (shield > lastShield)
            {
                shownShield = shield;
                hitTime = 9f;
                expireTime = 9f;
            }
            else if (expired && shield <= 0)
            {
                shieldFrom = shownShield;
                expireTime = 0f;    // 淡出，藍框維持原長度
                hitTime = 9f;
            }
            else
            {
                shieldFrom = lastShield;
                hitTime = 0f;
                expireTime = 9f;
                shownShield = shield;
            }

            lastShield = shield;
            back.SetVerticesDirty();
            top.SetVerticesDirty();
        }

        expired = false;
        if (shield <= 0 && expireTime >= 0.3f && expireTime < 9f)
        {
            shownShield = 0f;
            expireTime = 9f;
            back.SetVerticesDirty();
        }

        bool fading = shield <= 0 && expireTime < 0.3f;
        bool breaking = shield <= 0 && hitTime < 0.2f;
        bool show = shield > 0 || fading || breaking;
        shieldText.gameObject.SetActive(show);
        shieldArea.SetActive(shield > 0);
        if (!show)
            return;

        shieldText.text = shield > 0 || breaking ? shield.ToString() : Mathf.RoundToInt(shieldFrom).ToString();
        Color color = shieldText.color;
        color.a = fading ? 1f - expireTime / 0.3f : 1f;
        shieldText.color = color;
    }

    private void UpdateIntent()
    {
        bool visible = false;
        for (int i = 0; i < iconSlot.childCount && !visible; i++)
            visible = iconSlot.GetChild(i).gameObject.activeSelf;

        EnemyActionStep step = ai != null ? ai.CurrentAction : null;
        bool textOnly = step != null && step.actionType == EnemyActionType.Charge && step.intentIcon == null;
        visible |= textOnly;
        textIntentArea.SetActive(textOnly);
        string label = string.Empty;
        if (visible && step != null)
        {
            IntentInfo info = ai.DescribeIntent(step);
            label = info.label;
            intentText.color = ColorFor(info.type);
        }

        intentText.text = label;
        float width = label.Length > 0 ? Mathf.Max(46f, intentText.preferredWidth / 3f + 18f) : 0f;
        if (visible != intentVisible || !Mathf.Approximately(width, plateWidth))
        {
            intentVisible = visible;
            plateWidth = width;
            intent.SetVerticesDirty();
            plate.SetVerticesDirty();
        }

        // 沒有任何意圖圖示時整個收起來（圖示的開關由 EnemyHealthBarUI 控制）
        iconSlot.gameObject.SetActive(visible);
    }

    // 這回合有哪些干擾：只掛在場上的那一隻
    private void UpdateTags()
    {
        wantedTags.Clear();
        if (ai != null && ai.IsOnStage)
            CombatTooltips.CollectInterferenceTags(ai, wantedTags);

        for (int i = 0; i < wantedTags.Count; i++)
        {
            if (i == tags.Count)
                tags.Add(CreateTag(i));

            tags[i].root.SetActive(true);
            tags[i].text.text = wantedTags[i].label;
            tags[i].content = wantedTags[i].content;
        }

        for (int i = wantedTags.Count; i < tags.Count; i++)
            tags[i].root.SetActive(false);
    }

    private Tag CreateTag(int index)
    {
        Vector2 position = new Vector2(TagX, TagTop - TagSpacing * index);
        Tag tag = new Tag();

        UiPaint paint = UiPaint.Create("Tag", root, p =>
        {
            p.Fill(ShadowInk, UiPaint.Hexagon(Vector2.zero, TagWidth, TagHeight, 6f, 3f), new Vector2(1.5f, -3f));
            p.Fill(BronzeDeep, UiPaint.Hexagon(Vector2.zero, TagWidth, TagHeight, 6f, 3f));
            p.Fill(Bronze, UiPaint.Hexagon(Vector2.zero, TagWidth - 2.4f, TagHeight - 2.2f, 5.4f, 2.6f));
            p.Fill(PlateFill, UiPaint.Hexagon(Vector2.zero, TagWidth - 7f, TagHeight - 6.4f, 4.2f, 2f));
        });
        paint.rectTransform.anchoredPosition = position;
        paint.rectTransform.sizeDelta = new Vector2(TagWidth, TagHeight);
        tag.root = paint.gameObject;
        tag.text = UiPaint.Label("Text", paint.rectTransform, Vector2.zero, 15f, Cream, PlateFill);
        TooltipTrigger.Attach(tag.root, () => tag.content?.Invoke()).Priority = true;
        return tag;
    }

    // 等候中的敵人血條如果和場上的疊到，往下讓開（牠的身體就在下面，游標移過去不會跨到前面那隻）。
    // 不管現在有沒有顯示都讓位，指到時才不會跳動
    private void AvoidOverlap()
    {
        root.anchoredPosition = homePosition;

        Camera cam = Camera.main;
        if (cam == null || CombatTargetQuery.IsOnStage(actor) || !CombatTargetQuery.IsAlive(actor))
            return;

        Rect mine = ScreenRect(cam);
        float pixels = mine.width / (HudRight - HudLeft);   // 一個示意圖單位在螢幕上幾像素
        if (pixels <= 0f)
            return;

        float shift = 0f;
        foreach (EnemyHudView other in Active)
        {
            if (other == this || other.root == null || !CombatTargetQuery.IsOnStage(other.actor))
                continue;

            Rect front = other.ScreenRect(cam);
            if (mine.Overlaps(front))
                shift = Mathf.Max(shift, (mine.yMax - front.yMin) / pixels + 4f);
        }

        if (shift > 0f)
            root.anchoredPosition = homePosition + new Vector2(0f, -shift * Unit);
    }

    // 整組資訊在螢幕上佔的範圍（護盾數字、意圖、血條、韌性、有狀態時再往下含狀態列）
    private Rect ScreenRect(Camera cam)
    {
        bool hasDebuff = false;
        if (bar.debuffContainer != null)
        {
            for (int i = 0; i < bar.debuffContainer.childCount && !hasDebuff; i++)
                hasDebuff = bar.debuffContainer.GetChild(i).gameObject.activeSelf;
        }

        Vector3 min = cam.WorldToScreenPoint(root.TransformPoint(new Vector3(HudLeft, hasDebuff ? -60f : -40f)));
        Vector3 max = cam.WorldToScreenPoint(root.TransformPoint(new Vector3(HudRight, 50f)));
        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }

    private static Color ColorFor(EnemyActionType type)
    {
        switch (type)
        {
            case EnemyActionType.Defense: return CombatPalette.Shield;
            case EnemyActionType.Heal: return CombatPalette.Heal;
            case EnemyActionType.Empower:
            case EnemyActionType.Charge: return CombatPalette.Keyword;
            default: return CombatPalette.Damage;
        }
    }

    // ---- 畫圖 ----

    // 血條形狀：左端是以意圖圓心為中心的圓弧，右端圓角。grow 是往外長多少（畫深色邊用）
    private static void BarShape(float grow, float fillTo, float top, float bottom, List<Vector2> left, List<Vector2> right)
    {
        const float corner = 7f;
        left.Clear();
        right.Clear();

        float t = BarTop + grow;
        float b = BarBottom - grow;
        float r = corner + grow;
        float x = Right + grow;
        float hi = Mathf.Min(top, t);
        float lo = Mathf.Max(bottom, b);

        const int steps = 24;
        for (int i = 0; i <= steps; i++)
        {
            // 兩端取樣密一點，圓角才順
            float k = 0.5f - 0.5f * Mathf.Cos(i / (float)steps * Mathf.PI);
            float y = Mathf.Lerp(hi, lo, k);
            float radius = Cut - grow;
            float l = Mathf.Sqrt(Mathf.Max(0f, radius * radius - y * y));

            float over = Mathf.Max(y - (t - r), (b + r) - y);
            float edge = over > 0f ? x - r + Mathf.Sqrt(Mathf.Max(0f, r * r - over * over)) : x;
            left.Add(new Vector2(l, y));
            right.Add(new Vector2(Mathf.Clamp(fillTo, l, edge), y));
        }
    }

    private float XOf(float value, float max)
    {
        return Mathf.Lerp(Zero, Right, max > 0f ? Mathf.Clamp01(value / max) : 0f);
    }

    private readonly List<Vector2> lefts = new List<Vector2>();
    private readonly List<Vector2> rights = new List<Vector2>();

    private void Bar(UiPaint p, Color32 tint, float grow, float fillTo, float top = 99f, float bottom = -99f, Vector2 offset = default)
    {
        BarShape(grow, fillTo, top, bottom, lefts, rights);
        p.Strip(tint, lefts, rights, offset);
    }

    private void DrawBars(UiPaint p)
    {
        Vector2 shadow = new Vector2(1.5f, -3f);
        Bar(p, ShadowInk, 0f, Right + 20f, offset: shadow);
        Bar(p, Dark, 0f, Right + 20f);
        Bar(p, RedEmpty, -Edge, Right + 20f);

        float max = actor.maxHp;
        float current = XOf(shownHp, max);
        if (shownHp > 0f)
        {
            float solid = lossPreview > 0 ? XOf(shownHp - lossPreview, max) : current;
            if (lossPreview > 0)
                Bar(p, RedLoss, -Edge, current);
            if (solid > Zero + 0.01f)
            {
                Bar(p, Red, -Edge, solid);
                Bar(p, RedLight, -Edge, solid, BarTop - Edge, BarTop - 8f);
            }

            if (lossPreview > 0)
            {
                float x = Mathf.Max(solid, Zero + 1f);
                p.Line(Cream, 2.2f, new[] { new Vector2(x, BarTop - Edge - 0.5f), new Vector2(x, BarBottom + Edge + 0.5f) }, round: false);
            }
        }

        DrawPoise(p, shadow);
        DrawShieldFrame(p, max);
        DrawShieldIcon(p);
    }

    private void DrawPoise(UiPaint p, Vector2 shadow)
    {
        if (poise == null)
            return;

        int count = Mathf.Max(1, poise.MaxPoise);
        float cell = (Right - PoiseStart) / count;
        for (int i = 0; i < count; i++)
        {
            Cell(p, ShadowInk, i, count, cell, 0f, shadow);
            Cell(p, Dark, i, count, cell, 0f);

            bool has = i < poise.CurrentPoise;
            bool cut = has && i >= poise.CurrentPoise - poisePreview;
            if (cut)
            {
                Cell(p, Cream, i, count, cell, -Edge);
                Cell(p, PoiseEmpty, i, count, cell, -Edge - 1.6f);
            }
            else
            {
                Cell(p, has ? Gold : PoiseEmpty, i, count, cell, -Edge);
                if (has)
                    Cell(p, GoldLight, i, count, cell, -Edge, default, 0.55f);
            }
        }
    }

    // 平行四邊形格子：第一格左邊跟著圓弧，最後一格右邊是直的，只有格子之間是斜的
    private void Cell(UiPaint p, Color32 tint, int i, int count, float cell, float grow, Vector2 offset = default, float lowerLimit = 0f)
    {
        const float slant = 3.5f;
        const float gap = 1.5f;
        float t = PoiseTop + grow;
        float b = PoiseBottom - grow;
        float bottomY = lowerLimit > 0f ? Mathf.Lerp(t, b, 1f - lowerLimit) : b;

        lefts.Clear();
        rights.Clear();
        const int steps = 6;
        for (int s = 0; s <= steps; s++)
        {
            float y = Mathf.Lerp(t, bottomY, s / (float)steps);
            float k = Mathf.InverseLerp(PoiseBottom, PoiseTop, y);   // 0 下緣、1 上緣
            float lean = Mathf.LerpUnclamped(-slant, slant, k);
            float radius = Cut - grow;

            float l = i == 0
                ? Mathf.Sqrt(Mathf.Max(0f, radius * radius - y * y))
                : PoiseStart + cell * i + lean + gap - grow;
            float r = i == count - 1
                ? Right + grow
                : PoiseStart + cell * (i + 1) + lean - gap + grow;
            lefts.Add(new Vector2(l, y));
            rights.Add(new Vector2(Mathf.Max(l, r), y));
        }

        p.Strip(tint, lefts, rights, offset);
    }

    private void DrawShieldFrame(UiPaint p, float max)
    {
        bool fading = actor.shield <= 0 && expireTime < 0.3f;
        float amount = shownShield;
        if (amount <= 0f || max <= 0f)
            return;

        float alpha = fading ? 1f - expireTime / 0.3f : 1f;
        float end = XOf(amount, max);
        bool full = amount >= max;
        Color32 line = hitTime < 0.12f ? UiPaint.Hex(0xFFFFFF) : Blue;

        if (full)
        {
            const float corner = 7f;
            float r = corner + FrameGap + FrameWidth * 0.5f;
            List<Vector2> path = new List<Vector2> { new Vector2(FrameStartTop, FrameTop) };
            path.AddRange(UiPaint.Arc(new Vector2(FrameRight - r, FrameTop - r), r, -90f, 0f));
            path.AddRange(UiPaint.Arc(new Vector2(FrameRight - r, FrameBottom + r), r, 0f, 90f));
            path.Add(new Vector2(FrameStartBottom, FrameBottom));
            p.Line(UiPaint.Fade(Dark, alpha), FrameWidth + 2.4f, path, round: false);
            p.Line(UiPaint.Fade(line, alpha), FrameWidth, path, round: false);
            return;
        }

        FrameLine(p, FrameStartTop, end, FrameTop, line, alpha);
        FrameLine(p, FrameStartBottom, end, FrameBottom, line, alpha);
    }

    // 護盾數字前面的小盾牌，左緣對齊藍線起點
    private void DrawShieldIcon(UiPaint p)
    {
        if (!shieldText.gameObject.activeSelf)
            return;

        float alpha = shieldText.color.a;
        Vector2 center = new Vector2(FrameStartTop + 6f, ShieldRowY);
        p.Fill(UiPaint.Fade(Dark, alpha), UiPaint.Shield(center, 0.68f));
        p.Fill(UiPaint.Hex(0x5B9BE6, alpha), UiPaint.Shield(center, 0.55f));
    }

    private static void FrameLine(UiPaint p, float from, float to, float y, Color32 line, float alpha)
    {
        if (to <= from + 1f)
            return;

        p.Line(UiPaint.Fade(Dark, alpha), FrameWidth + 2.4f, new[] { new Vector2(from - 1f, y), new Vector2(to + 1f, y) }, round: false);
        p.Line(UiPaint.Fade(line, alpha), FrameWidth, new[] { new Vector2(from, y), new Vector2(to, y) }, round: false);
    }

    // 被打掉的那段藍框散成小菱形光點；全部由經過時間算出來，時間一到就沒有東西殘留
    private void DrawShards(UiPaint p)
    {
        if (hitTime >= 0.55f || actor.maxHp <= 0 || shieldFrom <= actor.shield)
            return;

        float from = actor.shield > 0 ? XOf(actor.shield, actor.maxHp) : FrameStartTop;
        float to = XOf(shieldFrom, actor.maxHp);
        float progress = Mathf.Clamp01((hitTime - 0.05f) / 0.45f);
        if (progress <= 0f || to - from < 0.5f)
            return;

        int count = Mathf.Clamp(Mathf.CeilToInt((to - from) / 9f), 2, 30);
        for (int side = 0; side < 2; side++)
        {
            float y = side == 0 ? FrameTop : FrameBottom;
            float direction = side == 0 ? 1f : -1f;
            for (int i = 0; i < count; i++)
            {
                float x = Mathf.Lerp(from, to, (i + 0.5f) / count);
                Shard(p, new Vector2(x, y), direction, progress, i + side * 37);
            }
        }
    }

    private static void Shard(UiPaint p, Vector2 origin, float direction, float progress, int seed)
    {
        float eased = 1f - (1f - progress) * (1f - progress);
        float a = Noise(seed, 1);
        float b = Noise(seed, 2);
        Vector2 position = origin + new Vector2((a - 0.5f) * 22f * eased, direction * (5f + 12f * b) * eased - 10f * progress * progress);
        float z = (1.6f + 1.8f * Noise(seed, 3)) * (1f - progress * 0.75f);
        Color32 tint = UiPaint.Fade(UiPaint.Hex(seed % 2 == 0 ? 0xEAF7FF : 0x8FCBFF), 1f - progress * progress);
        p.Fill(tint, new[]
        {
            position + new Vector2(0f, z * 1.3f), position + new Vector2(-z, 0f),
            position + new Vector2(0f, -z * 1.3f), position + new Vector2(z, 0f)
        });
    }

    private static float Noise(int i, int k)
    {
        return Mathf.Repeat(Mathf.Sin(i * 127.1f + k * 311.7f) * 43758.5453f, 1f);
    }

    private void DrawIntent(UiPaint p)
    {
        if (!intentVisible)
            return;

        Vector2 shadow = new Vector2(1.5f, -3f);
        p.Disc(ShadowInk, shadow, 29f);
        p.Disc(Dark, Vector2.zero, 29f);
        p.Disc(BronzeDeep, Vector2.zero, 27.5f);
        p.Disc(Bronze, Vector2.zero, 26.3f);
        p.Disc(PlateFill, Vector2.zero, 23.8f);
    }

    private void DrawPlate(UiPaint p)
    {
        if (!intentVisible || plateWidth <= 0f)
            return;

        Vector2 center = new Vector2(0f, -28.5f);
        p.Fill(ShadowInk, UiPaint.Hexagon(center, plateWidth, 22f, 6f, 3f), new Vector2(1.5f, -3f));
        p.Fill(BronzeDeep, UiPaint.Hexagon(center, plateWidth, 22f, 6f, 3f));
        p.Fill(Bronze, UiPaint.Hexagon(center, plateWidth - 2.4f, 19.8f, 5.4f, 2.6f));
        p.Fill(PlateFill, UiPaint.Hexagon(center, plateWidth - 7f, 15.6f, 4.2f, 2f));
    }
}
