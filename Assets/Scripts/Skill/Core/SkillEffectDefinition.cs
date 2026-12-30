using UnityEngine;

public abstract class SkillEffectDefinition : ScriptableObject, ISkillTextPart
{
    public abstract void Apply(SkillExecutionContext context);

    public virtual string DefaultText => null;

    /// <summary>要看上回合的線（循跡）：法陣上有這種技能時舊線要顯示</summary>
    public virtual bool ReadsLastSegment => false;

    public virtual void CollectTextValues(SkillTextValues values)
    {
    }
}
