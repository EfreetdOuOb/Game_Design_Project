using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Pointer = UnityEngine.InputSystem.Pointer;

public enum RestSpotState
{
    /// <summary>可以選：游標移上去會發亮、可以點</summary>
    Available,
    /// <summary>已經選了、效果用掉了</summary>
    Done,
    /// <summary>另一個選項已經選了，這個不能再選</summary>
    Locked
}

/// <summary>
/// 休息區裡可以點的 3D 物件（營火、帳棚）。像選怪物一樣用滑鼠點：
/// 游標移上去外框發亮、按下去縮一下、放開時彈回來並觸發 <see cref="Clicked"/>。
/// 要發亮、縮放的模型由 <see cref="_renderers"/> 指定；這個物件本身只要有一個 Collider 當點擊範圍。
/// 點擊會被畫面上的 UI 擋住（例如冥想的技能列表打開時就點不到背後的物件）。
/// </summary>
[RequireComponent(typeof(Collider))]
public class RestSpotSelectable : MonoBehaviour
{
    private const string OutlineMaterialPath = "Rest/RestHoverOutline";
    private const string MaskMaterialPath = "Rest/RestHoverMask";

    [Header("文字提示")]
    [Tooltip("一直顯示的名稱，例如「營火｜休息」")]
    [SerializeField] private string _title = "營火｜休息";
    [Tooltip("游標移上去才顯示的效果說明")]
    [SerializeField] private string _hint = string.Empty;

    [Header("模型")]
    [Tooltip("要發亮、要跟著縮放的模型（營火有兩塊、帳棚一塊）")]
    [SerializeField] private Renderer[] _renderers = Array.Empty<Renderer>();
    [Tooltip("文字標籤離模型頂端多高（公尺）")]
    [SerializeField, Min(0f)] private float _labelHeight = 0.5f;

    [Header("外框與點擊動效")]
    [Tooltip("發亮外框的粗細：模型從中心放大的比例（0.06 = 放大 6%）")]
    [SerializeField, Min(0f)] private float _outlineGrow = 0.07f;
    [SerializeField] private float _hoverScale = 1.03f;
    [Tooltip("按下去時縮到幾倍")]
    [SerializeField, Range(0.5f, 1f)] private float _pressScale = 0.93f;
    [Tooltip("放開（確定點擊）時彈到幾倍再回來")]
    [SerializeField, Min(1f)] private float _releaseOvershoot = 1.07f;

    private sealed class Hull
    {
        public Transform transform;
        public MeshRenderer renderer;
        public MeshRenderer mask;
        public Vector3 centerLocal;
    }

    private readonly List<Hull> hulls = new List<Hull>();
    private Transform pivot;
    private Bounds bounds;
    private bool built;
    private bool hovered;
    private bool pressed;
    private bool selected;
    private float glow;
    private Tween scaleTween;
    private Tween glowTween;

    public event Action<RestSpotSelectable> Clicked;
    public event Action<RestSpotSelectable> HoverChanged;

    public string Title => _title;
    public string Hint => _hint;
    public bool IsHovered => hovered;
    /// <summary>點選了、還沒按確定：外框保持亮著、說明一直顯示（電繪筆沒有滑過）</summary>
    public bool IsSelected => selected;
    public RestSpotState State { get; private set; } = RestSpotState.Available;

    /// <summary>標籤要放的世界座標（模型頂端正上方）</summary>
    public Vector3 LabelWorldPosition => new Vector3(bounds.center.x, bounds.max.y + _labelHeight, bounds.center.z);

    public void SetTexts(string title, string hint)
    {
        _title = title;
        _hint = hint;
    }

    public void SetState(RestSpotState state)
    {
        State = state;
        if (state != RestSpotState.Available)
        {
            selected = false;
            ResetVisual();
        }

        HoverChanged?.Invoke(this);
    }

    public void SetSelected(bool on)
    {
        selected = on && State == RestSpotState.Available;
        on = selected;
        float glowTarget = on || hovered ? 1f : 0f;
        SetGlow(glowTarget, 0.12f);
        TweenScale(on || hovered ? _hoverScale : 1f, 0.12f, Ease.OutQuad);
        HoverChanged?.Invoke(this);
    }

    private void Awake()
    {
        Build();
    }

    private void OnDisable()
    {
        ResetVisual();
    }

    private void OnDestroy()
    {
        scaleTween?.Kill();
        glowTween?.Kill();
    }

    private void OnMouseEnter()
    {
        if (!CanInteract())
            return;

        hovered = true;
        GameAudio.Play(GameAudio.Sounds.buttonHover);
        SetGlow(1f, 0.12f);
        TweenScale(_hoverScale, 0.12f, Ease.OutQuad);
        HoverChanged?.Invoke(this);
    }

    private void OnMouseExit()
    {
        if (!hovered && !pressed)
            return;

        hovered = false;
        pressed = false;
        SetGlow(selected ? 1f : 0f, 0.12f);
        TweenScale(selected ? _hoverScale : 1f, 0.12f, Ease.OutQuad);
        HoverChanged?.Invoke(this);
    }

    private void OnMouseDown()
    {
        if (!CanInteract())
            return;

        pressed = true;
        TweenScale(_pressScale, 0.06f, Ease.OutQuad);
    }

    private void OnMouseUpAsButton()
    {
        if (!pressed)
            return;

        pressed = false;
        if (!CanInteract())
        {
            TweenScale(1f, 0.1f, Ease.OutQuad);
            return;
        }

        // 彈回來：先衝過頭再落回目前的大小，外框閃一下
        scaleTween?.Kill();
        Transform target = pivot != null ? pivot : transform;
        scaleTween = DOTween.Sequence()
            .Append(target.DOScale(_releaseOvershoot, 0.1f).SetEase(Ease.OutQuad))
            .Append(target.DOScale(hovered || selected ? _hoverScale : 1f, 0.18f).SetEase(Ease.OutBack))
            .SetLink(gameObject);

        glowTween?.Kill();
        glowTween = DOTween.Sequence()
            .Append(DOTween.To(() => glow, ApplyGlow, 1.8f, 0.08f))
            .Append(DOTween.To(() => glow, ApplyGlow, 1f, 0.25f))
            .SetLink(gameObject);

        GameAudio.Play(GameAudio.Sounds.buttonClick);
        Clicked?.Invoke(this);
    }

    private bool CanInteract()
    {
        if (State != RestSpotState.Available || !isActiveAndEnabled)
            return false;

        // 前面有 UI（技能列表、按鈕）時不處理，免得點穿
        return !IsPointerOverUi();
    }

    private static readonly List<RaycastResult> uiHits = new List<RaycastResult>();

    // 不能用 EventSystem.IsPointerOverGameObject：相機上有 PhysicsRaycaster，
    // 游標移到 3D 物件上時它也會回傳 true，會把自己擋掉。這裡只看有沒有 UI 圖形。
    private static bool IsPointerOverUi()
    {
        EventSystem eventSystem = EventSystem.current;
        Pointer pointer = Pointer.current;
        if (eventSystem == null || pointer == null)
            return false;

        uiHits.Clear();
        eventSystem.RaycastAll(new PointerEventData(eventSystem) { position = pointer.position.ReadValue() }, uiHits);
        for (int i = 0; i < uiHits.Count; i++)
        {
            if (uiHits[i].module is GraphicRaycaster)
                return true;
        }

        return false;
    }

    private void Build()
    {
        if (built)
            return;

        built = true;
        List<Renderer> valid = new List<Renderer>();
        for (int i = 0; i < _renderers.Length; i++)
        {
            if (_renderers[i] != null)
                valid.Add(_renderers[i]);
        }

        if (valid.Count == 0)
            return;

        bounds = valid[0].bounds;
        for (int i = 1; i < valid.Count; i++)
            bounds.Encapsulate(valid[i].bounds);

        // 縮放要以整組模型的中心為準：在中心放一個空物件，把模型掛到它底下（執行時才做，不改場景檔）
        pivot = new GameObject(name + "_Pivot").transform;
        pivot.SetParent(valid[0].transform.parent, false);
        pivot.position = bounds.center;
        for (int i = 0; i < valid.Count; i++)
            valid[i].transform.SetParent(pivot, true);

        Material outline = Resources.Load<Material>(OutlineMaterialPath);
        Material mask = Resources.Load<Material>(MaskMaterialPath);
        if (outline == null || mask == null)
        {
            Debug.LogWarning($"[休息區] 找不到 Resources/{OutlineMaterialPath} 或 {MaskMaterialPath}，{name} 不會有發亮外框", this);
            return;
        }

        for (int i = 0; i < valid.Count; i++)
        {
            MeshFilter filter = valid[i].GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null)
                continue;

            MeshRenderer renderer = CreateOverlay(valid[i], filter.sharedMesh, outline, "_Outline");

            hulls.Add(new Hull
            {
                transform = renderer.transform,
                renderer = renderer,
                mask = CreateOverlay(valid[i], filter.sharedMesh, mask, "_Mask"),
                centerLocal = valid[i].transform.InverseTransformPoint(bounds.center)
            });
        }
    }

    // 疊在模型上的額外一層（外框或記號），預設不顯示
    private static MeshRenderer CreateOverlay(Renderer source, Mesh mesh, Material material, string suffix)
    {
        GameObject go = new GameObject(source.name + suffix);
        go.layer = source.gameObject.layer;
        go.transform.SetParent(source.transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer renderer = go.AddComponent<MeshRenderer>();
        Material[] materials = new Material[mesh.subMeshCount];
        for (int m = 0; m < materials.Length; m++)
            materials[m] = material;
        renderer.sharedMaterials = materials;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.enabled = false;
        return renderer;
    }

    private void SetGlow(float target, float duration)
    {
        glowTween?.Kill();
        glowTween = DOTween.To(() => glow, ApplyGlow, target, duration).SetLink(gameObject);
    }

    // glow 0 = 沒有外框，1 = 外框完整，超過 1 = 點擊時多撐開一點
    private void ApplyGlow(float value)
    {
        glow = value;
        float grow = 1f + _outlineGrow * value;
        for (int i = 0; i < hulls.Count; i++)
        {
            Hull hull = hulls[i];
            hull.renderer.enabled = value > 0.001f;
            hull.mask.enabled = hull.renderer.enabled;
            hull.transform.localScale = Vector3.one * grow;
            // 以整組中心放大：位置要補償，不然會往模型原點的方向偏
            hull.transform.localPosition = hull.centerLocal * (1f - grow);
        }
    }

    private void TweenScale(float scale, float duration, Ease ease)
    {
        scaleTween?.Kill();
        Transform target = pivot != null ? pivot : transform;
        scaleTween = target.DOScale(scale, duration).SetEase(ease).SetLink(gameObject);
    }

    private void ResetVisual()
    {
        hovered = false;
        pressed = false;
        scaleTween?.Kill();
        glowTween?.Kill();
        if (pivot != null)
            pivot.localScale = Vector3.one;

        ApplyGlow(0f);
    }
}
