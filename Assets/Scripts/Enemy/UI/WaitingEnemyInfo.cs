using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Pointer = UnityEngine.InputSystem.Pointer;

/// <summary>
/// 還沒上場的敵人先不顯示血條、意圖和狀態；玩家把游標移到牠身上才顯示，並附上敵人概況。
/// 被範圍技能打到時也會短暫顯示，讓玩家看到剩多少血。由 <see cref="EnemyHealthBarUI"/> 自動掛上。
/// </summary>
[DisallowMultipleComponent]
public class WaitingEnemyInfo : MonoBehaviour
{
    private static readonly Color WaitingTint = new Color(0.16f, 0.2f, 0.3f, 1f);

    [SerializeField, Min(0.1f)] private float _fadeSpeed = 6f;
    [Tooltip("等候中受到傷害時，血條顯示多久（秒）")]
    [SerializeField, Min(0f)] private float _showAfterDamage = 1.6f;
    [Tooltip("被打倒後血條再留多久（秒）；太久會和走上前的下一隻重疊")]
    [SerializeField, Min(0f)] private float _showAfterDeath = 0.6f;
    [Tooltip("等候中的敵人變暗多少，0 = 不變暗")]
    [SerializeField, Range(0f, 1f)] private float _dim = 0.45f;

    private readonly List<TooltipTrigger> hoverAreas = new List<TooltipTrigger>();
    private EnemyCombatAI ai;
    private CombatActor actor;
    private EnemyTintController tint;
    private Collider body;
    private Canvas canvas;
    private CanvasGroup group;
    private float showUntil;
    private float tintAmount = -1f;
    private const float UnselectedDim = 0.3f;     // 多怪戰沒選中的稍微變暗
    private GestureCombatActionHandler handler;
    private bool hovered;
    private bool initialized;

    /// <summary>資訊目前有沒有要顯示（場上、被指著、或剛受傷）</summary>
    public bool IsRevealed { get; private set; }

    public void Bind(EnemyCombatAI enemy, Canvas infoCanvas)
    {
        ai = enemy;
        actor = enemy.enemyActor;
        canvas = infoCanvas;
        body = GetComponentInChildren<Collider>();
        tint = GetComponent<EnemyTintController>();
        group = canvas.GetComponent<CanvasGroup>();
        if (group == null)
            group = canvas.gameObject.AddComponent<CanvasGroup>();

        actor.OnDamageResolved += HandleDamage;
    }

    private void OnDisable()
    {
        SetHovered(false);
    }

    private void OnDestroy()
    {
        if (actor != null)
            actor.OnDamageResolved -= HandleDamage;
    }

    private void HandleDamage(DamageResult result)
    {
        showUntil = Time.time + (CombatTargetQuery.IsAlive(actor) ? _showAfterDamage : _showAfterDeath);
    }

    private void Update()
    {
        if (actor == null || group == null)
            return;

        // 多怪戰每隻的意圖都要看得到
        bool onStage = CombatTargetQuery.IsOnStage(actor)
            || (BattleFormation.Instance != null && BattleFormation.Instance.TryGetSpot(actor, out _));
        bool waiting = !onStage && CombatTargetQuery.IsAlive(actor);
        SetHovered(waiting && IsPointerOver());

        IsRevealed = onStage || hovered || Time.time < showUntil;
        float target = IsRevealed ? 1f : 0f;
        group.alpha = initialized ? Mathf.MoveTowards(group.alpha, target, _fadeSpeed * Time.deltaTime) : target;

        if (tint != null)
            UpdateTint(waiting);

        initialized = true;
    }

    private void UpdateTint(bool waiting)
    {
        float target = waiting && !hovered ? _dim : 0f;
        if (BattleFormation.Instance != null && BattleFormation.Instance.TryGetSpot(actor, out _)
            && CombatTargetQuery.IsAlive(actor))
        {
            if (handler == null)
                handler = FindAnyObjectByType<GestureCombatActionHandler>();
            target = handler != null && handler.CurrentTarget != actor ? UnselectedDim : 0f;
        }
        float next = initialized ? Mathf.MoveTowards(tintAmount, target, 2.5f * Time.deltaTime) : target;
        if (Mathf.Approximately(next, tintAmount))
            return;

        tintAmount = next;
        tint.SetChannel(TintChannel.Waiting, WaitingTint, tintAmount);
    }

    private void SetHovered(bool value)
    {
        if (hovered == value)
            return;

        hovered = value;
        if (hovered)
            TooltipSystem.Instance.Show(this, () => CombatTooltips.ForEnemyOverview(ai));
        else
            TooltipSystem.Existing?.Hide(this);
    }

    private bool IsPointerOver()
    {
        Camera cam = Camera.main;
        Pointer device = Pointer.current;   // 滑鼠、電繪筆、觸控共用
        if (cam == null || device == null)
            return false;

        Vector2 pointer = device.position.ReadValue();
        if (body != null && body.Raycast(cam.ScreenPointToRay(pointer), out _, 500f))
            return true;

        // 血條比身體高出一截，游標從身體移到血條上時不能消失
        canvas.GetComponentsInChildren(hoverAreas);
        for (int i = 0; i < hoverAreas.Count; i++)
        {
            if (RectTransformUtility.RectangleContainsScreenPoint((RectTransform)hoverAreas[i].transform, pointer, cam))
                return true;
        }

        return false;
    }
}
