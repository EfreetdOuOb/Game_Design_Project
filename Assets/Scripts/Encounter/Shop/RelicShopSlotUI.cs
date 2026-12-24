using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 商店貨架上單一遺物的顯示與購買按鈕，本身不決定價格/是否買得起，
/// 純粹顯示資料 + 把點擊丟回給 ShopNodePanelUI 判斷。
/// </summary>
public class RelicShopSlotUI : MonoBehaviour
{
    [SerializeField] private Image icon;
    [SerializeField] private Text nameText;
    [SerializeField] private Text priceText;
    [SerializeField] private Button buyButton;
    [Tooltip("圖示看起來要多大：外輪廓面積換算成正方形的邊長")]
    [SerializeField, Min(1f)] private float iconVisualSize = 112f;

    private RelicDefinition relic;
    private ShopNodePanelUI ownerPanel;
    private UiStyledButton buyStyle;
    private bool sold;
    private int shownPrice;

    public void Setup(RelicDefinition relicDefinition, int effectivePrice, ShopNodePanelUI panel)
    {
        relic = relicDefinition;
        ownerPanel = panel;

        if (icon != null)
        {
            icon.sprite = relic.icon;
            icon.enabled = relic.icon != null;
            icon.rectTransform.localScale = Vector3.one * VisualScale(relic.icon);
        }

        if (nameText != null)
            nameText.text = relic.displayName;

        sold = false;
        shownPrice = effectivePrice;
        ShowPrice();

        TooltipTrigger.Attach(gameObject, () => CombatTooltips.ForRelic(relic));

        if (buyButton != null)
        {
            buyButton.interactable = true;
            buyButton.onClick.RemoveAllListeners();
            buyButton.onClick.AddListener(HandleBuyClicked);
            buyStyle = buyButton.GetComponent<UiStyledButton>();
        }

        RefreshPrice();
    }

    // 金幣和折扣（買到折扣遺物）都可能在開店中改變，所以每幀看一次
    private void LateUpdate()
    {
        RefreshPrice();
    }

    private void ShowPrice()
    {
        if (priceText != null)
            priceText.text = $"{shownPrice} 金幣";
    }

    // 顯示價和買不買得起都用現價（跟實際扣款同一個算法）
    private void RefreshPrice()
    {
        if (relic == null || sold)
            return;

        int price = RelicManager.Instance != null
            ? RelicManager.Instance.ApplyShopPriceModifiers(relic.price)
            : relic.price;
        if (price != shownPrice)
        {
            shownPrice = price;
            ShowPrice();
        }

        if (buyStyle != null)
            buyStyle.SetLooksDisabled(PlayerCurrency.Instance == null || PlayerCurrency.Instance.CurrentGold < price);
    }

    // 每張圖塞進同一個框後，圓環這類「撐滿四邊」的形狀會顯得特別大，
    // 所以照外輪廓（包含中空的部分）的面積縮放，讓它們看起來一樣大。新遺物不用另外設定。
    private float VisualScale(Sprite sprite)
    {
        if (sprite == null)
            return 1f;

        Rect box = icon.rectTransform.rect;
        float fit = Mathf.Min(box.width / sprite.rect.width, box.height / sprite.rect.height);
        float shownSide = Mathf.Sqrt(HullArea(sprite.vertices)) * sprite.pixelsPerUnit * fit;
        return shownSide > 0f ? Mathf.Clamp(iconVisualSize / shownSide, 0.6f, 1.12f) : 1f;
    }

    // 凸包面積（單調鏈），頂點用圖片自己的網格
    private static float HullArea(Vector2[] points)
    {
        var sorted = (Vector2[])points.Clone();
        System.Array.Sort(sorted, (a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));

        var hull = new Vector2[sorted.Length * 2];
        int count = 0;
        for (int i = 0; i < sorted.Length; i++)
            Push(hull, ref count, 2, sorted[i]);
        for (int i = sorted.Length - 2, lower = count + 1; i >= 0; i--)
            Push(hull, ref count, lower, sorted[i]);

        float twice = 0f;
        for (int i = 0; i < count - 1; i++)
            twice += hull[i].x * hull[i + 1].y - hull[i + 1].x * hull[i].y;
        return Mathf.Abs(twice) * 0.5f;
    }

    private static void Push(Vector2[] hull, ref int count, int minimum, Vector2 point)
    {
        while (count >= minimum)
        {
            Vector2 a = hull[count - 1] - hull[count - 2];
            Vector2 b = point - hull[count - 2];
            if (a.x * b.y - a.y * b.x > 0f)
                break;
            count--;
        }

        hull[count++] = point;
    }

    private void HandleBuyClicked()
    {
        ownerPanel?.TryPurchaseRelic(relic, this);
    }

    public void MarkSold()
    {
        sold = true;
        if (buyStyle != null)
            buyStyle.SetLooksDisabled(false);

        if (buyButton != null)
            buyButton.interactable = false;

        if (priceText != null)
            priceText.text = "已售出";
    }
}
