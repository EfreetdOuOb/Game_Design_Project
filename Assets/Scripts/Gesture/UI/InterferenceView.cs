using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 干擾發生時的演出：敵人頭上跳短句，同時一道光從敵人飛到法陣上的位置，飛到才顯示效果。
/// 由 <see cref="ui_thread"/> 自動掛在法陣上；演完之前不能畫線。
/// </summary>
public class InterferenceView : MonoBehaviour
{
    private const float FlySeconds = 0.45f;
    private const float FlashSeconds = 0.15f;
    private const int TrailDots = 5;
    // 敵人身上光出發的高度（離腳底幾公尺）
    private const float SourceHeight = 1.2f;

    private static readonly Color32 Glow = new Color32(0xFF, 0x9F, 0x4A, 0x66);
    private static readonly Color32 Core = new Color32(0xFF, 0xE3, 0xA3, 0xFF);
    private static readonly Color32 Rim = new Color32(0xD9, 0x6A, 0x2A, 0xFF);
    private static readonly Color32 Clear = new Color32(0, 0, 0, 0);
    private static readonly Color32 SealRed = new Color32(0xDB, 0x4A, 0x31, 0xFF);
    private static readonly Color32 SealEdge = new Color32(0x4E, 0x10, 0x16, 0xFF);
    private static readonly Color32 SealFill = new Color32(0x14, 0x0A, 0x12, 0xD8);

    private ui_thread input;
    private RectTransform layer;
    private RectTransform sealMark;
    private int drawnSeal = -1;
    private RectTransform wallMark;
    private int drawnWall = -1;

    public void Bind(ui_thread owner)
    {
        input = owner;

        GameObject go = new GameObject("Interference", typeof(RectTransform));
        go.layer = gameObject.layer;
        layer = (RectTransform)go.transform;
        layer.SetParent(transform, false);
        layer.sizeDelta = Vector2.zero;
        layer.localPosition = Vector3.zero;

        if (TurnManager.Instance != null)
        {
            TurnManager.Instance.OnPlayerTurnStart += Present;
            TurnManager.Instance.OnPlayerTurnEnd += BoardInterference.EndPlayerTurn;
        }

        // 開戰時回合事件比法陣打開得早
        Present();
    }

    private void OnDestroy()
    {
        if (TurnManager.Instance != null)
        {
            TurnManager.Instance.OnPlayerTurnStart -= Present;
            TurnManager.Instance.OnPlayerTurnEnd -= BoardInterference.EndPlayerTurn;
        }
    }

    // 演到一半被關掉的話直接顯示，才不會一直鎖住畫線
    private void OnDisable()
    {
        StopAllCoroutines();
        InterferenceHint.Close();
        FirstTimeHint.Close();
        for (int i = BoardInterference.Pending.Count - 1; i >= 0; i--)
            BoardInterference.Reveal(BoardInterference.Pending[i]);

        if (layer != null)
        {
            for (int i = layer.childCount - 1; i >= 0; i--)
            {
                if (layer.GetChild(i).name == "Light")
                    Destroy(layer.GetChild(i).gameObject);
            }
        }
    }

    private void LateUpdate()
    {
        // 換場、重新開始時把說明收掉
        if (GameFlowController.Instance != null && GameFlowController.Instance.CurrentPhase != GamePhase.Battle)
            InterferenceHint.Close();

        if (input == null)
            return;

        UpdateSeal();
        UpdateWall();
    }

    // 被封的點：暗色蓋子、紅圈、打叉。光飛到才出現
    private void UpdateSeal()
    {
        int pointId = BoardInterference.SealedPointId;
        if (pointId > 0 && BoardInterference.IsPending(pointId))
            pointId = -1;
        if (pointId == drawnSeal)
            return;

        drawnSeal = pointId;
        if (sealMark != null)
            Destroy(sealMark.gameObject);

        RectTransform point = pointId > 0 ? input.pointRegistry.GetPointTransformById(pointId) : null;
        if (point == null)
            return;

        GameObject go = new GameObject("Seal", typeof(RectTransform));
        go.layer = gameObject.layer;
        sealMark = (RectTransform)go.transform;
        sealMark.SetParent(layer, false);
        sealMark.sizeDelta = Vector2.zero;
        sealMark.localPosition = transform.InverseTransformPoint(point.TransformPoint(point.rect.center));

        float radius = point.rect.width * 0.5f * point.localScale.x;
        UiShape.Create("Cover", sealMark).Set(UiShape.Circle(radius + 12f, default),
            new UiShape.Band(SealEdge, 3f), new UiShape.Band(SealRed, 9f),
            new UiShape.Band(SealEdge, 3f), new UiShape.Band(SealFill));

        float arm = radius * 0.62f;
        foreach (float side in new[] { 1f, -1f })
        {
            Vector2 end = new Vector2(side * arm, arm) * 0.8f;
            UiShape.Create("BarEdge", sealMark).Set(UiShape.Taper(-end * 1.08f, end * 1.08f, 22f, 22f), new UiShape.Band(SealEdge));
            UiShape.Create("Bar", sealMark).Set(UiShape.Taper(-end, end, 13f, 13f), new UiShape.Band(SealRed));
        }
    }

    // 牆：深色外框、紅色牆身、幾道磚縫。滑過去有說明
    private void UpdateWall()
    {
        int spot = BoardInterference.IsPending(BoardInterference.Kind.Wall) ? -1 : BoardInterference.WallSpot;
        if (spot == drawnWall)
            return;

        drawnWall = spot;
        if (wallMark != null)
            Destroy(wallMark.gameObject);

        if (spot < 0 || !TryWall(spot, out Vector2 from, out Vector2 to))
            return;

        GameObject go = new GameObject("Wall", typeof(RectTransform), typeof(Image));
        go.layer = gameObject.layer;
        wallMark = (RectTransform)go.transform;
        wallMark.SetParent(layer, false);
        // 感應範圍（看不見）跟著牆轉
        wallMark.sizeDelta = new Vector2(GestureBoardRules.WallLength, 40f);
        wallMark.localPosition = (from + to) * 0.5f;
        Vector2 along = (to - from).normalized;
        wallMark.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(along.y, along.x) * Mathf.Rad2Deg);
        go.GetComponent<Image>().color = Clear;
        TooltipTrigger.Attach(go, CombatTooltips.ForWall, showWhilePressed: true);

        Vector2 half = Vector2.right * (GestureBoardRules.WallLength * 0.5f);
        UiShape.Create("Edge", wallMark).Set(UiShape.Taper(-half, half, 30f, 30f), new UiShape.Band(SealEdge));
        UiShape.Create("Body", wallMark).Set(UiShape.Taper(-half * 0.97f, half * 0.97f, 20f, 20f), new UiShape.Band(SealRed));
        for (int i = -2; i <= 2; i++)
        {
            Vector2 at = Vector2.right * (i * 40f);
            UiShape.Create("Joint", wallMark).Set(
                UiShape.Taper(at + Vector2.down * 10f, at + Vector2.up * 10f, 5f, 5f), new UiShape.Band(SealEdge));
        }
    }

    private bool TryWall(int spot, out Vector2 from, out Vector2 to)
    {
        from = to = Vector2.zero;
        RectTransform a = input.pointRegistry.GetPointTransformById(GestureBoardRules.WallSpots[spot].a);
        RectTransform b = input.pointRegistry.GetPointTransformById(GestureBoardRules.WallSpots[spot].b);
        if (a == null || b == null)
            return false;

        GestureBoardRules.WallSegment(BoardCenter(a), BoardCenter(b), out from, out to);
        return true;
    }

    private Vector2 BoardCenter(RectTransform point) => transform.InverseTransformPoint(point.TransformPoint(point.rect.center));

    private void Present()
    {
        if (!isActiveAndEnabled)
            return;

        List<BoardInterference.Happening> list = new List<BoardInterference.Happening>(BoardInterference.Pending);
        foreach (BoardInterference.Happening happening in list)
            StartCoroutine(Fly(happening));

        StartCoroutine(Explain());
    }

    // 光都飛到、效果顯示出來之後，第一次看到的干擾說明一次
    private IEnumerator Explain()
    {
        while (BoardInterference.Pending.Count > 0)
            yield return null;

        yield return new WaitForSeconds(FlashSeconds + 0.2f);
        if (TurnManager.Instance == null || TurnManager.Instance.CurrentPhase == TurnPhase.PlayerTurn)
        {
            InterferenceHint.TryShow(input, this);
            FirstTimeHint.TryShowOnTurn();
        }
    }

    /// <summary>沿著牆的幾個小範圍（高亮用）。牆是斜的時候，整條的外框會包到太多東西</summary>
    public IEnumerable<RectTransform> WallAnchors()
    {
        if (wallMark == null)
            yield break;

        for (int i = -2; i <= 2; i++)
        {
            string anchorName = "Anchor" + i;
            RectTransform anchor = wallMark.Find(anchorName) as RectTransform;
            if (anchor == null)
            {
                anchor = (RectTransform)new GameObject(anchorName, typeof(RectTransform)).transform;
                anchor.SetParent(wallMark, false);
                anchor.sizeDelta = Vector2.one * 36f;
                anchor.anchoredPosition = Vector2.right * (i * GestureBoardRules.WallLength * 0.22f);
            }

            yield return anchor;
        }
    }

    private IEnumerator Fly(BoardInterference.Happening happening)
    {
        CombatActor source = happening.source;

        if (happening.kind == BoardInterference.Kind.LightMove)
        {
            // 等一格：回合開始的訂閱者都跑完，這回合的光點和技能才抽得到
            yield return null;
            LightPoint light = input.Light;
            happening.pointId = light != null ? light.MovedPointId : -1;
            if (happening.pointId < 0)
            {
                BoardInterference.CancelLightMove(happening);
                yield break;
            }
        }

        RectTransform point = input.pointRegistry != null ? input.pointRegistry.GetPointTransformById(happening.pointId) : null;
        Camera cam = Camera.main;
        Vector2 to = Vector2.zero;
        float radius = 60f;
        bool found = false;
        if (happening.kind == BoardInterference.Kind.Wall)
        {
            int spot = BoardInterference.WallSpot;
            if (spot >= 0 && TryWall(spot, out Vector2 wallFrom, out Vector2 wallTo))
            {
                to = (wallFrom + wallTo) * 0.5f;
                found = true;
            }
        }
        else if (point != null)
        {
            to = BoardCenter(point);
            radius = point.rect.width * 0.5f * point.localScale.x;
            found = true;
        }

        // 放的敵人在那之後倒下了：效果照樣顯示，不演光
        if (!found || cam == null || !CombatTargetQuery.IsAlive(source))
        {
            BoardInterference.Reveal(happening);
            yield break;
        }

        source.GetComponent<CombatFeedbackPresenter>()?.Announce(happening.shout, CombatPalette.Damage, 0.3f);

        Vector2 from = BoardPoint(cam.WorldToScreenPoint(source.transform.position + Vector3.up * SourceHeight));
        // 稍微往上拱的弧線
        Vector2 control = (from + to) * 0.5f + Vector2.up * 160f;

        UiShape[] dots = new UiShape[TrailDots];
        for (int i = TrailDots - 1; i >= 0; i--)
        {
            dots[i] = UiShape.Create("Light", layer);
            float scale = 1f - i * 0.16f;
            dots[i].Set(UiShape.Circle(30f * scale, default, 32),
                new UiShape.Band(Glow, 11f * scale), new UiShape.Band(Rim, 5f * scale), new UiShape.Band(Core));
        }

        for (float time = 0f; time < FlySeconds; time += Time.deltaTime)
        {
            float k = time / FlySeconds;
            for (int i = 0; i < TrailDots; i++)
            {
                float t = Mathf.Clamp01(k - i * 0.06f);
                t = t * t * (3f - 2f * t);
                dots[i].rectTransform.localPosition = Bezier(from, control, to, t);
                dots[i].color = new Color(1f, 1f, 1f, 1f - i * 0.18f);
            }

            yield return null;
        }

        for (int i = 1; i < TrailDots; i++)
            Destroy(dots[i].gameObject);

        BoardInterference.Reveal(happening);

        // 落點擴散一圈
        UiShape flash = dots[0];
        flash.rectTransform.localPosition = to;
        flash.Set(UiShape.Circle(radius, default),
            new UiShape.Band(Rim, 4f), new UiShape.Band(Core, 8f), new UiShape.Band(Clear));
        for (float time = 0f; time < FlashSeconds; time += Time.deltaTime)
        {
            float k = time / FlashSeconds;
            flash.rectTransform.localScale = Vector3.one * (1f + k * 0.5f);
            flash.color = new Color(1f, 1f, 1f, 1f - k);
            yield return null;
        }

        Destroy(flash.gameObject);
    }

    private Vector2 BoardPoint(Vector3 screen)
    {
        Canvas canvas = GetComponentInParent<Canvas>();
        Camera uiCamera = canvas != null && canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? canvas.rootCanvas.worldCamera
            : null;
        RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, screen, uiCamera, out Vector2 local);
        return local;
    }

    private static Vector2 Bezier(Vector2 a, Vector2 b, Vector2 c, float t)
    {
        return Vector2.Lerp(Vector2.Lerp(a, b, t), Vector2.Lerp(b, c, t), t);
    }
}
