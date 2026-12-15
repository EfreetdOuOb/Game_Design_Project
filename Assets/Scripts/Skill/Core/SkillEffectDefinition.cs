using UnityEngine;

public abstract class SkillEffectDefinition : ScriptableObject, ISkillTextPart
{
    public abstract void Apply(SkillExecutionContext context);

    public virtual string DefaultText => null;

    public virtual void CollectTextValues(SkillTextValues values)
    {
    }
}
