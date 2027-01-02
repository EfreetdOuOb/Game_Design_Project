using System.Collections.Generic;
using UnityEngine;

public class SkillExecutionContext
{
    public CombatActor self;
    public CombatActor target;
    public GestureResult gestureResult;
    public SkillExecutionReport report;

    // 這次施放的技能是否已在休息點升過級；技能／效果自己讀取決定要不要套用強化
    public bool skillUpgraded;

    // 場上所有存活的敵人，供範圍（AoE）技能使用；單體技能忽略即可
    public System.Collections.Generic.IReadOnlyList<CombatActor> allEnemies;

    // 這一筆的上下文（前面打中幾下、過轉換點沒…）；不是在一筆手勢中施放時是 null
    public StrokeContext stroke;

    /// <summary>踩中光點是 2，沒有是 1（層數、虛弱回合、技能削韌用；傷害和護盾走倍率）</summary>
    public int LightFactor => stroke != null ? stroke.LightFactor : 1;
}

public class SkillExecutionReport
{
    public int totalDamageDealt;
    public int totalHealDone;
    public int totalDefenseAdded;
    public readonly System.Collections.Generic.List<string> appliedDebuffs = new System.Collections.Generic.List<string>();
}

/// <summary>建議放在這一筆的哪個位置</summary>
public enum SkillPosition
{
    [UnityEngine.InspectorName("不限")] Any,
    [UnityEngine.InspectorName("起始")] Opener,
    [UnityEngine.InspectorName("中心前")] BeforeCenter,
    [UnityEngine.InspectorName("中心後")] AfterCenter,
    [UnityEngine.InspectorName("最後")] Last
}

public abstract class SkillDefinition : ScriptableObject
{
    [System.Serializable]
    public class AnimationStage
    {
        public string animationStateName;
        public bool dealDamageAtEnd;
    }

    public string skillId;
    public string displayName;

    [Tooltip("留空時，法陣點位和獎勵卡片會改顯示技能名稱")]
    public Sprite icon;

    [Header("說明文字")]
    [TextArea(3, 8), Tooltip("懸浮窗、獎勵畫面顯示的說明。數值用 {代號} 代替，例如「造成 {傷害} 點傷害。」，遊戲會換成目前的數值並上色。\n有哪些代號可以用，看 Inspector 最上面的清單。留空 = 用自動產生的說明。")]
    public string description;
    [TextArea(2, 8), Tooltip("強化後整句話要不一樣時才填（例如從立即回血變成持續回血）。只是數字變大就留空。")]
    public string upgradedDescription;

    [Header("演出")]
    [Tooltip("玩家 Animator 的狀態名稱；留空就用 PlayerAnimator 的預設技能動畫")]
    public string animationStateName;
    [Tooltip("施放特效出現在誰身上")]
    public EffectVFX.SkillEffectTarget castEffectTarget = EffectVFX.SkillEffectTarget.Enemy;
    [Tooltip("施放特效；不放 prefab 就沒有")]
    public EffectVFX.EffectPrefab castEffect = new EffectVFX.EffectPrefab();
    [Tooltip("飛行特效：出手後從玩家飛向敵人，飛到才放上面的施放特效並扣血。不放 prefab = 不飛，出手那一刻直接命中。")]
    public EffectVFX.ProjectilePrefab flightEffect = new EffectVFX.ProjectilePrefab();
    [Tooltip("動畫播到幾成時出手（0～1）。0 = 用 PlayerAnimator 的預設（0.6）。多段動畫時，每一段標了「結束時造成傷害」的都用這個比例。")]
    [Range(0f, 1f)] public float releaseNormalizedTime;
    [Tooltip("施放音效；留空 = SoundBank 的預設施法聲")]
    public SoundCue castSound;

    /// <summary>
    /// 會不會打到敵人：會的走「出手 → 飛行 → 命中（含命中停頓）」；不會的（回血等）在出手那一刻對自己生效，不停頓。
    /// 預設看施放特效放在誰身上；傷害技能、回血技能各自覆寫，不靠資產欄位。
    /// </summary>
    public virtual bool HitsEnemy => castEffectTarget == EffectVFX.SkillEffectTarget.Enemy;
    [Tooltip("啟用時依序播放下方多段動畫；需至少兩段且每段都設定動畫狀態名稱。")]
    public bool useMultipleAnimationStages;
    [Tooltip("每段動畫可選擇是否在結束時造成一次技能傷害。")]
    public List<AnimationStage> animationStages = new List<AnimationStage>();

    [Header("流派設計（開發用，不會顯示在遊戲裡）")]
    [Tooltip("所屬流派（可多選），影響獎勵出現的機率。不選 = 不會出現在隨機獎勵裡。")]
    public SkillArchetype archetype = SkillArchetype.None;
    [Tooltip("在流派裡負責什麼")]
    public SkillRole role = SkillRole.Bridge;

    [Header("建議位置（顯示在名稱旁邊）")]
    public SkillPosition suggestedPosition = SkillPosition.Any;
    [TextArea(2, 4), Tooltip("設計目的：這個技能逼玩家做什麼選擇、為什麼需要它（給開發者看，不會顯示在遊戲裡）")]
    public string designPurpose;

    public abstract void Execute(SkillExecutionContext context);

    public string PositionName
    {
        get
        {
            switch (suggestedPosition)
            {
                case SkillPosition.Opener: return "起始";
                case SkillPosition.BeforeCenter: return "中心前";
                case SkillPosition.AfterCenter: return "中心後";
                case SkillPosition.Last: return "最後";
                default: return "不限";
            }
        }
    }

    /// <summary>有沒有看上回合線段的效果</summary>
    public virtual bool ReadsLastSegment => false;

    /// <summary>防禦類（給護盾或虛弱），由掛的效果決定，新技能不用另外登記</summary>
    public virtual bool IsDefensive => false;

    /// <summary>有沒有傷害、護盾或毒可以被單點倍率放大（破綻圈只出現在這種技能上），由掛的效果決定</summary>
    public virtual bool UsesPointBonus(bool upgraded) => false;

    // ---- 說明文字 ----

    /// <summary>玩家看到的說明，數值已經填好並上色。給 caster 的話會算進他身上的加成。</summary>
    public string GetDescription(bool upgraded, CombatActor caster = null)
    {
        return SkillText.Render(GetTextTemplate(upgraded), GetTextValues(upgraded, caster));
    }

    /// <summary>強化會改變什麼；沒有任何強化效果時回傳空字串。</summary>
    public string GetUpgradeSummary()
    {
        // 列出變動的數值：傷害 8 → 14
        SkillTextValues values = GetTextValues(true);
        List<string> lines = new List<string>();
        // 「加成傷害」是條件達成時的總傷害，有它就不用再列只算加多少的「條件傷害」
        bool hasBonusTotal = false;
        for (int i = 0; i < values.Entries.Count; i++)
            hasBonusTotal |= values.Entries[i].name == "加成傷害" && values.Entries[i].IsChanged;

        for (int i = 0; i < values.Entries.Count; i++)
        {
            SkillTextValues.Entry entry = values.Entries[i];
            if (hasBonusTotal && entry.name == "條件傷害")
                continue;

            if (entry.IsChanged)
                lines.Add(entry.name + " " + entry.ColoredOriginal + " → " + entry.Colored);
        }

        // 數值沒變但整句話換了（立即回血變成持續回血），就顯示強化後的說明
        string template = GetTextTemplate(true);
        if (lines.Count == 0 && template != GetTextTemplate(false))
            return SkillText.Render(template, values);

        return TooltipText.NoBreakSpaces(string.Join("\n", lines));
    }

    /// <summary>這個技能的說明可以使用的所有代號與數值</summary>
    public SkillTextValues GetTextValues(bool upgraded, CombatActor caster = null)
    {
        SkillTextValues values = new SkillTextValues(upgraded, caster);
        CollectTextValues(values);
        return values;
    }

    /// <summary>還沒填入數值的說明原文</summary>
    public string GetTextTemplate(bool upgraded)
    {
        if (upgraded && !string.IsNullOrWhiteSpace(upgradedDescription))
            return upgradedDescription;
        if (string.IsNullOrWhiteSpace(description) || (upgraded && UpgradeRewritesText))
            return BuildDefaultText(upgraded);
        return description;
    }

    /// <summary>強化後是不是換成另一種效果，原本的句子不能沿用</summary>
    protected virtual bool UpgradeRewritesText => false;

    protected abstract string BuildDefaultText(bool upgraded);
    protected abstract void CollectTextValues(SkillTextValues values);

    protected static string JoinDefaultTexts(IReadOnlyList<ISkillTextPart> parts)
    {
        List<string> texts = new List<string>();
        for (int i = 0; i < parts.Count; i++)
        {
            // 清單裡沒拉好的空欄位是 Unity 的假 null，要用 Object 判斷
            string text = (parts[i] as Object) != null ? parts[i].DefaultText : null;
            if (!string.IsNullOrEmpty(text))
                texts.Add(text);
        }

        return string.Join("\n", texts);
    }

    protected static void CollectPartValues(IReadOnlyList<ISkillTextPart> parts, SkillTextValues values)
    {
        for (int i = 0; i < parts.Count; i++)
        {
            if ((parts[i] as Object) != null)
                parts[i].CollectTextValues(values);
        }
    }
}
