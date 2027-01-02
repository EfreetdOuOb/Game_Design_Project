using System.Collections;
using DG.Tweening;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 王才有的兩段演出：開戰前的進場（鏡頭從腳往上到頭、吼一聲、跳出名字，點一下跳過），
/// 以及半血時只發生一次的第二階段（吼、變色、音樂變急，之後攻擊力提高、每回合都干擾）。
/// 掛在王的 prefab 上就會生效；什麼時候演由 <see cref="BattleController"/> 決定。
/// </summary>
[RequireComponent(typeof(EnemyCombatAI), typeof(EnemyTintController))]
[DisallowMultipleComponent]
public class BossEncounter : MonoBehaviour
{
    [Header("進場")]
    [Tooltip("名字上方的小字")]
    [SerializeField] private string _title = "終點的守門者";
    [Tooltip("鏡頭從腳往上移到頭花幾秒")]
    [SerializeField, Min(0.1f)] private float _tiltDuration = 1.4f;
    [Tooltip("名字停留幾秒")]
    [SerializeField, Min(0f)] private float _nameHold = 1f;
    [Tooltip("鏡頭拉回戰鬥花幾秒")]
    [SerializeField, Min(0f)] private float _pullBack = 0.8f;
    [Tooltip("鏡頭距離＝王的身高 × 這個數")]
    [SerializeField, Min(0.5f)] private float _cameraDistance = 1.6f;
    [Tooltip("鏡頭從王的正面往旁邊繞幾度")]
    [SerializeField, Range(-90f, 90f)] private float _cameraAngle = 22f;
    [SerializeField] private string _roarAnimation = "攻擊";

    [Header("第二階段")]
    [SerializeField, Min(0)] private int _attackBonus = 3;
    [SerializeField] private Color _enrageColor = new Color(1f, 0.22f, 0.18f, 1f);
    [SerializeField, Range(0f, 1f)] private float _enrageStrength = 0.5f;
    [SerializeField, Min(0f)] private float _enrageHold = 2.2f;

    private EnemyCombatAI ai;
    private EnemyTintController tint;
    private EnemyHitAnimator animator3d;
    private CinemachineCamera view;
    private GameObject overlay;
    private Canvas[] hiddenCanvases;
    private bool skipped, showDone, cutBlend;
    private int phase; // 0 = 還沒半血、1 = 演過了還沒加強、2 = 已加強

    /// <summary>進場演完（或跳過）後要做的事：開始第一回合</summary>
    private System.Action introDone;

    private void Awake()
    {
        ai = GetComponent<EnemyCombatAI>();
        tint = GetComponent<EnemyTintController>();
    }

    public void PrepareIntro(System.Action done) => introDone = done;

    // 用 Start：生成當下戰鬥畫面可能還沒打開
    private IEnumerator Start()
    {
        if (introDone == null)
            yield break;

        yield return Intro();

        System.Action done = introDone;
        introDone = null;
        done();
    }

    private void OnDisable()
    {
        Cleanup();
    }

    // ---- 進場 ----

    private IEnumerator Intro()
    {
        // 頭上資訊是開場那一格才生出來的，等它生好再藏
        HideCircle();
        yield return null;
        SetHudVisible(false);
        HideCircle();
        if (BattleFormation.Instance != null)
            yield return BattleFormation.Instance.WaitUntilReady();

        animator3d = GetComponent<EnemyHitAnimator>();
        skipped = showDone = cutBlend = false;
        overlay = CreateOverlay("BossIntro", () => skipped = true);
        CreateCamera();

        Coroutine show = StartCoroutine(Show());
        while (!showDone && !skipped)
            yield return null;

        if (skipped)
        {
            StopCoroutine(show);
            if (animator3d != null)
                animator3d.ReturnToIdle();
        }

        // 拉回戰鬥鏡頭：跳過就直接切
        cutBlend = skipped;
        overlay.SetActive(false);
        view.transform.DOKill();
        view.enabled = false;
        if (skipped)
            yield return null;
        else
            yield return new WaitForSeconds(_pullBack);

        SetHudVisible(true);
        MagicCircleMotion circle = FindAnyObjectByType<MagicCircleMotion>(FindObjectsInactive.Include);
        if (circle != null && !skipped)
            yield return circle.Restore(PlayerScreenPoint());
        else if (circle != null)
            circle.ShowImmediately();

        Cleanup();
    }

    private IEnumerator Show()
    {
        tint.EnsureCache();
        Bounds body = tint.ModelBounds;
        float feet = transform.position.y;
        float height = Mathf.Max(0.5f, body.max.y - feet);

        Vector3 toPlayer = ai.playerActor != null ? ai.playerActor.transform.position - transform.position : transform.forward;
        toPlayer = Vector3.ProjectOnPlane(toPlayer, Vector3.up).normalized;
        Vector3 offset = Quaternion.AngleAxis(_cameraAngle, Vector3.up) * toPlayer * (height * _cameraDistance);
        Vector3 ground = new Vector3(transform.position.x, feet, transform.position.z);

        for (float t = 0f; t < _tiltDuration; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / _tiltDuration);
            Aim(ground, offset, Mathf.Lerp(height * 0.08f, height * 0.85f, k));
            yield return null;
        }

        Aim(ground, offset, height * 0.85f);
        Roar();
        // 吼的時候退一步，整隻王和名字都看得到
        view.transform.DOMove(ground + offset * 1.75f + Vector3.up * (height * 0.7f), 0.35f).SetEase(Ease.OutCubic);
        view.transform.DORotateQuaternion(
            Quaternion.LookRotation(ground + Vector3.up * (height * 0.5f) - (ground + offset * 1.75f + Vector3.up * (height * 0.7f))), 0.35f)
            .SetEase(Ease.OutCubic)
            .OnComplete(() => view.transform.DOShakePosition(0.45f, height * 0.04f, 24));

        yield return new WaitForSeconds(0.35f);
        AddText(overlay.transform, _title, 40, -250f, TooltipContent.TitleColor);
        AddText(overlay.transform, ai.displayName, 120, -340f, Color.white);
        yield return new WaitForSeconds(_nameHold);
        showDone = true;
    }

    private void Aim(Vector3 ground, Vector3 offset, float y)
    {
        Vector3 position = ground + offset + Vector3.up * y;
        view.transform.SetPositionAndRotation(position, Quaternion.LookRotation(ground + Vector3.up * y - position));
    }

    private void CreateCamera()
    {
        GameObject go = new GameObject("BossIntroCamera");
        view = go.AddComponent<CinemachineCamera>();
        view.Priority = 100;
        if (Camera.main != null)
            view.Lens.FieldOfView = Camera.main.fieldOfView;

        // 進場一律直接切進來，出去時才慢慢拉
        CinemachineCore.GetBlendOverride += ResolveBlend;

        Bounds body = tint.ModelBounds;
        go.transform.position = transform.position + Vector3.up * body.size.y;
    }

    private CinemachineBlendDefinition ResolveBlend(ICinemachineCamera from, ICinemachineCamera to,
        CinemachineBlendDefinition defaultBlend, Object owner)
    {
        if (ReferenceEquals(to, view))
            return new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f);

        if (ReferenceEquals(from, view))
            return cutBlend
                ? new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f)
                : new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, _pullBack);

        return defaultBlend;
    }

    private static void HideCircle()
    {
        MagicCircleMotion circle = FindAnyObjectByType<MagicCircleMotion>(FindObjectsInactive.Include);
        if (circle != null)
            circle.HideImmediately();
    }

    private Vector2 PlayerScreenPoint()
    {
        Camera cam = Camera.main;
        if (cam == null || ai.playerActor == null)
            return new Vector2(Screen.width, Screen.height) * 0.5f;

        return cam.WorldToScreenPoint(ai.playerActor.transform.position + Vector3.up);
    }

    private void SetHudVisible(bool visible)
    {
        if (!visible)
            hiddenCanvases = GetComponentsInChildren<Canvas>();

        if (hiddenCanvases == null)
            return;

        foreach (Canvas canvas in hiddenCanvases)
        {
            if (canvas != null)
                canvas.enabled = visible;
        }
    }

    private void Cleanup()
    {
        CinemachineCore.GetBlendOverride -= ResolveBlend;
        if (view != null)
            Destroy(view.gameObject);
        if (overlay != null)
            Destroy(overlay);
        view = null;
        overlay = null;
    }

    // ---- 第二階段 ----

    /// <summary>半血了、還沒演過。一下就打死的不算</summary>
    public bool NeedsEnrage => phase == 0 && ai.enemyActor.currentHp > 0
        && ai.enemyActor.currentHp * 2 <= ai.enemyActor.maxHp;

    /// <summary>吼、變色、音樂變急、跳出說明</summary>
    public IEnumerator PlayEnrage()
    {
        if (!NeedsEnrage)
            yield break;

        phase = 1;
        BattleSpeed.HoldForCinematic(true);
        animator3d = GetComponent<EnemyHitAnimator>();
        GameAudio.PlayMusic(GameAudio.Sounds.bossEnrageMusic, 0.6f);
        Roar();

        float strength = 0f;
        DOTween.To(() => strength, v =>
            {
                strength = v;
                tint.SetChannel(TintChannel.Enrage, _enrageColor, v);
            }, _enrageStrength, 0.6f)
            .SetLink(gameObject);

        overlay = CreateOverlay("BossEnrage", null);
        AddText(overlay.transform, ai.displayName + "陷入狂怒", 72, -360f, Color.white);
        AddText(overlay.transform, $"本場戰鬥中，攻擊力提升 {_attackBonus} 點，每回合必定施加干擾。", 36, -440f, TooltipContent.TitleColor);
        yield return new WaitForSeconds(_enrageHold);
        Destroy(overlay);
        overlay = null;
        BattleSpeed.HoldForCinematic(false);
    }

    /// <summary>
    /// 真正加強。要在王這回合出完招之後才叫：這回合的意圖數字已經給玩家看過了，不能中途變大。
    /// </summary>
    public void ApplyEnrage()
    {
        if (phase != 1)
            return;

        phase = 2;
        ai.enemyActor.AddAttackBuff(_attackBonus);
        ai.AlwaysInterfere();
    }

    private void Roar()
    {
        GameAudio.Play(GameAudio.Sounds.bossRoar);
        if (animator3d != null)
            StartCoroutine(animator3d.PlayAttackAnimationAndWait(_roarAnimation, 1f, true, 1f, null));
    }

    // ---- 文字 ----

    private static GameObject CreateOverlay(string name, System.Action onClick)
    {
        GameObject go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;

        CanvasScaler scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        // 整面透明的底：擋住底下的按鈕，也接跳過的點擊
        GameObject blocker = new GameObject("Blocker", typeof(RectTransform), typeof(Image));
        RectTransform rect = (RectTransform)blocker.transform;
        rect.SetParent(go.transform, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        Image image = blocker.GetComponent<Image>();
        image.color = Color.clear;
        image.raycastTarget = onClick != null;
        if (onClick != null)
            blocker.AddComponent<ClickCatcher>().Clicked = onClick;

        return go;
    }

    private static void AddText(Transform parent, string content, int size, float y, Color color)
    {
        GameObject go = new GameObject("Text", typeof(RectTransform), typeof(Text), typeof(Outline));
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchoredPosition = new Vector2(0f, y);
        rect.sizeDelta = new Vector2(1600f, size * 1.6f);

        Text text = go.GetComponent<Text>();
        text.font = UiFonts.Bold;
        text.fontSize = size;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = color;
        text.raycastTarget = false;
        text.text = content;

        go.GetComponent<Outline>().effectColor = new Color(0.07f, 0.05f, 0.17f, 0.95f);
        go.GetComponent<Outline>().effectDistance = new Vector2(3f, -3f);
        text.canvasRenderer.SetAlpha(0f);
        text.CrossFadeAlpha(1f, 0.25f, true);
    }

    private class ClickCatcher : MonoBehaviour, IPointerClickHandler
    {
        public System.Action Clicked;

        public void OnPointerClick(PointerEventData eventData) => Clicked?.Invoke();
    }
}
