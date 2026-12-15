using UnityEngine;

public class SkillExecutionContext
{
    public CombatActor self;
    public CombatActor target;
    public GestureResult gestureResult;
    public SkillExecutionReport report;

    // 這次施放的技能是否已在休息點升過級；技能／效果自己讀取決定要不要套用強化
    public bool skillUpgraded;

    // 場上所有存活的敵人，供群體（AoE）技能使用；單體技能忽略即可
    public System.Collections.Generic.IReadOnlyList<CombatActor> allEnemies;

    // 這一筆的上下文（前面打中幾下、過轉換點沒…）；不是在一筆手勢中施放時是 null
    public StrokeContext stroke;
}

public class SkillExecutionReport
{
    public int totalDamageDealt;
    public int totalHealDone;
    public int totalDefenseAdded;
    public readonly System.Collections.Generic.List<string> appliedDebuffs = new System.Collections.Generic.List<string>();
}

public abstract class SkillDefinition : ScriptableObject
{
    public string skillId;
    public string displayName;

    [Tooltip("留空時，法陣點位和獎勵卡片會改顯示技能名稱")]
    public Sprite icon;

    [Header("演出")]
    [Tooltip("玩家 Animator 的狀態名稱；留空就用 PlayerAnimator 的預設技能動畫")]
    public string animationStateName;
    [Tooltip("施放特效出現在誰身上")]
    public EffectVFX.SkillEffectTarget castEffectTarget = EffectVFX.SkillEffectTarget.Enemy;
    [Tooltip("施放特效；不放 prefab 就沒有")]
    public EffectVFX.EffectPrefab castEffect = new EffectVFX.EffectPrefab();

    [Header("流派設計")]
    [Tooltip("所屬流派（可多選）。不選 = 不會出現在戰鬥獎勵裡。")]
    public SkillArchetype archetype = SkillArchetype.None;
    [Tooltip("在流派裡負責什麼")]
    public SkillRole role = SkillRole.Bridge;
    [TextArea(2, 4), Tooltip("設計目的：這個技能逼玩家做什麼選擇、為什麼需要它（給開發者看，不會顯示在遊戲裡）")]
    public string designPurpose;

    public abstract void Execute(SkillExecutionContext context);

    /// <summary>
    /// 技能說明（一行一條，可用富文字），給懸浮說明用。數字取自資產本身，所以改資產說明就跟著變。
    /// upgraded = 玩家這局是否已經把這個技能強化過。
    /// </summary>
    public virtual System.Collections.Generic.List<string> DescribeLines(bool upgraded)
    {
        return new System.Collections.Generic.List<string>();
    }

    /// <summary>強化後會多出什麼（尚未強化的技能才會顯示）。</summary>
    public virtual System.Collections.Generic.List<string> DescribeUpgradeLines()
    {
        return new System.Collections.Generic.List<string>();
    }
}
