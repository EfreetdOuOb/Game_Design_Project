using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 左下角的玩家血量：環形玻璃管、中間頭像、下面的數字牌；有護盾時外面多一圈符文環。
/// 護盾被打掉的符文當場碎散，整個打破時環線一起斷開，回合結束自然清掉只淡出。
/// 座標和動畫都照示意圖 `九版_符文消散預覽.html`（圓心是原點，角度順時針、0 度在右邊）。
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class PlayerHealthRing : MonoBehaviour
{
    private const float TubeRadius = 45f;
    private const float TubeStart = 128f;
    private const float TubeSweep = 284f;
    private const float RuneRadius = 62.5f;
    private const float PlateY = -56f;
    private static readonly Vector2 BadgeCenter = new Vector2(72f, -56f);

    private static readonly float[] RuneAngles =
        { 158f, 182.889f, 207.778f, 232.667f, 257.556f, 282.444f, 307.333f, 332.222f, 357.111f, 382f };
    private static readonly int[] RuneOrder = { 0, 1, 2, 3, 4, 1, 0, 4, 3, 2 };

    // 五種圖案，每個是幾條折線（y 向下，跟示意圖的路徑一樣）
    private static readonly Vector2[][][] Runes =
    {
        new[] { new[] { V(-4.6f, 4.4f), V(4.6f, 4.4f), V(0f, -5f), V(-4.6f, 4.4f) } },
        new[] { new[] { V(-5f, 4.6f), V(-2.6f, -4.6f), V(0f, 1.6f), V(2.6f, -4.6f), V(5f, 4.6f) } },
        new[] { new[] { V(0f, 5.2f), V(0f, -4.8f) }, new[] { V(-4.4f, -0.4f), V(0f, -5f), V(4.4f, -0.4f) } },
        new[] { new[] { V(-4.2f, -4.6f), V(4.2f, -4.6f), V(-4.2f, 4.6f), V(4.2f, 4.6f), V(-4.2f, -4.6f) } },
        new[] { new[] { V(0f, -5.2f), V(4.2f, -1f), V(0f, 3f), V(-4.2f, -1f), V(0f, -5.2f) }, new[] { V(0f, 3f), V(0f, 5.6f) } }
    };

    [SerializeField] private CombatActor _player;
    [SerializeField] private IncomingDamageIndicator _incoming;
    [Tooltip("血量數字滾動速度（每秒幾倍最大血量）")]
    [SerializeField, Min(0.1f)] private float _smooth = 0.8f;

    public static PlayerHealthRing Instance { get; private set; }

    private UiPaint runeLayer;
    private UiPaint tube;
    private UiPaint frame;      // 頭像框、數字牌
    private UiPaint badge;
    private UiPaint preview;
    private Text hpText;
    private Text badgeText;
    private Text previewText;
    private GameObject badgeArea;

    private float shownHp;
    private int shieldGainPreview;
    private int maxHpSeen;
    private int lastShield;
    private int from;           // 這次護盾變化前後的值
    private int to;
    private float time = 9f;    // 變化後過了幾秒
    private float expireTime = 9f;
    private bool expired;
    private int stateHash;

    private static Vector2 V(float x, float y)
    {
        return new Vector2(x, y);
    }

    private void Awake()
    {
        Instance = this;
        Build();
    }

    private void Start()
    {
        shownHp = _player.currentHp;
        lastShield = from = to = _player.shield;
        maxHpSeen = _player.maxHp;
        _player.OnShieldExpired += HandleShieldExpired;
    }

    private void OnDestroy()
    {
        if (_player != null)
            _player.OnShieldExpired -= HandleShieldExpired;
        if (Instance == this)
            Instance = null;
    }

    private void HandleShieldExpired(int amount)
    {
        expired = true;
    }

    /// <summary>畫線預覽：這一筆會得到的護盾</summary>
    public void SetForecast(int shieldGain)
    {
        shieldGainPreview = Mathf.Max(0, shieldGain);
        previewText.text = "+" + shieldGainPreview;
        previewText.color = PlayerCharge.Instance != null && PlayerCharge.Instance.BoostArmed
            ? (Color)CombatPalette.Boosted
            : (Color)UiPaint.Hex(0xBFE0FF);
        previewText.gameObject.SetActive(shieldGainPreview > 0);
        preview.SetVerticesDirty();
    }

    // ---- 建立 ----

    private void Build()
    {
        runeLayer = UiPaint.Create("Runes", transform, DrawRunes);
        tube = UiPaint.Create("Tube", transform, DrawTube);

        RectTransform portrait = UiPaint.Node("Portrait", transform, Vector2.zero, new Vector2(72.5f, 72.5f));
        RawImage image = portrait.gameObject.AddComponent<RawImage>();
        image.texture = Resources.Load<Texture2D>("Ui/PlayerPortrait");
        image.raycastTarget = false;

        frame = UiPaint.Create("Frame", transform, DrawFrame);
        hpText = UiPaint.Label("Hp", transform, new Vector2(0f, PlateY), 19f, UiPaint.Hex(0xF7E6CC), default);
        badge = UiPaint.Create("Badge", transform, DrawBadge);
        badgeText = UiPaint.Label("Shield", transform, BadgeCenter, 18f, Color.white, UiPaint.Hex(0x2A2208, 0.85f));
        preview = UiPaint.Create("Preview", transform, DrawPreview);
        previewText = UiPaint.Label("Gain", transform, new Vector2(88f, PlateY), 20f,
            UiPaint.Hex(0xBFE0FF), UiPaint.Hex(0x170F2E), TextAnchor.MiddleLeft);
        previewText.gameObject.SetActive(false);

        Area("HpArea", new Vector2(0f, -8f), new Vector2(104f, 124f),
            () => CombatTooltips.ForPlayerHp(_player, _incoming));
        badgeArea = Area("ShieldArea", BadgeCenter, new Vector2(30f, 36f), () => CombatTooltips.ForShield(_player));
    }

    private GameObject Area(string name, Vector2 position, Vector2 size, System.Func<TooltipContent> content)
    {
        RectTransform rect = UiPaint.Node(name, transform, position, size);
        TooltipTrigger.Attach(rect.gameObject, content);
        return rect.gameObject;
    }

    // ---- 更新 ----

    private void LateUpdate()
    {
        if (_player == null)
            return;

        shownHp = Mathf.MoveTowards(shownHp, _player.currentHp, _player.maxHp * _smooth * Time.deltaTime);
        hpText.text = _player.currentHp + "/" + _player.maxHp;
        UpdateShield();

        float alpha = _incoming != null ? _incoming.FlashAlpha : 0f;
        int hash = System.HashCode.Combine(shownHp, _player.maxHp, alpha, to, expireTime,
            _incoming != null ? _incoming.PredictedDamage : 0);
        bool animating = time < 0.8f;
        if (hash != stateHash || animating)
        {
            stateHash = hash;
            tube.SetVerticesDirty();
            runeLayer.SetVerticesDirty();
            frame.SetVerticesDirty();
            badge.SetVerticesDirty();
        }
    }

    private void UpdateShield()
    {
        int shield = _player.shield;
        time = Mathf.Min(9f, time + Time.deltaTime);
        expireTime = Mathf.Min(9f, expireTime + Time.deltaTime);

        if (shield != lastShield)
        {
            if (expired && shield <= 0)
            {
                // 回合結束：不閃白、不掉光點，保留原樣淡出
                from = to = lastShield;
                time = 9f;
                expireTime = 0f;
            }
            else
            {
                from = lastShield;
                to = shield;
                time = 0f;
                expireTime = 9f;
            }

            lastShield = shield;
            stateHash = 0;
        }

        expired = false;
        if (maxHpSeen != _player.maxHp)
        {
            maxHpSeen = _player.maxHp;
            stateHash = 0;
        }

        if (shield <= 0 && expireTime >= 0.3f && expireTime < 9f)
        {
            from = to = 0;
            expireTime = 9f;
            stateHash = 0;
        }

        float badgeAlpha = BadgeAlpha();
        bool show = badgeAlpha > 0.01f;
        badgeText.gameObject.SetActive(show);
        badgeArea.SetActive(shield > 0);
        if (show)
        {
            badgeText.text = (time < 0.06f ? from : to).ToString();
            badgeText.fontSize = (badgeText.text.Length >= 3 ? 14 : 18) * 3;   // 三位數縮小才放得進徽章
            badgeText.color = new Color(1f, 1f, 1f, badgeAlpha);
            badgeText.rectTransform.localScale = Vector3.one * (BadgeScale() / 3f);
        }

        previewText.rectTransform.anchoredPosition = new Vector2(show ? 112f : 80f, PlateY);
        preview.rectTransform.anchoredPosition = new Vector2(show ? 32f : 0f, 0f);
    }

    private bool Breaking => to <= 0 && from > 0;

    private float Fading => expireTime < 0.3f ? 1f - expireTime / 0.3f : 1f;

    private float Hot => from <= 0 && to <= 0 ? 0f : Breaking ? 1f - Mathf.Clamp01((time - 0.3f) / 0.25f) : to > 0 ? 1f : 0f;

    private float Flash => from > to ? Mathf.Clamp01(1f - time / 0.12f) : 0f;

    private float BadgeAlpha()
    {
        if (to > 0)
            return Fading;
        return Breaking ? 1f - Mathf.Clamp01((time - 0.12f) / 0.2f) : 0f;
    }

    private float BadgeScale()
    {
        return 1f + 0.25f * Flash;
    }

    private int LitCount(int shield)
    {
        return Mathf.Min(RuneAngles.Length, Mathf.CeilToInt(shield * 10f / Mathf.Max(1, _player.maxHp)));
    }

    // ---- 畫圖 ----

    private static void Arc(UiPaint p, float radius, float start, float end, float width, Color32 tint, Vector2 offset = default)
    {
        p.Line(tint, width, UiPaint.Arc(offset, radius, start, end));
    }

    private void DrawTube(UiPaint p)
    {
        float end = TubeStart + TubeSweep;
        p.Disc(UiPaint.Hex(0x120C2B, 0.2f), new Vector2(1.5f, -3f), 55f);
        Arc(p, TubeRadius, TubeStart, end, 18f, UiPaint.Hex(0x9DB6DA));
        Arc(p, TubeRadius, TubeStart, end, 13.6f, UiPaint.Hex(0x1C1640));

        float ratio = _player.maxHp > 0 ? Mathf.Clamp01(shownHp / _player.maxHp) : 0f;
        float blood = TubeStart + TubeSweep * ratio;
        if (shownHp > 0f)
        {
            Arc(p, TubeRadius, TubeStart, blood, 11f, UiPaint.Hex(0xC62A28));
            Arc(p, 47.6f, TubeStart + 3f, Mathf.Max(TubeStart + 3f, blood - 2f), 2.8f, UiPaint.Hex(0xE05848));

            // 預計會失去的那一段閃爍
            float flash = _incoming != null ? _incoming.FlashAlpha : 0f;
            if (flash > 0f)
            {
                float loss = Mathf.Clamp01((float)_incoming.PredictedDamage / _player.maxHp);
                Color32 tint = _incoming.FlashColor;
                tint.a = (byte)Mathf.RoundToInt(flash * 255f);
                p.Line(tint, 11f, UiPaint.Arc(Vector2.zero, TubeRadius, TubeStart + TubeSweep * Mathf.Max(0f, ratio - loss), blood), round: true);
            }
        }

        Arc(p, 50.4f, 200f, 256f, 2.2f, UiPaint.Hex(0xFFFFFF, 0.5f));
    }

    private void DrawFrame(UiPaint p)
    {
        float hot = Hot * Fading;

        // 頭像框：素材本身是古銅色，有護盾時在上面蓋一圈藍的
        if (hot > 0f)
        {
            p.Line(UiPaint.Hex(0x1E3E73, hot), 5f, UiShape.Circle(31.7f, default, 64), closed: true);
            p.Line(UiPaint.Hex(0x7FBDF5, hot), 3f, UiShape.Circle(31.7f, default, 64), closed: true);
        }

        Vector2 center = new Vector2(0f, PlateY);
        p.Fill(UiPaint.Hex(0x120C2B, 0.34f), UiPaint.Hexagon(center, 106f, 29f, 8f, 4f), new Vector2(1.5f, -3f));
        p.Fill(Color32.Lerp(UiPaint.Hex(0x5A3C1C), UiPaint.Hex(0x4F4736), hot), UiPaint.Hexagon(center, 104f, 28f, 8f, 4f));
        p.Fill(Color32.Lerp(UiPaint.Hex(0xD9A45F), UiPaint.Hex(0x7FBDF5), hot), UiPaint.Hexagon(center, 101.5f, 25.6f, 7.4f, 3.6f));
        p.Fill(UiPaint.Hex(0x2A1006), UiPaint.Hexagon(center, 96.5f, 21f, 6.2f, 3f));
    }

    private void DrawBadge(UiPaint p)
    {
        float alpha = BadgeAlpha();
        if (alpha <= 0.01f)
            return;

        float scale = BadgeScale();
        p.Fill(UiPaint.Hex(0x120C2B, 0.34f * alpha), UiPaint.Shield(BadgeCenter, 1.47f * scale), new Vector2(1.5f, -3f));
        p.Fill(UiPaint.Hex(0x1E3E73, alpha), UiPaint.Shield(BadgeCenter, 1.47f * scale));
        List<Vector2> face = UiPaint.Shield(BadgeCenter, 1.3f * scale);
        p.Fill(UiPaint.Hex(0x4A86D0, alpha), face);
        p.Fill(UiPaint.Hex(0x6FA6E6, alpha), face.GetRange(0, face.Count / 2 + 1));   // 右半邊亮一階
    }

    private void DrawPreview(UiPaint p)
    {
        if (shieldGainPreview <= 0)
            return;

        Vector2 center = new Vector2(66f, PlateY);
        p.Fill(UiPaint.Hex(0x170F2E), UiPaint.Shield(center, 0.85f));
        p.Fill(UiPaint.Hex(0x7FC0FF), UiPaint.Shield(center, 0.68f));
    }

    private void DrawRunes(UiPaint p)
    {
        if (from <= 0 && to <= 0)
            return;

        int before = LitCount(from);
        int after = LitCount(to);
        float fade = Fading;
        float flash = Flash;
        float bandProgress = Breaking ? Mathf.Clamp01((time - 0.22f) / 0.4f) : 0f;

        if (from > 0 || to > 0)
            DrawBand(p, bandProgress, flash, fade);

        for (int i = 0; i < RuneAngles.Length; i++)
        {
            bool was = i < (from > 0 ? before : after);
            bool stay = i < after;
            float progress = 0f;
            if (was && !stay)
                progress = Mathf.Clamp01((time - 0.08f - (before - 1 - i) * 0.035f) / 0.42f);
            else if (!was && Breaking)
                progress = Mathf.Clamp01((time - 0.2f) / 0.3f);

            // 護盾變少但還在：碎掉的位置淡淡浮出暗的符文
            if (was && !stay && !Breaking)
                DrawRune(p, i, false, 0f, 0f, Mathf.Clamp01(time / 0.5f) * fade);

            DrawRune(p, i, stay || (was && progress < 1f), progress, was ? flash : 0f, fade);
        }
    }

    private void DrawBand(UiPaint p, float progress, float flash, float fade)
    {
        if (progress >= 1f)
            return;

        float alpha = (1f - progress) * fade;
        float grow = 6f * (1f - (1f - progress) * (1f - progress));
        Color32 line = flash > 0.4f ? UiPaint.Hex(0xFFFFFF, alpha) : UiPaint.Hex(0x8FCBFF, alpha);

        p.Line(UiPaint.Hex(0x12305F, alpha), 16f * (1f - 0.5f * progress), UiShape.Circle(RuneRadius, default, 72), closed: true);
        Dashed(p, 70.4f + grow, 2.2f, line, progress);
        Dashed(p, 54.9f + grow, 1.2f, line, progress);
    }

    // progress 0＝完整的圓；越大缺口越大
    private static void Dashed(UiPaint p, float radius, float width, Color32 tint, float progress)
    {
        if (progress <= 0f)
        {
            p.Line(tint, width, UiShape.Circle(radius, default, 72), closed: true);
            return;
        }

        for (int i = 0; i < 30; i++)
            p.Line(tint, width, UiPaint.Arc(Vector2.zero, radius, i * 12f, i * 12f + 12f * (1f - progress)), round: false);
    }

    private void DrawRune(UiPaint p, int i, bool lit, float progress, float flash, float fade)
    {
        float angle = RuneAngles[i];
        float eased = 1f - (1f - progress) * (1f - progress);
        Vector2 center = UiPaint.Polar(RuneRadius + 9f * eased, angle) + new Vector2(0f, 9f * eased);

        if (progress < 1f)
        {
            float alpha = (1f - progress * progress) * fade;
            float rotation = (angle + 90f + (Noise(i, 9) - 0.5f) * 50f * eased) * Mathf.Deg2Rad;
            float scale = 1f + 0.25f * eased + 0.2f * flash;
            float cos = Mathf.Cos(rotation) * scale;
            float sin = Mathf.Sin(rotation) * scale;

            foreach (Vector2[] stroke in Runes[RuneOrder[i]])
            {
                Vector2[] path = new Vector2[stroke.Length];
                for (int k = 0; k < stroke.Length; k++)
                {
                    // 圖案是 y 向下、順時針轉；這裡轉完再翻成 y 向上
                    Vector2 q = stroke[k];
                    path[k] = center + new Vector2(q.x * cos - q.y * sin, -(q.x * sin + q.y * cos));
                }

                // 碎掉時每條線從中間斷開、越縮越短
                if (lit || progress > 0f)
                {
                    float shrink = 1f - 0.6f * progress;
                    Broken(p, UiPaint.Hex(flash > 0.4f ? 0xBFE4FF : 0x3F8FF0, alpha), 4.6f * shrink, path, progress);
                    Broken(p, UiPaint.Hex(flash > 0.4f ? 0xFFFFFF : 0xEAF7FF, alpha), 2f * shrink, path, progress);
                }
                else
                {
                    Broken(p, UiPaint.Hex(0x3C68A8, alpha), 1.8f, path, 0f);
                }
            }
        }

        if (progress > 0f && progress < 1f)
            DrawSparks(p, i, progress, fade);
    }

    private static void Broken(UiPaint p, Color32 tint, float width, Vector2[] path, float progress)
    {
        if (progress <= 0f)
        {
            bool closed = path.Length > 2 && path[0] == path[path.Length - 1];
            if (closed)
            {
                Vector2[] ring = new Vector2[path.Length - 1];
                System.Array.Copy(path, ring, ring.Length);
                p.Line(tint, width, ring, closed: true);
                return;
            }

            p.Line(tint, width, path);
            return;
        }

        for (int k = 0; k < path.Length - 1; k++)
        {
            Vector2 middle = (path[k] + path[k + 1]) * 0.5f;
            float keep = 1f - progress;
            p.Line(tint, width, new[] { Vector2.Lerp(middle, path[k], keep), Vector2.Lerp(middle, path[k + 1], keep) });
        }
    }

    // 每個碎掉的符文掉 5 顆小菱形；全部由經過時間算出來，不會殘留
    private void DrawSparks(UiPaint p, int i, float progress, float fade)
    {
        float angle = RuneAngles[i] * Mathf.Deg2Rad;
        for (int k = 0; k < 5; k++)
        {
            float q = Mathf.Clamp01((progress - 0.06f * k) / (1f - 0.06f * k));
            if (q <= 0f)
                continue;

            float u = angle + (Noise(i, k) - 0.5f) * 1.5f;
            float reach = (10f + 16f * Noise(i, k + 20)) * (1f - (1f - q) * (1f - q));
            Vector2 position = new Vector2(
                (RuneRadius + reach) * Mathf.Cos(u),
                -((RuneRadius + reach) * Mathf.Sin(u) - 16f * q * q));
            float z = (1.5f + 1.7f * Noise(i, k + 40)) * (1f - q * 0.75f);
            p.Fill(UiPaint.Hex(k % 2 == 1 ? 0x8FCBFF : 0xEAF7FF, (1f - q * q) * fade), new[]
            {
                position + new Vector2(0f, z * 1.3f), position + new Vector2(-z, 0f),
                position + new Vector2(0f, -z * 1.3f), position + new Vector2(z, 0f)
            });
        }
    }

    private static float Noise(int i, int k)
    {
        return Mathf.Repeat(Mathf.Sin(i * 127.1f + k * 311.7f) * 43758.5453f, 1f);
    }
}
