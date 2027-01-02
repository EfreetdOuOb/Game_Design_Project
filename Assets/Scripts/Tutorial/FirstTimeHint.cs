using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static TutorialSpotlight;

/// <summary>
/// 第一次遇到某樣東西時用高亮說明一次：狀態、敵人意圖、流派動作開放、菁英、冥想的強化面板。
/// 看過就記在 PlayerPrefs；開始教學時清掉重來。一回合最多跳一個，干擾說明跳過的回合不跳。
/// 教學進行中不跳。
/// </summary>
public static class FirstTimeHint
{
    private const string KeyPrefix = "FirstHint.Once.";

    private enum Kind
    {
        Elite, Style, Heavy, Charge, Combo, Defense, Heal, Empower,
        Vulnerable, Weak, Poison, Paralysis, Upgrade
    }

    private static TutorialSpotlight spotlight;
    private static int shownTurn;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        spotlight = null;
        shownTurn = 0;
    }

    public static void BeginBattle() => shownTurn = 0;

    /// <summary>玩家選了看教學：全部重新提示</summary>
    public static void ForgetAll()
    {
        foreach (Kind kind in System.Enum.GetValues(typeof(Kind)))
            PlayerPrefs.DeleteKey(KeyPrefix + kind);

        PlayerPrefs.Save();
        shownTurn = 0;
    }

    /// <summary>輪到玩家、干擾都演完之後呼叫</summary>
    public static void TryShowOnTurn()
    {
        TurnManager turns = TurnManager.Instance;
        if (turns == null || spotlight != null || InterferenceHint.IsShowing || TutorialDirector.IsRunning
            || shownTurn == turns.TurnNumber)
            return;

        foreach (Kind kind in System.Enum.GetValues(typeof(Kind)))
        {
            if (kind == Kind.Upgrade || Seen(kind) || !TryBuild(kind, out List<Target> lit, out string text))
                continue;

            shownTurn = turns.TurnNumber;
            Show(kind, lit, text);
            return;
        }
    }

    /// <summary>冥想的強化面板打開時呼叫</summary>
    public static void TryShowUpgrade(RectTransform options)
    {
        if (spotlight != null || TutorialDirector.IsRunning || Seen(Kind.Upgrade))
            return;

        Show(Kind.Upgrade, new List<Target> { Target.Box(options).Look() },
            $"請選擇 1 項{Key("強化")}，\n效果整局有效。");
    }

    /// <summary>收掉（點了繼續、換場、重新開始）</summary>
    public static void Close()
    {
        if (spotlight == null)
            return;

        spotlight.Hide();
        Object.Destroy(spotlight.gameObject);
        spotlight = null;
    }

    private static bool Seen(Kind kind) => PlayerPrefs.GetInt(KeyPrefix + kind, 0) == 1;

    private static void Show(Kind kind, List<Target> lit, string text)
    {
        PlayerPrefs.SetInt(KeyPrefix + kind, 1);
        PlayerPrefs.Save();
        spotlight = TutorialSpotlight.Create();
        spotlight.Show(lit, text, Side.Below, Close, nearFirst: true);
    }

    private static bool TryBuild(Kind kind, out List<Target> lit, out string text)
    {
        lit = new List<Target>();
        text = null;
        switch (kind)
        {
            case Kind.Elite:
                NodeContentManager content = Object.FindAnyObjectByType<NodeContentManager>();
                if (content == null || !content.IsCurrentNodeElite)
                    return false;

                AddEnemies(lit, _ => true);
                text = $"{Key("菁英")}敵人較強，\n擊敗後可多獲得遺物和技能。";
                break;

            case Kind.Style:
                SkillArchetype open = SkillArchetypes.All.FirstOrDefault(style => (StyleActions.Open & style) != 0);
                StyleBadgesUI badges = Object.FindAnyObjectByType<StyleBadgesUI>();
                RectTransform badge = open != SkillArchetype.None && badges != null ? badges.BadgeRect(open) : null;
                if (badge == null)
                    return false;

                lit.Add(Target.Box(badge).Look());
                text = $"已開放{Key(SkillArchetypes.DisplayName(open) + "動作")}。\n將游標移到牌子上查看用法。";
                break;

            case Kind.Heavy:
                AddIntents(lit, EnemyActionType.HeavyAttack);
                text = $"{Key("重擊")}的傷害很高，\n請先準備護盾。";
                break;

            case Kind.Charge:
                AddIntents(lit, EnemyActionType.Charge);
                text = $"敵人正在{Key("蓄力")}，\n下回合必定使出重擊。";
                break;

            case Kind.Combo:
                AddIntents(lit, EnemyActionType.Combo);
                text = $"敵人將{Key("攻擊多下")}，\n每完全擋下 1 下，韌性 -1。";
                break;

            case Kind.Defense:
                AddIntents(lit, EnemyActionType.Defense);
                text = $"敵人有{Key("護盾")}，\n須先打掉才能造成傷害。";
                break;

            case Kind.Heal:
                AddIntents(lit, EnemyActionType.Heal);
                text = $"敵人本回合將{Key("回復生命")}。";
                break;

            case Kind.Empower:
                AddIntents(lit, EnemyActionType.Empower);
                text = $"敵人的攻擊力會{Key("持續提高")}，\n戰鬥愈久愈危險。";
                break;

            case Kind.Vulnerable:
                AddStatus(lit, CombatActor.VulnerableDebuffId);
                text = $"{Key("易傷")}：下一次受到的傷害\n變為 2 倍。";
                break;

            case Kind.Weak:
                AddStatus(lit, CombatActor.WeakDebuffId);
                text = $"{Key("虛弱")}：每層使造成的傷害\n減少 20%。";
                break;

            case Kind.Poison:
                AddStatus(lit, CombatActor.PoisonDebuffId);
                text = $"{Key("毒")}：每回合結束時失去生命，\n無視護盾，之後少 1 層。";
                break;

            case Kind.Paralysis:
                AddStatus(lit, CombatActor.ParalysisDebuffId);
                text = $"{Key("麻痺")}：累積滿 2 層，\n敵人即暈眩。";
                break;
        }

        return lit.Count > 0;
    }

    private static void AddEnemies(List<Target> lit, System.Func<EnemyHudView, bool> match)
    {
        foreach (EnemyHudView view in EnemyHudView.Active)
        {
            if (CombatTargetQuery.IsAlive(view.Actor) && match(view))
                lit.Add(Target.Body(view.Actor.transform).Look());
        }
    }

    // 只亮出現這種意圖的那幾隻的意圖圖示
    private static void AddIntents(List<Target> lit, EnemyActionType type)
    {
        foreach (EnemyHudView view in EnemyHudView.Active)
        {
            if (!CombatTargetQuery.IsAlive(view.Actor) || view.IntentRect == null || !view.IntentRect.gameObject.activeInHierarchy)
                continue;

            EnemyCombatAI ai = view.GetComponentInParent<EnemyCombatAI>();
            if (ai != null && ai.CurrentActionType == type)
                lit.Add(Target.Box(view.IntentRect).Look());
        }
    }

    // 敵人身上的亮血條那一塊；玩家身上的亮血量環
    private static void AddStatus(List<Target> lit, string debuffId)
    {
        foreach (EnemyHudView view in EnemyHudView.Active)
        {
            if (CombatTargetQuery.IsAlive(view.Actor) && view.Actor.GetDebuffStacks(debuffId) > 0)
                lit.Add(Target.Box(view.Bounds != null ? view.Bounds : view.HpRect).Look());
        }

        PlayerHealthRing ring = PlayerHealthRing.Instance;
        GestureCombatActionHandler handler = Object.FindAnyObjectByType<GestureCombatActionHandler>();
        if (ring != null && handler != null && handler.self.GetDebuffStacks(debuffId) > 0)
            lit.Add(Target.Box((RectTransform)ring.transform).Look());
    }
}
