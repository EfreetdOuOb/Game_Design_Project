using UnityEngine;

/// <summary>
/// 傷害加成的來源（零件）。掛在 <see cref="DamageSkillDefinition"/> 的「傷害加成」清單上，
/// 出手前問一次「現在加多少」，加到每一下的傷害上。新的加成條件只要多寫一個小類別，不用動技能本身。
/// </summary>
public abstract class DamageBonusDefinition : ScriptableObject, ISkillTextPart
{
    /// <summary>目前狀況下，每一下額外加多少傷害</summary>
    public abstract int Evaluate(SkillExecutionContext context);

    public abstract string DefaultText { get; }

    public abstract void CollectTextValues(SkillTextValues values);
}
