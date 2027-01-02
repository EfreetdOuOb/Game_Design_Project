using System.Collections.Generic;
using UnityEngine;

public sealed class EnemyForecast
{
    public CombatActor enemy;
    public int hpLoss;
    public int poiseLoss;
    /// <summary>毒的層數變化</summary>
    public int poisonGain;
}

public sealed class StrokeForecastResult
{
    public int shieldGain;
    /// <summary>連回起點給的護盾（已含在 shieldGain 裡）</summary>
    public int loopShield;
    public readonly List<EnemyForecast> enemies = new List<EnemyForecast>();
}

/// <summary>
/// 「這一筆放開後會怎樣」：讓真的技能打在影子角色身上，再讀結果，所以新增技能不用另外寫預覽公式。
/// 影子是停用的物件（Awake、Start 不會跑，沒有跳字、聲音、回合訂閱），重複使用。
/// </summary>
public sealed class StrokeForecast
{
    private sealed class Shadow
    {
        public CombatActor actor;
        public EnemyPoise poise;
        /// <summary>暈眩時，場上的炸彈會不會反打在這隻身上</summary>
        public bool bombBridge;
    }

    private Shadow selfShadow;
    private readonly List<Shadow> pool = new List<Shadow>();
    private readonly List<CombatActor> realEnemies = new List<CombatActor>();
    private readonly List<CombatActor> aliveShadows = new List<CombatActor>();
    private readonly List<CombatActor> counterSources = new List<CombatActor>();
    private int enemyCount;
    private int bombsLeft;

    public StrokeForecastResult Compute(
        GestureCombatActionHandler combat, GestureResult gesture, ISkillSlotProvider skills)
    {
        StrokeForecastResult forecast = new StrokeForecastResult();
        if (combat == null || combat.self == null || gesture == null)
            return forecast;

        // 影子身上的結算會走一樣的程式，戰報和 Console 紀錄要先關掉
        bool logEnabled = Debug.unityLogger.logEnabled;
        Debug.unityLogger.logEnabled = false;
        CombatUI.Muted = true;
        StrokeContext stroke = null;
        try
        {
            if (selfShadow == null || selfShadow.actor == null)
                selfShadow = CreateShadow("ForecastPlayer", false);
            CombatActor self = selfShadow.actor;
            self.CopyStateFrom(combat.self);

            CombatTargetQuery.CollectAliveEnemies(realEnemies);
            enemyCount = realEnemies.Count;
            CombatActor target = null;
            for (int i = 0; i < enemyCount; i++)
            {
                Shadow shadow = EnemyShadow(i);
                shadow.actor.CopyStateFrom(realEnemies[i]);
                EnemyPoise poise = CombatTargetQuery.FindPoise(realEnemies[i]);
                if (poise != null)
                    shadow.poise.CopyStateFrom(poise);
                BombPoiseBridge bridge = realEnemies[i].GetComponent<BombPoiseBridge>();
                shadow.bombBridge = bridge != null && bridge.enabled;

                if (realEnemies[i] == combat.CurrentTarget)
                    target = shadow.actor;
            }

            bombsLeft = BattleBombManager.Instance != null ? BattleBombManager.Instance.ActiveBombCount : 0;
            stroke = new StrokeContext(self)
            {
                LastSegments = combat.LastTurnSegments,
                MinePlacer = _ => PlaceShadowMine()
            };
            stroke.SetPath(gesture.pointSnapshots);
            Run(combat, gesture, skills, self, target, stroke, forecast);
            if (gesture.fullBoard)
            {
                StrokeRules.CollectCounterSources(counterSources);
                foreach (CombatActor source in counterSources)
                {
                    int index = realEnemies.IndexOf(source);
                    if (index >= 0)
                        StrokeRules.ReduceOnePoise(pool[index].actor);
                }
            }

            forecast.shieldGain = self.shield - combat.self.shield;
            for (int i = 0; i < enemyCount; i++)
            {
                EnemyPoise poise = CombatTargetQuery.FindPoise(realEnemies[i]);
                forecast.enemies.Add(new EnemyForecast
                {
                    enemy = realEnemies[i],
                    hpLoss = realEnemies[i].currentHp - pool[i].actor.currentHp,
                    poiseLoss = poise != null ? poise.CurrentPoise - pool[i].poise.CurrentPoise : 0,
                    poisonGain = pool[i].actor.PoisonStacks - realEnemies[i].PoisonStacks
                });
            }
        }
        finally
        {
            stroke?.End();
            CombatUI.Muted = false;
            Debug.unityLogger.logEnabled = logEnabled;
        }

        return forecast;
    }

    // 順序和 PlayerActionAnimationSequence.Play 一樣：逐點結算，目標倒下就換下一隻，全倒就停
    private void Run(
        GestureCombatActionHandler combat, GestureResult gesture, ISkillSlotProvider skills,
        CombatActor self, CombatActor target, StrokeContext stroke, StrokeForecastResult forecast)
    {
        if (!CombatTargetQuery.IsAlive(target))
            target = FirstAlive();

        int pendingPoise = combat.PendingAttackPoints;
        for (int i = 0; i < gesture.pointSnapshots.Count; i++)
        {
            GesturePointSnapshot snap = gesture.pointSnapshots[i];
            stroke.BeginPoint(i + 1, 0f, StrokeRules.LightOrdinal(gesture, i + 1, combat.Light));

            // 流派動作：在這一點生效前
            if (snap.crossing)
            {
                StrokeRules.Attack(self, target, 1);
                StrokeRules.AccumulatePoise(target, 1, combat.AttackPointsPerPoiseDamage, ref pendingPoise);
            }
            if (snap.replay)
                StrokeRules.VenomReplay(self, target);
            if (StrokeRules.HitsLightOrdinal(gesture, snap, i + 1, combat.Light))
                StrokeRules.ReduceOnePoise(target);
            if (!CombatTargetQuery.IsAlive(target))
            {
                target = FirstAlive();
                if (target == null)
                    break;
            }

            if (snap.closing)
                forecast.loopShield = StrokeRules.LoopShield(self, gesture);
            if (snap.finalFunction == PointFunction.Transform)
            {
                stroke.EnterCenter();
                continue;
            }
            if (snap.finalFunction == PointFunction.None)
                continue;

            stroke.SetPointBonus(
                StrokeRules.PointBonus(gesture, snap, i + 1, combat.Light),
                StrokeRules.HitsLight(gesture, snap, i + 1, combat.Light));

            if (snap.finalFunction == PointFunction.Attack)
            {
                StrokeRules.Attack(self, target, 1);
                StrokeRules.AccumulatePoise(target, 1, combat.AttackPointsPerPoiseDamage, ref pendingPoise);
                StrokeRules.ResolveNextBonus(self, target, stroke, PointFunction.Attack);
            }
            else if (snap.finalFunction == PointFunction.Defense)
            {
                CombatActionResolver.Defend(self, 1);
                StrokeRules.ResolveNextBonus(self, target, stroke, PointFunction.Defense);
            }
            else if (snap.finalFunction == PointFunction.Skill)
            {
                RunSkill(snap, gesture, skills, self, target, stroke);
            }
            else
            {
                continue;
            }

            if (CombatTargetQuery.IsAlive(target))
                continue;

            target = FirstAlive();
            if (target == null)
                break;
        }
    }

    private void RunSkill(
        GesturePointSnapshot snap, GestureResult gesture, ISkillSlotProvider skills,
        CombatActor self, CombatActor target, StrokeContext stroke)
    {
        if (skills == null || !skills.TryGetSkillIdForPoint(snap.pointId, out string skillId))
            return;

        SkillDefinition skill = CombatCatalog.FindSkill(skillId);
        if (skill == null)
            return;

        aliveShadows.Clear();
        for (int i = 0; i < enemyCount; i++)
        {
            if (CombatTargetQuery.IsAlive(pool[i].actor))
                aliveShadows.Add(pool[i].actor);
        }

        SkillExecutionContext context = StrokeRules.SkillContext(
            skillId, self, target, gesture, new SkillExecutionReport(), aliveShadows, stroke);

        if (StrokeRules.UsesStagedDamage(skill))
        {
            DamageSkillDefinition damageSkill = (DamageSkillDefinition)skill;
            DamageSkillDefinition.AnimationExecution execution = damageSkill.BeginAnimationExecution(context);
            for (int i = 0; i < skill.animationStages.Count; i++)
            {
                if (skill.animationStages[i].dealDamageAtEnd)
                    damageSkill.ExecuteAnimationDamageHit(execution);
            }

            damageSkill.CompleteAnimationExecution(execution);
        }
        else
        {
            skill.Execute(context);
        }
    }

    // 埋雷：預覽只記多了一顆炸彈
    private void PlaceShadowMine()
    {
        if (BattleBombManager.Instance != null && bombsLeft < BattleBombManager.Instance.MaxActiveBombs)
            bombsLeft++;
    }

    private CombatActor FirstAlive()
    {
        for (int i = 0; i < enemyCount; i++)
        {
            if (CombatTargetQuery.IsAlive(pool[i].actor))
                return pool[i].actor;
        }

        return null;
    }

    private Shadow EnemyShadow(int index)
    {
        while (pool.Count <= index)
            pool.Add(CreateShadow("ForecastEnemy" + pool.Count, true));

        // 換場景後舊的影子會被銷毀
        if (pool[index].actor == null)
            pool[index] = CreateShadow("ForecastEnemy" + index, true);

        return pool[index];
    }

    private Shadow CreateShadow(string name, bool enemy)
    {
        GameObject go = new GameObject(name) { hideFlags = HideFlags.HideInHierarchy | HideFlags.DontSave };
        go.SetActive(false); // 先停用再加元件，Awake 才不會跑

        Shadow shadow = new Shadow { actor = go.AddComponent<CombatActor>() };
        if (enemy)
        {
            shadow.poise = go.AddComponent<EnemyPoise>();
            shadow.poise.OnStunApplied += _ => ConsumeBombs(shadow);
        }

        return shadow;
    }

    // 對應 BombPoiseBridge：暈眩時，未爆的炸彈反打敵人，不消耗真的炸彈
    private void ConsumeBombs(Shadow shadow)
    {
        if (!shadow.bombBridge || bombsLeft <= 0 || BattleBombManager.Instance == null)
            return;

        DamageCalculator.Deal(BattleBombManager.Instance.PoiseBreakDamage(bombsLeft, shadow.actor));
        bombsLeft = 0;
    }
}
