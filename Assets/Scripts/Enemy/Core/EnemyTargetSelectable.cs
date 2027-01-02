using UnityEngine;

public class EnemyTargetSelectable : MonoBehaviour
{
    [SerializeField] private CombatActor enemyActor;
    [SerializeField] private GestureCombatActionHandler playerHandler;

    private void Awake()
    {
        if (enemyActor == null)
            enemyActor = GetComponentInParent<CombatActor>();
    }

    public void Setup(GestureCombatActionHandler handler)
    {
        playerHandler = handler;
    }

    // 點擊改由 MultiEnemySelection 處理（身體、血條、意圖都能點，被介面蓋住時不算）
}
