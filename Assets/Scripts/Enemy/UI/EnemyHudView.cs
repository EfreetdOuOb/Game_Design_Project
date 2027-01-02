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
    private const float FullRight = 243f;
    private const float ShortRight = 137f;    // 多怪時沒選中的短血條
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
    private const float FrameStartTop = 28f;
    private const float FrameStartBottom = 35f;
    private const float ShieldRowY = 36f;

    private const float HudLeft = -30f;       // 整組的左右邊
    private const float HudMargin = 7f;

    // 干擾圖示：直排在意圖圓框左邊，不擋意圖數字和血條；預告的字接在圖示左邊
    private const float IconX = -48f;
    private const float IconTop = 6f;
    private const float IconSpacing = 36f;
    private const float IconScale = 1.1f;
    private const float PlateRight = IconX - 22f;
    private const float PlateHeight = 22f;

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
    private static readonly Color32 PreviewEdge = UiPaint.Hex(0xFF9F4A);
    private static readonly Color32 PreviewDeep = UiPaint.Hex(0x8A2A1A);

    public static readonly List<EnemyHudView> Active = new List<EnemyHudView>();

    private float right = FullRight;     // 血條右端
    private float FrameRight => right + FrameGap + FrameWidth * 0.5f;
    private float HudRight => right + HudMargin;
    private GestureCombatActionHandler handler;
    private RectTransform poiseRect;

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

    private class Ability
    {
        public GameObject root;
        public UiPaint icon;
        public UiPaint plate;
        public Text title;
        public Text sub;
        public BoardInterference.Kind kind;
        public bool planned;
        public float plateWidth;
    }

    private readonly List<Ability> abilities = new List<Ability>();
    private readonly List<BoardInterference.Kind> abilityKinds = new List<BoardInterference.Kind>();
    private readonly List<BoardInterference.Kind> plannedKinds = new List<BoardInterference.Kind>();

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

    /// <summary>畫線預覽：這一筆放開後會掉的血、削掉的韌性和上的毒</summary>
    public void SetForecast(int hpLoss, int poiseLoss, int poisonGain = 0)
    {
        lossPreview = Mathf.Max(0, hpLoss);
        poisePreview = Mathf.Max(0, poiseLoss);
        if (forecastText == null)
            return;

        string poison = poisonGain > 0 ? "<color=#9FD43A>毒 +" + poisonGain + "</color>" : string.Empty;
        string loss = lossPreview > 0 ? "-" + lossPreview : string.Empty;
        forecastText.gameObject.SetActive(poisonGain > 0 || lossPreview > 0);
        forecastText.text = poison.Length > 0 && loss.Length > 0 ? poison + "　" + loss : poison + loss;
        forecastText.supportRichText = true;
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
        basePosition = root.anchoredPosition3D;

        back = UiPaint.Create("Bars", root, DrawBars);
        hpText = UiPaint.Label("Hp", root, new Vector2((Zero + right) * 0.5f, (BarTop + BarBottom) * 0.5f), 21f,
            UiPaint.Hex(0xF7E6CC), UiPaint.Hex(0x2A1238));
        shieldText = UiPaint.Label("Shield", root, new Vector2(43f, ShieldRowY), 19f,
            UiPaint.Hex(0xBFE0FF), Dark, TextAnchor.MiddleLeft);
        forecastText = UiPaint.Label("Forecast", root, new Vector2(right, ShieldRowY + 2f), 25f,
            CombatPalette.Damage, Dark, TextAnchor.MiddleRight);
        forecastText.gameObject.SetActive(false);

        intent = UiPaint.Create("Intent", root, DrawIntent);
        BuildIcons();
        plate = UiPaint.Create("Plate", root, DrawPlate);
        intentText = UiPaint.Label("IntentNumber", root, new Vector2(0f, -28.5f), 19f, CombatPalette.Damage, PlateFill);
        top = UiPaint.Create("Shards", root, DrawShards);

        // 懸浮說明的範圍
        HpRect = (RectTransform)Area("HpArea", new Vector2((Zero + right) * 0.5f, (BarTop + BarBottom) * 0.5f), new Vector2(right - Zero, BarTop - BarBottom),
            () => ai != null ? CombatTooltips.ForEnemyOverview(ai) : null).transform;
        GameObject poiseArea = Area("PoiseArea", new Vector2((PoiseStart + right) * 0.5f, (PoiseTop + PoiseBottom) * 0.5f), new Vector2(right - PoiseStart, PoiseTop - PoiseBottom + 4f),
            () => CombatTooltips.ForPoise(poise));
        poiseRect = (RectTransform)poiseArea.transform;
        PoiseRect = poise != null ? (RectTransform)poiseArea.transform : null;
        shieldArea = Area("ShieldArea", new Vector2(52f, ShieldRowY), new Vector2(52f, 22f), () => CombatTooltips.ForShield(actor));

        textIntentArea = Area("TextIntentArea", new Vector2(0f, -6f), new Vector2(58f, 68f),
            () => ai != null ? CombatTooltips.ForIntent(ai, ai.CurrentAction) : null);
        textIntentArea.SetActive(false);

        Bounds = UiPaint.Node("Bounds", root, new Vector2((right - 29f) * 0.5f, 10f), new Vector2(right + 29f, 78f));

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
        float scale = (FullRight - Zero) / width;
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

        UpdateSpot();
        UpdateShield();
        UpdateIntent();
        UpdateAbilities();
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

    /// <summary>螢幕上這一點落在哪隻的意圖和血條上；沒有是 null</summary>
    public static CombatActor ActorAt(Vector2 screen, Camera cam)
    {
        foreach (EnemyHudView view in Active)
        {
            if (view.spreadOut && view.Bounds != null && CombatTargetQuery.IsAlive(view.actor)
                && RectTransformUtility.RectangleContainsScreenPoint(view.Bounds, screen, cam))
                return view.actor;
        }

        return null;
    }

    private bool spreadOut;
    private Vector3 basePosition;   // 單怪時的位置（含前後深度）
    private int row;
    private EnemyTintController body;
    private Collider bodyCollider;

    // 多怪時的排法（720p 像素）
    private const float HeadGap = 50f;          // 資訊原點離頭頂多高
    private const float SelectedHeadGap = 72f;  // 被選中的再高一點，中間放箭頭
    private const float RowGap = 78f;           // 左右會疊到時，後面的往上錯開
    private const float CircleEdge = 0.47f;     // 玩家回合法陣左緣（畫面寬的比例）
    private static readonly float ReferenceViewHeight = 6.72f * Mathf.Tan(27.5f * Mathf.Deg2Rad);

    /// <summary>目前的大小相對單怪時的倍率（多怪時離鏡頭越遠放越大，畫面上一樣大）</summary>
    public float ScreenScale => root != null ? root.localScale.x / Unit : 1f;

    // 多怪戰：資訊跟著各自的頭頂，沒被選中的血條變短
    private void UpdateSpot()
    {
        BattleFormation.Spot spot = default;
        bool wasSpread = spreadOut;
        spreadOut = BattleFormation.Instance != null && BattleFormation.Instance.TryGetSpot(actor, out spot);
        if (!spreadOut)
        {
            // 多怪打到剩一隻：回到單怪的樣子
            if (wasSpread && CombatTargetQuery.IsAlive(actor))
            {
                RaiseCanvas(false);
                SetBarRight(FullRight);
                root.localScale = Vector3.one * Unit;
                homePosition = basePosition;
                root.anchoredPosition3D = basePosition;
            }
            return;
        }

        row = spot.row;
        if (handler == null)
            handler = FindAnyObjectByType<GestureCombatActionHandler>();
        // 沒選中的短血條，指到才展開
        bool expanded = IsSelected || MultiEnemySelection.Hovered == actor;
        SetBarRight(expanded ? FullRight : ShortRight);
        RaiseCanvas(expanded);

        Camera cam = Camera.main;
        if (cam == null || !TryGetStackedAnchor(cam, out Vector3 anchor))
            return;

        // 護盾數字在原點上方，整組不能超出畫面上緣
        anchor.y = Mathf.Min(anchor.y, cam.pixelHeight * (1f - 50f / 720f));
        root.position = cam.ScreenToWorldPoint(anchor);
        root.localScale = Vector3.one
            * (Unit * anchor.z * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / ReferenceViewHeight);
        homePosition = root.anchoredPosition;
    }

    // 自己頭上的位置；左右會疊到前面幾隻時，往牠們「錯開後」的位置再往上疊
    private bool TryGetStackedAnchor(Camera cam, out Vector3 anchor)
    {
        if (!TryGetAnchor(cam, out anchor))
            return false;

        float pixel = cam.pixelHeight / 720f;
        foreach (EnemyHudView other in Active)
        {
            if (other == this || !other.spreadOut || other.row >= row || !CombatTargetQuery.IsAlive(other.actor)
                || !other.TryGetStackedAnchor(cam, out Vector3 front))
                continue;

            // 用沒展開的寬度判斷，指到時整組才不會跳上跳下
            bool overlaps = anchor.x + LeftEdge * pixel < front.x + other.LayoutRight * pixel
                && front.x + other.LeftEdge * pixel < anchor.x + LayoutRight * pixel;
            if (overlaps)
                anchor.y = Mathf.Max(anchor.y, front.y + RowGap * pixel);
        }
        return true;
    }

    // 干擾預告的字牌左緣（沒有預告時等於整組左緣）
    private float PlateLeft
    {
        get
        {
            float left = LeftEdge;
            foreach (Ability ability in abilities)
                if (ability.root.activeSelf && ability.planned)
                    left = Mathf.Min(left, PlateRight - ability.plateWidth - 10f);
            return left;
        }
    }

    // 有干擾圖示時，資訊的左緣是圖示
    private float LeftEdge => abilityKinds.Count > 0 ? IconX - InterferenceIcon.Radius * IconScale : HudLeft;

    private float LayoutRight => (IsSelected ? FullRight : ShortRight) + HudMargin;

    private Canvas ownCanvas;
    private int baseOrder;

    // 展開的血條蓋在別隻的上面
    private void RaiseCanvas(bool raised)
    {
        if (ownCanvas == null)
        {
            ownCanvas = root.GetComponentInParent<Canvas>();
            baseOrder = ownCanvas.sortingOrder;
        }

        ownCanvas.sortingOrder = raised ? baseOrder + 1 : baseOrder;
    }

    private bool IsSelected => handler != null && handler.CurrentTarget == actor;

    // 資訊原點在螢幕上該在哪（x、y 是像素，z 是離鏡頭多遠）：整組置中在身體上方
    private bool TryGetAnchor(Camera cam, out Vector3 anchor)
    {
        anchor = default;
        if (body == null)
        {
            body = GetComponent<EnemyTintController>();
            bodyCollider = GetComponentInChildren<Collider>();
        }
        if (body == null)
            return false;

        body.EnsureCache();
        if (!body.BoundsReady)
            return false;

        // 模型外框含武器（哥布林的棍子），左右位置改對準身體的碰撞框
        Vector3 top = body.HeadPosition;
        if (bodyCollider != null)
            top = new Vector3(bodyCollider.bounds.center.x, top.y, bodyCollider.bounds.center.z);

        float pixel = cam.pixelHeight / 720f;
        anchor = cam.WorldToScreenPoint(top);
        anchor.y += (IsSelected ? SelectedHeadGap : HeadGap) * pixel;
        anchor.x -= (LeftEdge + HudRight) * 0.5f * pixel;
        if (!BattleActionCamera.Framing)
            anchor.x = Mathf.Min(anchor.x, cam.pixelWidth * CircleEdge - HudRight * pixel);
        anchor.x = Mathf.Max(anchor.x, -PlateLeft * pixel);     // 字牌不能超出畫面左緣
        anchor.z -= 0.3f;
        return true;
    }

    private void SetBarRight(float value)
    {
        if (Mathf.Approximately(value, right))
            return;

        right = value;
        hpText.rectTransform.anchoredPosition = new Vector2((Zero + right) * 0.5f, hpText.rectTransform.anchoredPosition.y);
        forecastText.rectTransform.anchoredPosition = new Vector2(right, forecastText.rectTransform.anchoredPosition.y);
        SetSpan(HpRect, Zero, right);
        SetSpan(poiseRect, PoiseStart, right);
        Bounds.anchoredPosition = new Vector2((right - 29f) * 0.5f, Bounds.anchoredPosition.y);
        Bounds.sizeDelta = new Vector2(right + 29f, Bounds.sizeDelta.y);
        back.SetVerticesDirty();
        top.SetVerticesDirty();
    }

    private static void SetSpan(RectTransform rect, float from, float to)
    {
        rect.anchoredPosition = new Vector2((from + to) * 0.5f, rect.anchoredPosition.y);
        rect.sizeDelta = new Vector2(to - from, rect.sizeDelta.y);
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

    // 會哪些干擾一直掛著；下回合要做的那個亮起來、一脹一縮，旁邊寫「下回合…」
    private void UpdateAbilities()
    {
        abilityKinds.Clear();
        plannedKinds.Clear();
        if (ai != null)
        {
            ai.CollectInterferenceAbilities(abilityKinds);
            if (TurnManager.Instance != null && TurnManager.Instance.CurrentPhase == TurnPhase.PlayerTurn)
                ai.CollectPlannedInterference(plannedKinds);
        }

        while (abilities.Count < abilityKinds.Count)
            abilities.Add(CreateAbility(abilities.Count));

        for (int i = 0; i < abilities.Count; i++)
        {
            Ability ability = abilities[i];
            bool used = i < abilityKinds.Count;
            ability.root.SetActive(used);
            if (!used)
                continue;

            bool planned = plannedKinds.Contains(abilityKinds[i]);
            if (ability.kind != abilityKinds[i] || ability.planned != planned)
            {
                ability.kind = abilityKinds[i];
                ability.planned = planned;
                ability.icon.SetVerticesDirty();
                ability.title.gameObject.SetActive(planned);
                ability.sub.gameObject.SetActive(planned);
                ability.plate.gameObject.SetActive(planned);
                ability.title.text = planned ? CombatTooltips.PreviewTitle(ability.kind) : string.Empty;
                ability.plateWidth = 0f;
            }

            float pulse = planned ? 1f + 0.14f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f)) : 1f;
            ability.icon.rectTransform.localScale = Vector3.one * (IconScale * pulse);

            if (!planned)
                continue;

            float width = ability.title.preferredWidth / 3f + 18f;
            if (!Mathf.Approximately(width, ability.plateWidth))
            {
                ability.plateWidth = width;
                Vector2 at = new Vector2(PlateRight - width * 0.5f, IconTop - IconSpacing * i);
                ability.plate.rectTransform.anchoredPosition = at;
                ability.title.rectTransform.anchoredPosition = at;
                ability.sub.rectTransform.anchoredPosition = at + new Vector2(0f, -27f);
                ability.plate.SetVerticesDirty();
            }
        }
    }

    private Ability CreateAbility(int index)
    {
        float y = IconTop - IconSpacing * index;
        Ability ability = new Ability { kind = (BoardInterference.Kind)(-1) };
        RectTransform holder = UiPaint.Node("Interference", root);
        ability.root = holder.gameObject;

        ability.plate = UiPaint.Create("Plate", holder, p =>
        {
            float width = ability.plateWidth;
            if (width <= 0f)
                return;

            p.Fill(ShadowInk, UiPaint.Hexagon(Vector2.zero, width, PlateHeight, 6f, 3f), new Vector2(1.5f, -3f));
            p.Fill(PreviewDeep, UiPaint.Hexagon(Vector2.zero, width, PlateHeight, 6f, 3f));
            p.Fill(PreviewEdge, UiPaint.Hexagon(Vector2.zero, width - 2.4f, PlateHeight - 2.2f, 5.4f, 2.6f));
            p.Fill(PlateFill, UiPaint.Hexagon(Vector2.zero, width - 7f, PlateHeight - 6.4f, 4.2f, 2f));
        });
        ability.title = UiPaint.Label("Title", holder, new Vector2(PlateRight, y), 15f, Cream, PlateFill);
        // 分兩行：一行太長，血條高的敵人會壓到左邊的金幣
        ability.sub = UiPaint.Label("Sub", holder, new Vector2(PlateRight, y - 27f), 13.5f, UiPaint.Hex(0xFFD9A0), Dark);
        ability.sub.text = CombatTooltips.CancelHint;

        ability.icon = UiPaint.Create("Icon", holder, p => InterferenceIcon.Draw(p, ability.kind, ability.planned));
        ability.icon.rectTransform.anchoredPosition = new Vector2(IconX, y);
        ability.icon.rectTransform.sizeDelta = Vector2.one * (InterferenceIcon.Radius * 2f);
        TooltipTrigger.Attach(ability.icon.gameObject,
            () => ai != null ? CombatTooltips.ForAbility(ai, ability.kind, ability.planned) : null).Priority = true;

        ability.title.gameObject.SetActive(false);
        ability.sub.gameObject.SetActive(false);
        ability.plate.gameObject.SetActive(false);
        return ability;
    }

    // 等候中的敵人血條如果和場上的疊到，往下讓開（牠的身體就在下面，游標移過去不會跨到前面那隻）。
    // 不管現在有沒有顯示都讓位，指到時才不會跳動
    private void AvoidOverlap()
    {
        root.anchoredPosition = homePosition;
        if (spreadOut)
            return;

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

        Vector3 min = cam.WorldToScreenPoint(root.TransformPoint(new Vector3(abilityKinds.Count > 0 ? IconX - InterferenceIcon.Radius * IconScale : HudLeft, hasDebuff ? -60f : -40f)));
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
    private void BarShape(float grow, float fillTo, float top, float bottom, List<Vector2> leftEdge, List<Vector2> rightEdge)
    {
        const float corner = 7f;
        leftEdge.Clear();
        rightEdge.Clear();

        float t = BarTop + grow;
        float b = BarBottom - grow;
        float r = corner + grow;
        float x = right + grow;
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
            leftEdge.Add(new Vector2(l, y));
            rightEdge.Add(new Vector2(Mathf.Clamp(fillTo, l, edge), y));
        }
    }

    private float XOf(float value, float max)
    {
        return Mathf.Lerp(Zero, right, max > 0f ? Mathf.Clamp01(value / max) : 0f);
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
        Bar(p, ShadowInk, 0f, right + 20f, offset: shadow);
        Bar(p, Dark, 0f, right + 20f);
        Bar(p, RedEmpty, -Edge, right + 20f);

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
        float cell = (right - PoiseStart) / count;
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
                ? right + grow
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
