using UnityEngine;

/// <summary>畫線時的即時結果：敵人血條上會掉的血、削掉的韌性和上的毒，玩家數字牌旁的藍盾「+7」。</summary>
public sealed class StrokeForecastView
{
    public void Show(StrokeForecastResult forecast, CombatActor player)
    {
        Clear();
        if (forecast == null)
            return;

        if (PlayerHealthRing.Instance != null)
            PlayerHealthRing.Instance.SetForecast(forecast.shieldGain);

        foreach (EnemyHudView view in EnemyHudView.Active)
        {
            foreach (EnemyForecast enemy in forecast.enemies)
            {
                if (enemy.enemy == view.Actor)
                    view.SetForecast(enemy.hpLoss, enemy.poiseLoss, enemy.poisonGain);
            }
        }
    }

    public void Clear()
    {
        if (PlayerHealthRing.Instance != null)
            PlayerHealthRing.Instance.SetForecast(0);

        foreach (EnemyHudView view in EnemyHudView.Active)
            view.SetForecast(0, 0);
    }
}
