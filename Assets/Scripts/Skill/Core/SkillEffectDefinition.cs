using UnityEngine;

public abstract class SkillEffectDefinition : ScriptableObject, ISkillTextPart
{
    public abstract void Apply(SkillExecutionContext context);

    public virtual string DefaultText => null;

    /// <summary>會給護盾或虛弱：獎勵的防禦保底靠這個判斷</summary>
    public virtual bool IsDefensive => false;

    /// <summary>給的傷害、護盾或毒會吃這個點的倍率</summary>
    public virtual bool UsesPointBonus => false;

    /// <summary>要看上回合的線（循跡）：法陣上有這種技能時舊線要顯示</summary>
    public virtual bool ReadsLastSegment => false;

    public virtual void CollectTextValues(SkillTextValues values)
    {
    }
}
