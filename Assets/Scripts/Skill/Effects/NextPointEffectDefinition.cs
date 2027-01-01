using UnityEngine;

/// <summary>線上下一點是指定的點時，給它加成（餘勁、回刃、相扣、蔓延）。下一個是別的就沒有效果。</summary>
[CreateAssetMenu(menuName = "GestureCombat/Skill Effects/Next Point", fileName = "EFF_NextPoint")]
public class NextPointEffectDefinition : SkillEffectDefinition
{
    public enum Kind { ExtraHits, Damage, Shield, Poison }

    public PointFunction requiredPoint = PointFunction.Attack;
    public Kind kind;
    [Min(0)] public int amount = 2;
    [Min(0)] public int upgradedBonus = 1;

    public override bool IsDefensive => kind == Kind.Shield;

    public override void Apply(SkillExecutionContext context)
    {
        if (context == null || context.stroke == null || context.stroke.NextFunction != requiredPoint)
            return;

        int value = amount + (context.skillUpgraded ? upgradedBonus : 0);
        NextPointBonus bonus = default;
        switch (kind)
        {
            case Kind.ExtraHits: bonus.extraHits = value; break;
            case Kind.Damage: bonus.extraDamage = value; break;
            case Kind.Shield: bonus.extraShield = value; break;
            default: bonus.poison = value; break;
        }

        context.stroke.QueueNext(bonus);
    }

    public override string DefaultText => "強化線上的下一點（{下一點}）。";

    public override void CollectTextValues(SkillTextValues values)
    {
        values.Add("下一點", amount, upgradedBonus);
    }
}
