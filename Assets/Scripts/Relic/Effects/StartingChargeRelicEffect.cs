using UnityEngine;

/// <summary>
/// 「蓄能石」：每場戰鬥開始時就有充能。
/// </summary>
[CreateAssetMenu(menuName = "Game/Relics/Effects/Starting Charge", fileName = "RelicEffect_StartingCharge")]
public class StartingChargeRelicEffect : RelicEffectDefinition
{
    [Tooltip("每場戰鬥開始時多幾格充能")]
    public int amount = 1;

    public override int ModifyStartingCharge(int charge) => charge + amount;
}
