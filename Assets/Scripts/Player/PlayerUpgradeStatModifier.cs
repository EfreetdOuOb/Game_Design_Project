using UnityEngine;

/// <summary>
/// 把休息點冥想買到的「攻擊強化／防禦強化」、和石碑「不換角落」的加成，變成玩家的固定數值加成。
/// 掛在玩家的 CombatActor 同一個物件上；升級旗標由 <see cref="SkillUpgradeManager"/> 記錄。
/// </summary>
[RequireComponent(typeof(CombatActor))]
public class PlayerUpgradeStatModifier : MonoBehaviour, IStatModifier
{
    [Tooltip("攻擊強化後，每次攻擊增加的傷害")]
    [SerializeField] private int _attackUpgradeBonus = 1;
    [Tooltip("防禦強化後，每個防禦點增加的防禦值")]
    [SerializeField] private int _defenseUpgradeBonus = 1;

    private CombatActor _actor;

    /// <summary>強化後的加成量（說明文字用，不管有沒有強化都回傳設定值）</summary>
    public int AttackUpgradeBonus => _attackUpgradeBonus;
    public int DefenseUpgradeBonus => _defenseUpgradeBonus;

    public int AttackBonus => (IsUpgraded(SkillUpgradeManager.AttackUpgradeId) ? _attackUpgradeBonus : 0) + KeptCornerBonus;
    public int DefenseBonus => (IsUpgraded(SkillUpgradeManager.DefenseUpgradeId) ? _defenseUpgradeBonus : 0) + KeptCornerBonus;

    // 石碑選了「不換」：跟冥想的強化疊加
    private static int KeptCornerBonus =>
        GesturePointRegistry.Instance != null && GesturePointRegistry.Instance.Choice == CornerChoice.Keep
            ? GesturePointRegistry.KeptCornerBonus
            : 0;

    private void OnEnable()
    {
        if (_actor == null)
            _actor = GetComponent<CombatActor>();

        _actor.AddStatModifier(this);
    }

    private void OnDisable()
    {
        if (_actor != null)
            _actor.RemoveStatModifier(this);
    }

    private static bool IsUpgraded(string upgradeId)
    {
        return SkillUpgradeManager.Instance != null && SkillUpgradeManager.Instance.IsUpgraded(upgradeId);
    }
}
