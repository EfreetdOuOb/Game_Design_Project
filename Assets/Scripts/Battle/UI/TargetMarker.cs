using DG.Tweening;
using UnityEngine;

/// <summary>
/// 在「目前選取的敵人」頭上（血條上方）顯示一個上下浮動的小箭頭。
/// 整場共用同一個箭頭，換目標時移過去並彈一下。只負責顯示，選取誰由 <see cref="GestureCombatActionHandler"/> 決定。
/// 由 GestureCombatActionHandler 自動掛上預設版本；想換成自己的圖，就在玩家身上掛這個元件並指定圖片。
/// </summary>
[DisallowMultipleComponent]
public class TargetMarker : MonoBehaviour
{
    [Tooltip("選填：自己的箭頭圖。留空就用程式畫的箭頭。")]
    [SerializeField] private Sprite _customSprite;
    [SerializeField] private Color _color = new Color(1f, 0.82f, 0.25f, 1f);
    [Tooltip("只有一個敵人時也顯示")]
    [SerializeField] private bool _showForSingleEnemy = true;

    [Header("大小與動態（單位是敵人高度的比例）")]
    [SerializeField, Min(0.02f)] private float _size = 0.26f;
    [SerializeField, Min(0f)] private float _gap = 0.06f;
    [SerializeField, Min(0f)] private float _bobDistance = 0.05f;
    [SerializeField, Min(0f)] private float _bobsPerSecond = 1.2f;

    private readonly Vector3[] corners = new Vector3[4];
    private GestureCombatActionHandler handler;
    private CombatActor target;
    private EnemyTintController targetBody;
    private RectTransform targetBar;
    private SpriteRenderer arrow;
    private Tween popTween;
    private float popScale = 1f;

    private void Awake()
    {
        handler = GetComponent<GestureCombatActionHandler>();
    }

    private void OnEnable()
    {
        if (handler == null)
            return;

        handler.OnTargetChanged += HandleTargetChanged;
        HandleTargetChanged(handler.CurrentTarget);
    }

    private void OnDisable()
    {
        if (handler != null)
            handler.OnTargetChanged -= HandleTargetChanged;

        if (arrow != null)
            arrow.enabled = false;
    }

    private void OnDestroy()
    {
        popTween?.Kill();
        if (arrow != null)
            Destroy(arrow.gameObject);
    }

    private void HandleTargetChanged(CombatActor newTarget)
    {
        target = newTarget;
        targetBody = null;
        targetBar = null;
        if (target == null)
            return;

        targetBody = target.GetComponent<EnemyTintController>();
        popTween?.Kill();
        popScale = 1.8f;
        popTween = DOTween.To(() => popScale, v => popScale = v, 1f, 0.25f).SetEase(Ease.OutBack).SetLink(gameObject);
    }

    private void LateUpdate()
    {
        bool visible = CombatTargetQuery.IsAlive(target)
            && (_showForSingleEnemy || CombatTargetQuery.CountAliveEnemies() > 1);

        if (arrow == null)
        {
            if (!visible)
                return;
            arrow = BuildArrow();
        }

        arrow.enabled = visible;
        Camera cam = Camera.main;
        if (!visible || cam == null)
            return;

        float height = 1f;
        Vector3 top = target.transform.position + Vector3.up;
        if (targetBody != null)
        {
            targetBody.EnsureCache();
            if (targetBody.BoundsReady)
            {
                height = Mathf.Max(0.1f, targetBody.ModelBounds.size.y);
                top = targetBody.HeadPosition;
            }
        }

        // 血條在頭上，箭頭要再高一點才不會疊在一起
        // 血條畫面是敵人 Start 時才建的，比選目標晚的話在這裡補抓
        if (targetBar == null && target.TryGetComponent(out EnemyHudView hud))
            targetBar = hud.Bounds;

        // 多怪時資訊疊了幾層，箭頭改指在頭上
        if (BattleFormation.Instance != null && BattleFormation.Instance.TryGetSpot(target, out _)
            && target.TryGetComponent(out EnemyHudView spreadHud))
        {
            height = spreadHud.ScreenScale;     // 站得遠的放大，畫面上箭頭一樣大
            // 模型外框含武器（哥布林的棍子），左右位置改對準身體的碰撞框
            Collider body = target.GetComponentInChildren<Collider>();
            if (body != null)
                top = new Vector3(body.bounds.center.x, top.y, body.bounds.center.z);
        }
        else if (targetBar != null)
        {
            targetBar.GetWorldCorners(corners);
            Vector3 barTop = (corners[1] + corners[2]) * 0.5f;
            if (barTop.y > top.y)
                top = barTop;
        }

        float bob = Mathf.Sin(Time.time * _bobsPerSecond * Mathf.PI * 2f) * _bobDistance;
        Transform arrowTransform = arrow.transform;
        arrowTransform.SetPositionAndRotation(
            top + Vector3.up * (height * (_gap + _bobDistance + _size * 0.5f + bob)),
            cam.transform.rotation);
        arrowTransform.localScale = Vector3.one * (height * _size * popScale / Mathf.Max(0.001f, arrow.sprite.bounds.size.y));
    }

    private SpriteRenderer BuildArrow()
    {
        GameObject go = new GameObject("TargetMarker", typeof(SpriteRenderer));
        SpriteRenderer spriteRenderer = go.GetComponent<SpriteRenderer>();
        spriteRenderer.sprite = _customSprite != null ? _customSprite : CombatUiSprites.ArrowDown;
        spriteRenderer.color = _color;
        spriteRenderer.sortingOrder = 400;
        WorldInfoLayer.Apply(go);
        return spriteRenderer;
    }
}
