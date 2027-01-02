using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 多怪戰玩家回合的合計：「本回合共受 N，護盾 N」。單怪時不顯示。由 <see cref="BattleFormation"/> 自動掛上。
/// </summary>
[DisallowMultipleComponent]
public class IncomingDamageText : MonoBehaviour
{
    // 假數字：工作單 10 接上實際的敵人意圖和玩家護盾後換掉
    private const int FakeDamage = 18;
    private const int FakeShield = 5;

    private const float Width = 300f;
    private const float Height = 42f;

    private GameObject root;
    private Text label;
    private int shownDamage = -1;
    private int shownShield = -1;

    private void Update()
    {
        bool show = BattleFormation.Instance != null && BattleFormation.Instance.IsSpread
            && (TurnManager.Instance == null || TurnManager.Instance.CurrentPhase == TurnPhase.PlayerTurn)
            && (BattleStageDirector.Instance == null || !BattleStageDirector.Instance.InAction);

        if (show && root == null)
            Build();
        if (root == null)
            return;

        root.SetActive(show);
        if (show)
            SetNumbers(FakeDamage, FakeShield);
    }

    private void SetNumbers(int damage, int shield)
    {
        if (damage == shownDamage && shield == shownShield)
            return;

        shownDamage = damage;
        shownShield = shield;
        label.text = $"本回合共受 <color=#{ColorUtility.ToHtmlStringRGB(CombatPalette.Damage)}>{damage}</color>"
            + $"，護盾 <color=#{ColorUtility.ToHtmlStringRGB(CombatPalette.Shield)}>{shield}</color>";
    }

    private void Build()
    {
        root = new GameObject("IncomingDamage", typeof(Canvas), typeof(CanvasScaler));
        root.transform.SetParent(transform, false);
        root.layer = LayerMask.NameToLayer("UI");

        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.matchWidthOrHeight = 0f;     // 跟著寬度縮放，才一直在法陣左邊

        UiPaint back = UiPaint.Create("Back", root.transform, Draw);
        RectTransform rect = back.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 0f);
        rect.anchoredPosition = new Vector2(405f, 92f);

        label = UiPaint.Label("Text", rect, Vector2.zero, 24f, UiPaint.Hex(0xF7E6CC), UiPaint.Hex(0x1A0F22));
        label.supportRichText = true;
    }

    private static void Draw(UiPaint p)
    {
        Color32 dark = UiPaint.Hex(0x1A0F22);
        p.Fill(UiPaint.Fade(dark, 0.8f), UiPaint.Hexagon(Vector2.zero, Width, Height, 12f, 4f), new Vector2(3f, -5f));
        p.Fill(dark, UiPaint.Hexagon(Vector2.zero, Width, Height, 12f, 4f));
        p.Fill(UiPaint.Hex(0x3A2350), UiPaint.Hexagon(Vector2.zero, Width - 6f, Height - 6f, 10f, 3f));
    }
}
