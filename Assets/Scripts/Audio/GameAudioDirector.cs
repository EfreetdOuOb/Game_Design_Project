using UnityEngine;

/// <summary>
/// 把遊戲裡發生的事接上聲音：換場景的背景音樂與勝敗旋律、金幣、取得技能、強化、遺物、炸彈、法陣連線、教學書翻頁。
/// 只聽各系統原本就有的事件，不改任何遊戲規則；場景裡沒有某個系統時就略過那一項。
/// 由 <see cref="GameAudio"/> 自動建立。
/// </summary>
[AddComponentMenu("")]
public class GameAudioDirector : MonoBehaviour
{
    // 開場、重新開始時各系統會一口氣設定好金幣、技能，這段時間不要發聲
    private const float QuietSeconds = 0.6f;
    private const float FindInterval = 1f;

    private GameFlowController flow;
    private PlayerCurrency currency;
    private PlayerSkillPool skillPool;
    private SkillUpgradeManager upgrades;
    private RelicManager relics;
    private BattleBombManager bombs;
    private TutorialReplayPanel book;

    private float quietUntil;
    private float nextFindTime;
    private int lastGold = -1;

    private static SoundBank Sounds => GameAudio.Sounds;
    private bool Quiet => Time.unscaledTime < quietUntil;

    private void OnEnable()
    {
        quietUntil = Time.unscaledTime + QuietSeconds;
        ui_thread.PointConnected += HandlePointConnected;
        ui_thread.PointRemoved += HandlePointRemoved;
        ui_thread.TransformActivated += HandleTransformActivated;
    }

    private void OnDisable()
    {
        ui_thread.PointConnected -= HandlePointConnected;
        ui_thread.PointRemoved -= HandlePointRemoved;
        ui_thread.TransformActivated -= HandleTransformActivated;

        Track(ref flow, null, BindFlow, UnbindFlow);
        Track(ref currency, null, c => c.OnGoldChanged += HandleGoldChanged, c => c.OnGoldChanged -= HandleGoldChanged);
        Track(ref skillPool, null, p => p.OnSkillAdded += HandleSkillAdded, p => p.OnSkillAdded -= HandleSkillAdded);
        Track(ref upgrades, null, u => u.OnSkillUpgraded += HandleUpgraded, u => u.OnSkillUpgraded -= HandleUpgraded);
        Track(ref relics, null, r => r.OnRelicAcquired += HandleRelicAcquired, r => r.OnRelicAcquired -= HandleRelicAcquired);
        Track(ref bombs, null, BindBombs, UnbindBombs);
        Track(ref book, null, b => b.PageChanged += HandlePageChanged, b => b.PageChanged -= HandlePageChanged);
    }

    // 各系統的 Instance 可能比這裡晚出現，或在重新開始時換一個，所以每一幀對一下
    private void Update()
    {
        Track(ref flow, GameFlowController.Instance, BindFlow, UnbindFlow);
        Track(ref currency, PlayerCurrency.Instance, BindCurrency, c => c.OnGoldChanged -= HandleGoldChanged);
        Track(ref skillPool, PlayerSkillPool.Instance, p => p.OnSkillAdded += HandleSkillAdded, p => p.OnSkillAdded -= HandleSkillAdded);
        Track(ref upgrades, SkillUpgradeManager.Instance, u => u.OnSkillUpgraded += HandleUpgraded, u => u.OnSkillUpgraded -= HandleUpgraded);
        Track(ref relics, RelicManager.Instance, r => r.OnRelicAcquired += HandleRelicAcquired, r => r.OnRelicAcquired -= HandleRelicAcquired);
        Track(ref bombs, BattleBombManager.Instance, BindBombs, UnbindBombs);

        // 教學書沒有 Instance，偶爾找一次就好
        if (book == null && Time.unscaledTime >= nextFindTime)
        {
            nextFindTime = Time.unscaledTime + FindInterval;
            Track(ref book, FindAnyObjectByType<TutorialReplayPanel>(FindObjectsInactive.Include),
                b => b.PageChanged += HandlePageChanged, b => b.PageChanged -= HandlePageChanged);
        }
    }

    private static void Track<T>(ref T current, T found, System.Action<T> subscribe, System.Action<T> unsubscribe) where T : Object
    {
        if (current == found)
            return;

        if (current != null)
            unsubscribe(current);

        current = found;
        if (current != null)
            subscribe(current);
    }

    private void BindFlow(GameFlowController target)
    {
        target.PhaseChanged += HandlePhaseChanged;
        target.RunRestarting += HandleRunRestarting;
        HandlePhaseChanged(target.CurrentPhase);
    }

    private void UnbindFlow(GameFlowController target)
    {
        target.PhaseChanged -= HandlePhaseChanged;
        target.RunRestarting -= HandleRunRestarting;
    }

    private void BindCurrency(PlayerCurrency target)
    {
        lastGold = target.CurrentGold;
        target.OnGoldChanged += HandleGoldChanged;
    }

    private void BindBombs(BattleBombManager target)
    {
        target.OnBombRegistered += HandleBombRegistered;
        target.OnBombTurnsChanged += HandleBombTurnsChanged;
        target.OnBombDetonatedByTimer += HandleBombDetonated;
        target.OnBombsConsumedForDamage += HandleBombsConsumed;
    }

    private void UnbindBombs(BattleBombManager target)
    {
        target.OnBombRegistered -= HandleBombRegistered;
        target.OnBombTurnsChanged -= HandleBombTurnsChanged;
        target.OnBombDetonatedByTimer -= HandleBombDetonated;
        target.OnBombsConsumedForDamage -= HandleBombsConsumed;
    }

    private void HandlePhaseChanged(GamePhase phase)
    {
        switch (phase)
        {
            case GamePhase.Map:
                GameAudio.PlayMusic(Sounds.mapMusic, 1.5f);
                break;
            case GamePhase.Battle:
                GameAudio.PlayMusic(Sounds.battleMusic, 0.8f);
                break;
            case GamePhase.BossBattle:
                GameAudio.PlayMusic(Sounds.bossMusic, 0.8f);
                break;
            case GamePhase.Victory:
                GameAudio.StopMusic(0.4f);
                GameAudio.Play(Sounds.victory);
                break;
            case GamePhase.BossVictory:
                GameAudio.StopMusic(0.6f);
                GameAudio.Play(Sounds.bossVictory);
                break;
            case GamePhase.Defeat:
                GameAudio.StopMusic(0.4f);
                GameAudio.Play(Sounds.playerDeath);
                GameAudio.Play(Sounds.defeat);
                break;
        }
    }

    private void HandleRunRestarting()
    {
        quietUntil = Time.unscaledTime + QuietSeconds;
    }

    private void HandleGoldChanged(int total)
    {
        int before = lastGold;
        lastGold = total;
        if (Quiet || before < 0 || total == before)
            return;

        GameAudio.Play(total > before ? Sounds.coinsGained : Sounds.coinsSpent);
    }

    private void HandleSkillAdded(SkillDefinition skill)
    {
        if (!Quiet)
            GameAudio.Play(Sounds.skillAcquired);
    }

    private void HandleUpgraded(string id)
    {
        if (!Quiet)
            GameAudio.Play(Sounds.upgraded);
    }

    private void HandleRelicAcquired(RelicDefinition relic)
    {
        if (!Quiet)
            GameAudio.Play(Sounds.relicAcquired);
    }

    private void HandleBombRegistered(int pointId, int turns) => GameAudio.Play(Sounds.bombPlaced);
    private void HandleBombTurnsChanged(int pointId, int turns) => GameAudio.Play(Sounds.bombTick);
    private void HandleBombDetonated(int pointId) => GameAudio.Play(Sounds.bombExplode);

    private void HandleBombsConsumed(int count, int damage, CombatActor target)
    {
        if (count > 0)
            GameAudio.Play(Sounds.bombExplode, 0.85f);
    }

    private void HandlePageChanged(int page) => GameAudio.Play(Sounds.pageFlip);

    // 第 1 個點原本的音高，之後每個點高一個全音
    private static float PointPitch(int order) => Mathf.Pow(1.1225f, Mathf.Clamp(order - 1, 0, 6));

    private void HandlePointConnected(int order, PointFunction function, bool light)
    {
        // 照順位踩中光點：換成專屬的聲音
        if (light)
            GameAudio.Play(Sounds.pointLight);
        else
            GameAudio.Play(Sounds.pointConnect, PointPitch(order));
    }

    // 退回的音本身往下掉；連著退時一聲比一聲低
    private void HandlePointRemoved(int remaining) => GameAudio.Play(Sounds.pointRemove, PointPitch(remaining));

    private void HandleTransformActivated() => GameAudio.Play(Sounds.transformPoint);
}
