using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 戰鬥資訊的懸浮說明內容：把各系統的資料（技能、敵人意圖、護盾、狀態、韌性、炸彈…）整理成玩家看得懂的文字。
/// 純讀取資料、不改任何東西；數字用的都是和實際結算同一套公式，所以說明裡看到的就是真的會發生的。
/// </summary>
public static class CombatTooltips
{
    // ---- 技能 ----

    /// <param name="caster">戰鬥中給施放者，傷害會算進他身上的加成；獎勵、冥想面板不用給</param>
    public static TooltipContent ForSkill(SkillDefinition skill, CombatActor caster = null)
    {
        if (skill == null)
            return null;

        bool upgraded = SkillUpgradeManager.Instance != null && SkillUpgradeManager.Instance.IsUpgraded(skill.skillId);
        TooltipContent content = new TooltipContent(skill.displayName + (upgraded ? "（已強化）" : string.Empty)
            + "　" + Small(skill.PositionName));
        string description = skill.GetDescription(upgraded, caster);
        content.Line(description);

        string upgradeSummary = upgraded ? string.Empty : skill.GetUpgradeSummary();
        if (upgradeSummary.Length > 0)
            content.Gap().Line(TooltipText.Dim("在休息區冥想強化後：")).Line(upgradeSummary);

        AppendGlossary(content, description);
        return content;
    }

    // ---- 名詞解釋 ----

    private static readonly string[] Terms = { "易傷", "虛弱", "毒", "麻痺", "暈眩", "護盾", "韌性" };

    private static string Small(string text) => "<size=22><color=#" + CombatPalette.Hex(CombatPalette.Dim) + ">" + text + "</color></size>";

    // 說明裡出現哪個名詞就附哪個，新技能不用登記
    private static void AppendGlossary(TooltipContent content, string description)
    {
        bool first = true;
        foreach (string term in Terms)
        {
            if (!description.Contains(term))
                continue;

            if (first)
                content.Gap();
            first = false;
            content.Line(Small(term + "：" + Glossary(term).Replace("\n", string.Empty)));
        }
    }

    /// <summary>固定名詞的解釋，技能下面的灰字和狀態圖示的說明共用</summary>
    public static string Glossary(string term)
    {
        switch (term)
        {
            case "易傷":
                return "下一次受到的傷害變 2 倍，然後少 1 層。\n毒的傷害不算。最多 "
                    + CombatCatalog.GetStatus(CombatActor.VulnerableDebuffId).maxStacks + " 層，不會隨回合消失。";
            case "虛弱":
                GestureCombatActionHandler handler = Object.FindAnyObjectByType<GestureCombatActionHandler>();
                float perStack = handler != null && handler.self != null ? handler.self.WeakReductionPerStack : 0.2f;
                return "每層讓造成的傷害 -" + Mathf.RoundToInt(perStack * 100f) + "%，最多 "
                    + CombatCatalog.GetStatus(CombatActor.WeakDebuffId).maxStacks + " 層。\n再次施加：層數相加，回合數取較長的。";
            case "毒":
                return "每回合結束時，失去等同層數的生命（無視護盾），然後少 1 層。";
            case "麻痺":
                return "累積滿 " + CombatCatalog.GetStatus(CombatActor.ParalysisDebuffId).maxStacks
                    + " 層時暈眩，層數歸零。不會隨回合消失。";
            case "暈眩":
                int perBomb = BattleBombManager.Instance != null ? BattleBombManager.Instance.ReturnDamagePerBomb : 20;
                return "跳過下一次行動。暈眩時，場上的炸彈全部打回牠身上，每顆 " + perBomb + " 點。";
            case "護盾":
                return "受到傷害時先扣護盾，不夠才扣生命。本回合結束時消失。";
            case "韌性":
                return "歸零時暈眩。從韌性歸零的暈眩醒來後，韌性補滿。\n麻痺造成的暈眩不會補滿韌性。";
            default:
                return string.Empty;
        }
    }

    // ---- 法陣點位 ----

    public static TooltipContent ForAttackPoint(CombatActor player)
    {
        TooltipContent content = new TooltipContent("攻擊點");
        if (player != null)
        {
            string bonus = player.HitDamageBonus > 0 ? TooltipText.Dim("（含磨刃 +" + player.HitDamageBonus + "）") : string.Empty;
            content.Line("對目標打 1 下，造成 " + TooltipText.Damage(player.AttackPointDamage) + " 點傷害。" + bonus);
        }

        content.Line("一回合每連到 " + TooltipText.Keyword(AttackPointsPerPoise()) + " 個攻擊點，敵人韌性 -1。");
        content.Line("過中心後會變成防禦點。");
        return content;
    }

    public static TooltipContent ForDefensePoint(CombatActor player)
    {
        TooltipContent content = new TooltipContent("防禦點");
        if (player != null)
            content.Line("獲得 " + TooltipText.Shield(player.EffectiveDefensePower) + " 點護盾。");

        content.Line("護盾在本回合結束時消失。");
        return content;
    }

    public static TooltipContent ForTransformPoint()
    {
        return new TooltipContent("中心")
            .Line("過中心後，這一筆接下來的攻擊點都變成防禦點。")
            .Line("也可以從中心開始畫。");
    }

    private static int AttackPointsPerPoise()
    {
        GestureCombatActionHandler handler = Object.FindAnyObjectByType<GestureCombatActionHandler>();
        return handler != null ? handler.AttackPointsPerPoiseDamage : 3;
    }

    /// <summary>光點的說明行。點上的技能有虛弱、麻痺時，直接寫加倍後的結果。</summary>
    public const string ExposeRingLine = "破綻圈：從缺口那一側連到它，傷害、護盾和毒變 3 倍。";

    public static string LightPointLine(int ordinal, SkillDefinition skill = null)
    {
        string head = "<color=#FFC21A><b>光點</b></color>：第 " + TooltipText.Keyword(ordinal) + " 個連到它，";
        List<SkillEffectDefinition> effects = skill is DamageSkillDefinition damageSkill ? damageSkill.extraEffects
            : skill is ComposableSkillDefinition composable ? composable.effects : null;

        if (effects != null)
        {
            foreach (SkillEffectDefinition effect in effects)
            {
                if (effect is WeakEffectDefinition weak)
                {
                    bool upgraded = SkillUpgradeManager.Instance != null && SkillUpgradeManager.Instance.IsUpgraded(skill.skillId);
                    int turns = (weak.durationTurns + (upgraded ? weak.upgradedBonusDuration : 0)) * 2;
                    return head + "虛弱持續 " + TooltipText.Keyword(turns) + " 回合（層數不變）。";
                }

                if (effect is ParalysisEffectDefinition paralysis)
                {
                    int stacks = paralysis.stacks * 2;
                    bool stuns = stacks >= CombatCatalog.GetStatus(CombatActor.ParalysisDebuffId).maxStacks;
                    return head + "施加 " + TooltipText.Keyword(stacks) + " 層麻痺" + (stuns ? "，敵人立刻暈眩" : string.Empty) + "。";
                }
            }
        }

        return head + "效果變 2 倍（中心也算一個）。\n每回合會換位置和數字。";
    }

    /// <summary>如果這個點上有炸彈，回傳炸彈說明的行；沒有就回傳空清單。</summary>
    public static List<string> BombLines(int pointId, CombatActor player)
    {
        List<string> lines = new List<string>();
        BattleBombManager bombs = BattleBombManager.Instance;
        if (bombs == null || !bombs.HasBombAt(pointId) || !bombs.TryGetRemainingTurns(pointId, out int remaining))
            return lines;

        lines.Add("<color=#FF9F4A><b>這個點上有炸彈</b></color>");
        lines.Add("再 " + TooltipText.Keyword(remaining) + " 回合爆炸，對你造成 " + TooltipText.Damage(bombs.PreviewSingleBombDamage(player)) + " 點傷害，護盾可以擋。");
        if (bombs.HasBeenDelayed(pointId))
        {
            lines.Add("已經延後過，不能再延。");
        }
        else
        {
            lines.Add("連到這個點，延後 " + TooltipText.Keyword(bombs.DelayOnTouch) + " 回合爆炸（每顆只有第一次有效）。");
            lines.Add("敵人暈眩時，炸彈會全部打回牠身上。");
        }
        return lines;
    }

    // ---- 干擾 ----

    /// <summary>預告的牌子上寫什麼</summary>
    public static string PreviewTitle(BoardInterference.Kind kind)
    {
        switch (kind)
        {
            case BoardInterference.Kind.Seal: return "下回合封點";
            case BoardInterference.Kind.Wall: return "下回合立牆";
            case BoardInterference.Kind.LightMove: return "下回合移光";
            default: return "下回合放炸彈";
        }
    }

    public const string CancelHint = "使其暈眩即可取消。";

    /// <summary>敵人身旁干擾圖示的說明：會什麼、這回合正在做什麼、下回合要不要做</summary>
    public static TooltipContent ForAbility(EnemyCombatAI ai, BoardInterference.Kind kind, bool planned)
    {
        TooltipContent content;
        switch (kind)
        {
            case BoardInterference.Kind.Seal:
                content = new TooltipContent("封點").Line("此敵人會封印點位");
                int sealedPoint = BoardInterference.SealedPointId;
                if (sealedPoint > 0 && !BoardInterference.IsPending(sealedPoint) && BoardInterference.SealSource == ai.enemyActor)
                    content.Gap().Line(SealLine(ai));
                break;

            case BoardInterference.Kind.Wall:
                content = new TooltipContent("牆").Line("此敵人會築牆");
                if (BoardInterference.WallSpot >= 0 && !BoardInterference.IsPending(kind) && BoardInterference.WallSource == ai.enemyActor)
                    content.Gap().Line(WallLine);
                break;

            case BoardInterference.Kind.LightMove:
                content = new TooltipContent("移光").Line("此敵人會移動光點");
                if (BoardInterference.LightMoves && !BoardInterference.IsPending(kind) && BoardInterference.LightSource == ai.enemyActor)
                    content.Gap().Line(LightMoveLine);
                break;

            default:
                content = new TooltipContent("炸彈").Line("此敵人會放置炸彈");
                BattleBombManager bombs = BattleBombManager.Instance;
                if (bombs != null && HasShownBomb(bombs))
                {
                    content.Gap()
                        .Line("法陣上有 " + TooltipText.Keyword(bombs.ActiveBombCount) + " 顆炸彈，倒數歸零時爆炸。")
                        .Line("連到它，延後 " + TooltipText.Keyword(bombs.DelayOnTouch) + " 回合爆炸（每顆只有第一次有效）。")
                        .Line(TooltipText.Dim("敵人暈眩時，炸彈全部打回牠身上。"));
                }
                break;
        }

        if (planned)
            content.Gap().Line(TooltipText.Keyword(PreviewTitle(kind))).Line(CancelHint);

        return content;
    }

    public const string LightMoveLine = "過中心後，光點移至對面的虛線圈。\n移動後的光點不限順序，連接即 2 倍。";

    public static TooltipContent ForWall()
    {
        CombatActor source = BoardInterference.WallSource;
        EnemyCombatAI ai = source != null ? source.GetComponent<EnemyCombatAI>() : null;
        return ai == null ? null : new TooltipContent("牆").Line(WallLine);
    }

    private const string WallLine = "本回合連線無法穿越牆。\n繞牆連接所有點，築牆的敵人韌性 -1。";

    private static string SealLine(EnemyCombatAI ai)
    {
        return "本回合無法連接此點。\n連接其餘所有點即視為全數連接，施放封印的敵人韌性 -1。";
    }

    /// <summary>如果這個點被封住，回傳說明的行；沒有就回傳空清單。</summary>
    public static List<string> SealLines(int pointId)
    {
        List<string> lines = new List<string>();
        if (!BoardInterference.IsSealed(pointId) || BoardInterference.SealSource == null)
            return lines;

        EnemyCombatAI ai = BoardInterference.SealSource.GetComponent<EnemyCombatAI>();
        lines.Add("<color=#FF7A6B><b>此點已被封印</b></color>");
        if (ai != null)
            lines.Add(SealLine(ai));
        return lines;
    }

    private static bool HasShownBomb(BattleBombManager bombs)
    {
        foreach (int pointId in bombs.ActiveBombPointIds)
        {
            if (!BoardInterference.IsPending(pointId))
                return true;
        }

        return false;
    }

    // ---- 敵人 ----

    public static TooltipContent ForIntent(EnemyCombatAI ai, EnemyActionStep step)
    {
        if (ai == null || step == null)
            return null;

        IntentInfo info = ai.DescribeIntent(step);
        TooltipContent content = new TooltipContent("敵人意圖：" + EnemyCombatAI.ActionName(step.actionType));

        EnemyPoise poise = ai.GetComponent<EnemyPoise>();
        if (poise != null && poise.IsStunned)
            content.Line("<color=#FFE066><b>暈眩中：本回合不會行動</b></color>");

        CombatActor player = ai.playerActor;
        switch (step.actionType)
        {
            case EnemyActionType.Attack:
            case EnemyActionType.HeavyAttack:
            case EnemyActionType.Combo:
                content.Line(info.hits > 1
                    ? "本回合攻擊你 " + TooltipText.Keyword(info.hits) + " 下，每下 " + TooltipText.Damage(info.perHit) + " 點，共 " + TooltipText.Damage(info.TotalDamage) + " 點傷害。"
                    : "本回合" + (step.actionType == EnemyActionType.HeavyAttack ? "重擊" : "攻擊") + "你 1 下，造成 " + TooltipText.Damage(info.perHit) + " 點傷害。");

                if (player != null)
                {
                    int absorbed = Mathf.Min(player.shield, info.TotalDamage);
                    content.Line("扣掉你目前的護盾，會失去 " + TooltipText.Damage(info.TotalDamage - absorbed) + " 點生命。");
                }
                break;

            case EnemyActionType.Defense:
                content.Line("已獲得 " + TooltipText.Shield(info.amount) + " 點護盾，本回合結束時消失。本回合不攻擊。");
                break;

            case EnemyActionType.Heal:
                content.Line("本回合回復 " + TooltipText.Heal(info.amount) + " 點生命，不攻擊。");
                break;

            case EnemyActionType.Charge:
                content.Line("本回合不攻擊。下回合一定重擊，造成 " + TooltipText.Damage(info.amount) + " 點傷害。");
                break;

            case EnemyActionType.Wait:
                content.Line("本回合不攻擊。");
                break;

            case EnemyActionType.Empower:
                content.Line("本回合不攻擊。這場戰鬥中，攻擊力 +" + TooltipText.Keyword(info.amount) + "。");
                break;
        }

        return content;
    }

    public static TooltipContent ForEnemyOverview(EnemyCombatAI ai)
    {
        if (ai == null || ai.enemyActor == null)
            return null;

        CombatActor enemy = ai.enemyActor;
        TooltipContent content = new TooltipContent("敵人");
        content.Line("生命 " + TooltipText.Heal(enemy.currentHp + " / " + enemy.maxHp));

        string attackText = TooltipText.Damage(enemy.EffectiveAttackPower);
        if (enemy.AttackBuff > 0)
            attackText += TooltipText.Dim("（含強化 +" + enemy.AttackBuff + "）");
        bool canDefend = ai.actionSequence != null
            && ai.actionSequence.Exists(step => step != null && step.actionType == EnemyActionType.Defense);
        content.Line("攻擊力 " + attackText
            + (canDefend ? "　每次防禦獲得 " + TooltipText.Shield(enemy.EffectiveDefensePower) + " 護盾" : string.Empty));

        if (enemy.shield > 0)
            content.Line("目前護盾 " + TooltipText.Shield(enemy.shield));

        AppendMoves(content, ai);
        return content;
    }

    // 招式是抽的，不顯示順序和機率，只列出會用哪些
    private static void AppendMoves(TooltipContent content, EnemyCombatAI ai)
    {
        if (ai.actionSequence == null)
            return;

        List<string> names = new List<string>();
        foreach (EnemyActionStep step in ai.actionSequence)
        {
            if (step == null)
                continue;

            string name = EnemyCombatAI.ActionName(step.actionType);
            if (!names.Contains(name))
                names.Add(name);
        }

        if (names.Count > 0)
            content.Gap().Line("會用的招式：" + TooltipText.Keyword(string.Join("、", names)));
    }

    public static TooltipContent ForPoise(EnemyPoise poise)
    {
        if (poise == null)
            return null;

        TooltipContent content = new TooltipContent("韌性");
        content.Line("剩 " + TooltipText.Keyword(poise.CurrentPoise) + " 格，歸零時暈眩。");
        content.Line("讓韌性 -1 的方法：");
        content.Line("・一回合每連到 " + TooltipText.Keyword(AttackPointsPerPoise()) + " 個攻擊點");
        content.Line("・完全擋下敵人的 1 下攻擊");
        content.Line("・使用會讓韌性 -1 的技能");
        return content;
    }

    // ---- 護盾、狀態、生命 ----

    public static TooltipContent ForShield(CombatActor actor)
    {
        if (actor == null)
            return null;

        return new TooltipContent("護盾 " + actor.shield).Line(Glossary("護盾"));
    }

    public static TooltipContent ForDebuff(CombatActor actor, string debuffId)
    {
        if (actor == null || string.IsNullOrEmpty(debuffId))
            return null;

        CombatActor.DebuffState state = null;
        IReadOnlyList<CombatActor.DebuffState> debuffs = actor.ActiveDebuffs;
        for (int i = 0; i < debuffs.Count; i++)
        {
            if (debuffs[i] != null && debuffs[i].debuffId == debuffId)
            {
                state = debuffs[i];
                break;
            }
        }

        if (state == null)
            return null;

        if (debuffId == CombatActor.VulnerableDebuffId)
            return new TooltipContent("易傷 ×" + state.stacks).Line(Glossary("易傷"));

        if (debuffId == CombatActor.PoisonDebuffId)
        {
            TooltipContent poison = new TooltipContent("毒 " + state.stacks).Line(Glossary("毒"));
            if (actor.PoisonDormant)
                poison.Line("潛伏：本回合毒不發作也不減少，下回合毒的傷害變 2 倍。");
            else if (actor.PoisonAmplified)
                poison.Line("本回合結束時失去 " + TooltipText.Damage(state.stacks * 2) + " 點生命。");
            return poison;
        }

        StatusDefinition status = CombatCatalog.GetStatus(debuffId);
        if (status.persistent)
            return new TooltipContent(status.displayName + " " + state.stacks + "/" + status.maxStacks).Line(Glossary(status.displayName));

        TooltipContent content = new TooltipContent(status.displayName + " ×" + state.stacks);
        content.Line(Glossary(status.displayName));
        content.Line("剩餘 " + TooltipText.Keyword(state.remainingTurns) + " 回合。");
        return content;
    }

    public static TooltipContent ForPlayerHp(CombatActor player, IncomingDamageIndicator incoming)
    {
        if (player == null)
            return null;

        TooltipContent content = new TooltipContent("生命");
        content.Line(TooltipText.Heal(player.currentHp + " / " + player.maxHp));

        if (incoming != null && (incoming.IncomingFromEnemies > 0 || incoming.IncomingFromBombs > 0))
        {
            content.Gap().Line("<b>本回合預計受到</b>");
            if (incoming.IncomingFromEnemies > 0)
                content.Line("・敵人出手 " + TooltipText.Damage(incoming.IncomingFromEnemies));
            if (incoming.IncomingFromBombs > 0)
                content.Line("・炸彈引爆 " + TooltipText.Damage(incoming.IncomingFromBombs));
            if (incoming.ShieldAbsorbed > 0)
                content.Line("・護盾吸收 -" + TooltipText.Shield(incoming.ShieldAbsorbed) + TooltipText.Dim("（你現在的護盾 " + player.shield + "）"));
            content.Line("→ 實際扣血 " + TooltipText.Damage(incoming.PredictedDamage));
        }
        else
        {
            content.Gap().Line(TooltipText.Dim("本回合沒有預計受到的傷害"));
        }

        content.Gap();
        if (player.HitDamageBonus > 0)
            content.Line("磨刃：這一筆每一下攻擊傷害 +" + TooltipText.Damage(player.HitDamageBonus));
        content.Line("每個攻擊點 " + TooltipText.Damage(player.AttackPointDamage) + " 傷害　每個防禦點 " + TooltipText.Shield(player.EffectiveDefensePower) + " 護盾");
        return content;
    }

    // ---- 遺物與冥想升級 ----

    public static TooltipContent ForRelic(RelicDefinition relic)
    {
        if (relic == null)
            return null;

        TooltipContent content = new TooltipContent(relic.displayName);
        content.Line(relic.effectDescription);
        if (!string.IsNullOrEmpty(relic.flavorText))
            content.Gap().Line(TooltipText.Dim(relic.flavorText));
        return content;
    }

    public static TooltipContent ForUpgrade(SkillUpgradeDefinition definition)
    {
        if (definition == null)
            return null;

        // 攻擊、防禦強化：不是技能資產，直接說明每個點的數值變化
        if (definition.skillId == SkillUpgradeManager.AttackUpgradeId || definition.skillId == SkillUpgradeManager.DefenseUpgradeId)
        {
            PlayerUpgradeStatModifier modifier = Object.FindAnyObjectByType<PlayerUpgradeStatModifier>();
            GestureCombatActionHandler handler = Object.FindAnyObjectByType<GestureCombatActionHandler>();
            CombatActor player = handler != null ? handler.self : null;

            TooltipContent stat = new TooltipContent(definition.displayName);
            stat.Line(definition.upgradeDescription);
            if (modifier != null && player != null)
            {
                bool isAttack = definition.skillId == SkillUpgradeManager.AttackUpgradeId;
                int now = isAttack ? player.EffectiveAttackPower : player.EffectiveDefensePower;
                int bonus = isAttack ? modifier.AttackUpgradeBonus : modifier.DefenseUpgradeBonus;
                bool upgraded = SkillUpgradeManager.Instance != null && SkillUpgradeManager.Instance.IsUpgraded(definition.skillId);
                string unit = isAttack ? "每個攻擊點傷害" : "每個防禦點護盾";
                stat.Gap().Line(upgraded
                    ? unit + "：" + TooltipText.Keyword(now) + TooltipText.Dim("（已包含強化）")
                    : unit + "：" + TooltipText.Keyword(now) + " → " + TooltipText.Keyword(now + bonus));
            }

            return stat;
        }

        return new TooltipContent(definition.displayName).Line(definition.upgradeDescription);
    }
}
