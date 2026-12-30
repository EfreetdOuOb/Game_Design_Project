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
    public RectTransform fingerLine;
    public RectTransform jointPrefab;

    [Header("連線規則")]
    [Tooltip("打開：線不能交叉，也不能跨過別的點")]
    [SerializeField] private bool _forbidCrossing = true;
    [SerializeField] private Color _rejectedLineColor = new Color32(0x8B, 0x81, 0x72, 0xFF);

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

    public List<GameObject> games = new List<GameObject>();
    public List<GameObject> joints = new List<GameObject>();

    public RectTransform start;

    private Vector3 touchPos;
    private bool isPress = false;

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
    private Graphic fingerGraphic;
    private Color fingerColor;
    private GestureCombatActionHandler combat;
    private GestureActionRouter router;
    private PlayerCharge charge;
    private readonly StrokeForecast forecaster = new StrokeForecast();
    private readonly StrokeForecastView forecastView = new StrokeForecastView();

    /// <summary>目前這一筆的預覽結果；沒有在畫線時是 null</summary>
    public StrokeForecastResult LastForecast { get; private set; }

    /// <summary>連到一個點（這一筆的第幾個點、點的功能），給音效之類的表現用</summary>
    public static event Action<int, PointFunction> PointConnected;
    /// <summary>經過轉換點、轉換生效的那一刻</summary>
    public static event Action TransformActivated;

    public bool IsInputLocked { get; private set; }
    public event Action<bool> OnInputLockChanged;

    private static void DisableRaycast(Component target)
    {
        if (target == null)
            return;

        Graphic[] graphics = target.GetComponentsInChildren<Graphic>(true);
        for (int i = 0; i < graphics.Length; i++)
            graphics[i].raycastTarget = false;
    }

    private void Awake()
    {
        if (actionAnimationSequence == null)
            actionAnimationSequence = FindAnyObjectByType<PlayerActionAnimationSequence>();

        if (pointRegistry != null)
        {
            pointRegistry.Rebuild();
        }

        // 連線與端點圖示只是畫面，不能接收游標射線：否則游標下的線條會取代原本的點位，
        // 手勢就偵測不到被線蓋住的點（例如一條線剛好經過另一個點）。複製出來的線與端點會沿用這個設定。
        DisableRaycast(fingerLine);
        DisableRaycast(jointPrefab);

        fingerGraphic = fingerLine != null ? fingerLine.GetComponent<Graphic>() : null;
        if (fingerGraphic != null)
            fingerColor = fingerGraphic.color;
    }

    private void OnEnable()
    {
        SubscribeToTurnManager();

        // 開戰時回合事件比戰鬥畫面打開得早，這裡收不到，所以打開時自己補一次
        if (TurnManager.Instance == null || TurnManager.Instance.CurrentPhase == TurnPhase.PlayerTurn)
            BeginPrepare();
    }

    private void Update()
    {
        // 時間到了還要等筆提起、滑鼠放開，壓著不放的那一下永遠不會變成線
        if (isPreparing && Time.unscaledTime >= prepareEndTime && !IsPointerHeld())
            EndPrepare();
    }

    private void Start()
    {
        SubscribeToTurnManager();

        combat = FindAnyObjectByType<GestureCombatActionHandler>();
        router = FindAnyObjectByType<GestureActionRouter>();
        if (combat == null)
            return;

        combat.OnTargetChanged += HandleTargetChanged;
        charge = combat.GetComponent<PlayerCharge>();
        if (charge != null)
            gameObject.AddComponent<ChargeBarUI>().Bind(this, charge);
    }

    private void OnDestroy()
    {
        if (combat != null)
            combat.OnTargetChanged -= HandleTargetChanged;
    }

    private void HandleTargetChanged(CombatActor target) => RefreshForecast();

    /// <summary>現在能不能按重抽／加倍：玩家回合，而且還沒開始畫</summary>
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

    public void TryToggleBoost()
    {
        if (CanUseCharge)
            charge?.ToggleBoost();
    }

    // 沒有技能的技能格不能連
    private bool IsPointAvailable(RectTransform point)
    {
        if (router == null || pointRegistry == null || pointRegistry.GetPointFunction(point) != PointFunction.Skill)
            return true;

        return router.TryGetSkillIdForPoint(GetPointId(point), out _);
    }

    private int AvailablePointCount()
    {
        if (pointRegistry == null)
            return 0;

        int count = 0;
        foreach (GesturePointRegistry.PointRule rule in pointRegistry.GetAllRules())
        {
            if (rule != null && rule.point != null && IsPointAvailable(rule.point))
                count++;
        }

        return count;
    }

    private Vector2 LocalCenter(RectTransform point)
    {
        return transform.InverseTransformPoint(point.TransformPoint(point.rect.center));
    }

    /// <summary>從目前的點拉到 end（目標點或游標）違反哪條規則；null = 可以</summary>
    private string RejectReason(Vector2 end, RectTransform target)
    {
        if (!_forbidCrossing)
            return null;

        Vector2 from = LocalCenter(start);
        for (int i = 1; i < selectedPoints.Count; i++)
        {
            if (GestureBoardRules.SegmentsCross(from, end, LocalCenter(selectedPoints[i - 1]), LocalCenter(selectedPoints[i])))
                return "線不能交叉";
        }

        if (target == null || pointRegistry == null)
            return null;

        foreach (GesturePointRegistry.PointRule rule in pointRegistry.GetAllRules())
        {
            RectTransform other = rule != null ? rule.point : null;
            if (other == null || other == start || other == target)
                continue;

            float radius = other.rect.width * 0.5f * other.localScale.x * GestureBoardRules.SkipRadiusRatio;
            if (GestureBoardRules.DistanceToSegment(LocalCenter(other), from, end) < radius)
                return "要一個一個連";
        }

        return null;
    }

    private void ShowRule(string reason, PointerEventData eventData)
    {
        if (fingerGraphic != null)
            fingerGraphic.color = reason == null ? fingerColor : _rejectedLineColor;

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
            ruleHint.transform.position = world + transform.TransformVector(new Vector3(150f, 70f));
    }

    private void RefreshForecast()
    {
        if (combat == null || selectedPoints.Count == 0)
            return;

        GestureResult preview = BuildGestureResult(ResolveFunctionByPath());
        LastForecast = forecaster.Compute(combat, preview, charge != null ? charge.Multiplier : 1f, router);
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
        actionAnimationSequence?.ResetSpeed();
    }

    private void HandlePlayerTurnStart()
    {
        charge?.SetBoost(false);
        SetInputLocked(false);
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

        for (int i = 0; i < selectedPoints.Count; i++)
        {
            RectTransform point = selectedPoints[i];
            int pointId = GetPointId(point);
            PointFunction baseFunction = pointRegistry != null ? pointRegistry.GetPointFunction(point) : PointFunction.None;

            bool lockedBeforeTransform = result.hasTransform && i < transformIndex;
            bool transformedPhase = result.hasTransform && i > transformIndex;

            PointFunction finalFunction = baseFunction;
            if (!lockedBeforeTransform && transformedPhase)
            {
                if (baseFunction == PointFunction.Attack)
                {
                    finalFunction = PointFunction.Defense;
                }
                else if (baseFunction == PointFunction.Skill)
                {
                    finalFunction = PointFunction.Skill;
                }
            }

            result.pointSnapshots.Add(new GesturePointSnapshot
            {
                pointId = pointId,
                baseFunction = baseFunction,
                finalFunction = finalFunction,
                lockedBeforeTransform = lockedBeforeTransform
            });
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

    private void RegisterSelectedPoint(RectTransform point)
    {
        selectedPointCount++;

        int pointId = GetPointId(point);
        if (pointId > 0)
        {
            selectedPointIds.Add(pointId);
        }

        selectedPoints.Add(point);
        PointConnected?.Invoke(selectedPointCount, pointRegistry != null ? pointRegistry.GetPointFunction(point) : PointFunction.None);

        if (IsMiddlePoint(point))
        {
            touchedMiddlePoint = true;
        }

        // 路徑中途碰到轉換點：馬上觸發。起手就是轉換點：先不觸發，等真的開始拖曳才觸發，
        // 不然單純點一下轉換點（沒有出手）就能無限重抽技能。
        if (selectedPointCount > 1 || hasDraggedThisGesture)
            DispatchTransformActivatedIfNeeded();

        RefreshForecast();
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



    private void UpdateFingerLine(Vector3 startPos)
    {
        Vector3 uiStartPos = Vector3.zero;
        Vector3 uitouchPos = Vector3.zero;
        if (canvas.renderMode == RenderMode.ScreenSpaceOverlay)
        {
            uiStartPos = startPos;
            uitouchPos = touchPos;
        }
        else if (canvas.renderMode == RenderMode.ScreenSpaceCamera)
        {
            Camera camera = canvas.worldCamera;
            Vector2 screenStartPos = RectTransformUtility.WorldToScreenPoint(camera, startPos);
            RectTransformUtility.ScreenPointToWorldPointInRectangle(canvas.GetComponent<RectTransform>(), screenStartPos,
                camera, out uiStartPos);
            RectTransformUtility.ScreenPointToWorldPointInRectangle(canvas.GetComponent<RectTransform>(), touchPos,
                camera, out uitouchPos);
        }
        fingerLine.pivot = new Vector2(0, 0.5f);
        fingerLine.position = startPos;
        fingerLine.eulerAngles = new Vector3(0, 0, GetAngle(uiStartPos, uitouchPos));
        fingerLine.sizeDelta = new Vector2(GetDistance(uiStartPos, uitouchPos), fingerLine.sizeDelta.y);
    }

    private RectTransform SetLine(RectTransform lineSource, Vector3 startPos, Vector3 endPos)
    {
        RectTransform line = lineSource;
        line.pivot = new Vector2(0, 0.5f);
        line.position = startPos;
        line.eulerAngles = new Vector3(0, 0, GetAngle(startPos, endPos));
        line.sizeDelta = new Vector2(GetDistance(startPos, endPos), lineSource.sizeDelta.y);
        return line;
    }
    private float GetAngle(Vector3 startPos, Vector3 endPos)
    {
        Vector3 dir = endPos - startPos;
        float angle = Vector3.Angle(Vector3.right, dir);
        Vector3 cross = Vector3.Cross(Vector3.right, dir);
        float dirF = cross.z > 0 ? 1 : -1;
        angle = angle * dirF;
        return angle;
    }
    private float GetDistance(Vector3 startPos, Vector3 endPos)
    {
        float distance = Vector3.Distance(endPos, startPos);
        return distance * 1 / canvas.transform.localScale.x;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (IsInputLocked || isPlayingActionAnimations || isPreparing)
            return;

        if(eventData.pointerEnter != null && eventData.pointerEnter.GetComponent<sta>() != null)
        {
            if (!IsPointAvailable((RectTransform)eventData.pointerEnter.transform))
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
            transformTriggeredThisGesture = false;
            hasDraggedThisGesture = false;
            RegisterSelectedPoint(start);
            CreateJoint(start.position);
        }
    }
    public void OnDrag(PointerEventData eventData)
    {
        // start 是空的：這一下不是從點位按下去的（或是準備時間裡按的），拖到點位上也不算
        if (IsInputLocked || start == null)
            return;

        isPress = true;
        hasDraggedThisGesture = true;
        touchPos = eventData.position;
        DispatchTransformActivatedIfNeeded();
        if (isPress && CanPreviewFingerLine())
        {
            fingerLine.gameObject.SetActive(true);
            UpdateFingerLine(start.position);
        }
        else
        {
            fingerLine.gameObject.SetActive(false);
        }
        // 游標下的點（還沒連過、不是沒技能的空格）
        RectTransform hovered = null;
        if (eventData.pointerEnter != null && eventData.pointerEnter.GetComponent<sta>() != null)
        {
            RectTransform point = (RectTransform)eventData.pointerEnter.transform;
            if (!selectedPoints.Contains(point) && IsPointAvailable(point) && CanAddPoint(point))
                hovered = point;
        }

        Vector2 end = hovered != null ? LocalCenter(hovered) : default;
        if (hovered == null)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                (RectTransform)transform, eventData.position, eventData.pressEventCamera, out end);
        }

        string reason = CanPreviewFingerLine() ? RejectReason(end, hovered) : null;
        ShowRule(reason, eventData);
        if (hovered == null || reason != null)
            return;

        GameObject game = Instantiate(fingerLine.gameObject, start.position, Quaternion.identity, fingerLine.parent);
        game.name = start.gameObject.name + "cs";
        SetLine((RectTransform)game.transform, start.position, hovered.position);
        games.Add(game);
        CreateJoint(hovered.position);
        start = hovered;
        RegisterSelectedPoint(hovered);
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

        PointFunction resolvedFunction = ResolveFunctionByPath();
        GestureResult result = BuildGestureResult(resolvedFunction);
        LogGestureSummary(result);

        // 先扣加倍的格子，再發連滿的獎勵
        float multiplier = charge != null ? charge.CommitBoost() : 1f;
        if (charge != null && selectedPoints.Count >= AvailablePointCount())
            charge.Gain(1);

        // 起手就是轉換點的情況，轉換已經在開始拖曳時觸發過了（見 OnDrag），這裡不再重複派發。
        ResetGestureState();

        StartCoroutine(PlayActionAnimationsAndEndTurn(result, multiplier));
    }

    private IEnumerator PlayActionAnimationsAndEndTurn(GestureResult result, float multiplier)
    {
        isPlayingActionAnimations = true;
        SetInputLocked(true);

        BattleStageDirector stage = BattleStageDirector.Instance;
        if (stage != null)
            yield return stage.EnterAction();

        if (actionAnimationSequence != null)
            yield return actionAnimationSequence.Play(result, actionDispatcher, multiplier);
        else
            NotifyActionHandlers(result);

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
        while (games.Count > 0)
        {
            Destroy(games[0]);
            games.RemoveAt(0);
        }
        while (joints.Count > 0)
        {
            Destroy(joints[0]);
            joints.RemoveAt(0);
        }
        start = null;
        selectedPointCount = 0;
        touchedMiddlePoint = false;
        selectedPointIds.Clear();
        selectedPoints.Clear();
        transformTriggeredThisGesture = false;
        hasDraggedThisGesture = false;
        isPress = false;
        
        fingerLine.gameObject.SetActive(false);
        if (fingerGraphic != null)
            fingerGraphic.color = fingerColor;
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
    private void CreateJoint(Vector3 worldPos)
    {
        if (jointPrefab == null)
        {
            return;
        }
        GameObject joint = Instantiate(jointPrefab.gameObject, worldPos, Quaternion.identity, fingerLine.parent);
        joint.SetActive(true);
        joints.Add(joint);
    }
}