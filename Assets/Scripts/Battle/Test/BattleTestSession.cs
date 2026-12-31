using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

/// <summary>
/// 測試入口（工作單 05 第 6 節）：指定流派、技能數、敵人和層數直接開打，打完在 Console 印一份數字。
/// 視窗在 Tools/測試/戰鬥測試。測試戰鬥打完直接回地圖，不給獎勵。
/// </summary>
public class BattleTestSession
{
    public static readonly int[] Stages = { 3, 6, 8 };
    private const string Won = "勝利";

    private static BattleTestSession current;

    private class TurnStats
    {
        public int damage;
        public int blockedByEnemy;
        public int shield;
    }

    private readonly List<SkillDefinition> lineup;
    private readonly SkillArchetype[] styles;
    private readonly string enemyName;
    private readonly int floor;
    private readonly List<TurnStats> turns = new List<TurnStats>();
    private readonly Dictionary<SkillDefinition, int> skillUses = new Dictionary<SkillDefinition, int>();
    private readonly Dictionary<SkillArchetype, int> styleUses = new Dictionary<SkillArchetype, int>();
    // 扣血量可能超過剩下的血（最後一下），用上一次的血量算實際扣掉多少
    private readonly Dictionary<CombatActor, int> enemyHp = new Dictionary<CombatActor, int>();
    private readonly List<System.Action> unsubscribe = new List<System.Action>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => current = null;

    private BattleTestSession(List<SkillDefinition> lineup, SkillArchetype[] styles, string enemyName, int floor)
    {
        this.lineup = lineup;
        this.styles = styles;
        this.enemyName = enemyName;
        this.floor = floor;
    }

    /// <summary>不能開打的原因；可以開打回傳 null。</summary>
    public static string BlockedReason()
    {
        if (!Application.isPlaying || GameFlowController.Instance == null)
            return "播放中才能用";

        PlayerActionAnimationSequence sequence = Object.FindAnyObjectByType<PlayerActionAnimationSequence>(FindObjectsInactive.Include);
        if (sequence != null && sequence.IsPlaying)
            return "玩家正在出招，等這一筆打完";

        TurnManager turn = TurnManager.Instance;
        if (turn != null && turn.CurrentPhase == TurnPhase.EnemyTurn && !turn.IsBattleLocked)
            return "敵人回合中，等輪到玩家";

        return null;
    }

    /// <param name="second">第二個流派；None = 只測一派</param>
    /// <param name="floor">玩家看到的層數（第一層是 1），敵人照這層加強</param>
    public static bool Start(SkillArchetype first, SkillArchetype second, int skillCount, BattleEncounterDefinition encounter, int floor)
    {
        string blocked = BlockedReason();
        if (blocked != null || encounter == null || first == SkillArchetype.None)
        {
            Debug.LogWarning("[測試戰鬥] 沒有開打：" + (blocked ?? "要選流派和敵人"));
            return false;
        }

        Abort();

        // 只清戰鬥相關的局內狀態，金幣和地圖不動
        GesturePointRegistry.Instance?.ResetForNewRun();
        SkillUpgradeManager.Instance?.ResetForNewRun();
        RelicManager.Instance?.ResetForNewRun();
        CombatUI.Instance?.ClearBattleLog();

        if (second == first)
            second = SkillArchetype.None;
        List<SkillDefinition> lineup = BuildLineup(first, second, skillCount);
        PlayerSkillPool.Instance.ReplaceForTest(lineup);

        List<CombatActor> enemies = GameFlowController.Instance.StartTestBattle(encounter, floor - 1);
        if (enemies == null || enemies.Count == 0)
        {
            Debug.LogWarning("[測試戰鬥] 沒有生出敵人：" + encounter.name);
            return false;
        }

        SkillArchetype[] styles = second == SkillArchetype.None ? new[] { first } : new[] { first, second };
        current = new BattleTestSession(lineup, styles, encounter.name, floor);
        current.Subscribe(enemies);
        Debug.Log($"[測試戰鬥] 開打｜{current.Header()}\n上場：{string.Join("、", lineup.Select(s => s.displayName))}");
        return true;
    }

    /// <summary>流派動作每用一次呼叫一次（第 5 段接上）。</summary>
    public static void RecordStyleAction(SkillArchetype style)
    {
        if (current == null)
            return;

        current.styleUses.TryGetValue(style, out int count);
        current.styleUses[style] = count + 1;
    }

    /// <summary>這場沒打完就離開（換場、重新開始）：照樣印目前的數字。</summary>
    public static void Abort()
    {
        current?.Finish("中止");
    }

    /// <summary>
    /// 技能全部從選的流派抽；兩派各一半。流派的技能不夠時，先用開局技能補，再用其他技能補。
    /// </summary>
    private static List<SkillDefinition> BuildLineup(SkillArchetype first, SkillArchetype second, int count)
    {
        List<SkillDefinition> result = new List<SkillDefinition>();
        SkillArchetype both = first | second;

        if (second == SkillArchetype.None)
        {
            Take(result, OfStyle(first), count);
        }
        else
        {
            Take(result, OfStyle(first), (count + 1) / 2);
            Take(result, OfStyle(second), count - result.Count);
        }

        Take(result, OfStyle(both), count - result.Count);
        Take(result, PlayerSkillPool.Instance.StartingSkills.Where(s => s != null).ToList(), count - result.Count);
        Take(result, Shuffle(CombatCatalog.Skills.Where(s => s != null && s.archetype != SkillArchetype.None)), count - result.Count);
        return result;
    }

    // 引爆毒的技能排最前面：蝕毒只帶 3 個時開不了流派動作，沒有它毒就引爆不了
    private static List<SkillDefinition> OfStyle(SkillArchetype style) =>
        Shuffle(CombatCatalog.Skills.Where(s => s != null && (s.archetype & style) != 0))
            .OrderByDescending(DetonatesPoison).ToList();

    private static bool DetonatesPoison(SkillDefinition skill) =>
        skill is DamageSkillDefinition damage && damage.extraEffects.Any(e => e is ConsumePoisonEffectDefinition);

    private static List<SkillDefinition> Shuffle(IEnumerable<SkillDefinition> skills) =>
        skills.OrderBy(_ => Random.value).ToList();

    private static void Take(List<SkillDefinition> result, List<SkillDefinition> from, int count)
    {
        foreach (SkillDefinition skill in from)
        {
            if (count <= 0)
                return;
            if (result.Contains(skill))
                continue;

            result.Add(skill);
            count--;
        }
    }

    private void Subscribe(List<CombatActor> enemies)
    {
        foreach (CombatActor enemy in enemies)
        {
            CombatActor actor = enemy;
            enemyHp[actor] = actor.currentHp;
            System.Action<DamageResult> damaged = result => HandleEnemyDamaged(actor, result);
            System.Action<int> healed = _ => enemyHp[actor] = actor.currentHp;
            actor.OnDamageResolved += damaged;
            actor.OnHealed += healed;
            unsubscribe.Add(() => { actor.OnDamageResolved -= damaged; actor.OnHealed -= healed; });
        }

        GestureCombatActionHandler handler = Object.FindAnyObjectByType<GestureCombatActionHandler>(FindObjectsInactive.Include);
        handler.OnSkillUsed += HandleSkillUsed;
        unsubscribe.Add(() => handler.OnSkillUsed -= HandleSkillUsed);

        CombatActor player = handler.self;
        player.OnShieldGained += HandleShield;
        unsubscribe.Add(() => player.OnShieldGained -= HandleShield);

        BattleController battle = Object.FindAnyObjectByType<BattleController>(FindObjectsInactive.Include);
        battle.OnBattleEnded += HandleBattleEnded;
        unsubscribe.Add(() => battle.OnBattleEnded -= HandleBattleEnded);
    }

    private TurnStats CurrentTurn()
    {
        int number = TurnManager.Instance != null ? TurnManager.Instance.TurnNumber : 1;
        while (turns.Count < number)
            turns.Add(new TurnStats());

        return turns[number - 1];
    }

    private void HandleEnemyDamaged(CombatActor enemy, DamageResult result)
    {
        TurnStats turn = CurrentTurn();
        turn.damage += Mathf.Min(result.HpLoss, enemyHp[enemy]);
        turn.blockedByEnemy += result.Absorbed;
        enemyHp[enemy] = enemy.currentHp;
    }

    private void HandleShield(int amount) => CurrentTurn().shield += amount;

    private void HandleSkillUsed(SkillDefinition skill)
    {
        CurrentTurn();
        skillUses.TryGetValue(skill, out int count);
        skillUses[skill] = count + 1;
    }

    private void HandleBattleEnded(bool won) => Finish(won ? Won : "落敗");

    private string Header() =>
        $"流派：{string.Join("＋", styles.Select(s => SkillArchetypes.DisplayName(s)))}｜{lineup.Count} 個技能｜敵人：{enemyName}｜第 {floor} 層";

    private void Finish(string outcome)
    {
        current = null;
        for (int i = 0; i < unsubscribe.Count; i++)
            unsubscribe[i]();
        unsubscribe.Clear();

        // 打贏時，死亡動畫播完前可能已經換到下一回合，那個空回合不算
        if (outcome != Won || turns.Count == 0)
            CurrentTurn();

        StringBuilder report = new StringBuilder();
        report.AppendLine($"[測試戰鬥] {outcome}｜回合數 {turns.Count}｜{Header()}");
        for (int i = 0; i < turns.Count; i++)
        {
            TurnStats turn = turns[i];
            string blocked = turn.blockedByEnemy > 0 ? $"（另有 {turn.blockedByEnemy} 打在敵人護盾上）" : string.Empty;
            report.AppendLine($"第 {i + 1} 回合：傷害 {turn.damage}{blocked}、護盾 {turn.shield}");
        }

        int damage = turns.Sum(t => t.damage);
        int shield = turns.Sum(t => t.shield);
        report.AppendLine($"合計：傷害 {damage}、護盾 {shield}｜每回合平均：傷害 {(float)damage / turns.Count:0.#}、護盾 {(float)shield / turns.Count:0.#}");
        report.AppendLine("技能使用：" + string.Join("、", lineup.Select(s => $"{s.displayName}×{(skillUses.TryGetValue(s, out int n) ? n : 0)}")));
        report.Append("流派動作：" + string.Join("、", styles.Select(s => $"{SkillArchetypes.DisplayName(s)}×{(styleUses.TryGetValue(s, out int n) ? n : 0)}")));
        Debug.Log(report.ToString());
    }
}
