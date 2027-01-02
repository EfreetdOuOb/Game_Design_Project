using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using Pointer = UnityEngine.InputSystem.Pointer;

/// <summary>
/// 多怪戰的「選中」：點身體、血條或意圖換目標；選中的往前踏一步、腳下金圈、身體亮邊。
/// 單怪時什麼都不做。由 <see cref="BattleFormation"/> 自動掛上。
/// </summary>
[DisallowMultipleComponent]
public class MultiEnemySelection : MonoBehaviour
{
    private const float StepDistance = 0.35f;     // 往前踏多遠（公尺）
    private const float StepTime = 0.18f;
    private const float RingScale = 1.25f;        // 金圈比身體寬多少

    private static readonly List<RaycastResult> Hits = new List<RaycastResult>();
    private static int hoverFrame = -1;
    private static CombatActor hovered;

    private class Member
    {
        public float step;          // 0 = 原位，1 = 踏出去
        public Vector3 offset;      // 目前加在位置上的位移
    }

    private readonly Dictionary<CombatActor, Member> members = new Dictionary<CombatActor, Member>();
    private readonly List<CombatActor> alive = new List<CombatActor>();
    private GestureCombatActionHandler handler;
    private Transform player;
    private SpriteRenderer ring;
    private CombatActor ringActor;
    private Transform leftFoot;
    private Transform rightFoot;

    /// <summary>游標現在指著哪隻敵人（身體、血條或意圖）；沒指到是 null</summary>
    public static CombatActor Hovered
    {
        get
        {
            if (hoverFrame != Time.frameCount)
            {
                hoverFrame = Time.frameCount;
                Pointer device = Pointer.current;   // 滑鼠、電繪筆、觸控共用
                hovered = device != null ? Pick(device.position.ReadValue()) : null;
            }

            return hovered;
        }
    }

    /// <summary>螢幕上這一點是哪隻敵人；被其他介面（法陣、按鈕、教學暗幕）蓋住時不算</summary>
    public static CombatActor Pick(Vector2 screen)
    {
        EventSystem events = EventSystem.current;
        if (events != null)
        {
            Hits.Clear();
            events.RaycastAll(new PointerEventData(events) { position = screen }, Hits);
            foreach (RaycastResult result in Hits)
            {
                EnemyHudView view = result.gameObject.GetComponentInParent<EnemyHudView>();
                if (view != null)
                    return view.Actor;
                if (!IsInvisibleBackdrop(result.gameObject))
                    return null;
            }
        }

        Camera cam = Camera.main;
        if (cam == null)
            return null;

        // 血條沒有接滑鼠的圖形，直接看範圍
        CombatActor onHud = EnemyHudView.ActorAt(screen, cam);
        if (onHud != null)
            return onHud;

        if (!Physics.Raycast(cam.ScreenPointToRay(screen), out RaycastHit hit, 500f))
            return null;

        EnemyHudView body = hit.collider.GetComponentInParent<EnemyHudView>();
        return body != null ? body.Actor : null;
    }

    // 畫面上鋪著一層接滑鼠用的全透明底板（MagicPanel），不算遮住
    private static bool IsInvisibleBackdrop(GameObject hit)
    {
        return hit.TryGetComponent(out UnityEngine.UI.Image image) && image.color.a <= 0f
            && hit.GetComponents<Component>().Length == 3;     // 只有 RectTransform、CanvasRenderer、Image
    }

    private void Update()
    {
        BattleFormation formation = BattleFormation.Instance;
        if (formation == null)
            return;

        if (handler == null)
            handler = FindAnyObjectByType<GestureCombatActionHandler>();

        HandleClick(formation);
        UpdateStep(formation);
    }

    private void HandleClick(BattleFormation formation)
    {
        Pointer device = Pointer.current;
        if (handler == null || device == null || !device.press.wasPressedThisFrame)
            return;

        // 出招和敵人回合的演出中不能換
        if (TurnManager.Instance != null && TurnManager.Instance.CurrentPhase != TurnPhase.PlayerTurn)
            return;
        if (BattleStageDirector.Instance != null && BattleStageDirector.Instance.InAction)
            return;

        CombatActor picked = Pick(device.position.ReadValue());
        if (picked != null && formation.TryGetSpot(picked, out _))
            handler.TrySelectTarget(picked);
    }

    // 踏步用「加減位移」做，不蓋掉受擊、出招自己的移動
    private void UpdateStep(BattleFormation formation)
    {
        // 有人倒下在重新排位時，位置由隊伍控制
        if (formation.IsAdvancing)
        {
            members.Clear();
            ShowRing(null);
            return;
        }

        CombatActor selected = handler != null ? handler.CurrentTarget : null;
        if (selected != null && (!CombatTargetQuery.IsAlive(selected) || !formation.TryGetSpot(selected, out _)))
            selected = null;

        if (player == null)
        {
            PlayerAnimator found = FindAnyObjectByType<PlayerAnimator>();
            player = found != null ? found.transform : null;
        }

        CombatTargetQuery.CollectAliveEnemies(alive);
        foreach (CombatActor actor in alive)
        {
            if (!formation.TryGetSpot(actor, out BattleFormation.Spot spot))
                continue;

            if (!members.TryGetValue(actor, out Member member))
                members[actor] = member = new Member();

            member.step = Mathf.MoveTowards(member.step, actor == selected ? 1f : 0f, Time.deltaTime / StepTime);
            Vector3 toPlayer = player != null
                ? Vector3.ProjectOnPlane(player.position - spot.position, Vector3.up).normalized
                : Vector3.forward;
            Vector3 offset = toPlayer * (StepDistance * Mathf.SmoothStep(0f, 1f, member.step));
            actor.transform.position += offset - member.offset;
            member.offset = offset;

            SetHighlight(actor, actor == selected);
        }

        ShowRing(selected);
    }

    private static void SetHighlight(CombatActor actor, bool on)
    {
        if (actor.TryGetComponent(out EnemyTintController tint))
            tint.SetHighlight(on);
    }

    private void ShowRing(CombatActor selected)
    {
        if (selected == null)
        {
            if (ring != null)
                ring.enabled = false;
            return;
        }

        if (ring == null)
            ring = BuildRing();

        Collider body = selected.GetComponentInChildren<Collider>();
        Vector3 center = FootCenter(selected, body);
        float width = body != null ? Mathf.Max(body.bounds.size.x, body.bounds.size.z) * RingScale : 1.5f;
        ring.enabled = true;
        ring.transform.SetPositionAndRotation(new Vector3(center.x, selected.transform.position.y + 0.03f, center.z),
            Quaternion.Euler(90f, 0f, 0f));
        ring.transform.localScale = Vector3.one * width;
    }

    // 模型的腳不一定在碰撞框正中間（哥布林偏了半公尺）：有腳的骨架就對準兩腳中間
    private Vector3 FootCenter(CombatActor actor, Collider body)
    {
        if (actor != ringActor)
        {
            ringActor = actor;
            leftFoot = rightFoot = null;
            foreach (Transform part in actor.GetComponentsInChildren<Transform>())
            {
                if (part.name.EndsWith(":LeftFoot"))
                    leftFoot = part;
                else if (part.name.EndsWith(":RightFoot"))
                    rightFoot = part;
            }
        }

        if (leftFoot != null && rightFoot != null)
            return (leftFoot.position + rightFoot.position) * 0.5f;

        return body != null ? body.bounds.center : actor.transform.position;
    }

    // 平塗的金色圓圈：深色外框、往下偏一點的實心陰影；圖的寬度是 1 公尺
    private SpriteRenderer BuildRing()
    {
        const int size = 256;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
        Color32 gold = UiPaint.Hex(0xFFCC45);
        Color32 dark = UiPaint.Hex(0x1A0F22);
        Color32[] pixels = new Color32[size * size];
        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float radius = Mathf.Sqrt((x - half) * (x - half) + (y - half) * (y - half));
                float shadow = Mathf.Sqrt((x - half) * (x - half) + (y - half + 7f) * (y - half + 7f));
                Color32 color = default;
                if (radius <= 120f && radius >= 96f)
                    color = radius > 115f || radius < 101f ? dark : gold;
                else if (shadow <= 120f && shadow >= 96f)
                    color = UiPaint.Fade(dark, 0.75f);
                pixels[y * size + x] = color;
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply();

        SpriteRenderer renderer = new GameObject("SelectedRing", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
        renderer.transform.SetParent(transform, false);
        renderer.sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return renderer;
    }

    private void OnDisable()
    {
        members.Clear();
        ShowRing(null);
    }
}
