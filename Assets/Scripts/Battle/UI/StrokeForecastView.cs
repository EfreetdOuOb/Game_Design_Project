using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>畫線時的即時結果：敵人血條右上角「-38」，玩家血條右上角藍盾「+7」。</summary>
public sealed class StrokeForecastView
{
    private const float TextOversample = 4f;

    private readonly Dictionary<EnemyHealthBarUI, Text> labels = new Dictionary<EnemyHealthBarUI, Text>();

    public void Show(StrokeForecastResult forecast, CombatActor player)
    {
        Clear();
        if (forecast == null)
            return;

        foreach (EnemyHealthBarUI bar in Object.FindObjectsByType<EnemyHealthBarUI>())
        {
            if (bar.enemyActor == null || bar.hpSlider == null)
                continue;

            if (bar.enemyActor == player)
            {
                if (forecast.shieldGain > 0)
                    Set(bar, "+" + forecast.shieldGain, CombatPalette.Shield, true);
                continue;
            }

            foreach (EnemyForecast enemy in forecast.enemies)
            {
                if (enemy.enemy == bar.enemyActor && enemy.hpLoss > 0)
                    Set(bar, "-" + enemy.hpLoss, CombatPalette.Damage, false);
            }
        }
    }

    public void Clear()
    {
        foreach (Text label in labels.Values)
        {
            if (label != null)
                label.transform.parent.gameObject.SetActive(false);
        }
    }

    private void Set(EnemyHealthBarUI bar, string text, Color color, bool shieldIcon)
    {
        if (!labels.TryGetValue(bar, out Text label) || label == null)
            labels[bar] = label = Create((RectTransform)bar.hpSlider.transform, shieldIcon);

        label.text = text;
        label.color = PlayerCharge.Instance != null && PlayerCharge.Instance.BoostArmed ? CombatPalette.Boosted : color;
        label.transform.parent.gameObject.SetActive(true);
    }

    // 掛在血條右上角。血條畫布很小，字放大畫再縮回來才不會糊
    private static Text Create(RectTransform bar, bool shieldIcon)
    {
        float height = Mathf.Max(1f, bar.rect.height);

        GameObject root = new GameObject("Forecast", typeof(RectTransform));
        root.layer = bar.gameObject.layer;
        RectTransform rootRect = (RectTransform)root.transform;
        rootRect.SetParent(bar, false);
        rootRect.anchorMin = rootRect.anchorMax = Vector2.one;
        rootRect.pivot = new Vector2(1f, 0f);
        rootRect.sizeDelta = new Vector2(height * 5f, height * 2f);
        rootRect.anchoredPosition = new Vector2(0f, height * 0.2f);

        GameObject go = new GameObject("Text", typeof(RectTransform), typeof(Text), typeof(Outline));
        go.layer = root.layer;
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(rootRect, false);
        rect.anchorMin = rect.anchorMax = new Vector2(1f, 0f);
        rect.pivot = new Vector2(1f, 0f);
        rect.sizeDelta = rootRect.sizeDelta * TextOversample;
        rect.localScale = Vector3.one / TextOversample;

        Text label = go.GetComponent<Text>();
        label.font = UiFonts.Bold;
        label.fontSize = Mathf.Max(1, Mathf.RoundToInt(height * 1.7f * TextOversample));
        label.alignment = TextAnchor.LowerRight;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        label.raycastTarget = false;

        Outline outline = go.GetComponent<Outline>();
        outline.effectColor = new Color(0.08f, 0.02f, 0.02f, 1f);
        outline.effectDistance = Vector2.one * Mathf.Max(1f, height * 0.12f * TextOversample);

        if (shieldIcon)
        {
            GameObject icon = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            icon.layer = root.layer;
            RectTransform iconRect = (RectTransform)icon.transform;
            iconRect.SetParent(rootRect, false);
            iconRect.anchorMin = iconRect.anchorMax = new Vector2(1f, 0f);
            iconRect.pivot = new Vector2(1f, 0f);
            iconRect.sizeDelta = Vector2.one * height * 1.7f;
            iconRect.anchoredPosition = new Vector2(-height * 2.8f, 0f);
            Image image = icon.GetComponent<Image>();
            image.sprite = CombatUiSprites.Shield;
            image.color = CombatPalette.Shield;
            image.raycastTarget = false;
        }

        return label;
    }
}
