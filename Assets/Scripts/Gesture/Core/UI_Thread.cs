using System.Collections.Generic;
using System.Collections;
using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class ui_thread : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerEnterHandler, IEndDragHandler, IPointerUpHandler
{
    [Header("Dependencies")]
    public GesturePointRegistry pointRegistry;
    public GestureActionDispatcher actionDispatcher;
    public PlayerActionAnimationSequence actionAnimationSequence;
    public GestureLimitPolicy limitPolicy = new GestureLimitPolicy();

    [Header("View")]
    public Canvas canvas;

    [Header("連線規則")]
    [Tooltip("打開：線不能交叉，也不能跨過別的點")]
    [SerializeField] private bool _forbidCrossing = true;

    [Header("回合開始的準備時間")]
    [Tooltip("換玩家畫時，先鎖幾秒才能畫（讓玩家看清楚法陣，避免誤觸）。0 = 只要求先提筆／放開滑鼠")]
    [SerializeField, Min(0f)] private float _prepareSeconds = 1f;

    [Header("Debug Colors")]
    [Range(0f, 1f)]
    public float lockedOverlayStrength = 0.55f;
    public bool useDebugColors = true;
    public Color idleColor = Color.white;
    public Color attackColor = new Color(1f, 0.3f, 0.3f, 1f);
    public Color skillColor = new Color(0.3f, 0.6f, 1f, 1f);
    public Color transformColor = new Color(0.9f, 0.4f, 1f, 1f);
    public Color defenseColor = new Color(0.3f, 1f, 0.5f, 1f);
    public Color lockedColor = new Color(0.6f, 0.6f, 0.6f, 1f);

    [Header("Debug Logs")]
    public bool enableDebugLogs = false;

    public RectTransform start;

    private int selectedPointCount = 0;
    private bool touchedMiddlePoint = false;
    private readonly List<int> selectedPointIds = new List<int>();
    private readonly List<RectTransform> selectedPoints = new List<RectTransform>();
    private bool transformTriggeredThisGesture = false;
    private bool hasDraggedThisGesture = false;
    private bool isPlayingActionAnimations = false;
    private bool subscribedToTurnManager;
    private bool isPreparing;
    private float prepareEndTime;
    private GameObject prepareHint;
    private GameObject ruleHint;
    private GestureCombatActionHandler combat;
    private GestureActionRouter router;
    private PlayerCharge charge;
    private readonly StrokeForecast forecaster = new StrokeForecast();
    private readonly StrokeForecastView forecastView = new StrokeForecastView();

    /// <summary>目前這一筆的預覽結果；沒有在畫線時是 null</summary>
    public StrokeForecastResult LastForecast { get; private set; }

    // ---- 教學 ----

    /// <summary>教學指定的路線（點位 ID）：只能照順序連完才出招。null = 自由畫。</summary>
    public IReadOnlyList<int> GuidedRoute { get; set; }
    /// <summary>照指定路線畫完、出招了</summary>
    public event Action GuidedStrokeReleased;
    /// <summary>連到路線外的點（接不上去，線還在），或中途放開（這一筆作廢）</summary>
    public event Action GuidedStrokeRejected;

    private const string OffRouteReason = "請沿著虛線連接";
    private RectTransform offRoutePoint;

    private bool MatchesGuide()
    {
        if (selectedPointIds.Count != GuidedRoute.Count)
            return false;

        for (int i = 0; i < GuidedRoute.Count; i++)
        {
            if (selectedPointIds[i] != GuidedRoute[i])
                return false;
        }

        return true;
    }

    private void RejectGuidedStroke()
    {
        ResetGestureState();
        releasedStyles = SkillArchetype.None;
        GuidedStrokeRejected?.Invoke();
    }

    // ---- 流派動作 ----

    // 退回：拉出去超過點半徑的幾倍算「拉出去」，回到幾倍以內算「碰回」
    private const float PullOutRatio = 1.8f;
    private const float PullBackRatio = 0.9f;

    /// <summary>跟 selectedPoints 一一對應：走到這點的那一段有沒有跟之前的線交叉</summary>
    private readonly List<bool> crossings = new List<bool>();
    private bool pulledOut;
    /// <summary>剛退回的點：游標離開它之前不能再連上</summary>
    private RectTransform blockedPoint;
    private SkillArchetype strokeStyles;
    private SkillArchetype releasedStyles;

    /// <summary>畫線中的這一筆（含流派動作的旗標）；沒在畫是 null</summary>
    public GestureResult LastGesture { get; private set; }
    /// <summary>線或流派選擇有變就加一，畫面靠它決定要不要重畫</summary>
    public int StrokeVersion { get; private set; }
    /// <summary>破韌：多算前一個（-1）或後一個（+1）順位，0 = 沒選</summary>
    public int LightShift { get; private set; }
    /// <summary>正在畫這一筆，或這一筆正在出招</summary>
    public bool IsStrokeInPlay => LastGesture != null || isPlayingActionAnimations;
    /// <summary>這一筆（或剛放開的這一筆）觸發的流派動作</summary>
    public SkillArchetype UsedStyles => LastGesture != null ? StylesUsedBy(LastGesture) : releasedStyles;
    public ICollection<long> LastTurnSegments => combat != null ? combat.LastTurnSegments : null;
    public LightPoint Light => combat != null ? combat.Light : null;
    public ExposeRing Ring => combat != null ? combat.Ring : null;

    public void ChooseLightShift(int shift)
    {
        if (!CanUseCharge || (StyleActions.Open & SkillArchetype.Break) == 0)
            return;

        LightShift = LightShift == shift ? 0 : shift;
        StrokeVersion++;
    }

    private void ResetStyles()
    {
        LightShift = 0;
        releasedStyles = SkillArchetype.None;
        StrokeVersion++;
    }

    private bool StyleOn(SkillArchetype style) => (strokeStyles & style) != 0;

    private int MiddleVisits()
    {
        int count = 0;
        for (int i = 0; i < selectedPoints.Count; i++)
        {
            if (IsMiddlePoint(selectedPoints[i]))
                count++;
        }

        return count;
    }

    private int DistinctCount() => new HashSet<RectTransform>(selectedPoints).Count;

    /// <summary>已經連回起點圍起來了，這一筆不能再畫</summary>
    private bool IsLoopClosed()
    {
        int count = selectedPoints.Count;
        return count > 1 && selectedPoints[count - 1] == selectedPoints[0]
            && !(StyleOn(SkillArchetype.Shift) && IsMiddlePoint(selectedPoints[0]));
    }

    /// <summary>這個點現在能不能接在線上</summary>
    private bool CanLink(RectTransform point)
    {
        if (point == start || point == blockedPoint || !IsPointAvailable(point) || !CanAddPoint(point))
            return false;

        if (!selectedPoints.Contains(point))
            return true;

        // 轉換：中心可以過兩次，兩次之間至少要連 2 個點
        if (StyleOn(SkillArchetype.Shift) && IsMiddlePoint(point) && MiddleVisits() == 1
            && selectedPoints.Count - 1 - selectedPoints.IndexOf(point) >= 2)
            return true;

        // 鐵壁：連回起點
        return StyleOn(SkillArchetype.Bulwark) && point == selectedPoints[0]
            && DistinctCount() >= StyleActions.MinLoopPoints
            && !(IsMiddlePoint(point) && MiddleVisits() >= 2);
    }

    // 退回：把線從最後連的點拉出去，再碰回同一個點就取消它。起點不能這樣取消
    private bool TryPullBack(Vector2 cursor, RectTransform pointed)
    {
        int last = selectedPoints.Count - 1;
        if (last < 1)
            return false;

        RectTransform point = selectedPoints[last];
        float radius = StrokeEffectsView.Radius(point);
        float distance = Vector2.Distance(cursor, LocalCenter(point));
        // 技能名稱牌也算點的感應範圍，還壓在上面不算拉出去
        if (distance > radius * PullOutRatio && pointed != point)
            pulledOut = true;

        if (!pulledOut || distance >= radius * PullBackRatio)
            return false;

        blockedPoint = point;
        RemoveLastPoint();
        return true;
    }

    private SkillArchetype StylesUsedBy(GestureResult gesture)
    {
        SkillArchetype used = SkillArchetype.None;
        int replays = 0;
        for (int i = 0; i < gesture.pointSnapshots.Count; i++)
        {
            GesturePointSnapshot snap = gesture.pointSnapshots[i];
            if (snap.crossing) used |= SkillArchetype.Combo;
            if (snap.ringHit) used |= SkillArchetype.Expose;
            if (snap.secondCenter) used |= SkillArchetype.Shift;
            if (snap.closing) used |= SkillArchetype.Bulwark;
            if (snap.replay) replays++;
            if (StrokeRules.HitsLightOrdinal(gesture, snap, i + 1, Light)) used |= SkillArchetype.Break;
        }

        if (replays >= StyleActions.MaxReplays)
            used |= SkillArchetype.Venom;
        return used;
    }

    /// <summary>這一筆依序連到的點</summary>
    public IReadOnlyList<RectTransform> SelectedPoints => selectedPoints;
    /// <summary>正在拖的線頭（法陣的本地座標）；沒在拖或不能再連時是 null</summary>
    public Vector2? CursorPoint { get; private set; }
    /// <summary>線頭目前的位置違反連線規則</summary>
    public bool CursorRejected { get; private set; }

    /// <summary>連到一個點（這一筆的第幾個點、點的功能、有沒有照順位踩中光點），給音效之類的表現用</summary>
    public static event Action<int, PointFunction, bool> PointConnected;
    /// <summary>退回一點（剩下幾個點）</summary>
    public static event Action<int> PointRemoved;
    /// <summary>跟 <see cref="PointConnected"/> 同一刻，給法陣上的連線動態用（連到的點、有沒有踩中光點）</summary>
    public event Action<RectTransform, bool> PointLinked;
    /// <summary>經過轉換點、轉換生效的那一刻</summary>
    public static event Action TransformActivated;

    public bool IsInputLocked { get; private set; }
    public event Action<bool> OnInputLockChanged;

    private void Awake()
    {
        if (actionAnimationSequence == null)
            actionAnimationSequence = FindAnyObjectByType<PlayerActionAnimationSequence>();

        if (pointRegistry != null)
        {
            pointRegistry.Rebuild();
        }
    }

    private void OnEnable()
    {
        SubscribeToTurnManager();
        ResetStyles();

        // 開戰時回合事件比戰鬥畫面打開得早，這裡收不到，所以打開時自己補一次
        if (TurnManager.Instance == null || TurnManager.Instance.CurrentPhase == TurnPhase.PlayerTurn)
            BeginPrepare();
    }

    private void Update()
    {
        // 時間到了還要等筆提起、滑鼠放開，壓著不放的那一下永遠不會變成線
        // 干擾還沒出現完也不能畫
        if (isPreparing && Time.unscaledTime >= prepareEndTime && !IsPointerHeld() && BoardInterference.Pending.Count == 0)
            EndPrepare();
    }

    private void Start()
    {
        SubscribeToTurnManager();

        combat = FindAnyObjectByType<GestureCombatActionHandler>();
        router = FindAnyObjectByType<GestureActionRouter>();
        gameObject.AddComponent<BoardStrokeView>().Bind(this, router, combat != null ? combat.Light : null);
        gameObject.AddComponent<StrokeEffectsView>().Bind(this);
        gameObject.AddComponent<InterferenceView>().Bind(this);
        if (combat == null)
            return;

        combat.OnTargetChanged += HandleTargetChanged;
        charge = combat.GetComponent<PlayerCharge>();
        if (charge != null)
            gameObject.AddComponent<ChargeBarUI>().Bind(this, charge);

        if (PlayerHealthRing.Instance != null)
            PlayerHealthRing.Instance.gameObject.AddComponent<StyleBadgesUI>().Bind(this);
    }

    private void OnDestroy()
    {
        if (combat != null)
            combat.OnTargetChanged -= HandleTargetChanged;
    }

    private void HandleTargetChanged(CombatActor target) => RefreshForecast();

    /// <summary>現在能不能按重抽、淨化：玩家回合，而且還沒開始畫</summary>
    public bool CanUseCharge =>
        TurnManager.Instance != null
        && TurnManager.Instance.CurrentPhase == TurnPhase.PlayerTurn
        && !TurnManager.Instance.IsBattleLocked
        && !IsInputLocked && !isPlayingActionAnimations && !isPreparing
        && selectedPoints.Count == 0;

    public void TryReroll()
    {
        if (CanUseCharge && router != null && charge != null && charge.TrySpend(PlayerCharge.RerollCost))
            router.RerollAll();
    }

    public void TryPurify()
    {
        if (!CanUseCharge || !BoardInterference.CanPurify || charge == null || !charge.TrySpend(PlayerCharge.PurifyCost))
            return;

        BoardInterference.Purify();
        StrokeVersion++;
    }

    // 被封住的點、沒有技能的技能格不能連
    private bool IsPointAvailable(RectTransform point)
    {
        return !BoardInterference.IsSealed(GetPointId(point)) && !IsEmptySlot(point);
    }

    // 沒有技能的技能格：不能連，線也可以直接穿過去
    private bool IsEmptySlot(RectTransform point)
    {
        return router != null && pointRegistry != null && pointRegistry.GetPointFunction(point) == PointFunction.Skill
            && !router.TryGetSkillIdForPoint(GetPointId(point), out _);
    }

    // 連滿：中心以外、現在能連的點全部連到。中心連不連都可以
    private bool LinkedAllOuterPoints()
    {
        if (pointRegistry == null)
            return false;

        foreach (GesturePointRegistry.PointRule rule in pointRegistry.GetAllRules())
        {
            if (rule != null && rule.point != null && !IsMiddlePoint(rule.point)
                && IsPointAvailable(rule.point) && !selectedPoints.Contains(rule.point))
                return false;
        }

        return true;
    }

    private Vector2 LocalCenter(RectTransform point)
    {
        return transform.InverseTransformPoint(point.TransformPoint(point.rect.center));
    }

    /// <summary>從目前的點拉到 end（目標點或游標）違反哪條規則；null = 可以</summary>
    /// <param name="pointed">游標壓著的點（不管能不能接）</param>
    private string RejectReason(Vector2 end, RectTransform target, RectTransform pointed, out bool crosses)
    {
        crosses = false;
        if (pointed != null && BoardInterference.IsSealed(GetPointId(pointed)))
            return "此點已被封印";

        Vector2 from = LocalCenter(start);
        if (CrossesWall(from, end))
            return "被牆擋住了";

        if (!_forbidCrossing)
            return null;

        int crossed = 0;
        for (int i = 1; i < selectedPoints.Count; i++)
        {
            if (GestureBoardRules.SegmentsCross(from, end, LocalCenter(selectedPoints[i - 1]), LocalCenter(selectedPoints[i])))
                crossed++;
        }

        // 連擊：整筆可以交叉 1 次
        if (crossed > 0 && !(crossed == 1 && StyleOn(SkillArchetype.Combo) && !crossings.Contains(true)))
            return "線不能交叉";
        crosses = crossed > 0;

        if (target == null || pointRegistry == null)
            return null;

        foreach (GesturePointRegistry.PointRule rule in pointRegistry.GetAllRules())
        {
            RectTransform other = rule != null ? rule.point : null;
            if (other == null || other == start || other == target || IsEmptySlot(other))
                continue;

            float radius = StrokeEffectsView.Radius(other) * GestureBoardRules.SkipRadiusRatio;
            if (GestureBoardRules.DistanceToSegment(LocalCenter(other), from, end) < radius)
                return "不能跳過點";
        }

        return null;
    }

    // 王的牆：線一碰到就連不過去
    private bool CrossesWall(Vector2 from, Vector2 end)
    {
        int spot = BoardInterference.WallSpot;
        if (spot < 0 || pointRegistry == null)
            return false;

        RectTransform a = pointRegistry.GetPointTransformById(GestureBoardRules.WallSpots[spot].a);
        RectTransform b = pointRegistry.GetPointTransformById(GestureBoardRules.WallSpots[spot].b);
        if (a == null || b == null)
            return false;

        GestureBoardRules.WallSegment(LocalCenter(a), LocalCenter(b), out Vector2 wallFrom, out Vector2 wallTo);
        return GestureBoardRules.SegmentsCross(from, end, wallFrom, wallTo);
    }

    private void ShowRule(string reason, PointerEventData eventData)
    {
        CursorRejected = reason != null;

        if (reason == null)
        {
            if (ruleHint != null)
                ruleHint.SetActive(false);
            return;
        }

        if (ruleHint == null)
            ruleHint = CreateHint("RuleHint", new Vector2(250f, 70f), 32);

        ruleHint.GetComponentInChildren<Text>().text = reason;
        ruleHint.SetActive(true);
        ruleHint.transform.SetAsLastSibling();
        if (RectTransformUtility.ScreenPointToWorldPointInRectangle(
                (RectTransform)transform, eventData.position, eventData.pressEventCamera, out Vector3 world))
            // 靠畫面右邊時改放游標左邊，才不會被切掉
            ruleHint.transform.position = world + transform.TransformVector(
                new Vector3(eventData.position.x > Screen.width * 0.8f ? -150f : 150f, 70f));
    }

    private void RefreshForecast()
    {
        if (combat == null || selectedPoints.Count == 0)
            return;

        GestureResult preview = BuildGestureResult(ResolveFunctionByPath());
        LastGesture = preview;
        StrokeVersion++;
        LastForecast = forecaster.Compute(combat, preview, router);
        forecastView.Show(LastForecast, combat.self);
    }

    private void SubscribeToTurnManager()
    {
        if (subscribedToTurnManager || TurnManager.Instance == null)
            return;

        TurnManager.Instance.OnPlayerTurnStart += HandlePlayerTurnStart;
        TurnManager.Instance.OnEnemyTurnStart += HandleEnemyTurnStart;
        subscribedToTurnManager = true;
    }

    private void UnsubscribeFromTurnManager()
    {
        if (!subscribedToTurnManager || TurnManager.Instance == null)
            return;

        TurnManager.Instance.OnPlayerTurnStart -= HandlePlayerTurnStart;
        TurnManager.Instance.OnEnemyTurnStart -= HandleEnemyTurnStart;
        subscribedToTurnManager = false;
    }

    private void OnDisable()
    {
        UnsubscribeFromTurnManager();
        isPlayingActionAnimations = false;   // 物件關閉時協程會中斷，旗標沒清掉的話下次就不能畫了
        EndPrepare();
        ResetGestureState();
        ResetStyles();
        actionAnimationSequence?.ResetSpeed();
    }

    private void HandlePlayerTurnStart()
    {
        SetInputLocked(false);
        ResetStyles();
        BeginPrepare();
    }

    private void HandleEnemyTurnStart()
    {
        SetInputLocked(true);
        EndPrepare();
    }

    private void BeginPrepare()
    {
        isPreparing = true;
        prepareEndTime = Time.unscaledTime + _prepareSeconds;

        if (prepareHint == null)
            prepareHint = CreateHint("PrepareHint", new Vector2(240f, 110f), 56, "準備");
        prepareHint.SetActive(true);
        prepareHint.transform.SetAsLastSibling();
    }

    private void EndPrepare()
    {
        isPreparing = false;
        if (prepareHint != null)
            prepareHint.SetActive(false);
    }

    private static bool IsPointerHeld()
    {
        return (Pen.current != null && Pen.current.tip.isPressed)
            || (Mouse.current != null && Mouse.current.leftButton.isPressed)
            || (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.isPressed);
    }

    // 「準備」和規則提示的牌子：跟懸浮說明框同一種底框，不接收游標，下面點位的說明照樣看得到
    private GameObject CreateHint(string hintName, Vector2 size, int fontSize, string message = "")
    {
        GameObject box = new GameObject(hintName, typeof(RectTransform), typeof(UiPanelFrame));
        box.layer = gameObject.layer;
        RectTransform boxRect = (RectTransform)box.transform;
        boxRect.SetParent(transform, false);
        boxRect.sizeDelta = size;
        box.GetComponent<UiPanelFrame>().raycastTarget = false;

        GameObject label = new GameObject("Text", typeof(RectTransform), typeof(Text));
        label.layer = gameObject.layer;
        RectTransform labelRect = (RectTransform)label.transform;
        labelRect.SetParent(boxRect, false);
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = Vector2.zero;
        labelRect.offsetMax = Vector2.zero;

        Text text = label.GetComponent<Text>();
        text.text = message;
        text.font = UiFonts.Bold;
        text.fontSize = fontSize;
        text.color = TooltipContent.TitleColor;
        text.alignment = TextAnchor.MiddleCenter;
        text.raycastTarget = false;
        return box;
    }

    public void SetInputLocked(bool locked)
    {
        if (IsInputLocked == locked)
            return;

        IsInputLocked = locked;
        OnInputLockChanged?.Invoke(locked);
    }

    private bool IsMiddlePoint(RectTransform point)
    {
        return pointRegistry != null && pointRegistry.IsMiddlePoint(point);
    }

    private bool CanAddPoint(RectTransform nextPoint)
    {
        if (limitPolicy == null)
        {
            return true;
        }

        return limitPolicy.CanAddPoint(selectedPointCount, touchedMiddlePoint);
    }

    private bool CanPreviewFingerLine()
    {
        if (limitPolicy == null)
        {
            return true;
        }

        return limitPolicy.CanPreviewFingerLine(selectedPointCount, touchedMiddlePoint);
    }

    private int GetPointId(RectTransform point)
    {
        if (pointRegistry == null)
        {
            return -1;
        }

        return pointRegistry.GetPointId(point);
    }

    private PointFunction ResolveFunctionByPath()
    {
        if (start == null || pointRegistry == null)
        {
            return PointFunction.None;
        }

        // Default strategy: last selected point decides action.
        return pointRegistry.GetPointFunction(start);
    }

    private void DispatchTransformActivatedIfNeeded()
    {
        if (transformTriggeredThisGesture || !touchedMiddlePoint || actionDispatcher == null)
        {
            return;
        }

        GestureResult previewResult = BuildGestureResult(ResolveFunctionByPath());
        actionDispatcher.DispatchTransformActivated(previewResult);
        transformTriggeredThisGesture = true;
        TransformActivated?.Invoke();
        RefreshForecast();
    }


// 抽出來的輔助方法，讓邏輯只寫一次
private Color GetBaseColorForFunction(PointFunction func)
{
    switch (func)
    {
        case PointFunction.Attack:    return attackColor;
        case PointFunction.Skill:     return skillColor;
        case PointFunction.Transform: return transformColor;
        case PointFunction.Defense:   return defenseColor;
        default:                      return idleColor;
    }
}

    private GestureResult BuildGestureResult(PointFunction resolvedFunction)
    {
        GestureResult result = new GestureResult
        {
            resolvedFunction = resolvedFunction,
            pointIds = new List<int>(selectedPointIds)
        };

        int transformIndex = -1;
        for (int i = 0; i < selectedPoints.Count; i++)
        {
            if (IsMiddlePoint(selectedPoints[i]))
            {
                transformIndex = i;
                break;
            }
        }

        result.hasTransform = transformIndex >= 0;
        result.transformPointIndex = transformIndex;

        result.fullBoard = selectedPoints.Count > 0 && LinkedAllOuterPoints();
        result.breakOpen = StyleOn(SkillArchetype.Break);
        if (result.breakOpen && LightShift != 0 && Light != null)
            result.extraOrdinal = Light.Ordinal + LightShift;

        bool shift = StyleOn(SkillArchetype.Shift);
        ICollection<long> oldSegments = StyleOn(SkillArchetype.Venom) ? LastTurnSegments : null;
        int centerVisits = 0;
        int replays = 0;
        ExposeRing ring = StyleOn(SkillArchetype.Expose) ? Ring : null;

        for (int i = 0; i < selectedPoints.Count; i++)
        {
            RectTransform point = selectedPoints[i];
            int pointId = GetPointId(point);
            PointFunction baseFunction = pointRegistry != null ? pointRegistry.GetPointFunction(point) : PointFunction.None;
            bool middle = IsMiddlePoint(point);
            if (middle)
                centerVisits++;

            var snap = new GesturePointSnapshot
            {
                pointId = pointId,
                baseFunction = baseFunction,
                lockedBeforeTransform = result.hasTransform && i < transformIndex,
                crossing = crossings[i],
                secondCenter = shift && middle && centerVisits == 2,
                closing = StyleOn(SkillArchetype.Bulwark) && i > 0 && i == selectedPoints.Count - 1
                    && point == selectedPoints[0] && DistinctCount() >= StyleActions.MinLoopPoints
            };

            if (middle)
                snap.finalFunction = snap.closing && !snap.secondCenter ? PointFunction.None : PointFunction.Transform;
            else if (snap.closing)
                snap.finalFunction = PointFunction.None;
            // 過中心一次：攻擊變防禦；轉換的第二次換回來
            else if (centerVisits == 1 && baseFunction == PointFunction.Attack)
                snap.finalFunction = PointFunction.Defense;
            else
                snap.finalFunction = baseFunction;

            if (!middle && !snap.closing)
            {
                // 破綻：從缺口那一側連進來（起點沒有上一段，不算）
                snap.ringHit = ring != null && i > 0 && ring.Admits(pointId, GetPointId(selectedPoints[i - 1]));
                if (snap.ringHit)
                    snap.extraBonus += ExposeRing.Bonus;
                if (shift && centerVisits >= 2 && baseFunction == PointFunction.Attack)
                    snap.extraBonus += 1f;
            }

            if (oldSegments != null && i > 0 && replays < StyleActions.MaxReplays
                && oldSegments.Contains(StrokeContext.Segment(GetPointId(selectedPoints[i - 1]), pointId)))
            {
                snap.replay = true;
                replays++;
            }

            result.pointSnapshots.Add(snap);
        }

        if (result.pointSnapshots.Count > 0)
        {
            result.resolvedFunction = result.pointSnapshots[result.pointSnapshots.Count - 1].finalFunction;
        }

        return result;
    }

    // 修改 NotifyActionHandlers，對每個 snapshot 依序執行
    private void NotifyActionHandlers(GestureResult result)
    {
        if (actionDispatcher == null || result == null) return;

    foreach (var snap in result.pointSnapshots)
    {
        // lockedBeforeTransform 只是視覺鎖定，效果仍然要執行
        // 只跳過 Transform 點本身和 None
        if (snap.finalFunction == PointFunction.None) continue;
        if (snap.finalFunction == PointFunction.Transform) continue; // Transform點只觸發形態變換，不執行戰鬥效果

        GestureResult singleResult = new GestureResult
        {
            resolvedFunction = snap.finalFunction,
            pointIds = new List<int> { snap.pointId },
            pointSnapshots = new List<GesturePointSnapshot> { snap }
        };
        actionDispatcher.Dispatch(singleResult);
    }
    }

    private void RegisterSelectedPoint(RectTransform point, bool crosses = false)
    {
        crossings.Add(crosses);
        pulledOut = false;
        selectedPointCount++;

        int pointId = GetPointId(point);
        if (pointId > 0)
        {
            selectedPointIds.Add(pointId);
        }

        selectedPoints.Add(point);

        if (IsMiddlePoint(point))
        {
            touchedMiddlePoint = true;
        }

        // 路徑中途碰到轉換點：馬上觸發。起手就是轉換點：先不觸發，等真的開始拖曳才觸發，
        // 不然單純點一下轉換點（沒有出手）就能無限重抽技能。
        if (selectedPointCount > 1 || hasDraggedThisGesture)
            DispatchTransformActivatedIfNeeded();

        RefreshForecast();

        // 預覽算完才知道這一點有沒有踩中光點
        bool light = OnLight(selectedPoints.Count - 1);
        PointConnected?.Invoke(selectedPointCount, pointRegistry != null ? pointRegistry.GetPointFunction(point) : PointFunction.None, light);
        PointLinked?.Invoke(point, light);
    }

    private bool OnLight(int index)
    {
        if (LastGesture == null || index < 0 || index >= LastGesture.pointSnapshots.Count)
            return false;

        GesturePointSnapshot snap = LastGesture.pointSnapshots[index];
        return !snap.closing && StrokeRules.HitsLight(LastGesture, snap, index + 1, Light);
    }

    // 退回：拿掉最後連的點，其餘照剩下的點重新算
    private void RemoveLastPoint()
    {
        int last = selectedPoints.Count - 1;
        selectedPoints.RemoveAt(last);
        crossings.RemoveAt(last);
        selectedPointIds.Clear();
        foreach (RectTransform point in selectedPoints)
        {
            int pointId = GetPointId(point);
            if (pointId > 0)
                selectedPointIds.Add(pointId);
        }

        selectedPointCount = selectedPoints.Count;
        start = selectedPoints[last - 1];
        pulledOut = false;
        touchedMiddlePoint = MiddleVisits() > 0;
        if (!touchedMiddlePoint)
            transformTriggeredThisGesture = false;

        RefreshForecast();
        PointRemoved?.Invoke(selectedPointCount);
    }

    private void LogGestureSummary(GestureResult result)
    {
        if (!enableDebugLogs || result == null)
        {
            return;
        }

        string pathText = "";
        for (int i = 0; i < result.pointSnapshots.Count; i++)
        {
            if (i > 0)
            {
                pathText += " -> ";
            }

            GesturePointSnapshot snap = result.pointSnapshots[i];
            pathText += $"{snap.pointId}({snap.finalFunction})";
        }

        Debug.Log($"[總結] 路徑={pathText}，有轉換={result.hasTransform}，最終功能={result.resolvedFunction}");
    }



    public void OnPointerDown(PointerEventData eventData)
    {
        if (IsInputLocked || isPlayingActionAnimations || isPreparing)
            return;

        if(eventData.pointerEnter != null && eventData.pointerEnter.GetComponent<sta>() != null)
        {
            if (!IsPointAvailable((RectTransform)eventData.pointerEnter.transform))
                return;

            if (GuidedRoute != null && GetPointId((RectTransform)eventData.pointerEnter.transform) != GuidedRoute[0])
                return;

            if (pointRegistry != null)
            {
                pointRegistry.Rebuild();
            }

            start = (RectTransform)eventData.pointerEnter.transform;
            selectedPointCount = 0;
            touchedMiddlePoint = false;
            selectedPointIds.Clear();
            selectedPoints.Clear();
            crossings.Clear();
            blockedPoint = null;
            strokeStyles = StyleActions.Open;
            releasedStyles = SkillArchetype.None;
            transformTriggeredThisGesture = false;
            hasDraggedThisGesture = false;
            RegisterSelectedPoint(start);
        }
    }
    public void OnDrag(PointerEventData eventData)
    {
        // start 是空的：這一下不是從點位按下去的（或是準備時間裡按的），拖到點位上也不算
        if (IsInputLocked || start == null)
            return;

        hasDraggedThisGesture = true;
        DispatchTransformActivatedIfNeeded();

        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            (RectTransform)transform, eventData.position, eventData.pressEventCamera, out Vector2 cursor);
        RectTransform pointed = eventData.pointerEnter != null && eventData.pointerEnter.GetComponent<sta>() != null
            ? (RectTransform)eventData.pointerEnter.transform
            : null;

        if (blockedPoint != null && pointed != blockedPoint
            && Vector2.Distance(cursor, LocalCenter(blockedPoint)) > StrokeEffectsView.Radius(blockedPoint))
            blockedPoint = null;

        // 排在最前面：圍起來之後、走教學路線時都能退回
        if (TryPullBack(cursor, pointed))
        {
            offRoutePoint = null;
            CursorPoint = CanPreviewFingerLine() ? cursor : (Vector2?)null;
            ShowRule(null, eventData);
            return;
        }

        // 教學：路線外的點接不上去，提示一下，線照樣留著
        if (GuidedRoute != null && OffRoute(pointed, cursor))
        {
            CursorPoint = cursor;
            ShowRule(OffRouteReason, eventData);
            return;
        }

        offRoutePoint = null;

        if (IsLoopClosed())
        {
            CursorPoint = null;
            ShowRule(null, eventData);
            return;
        }

        // 游標下能接上的點
        RectTransform hovered = pointed != null && CanLink(pointed) ? pointed : null;

        Vector2 end = hovered != null ? LocalCenter(hovered) : cursor;
        CursorPoint = CanPreviewFingerLine() ? cursor : (Vector2?)null;

        bool crosses = false;
        string reason = CanPreviewFingerLine() ? RejectReason(end, hovered, pointed, out crosses) : null;
        ShowRule(reason, eventData);
        if (hovered == null || reason != null)
            return;

        start = hovered;
        RegisterSelectedPoint(hovered, crosses);
    }

    // 游標壓在一個不是路線下一步的點上。教學的暗幕會擋掉沒亮的點的感應，所以另外用距離找
    private bool OffRoute(RectTransform pointed, Vector2 cursor)
    {
        if (pointed == null && pointRegistry != null)
        {
            foreach (GesturePointRegistry.PointRule rule in pointRegistry.GetAllRules())
            {
                if (rule != null && rule.point != null
                    && Vector2.Distance(cursor, LocalCenter(rule.point)) < StrokeEffectsView.Radius(rule.point))
                {
                    pointed = rule.point;
                    break;
                }
            }
        }

        if (pointed == null || selectedPoints.Contains(pointed)
            || (selectedPointIds.Count < GuidedRoute.Count && GetPointId(pointed) == GuidedRoute[selectedPointIds.Count]))
            return false;

        // 同一個點只閃一次
        if (offRoutePoint != pointed)
        {
            offRoutePoint = pointed;
            GuidedStrokeRejected?.Invoke();
        }

        return true;
    }
    public void OnPointerEnter(PointerEventData eventData)
    {
    }
    public void OnEndDrag(PointerEventData eventData)
    {
        // 未點到任何節點的拖曳（例如在空白區域滑動）不應視為連線手勢
        if (selectedPoints.Count == 0)
        {
            ResetGestureState();
            return;
        }

        bool guided = GuidedRoute != null;
        if (guided && !MatchesGuide())
        {
            RejectGuidedStroke();
            return;
        }

        // 只連 1 個點就放開 = 取消，不出手、不算一回合
        if (selectedPoints.Count < 2)
        {
            ResetGestureState();
            return;
        }

        PointFunction resolvedFunction = ResolveFunctionByPath();
        GestureResult result = BuildGestureResult(resolvedFunction);
        LogGestureSummary(result);

        releasedStyles = StylesUsedBy(result);

        if (charge != null && result.fullBoard)
            charge.Gain(1);

        // 起手就是轉換點的情況，轉換已經在開始拖曳時觸發過了（見 OnDrag），這裡不再重複派發。
        ResetGestureState();

        StartCoroutine(PlayActionAnimationsAndEndTurn(result));
        if (guided)
        {
            GuidedRoute = null;
            GuidedStrokeReleased?.Invoke();
        }
    }

    private IEnumerator PlayActionAnimationsAndEndTurn(GestureResult result)
    {
        isPlayingActionAnimations = true;
        SetInputLocked(true);

        BattleStageDirector stage = BattleStageDirector.Instance;
        if (stage != null)
            yield return stage.EnterAction();

        if (actionAnimationSequence != null)
            yield return actionAnimationSequence.Play(result, actionDispatcher);
        else
            NotifyActionHandlers(result);

        if (result.fullBoard && combat != null)
            combat.ResolveBoardCounter();

        if (stage != null)
            yield return stage.PauseBetweenSides();

        isPlayingActionAnimations = false;
        Debug.Log("[UI] 動作動畫結束，呼叫 EndPlayerTurn");
        TurnManager.Instance?.EndPlayerTurn();
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        // Tap-only fallback: if this gesture never dragged, EndDrag might not fire.
        if (!hasDraggedThisGesture)
        {
            ResetGestureState();
        }
    }

    private void ResetGestureState()
    {
        start = null;
        selectedPointCount = 0;
        touchedMiddlePoint = false;
        selectedPointIds.Clear();
        selectedPoints.Clear();
        crossings.Clear();
        pulledOut = false;
        blockedPoint = null;
        offRoutePoint = null;
        LastGesture = null;
        StrokeVersion++;
        transformTriggeredThisGesture = false;
        hasDraggedThisGesture = false;
        CursorPoint = null;
        CursorRejected = false;
        if (ruleHint != null)
            ruleHint.SetActive(false);
        LastForecast = null;
        forecastView.Clear();
    }

    // 公开：获取当前正在绘制的点位列表
    public List<int> GetSelectedPointIds()
    {
        return new List<int>(selectedPointIds);
    }
}
