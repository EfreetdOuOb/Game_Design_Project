using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class EnemyHealthBarUI : MonoBehaviour
{

    public CombatActor enemyActor;
    public Slider hpSlider;
    public Text hpText;

    // Slider 和 Text 只用來找畫布、位置；實際畫面由 EnemyHudView 畫
    public Slider poiseSlider;
    public Text poiseText;

    public GameObject attackIntent;
    public GameObject protectIntent;

    [Header("Debuff display")]
    public Transform debuffContainer;
    public GameObject debuffSlotPrefab;

    public int maxDebuffSlots = 6;

    public float smoothSpeed = 8f;

    private EnemyPoise enemyPoise;
    private EnemyCombatAI enemyCombatAI;
    private int lastIntentTurn = int.MinValue;
    private EnemyActionStep lastIntentAction;
    private struct DebuffDisplay
    {
        public string id;
        public int stacks;
        public int turns;
        public string badge;
    }

    /// <summary>暈眩（麻痺／韌性歸零）在狀態欄上用的 id；想顯示圖示就建一個這個 id 的 StatusDefinition 資產。</summary>
    public const string StunDebuffId = "Stun";

    /// <summary>敵人攻擊力強化（強化招式）在狀態欄上用的 id；沒有回合限制，右下角顯示累積的攻擊增加量。</summary>
    public const string AttackUpDebuffId = "AttackUp";

    private readonly Dictionary<string, DebuffSlotView> debuffSlots = new Dictionary<string, DebuffSlotView>(StringComparer.Ordinal);
    private readonly List<DebuffDisplay> debuffDisplayBuffer = new List<DebuffDisplay>();
    private readonly HashSet<string> usedDebuffIds = new HashSet<string>(StringComparer.Ordinal);

    private string lastDebuffSignature = string.Empty;

    private void Start()
    {
        enemyPoise = GetComponent<EnemyPoise>();
        enemyCombatAI = GetComponent<EnemyCombatAI>();
        if (enemyCombatAI == null)
            enemyCombatAI = GetComponentInParent<EnemyCombatAI>();

        // 畫面上的血條、韌性、護盾、意圖由 EnemyHudView 畫；懸浮說明也在那邊掛
        Canvas infoCanvas = hpSlider != null ? hpSlider.GetComponentInParent<Canvas>() : null;
        if (enemyActor != null && infoCanvas != null && GetComponent<EnemyHudView>() == null)
        {
            gameObject.AddComponent<EnemyHudView>().Bind(this);

            // 還沒上場的敵人先不顯示這些資訊，指著牠才顯示
            if (enemyCombatAI != null && GetComponent<EnemyInfoFade>() == null)
            {
                gameObject.AddComponent<EnemyInfoFade>().Bind(enemyCombatAI, infoCanvas);
                infoCanvas.gameObject.AddComponent<FaceCamera>();
                infoCanvas.gameObject.AddComponent<WorldInfoLayer>();
            }
        }

        RefreshImmediate();
    }

    private void Update()
    {
        if (enemyActor == null)
        {
            UpdateIntentDisplay();
            return;
        }

        UpdateIntentDisplay();
        UpdateDebuffDisplay();
    }

    public void RefreshImmediate()
    {
        UpdateIntentDisplay();
        UpdateDebuffDisplay();
    }

    private void UpdateIntentDisplay()
    {
        if (TurnManager.Instance == null)
        {
            return;
        }

        int turn = TurnManager.Instance.TurnNumber;
        EnemyActionStep nextAction = enemyCombatAI != null ? enemyCombatAI.CurrentAction : null;
        if (turn == lastIntentTurn && nextAction == lastIntentAction)
        {
            return;
        }

        lastIntentTurn = turn;
        lastIntentAction = nextAction;
        if (enemyCombatAI != null)
        {
            EnemyActionStep currentAction = nextAction;

            if (attackIntent != null)
                attackIntent.SetActive(false);

            if (protectIntent != null)
                protectIntent.SetActive(false);

            if (currentAction != null && currentAction.intentIcon != null)
            {
                currentAction.intentIcon.SetActive(true);
            }
            else if (currentAction != null && !EnemyCombatAI.IsTextOnlyIntent(currentAction.actionType))
            {
                bool isDefenseAction = currentAction.actionType == EnemyActionType.Defense;
                if (attackIntent != null)
                    attackIntent.SetActive(!isDefenseAction);

                if (protectIntent != null)
                    protectIntent.SetActive(isDefenseAction);
            }

            if (enemyCombatAI.actionSequence != null)
            {
                for (int i = 0; i < enemyCombatAI.actionSequence.Count; i++)
                {
                    EnemyActionStep action = enemyCombatAI.actionSequence[i];
                    if (action != null && action.intentIcon != null && action != currentAction)
                        action.intentIcon.SetActive(false);
                }
            }
            return;
        }

        bool isAttackTurn = turn % 2 == 1;
        if (attackIntent != null)
            attackIntent.SetActive(isAttackTurn);

        if (protectIntent != null)
            protectIntent.SetActive(!isAttackTurn);
    }

    private void UpdateDebuffDisplay()
    {
        if (enemyActor == null)
        {
            return;
        }

        BuildDebuffDisplayList();
        if (debuffDisplayBuffer.Count == 0)
        {
            HideAllDebuffSlots();
            lastDebuffSignature = string.Empty;
            return;
        }

        string signature = BuildDebuffSignature();
        if (string.Equals(signature, lastDebuffSignature, StringComparison.Ordinal))
        {
            return;
        }

        lastDebuffSignature = signature;
        RefreshDebuffSlots();
    }

    // 狀態欄要顯示的東西 = CombatActor 的 debuff + 暈眩（麻痺／韌性歸零，暈眩狀態存在 EnemyPoise）
    private void BuildDebuffDisplayList()
    {
        debuffDisplayBuffer.Clear();

        var activeDebuffs = enemyActor.ActiveDebuffs;
        if (activeDebuffs != null)
        {
            for (int i = 0; i < activeDebuffs.Count; i++)
            {
                CombatActor.DebuffState state = activeDebuffs[i];
                if (state == null)
                    continue;

                debuffDisplayBuffer.Add(new DebuffDisplay
                {
                    id = state.debuffId,
                    stacks = state.stacks,
                    turns = state.remainingTurns,
                    // 累積到滿才發作的狀態（麻痺）沒有回合數，右下角改顯示累積進度
                    badge = ProgressBadge(state)
                });
            }
        }

        if (enemyPoise != null && enemyPoise.StunTurns > 0)
            debuffDisplayBuffer.Add(new DebuffDisplay { id = StunDebuffId, stacks = 1, turns = enemyPoise.StunTurns });

        if (enemyActor.AttackBuff > 0)
            debuffDisplayBuffer.Add(new DebuffDisplay { id = AttackUpDebuffId, stacks = 1, turns = 0, badge = "+" + enemyActor.AttackBuff });
    }

    private static string ProgressBadge(CombatActor.DebuffState state)
    {
        StatusDefinition status = CombatCatalog.GetStatus(state.debuffId);
        return status.persistent && status.maxStacks > 0 && state.debuffId == CombatActor.ParalysisDebuffId
            ? state.stacks + "/" + status.maxStacks
            : null;
    }

    // 每種狀態固定用同一個格子（用 id 對應），這樣其他狀態到期、格子順序變動時，不會讓留著的圖示重播進場動畫
    private void RefreshDebuffSlots()
    {
        usedDebuffIds.Clear();
        int shown = Mathf.Min(debuffDisplayBuffer.Count, maxDebuffSlots);

        for (int i = 0; i < shown; i++)
        {
            DebuffDisplay display = debuffDisplayBuffer[i];
            // 沒有設定圖示的狀態（例如暈眩、強化）不佔狀態列，只靠特效表現；之後在狀態資產放圖就會自動出現
            Sprite sprite = CombatCatalog.GetStatus(display.id).icon;
            if (sprite == null)
                continue;

            DebuffSlotView slot = GetOrCreateSlot(display.id);
            if (slot == null)
                continue;

            slot.transform.SetSiblingIndex(i);
            slot.Bind(display.id, sprite, display.stacks, display.turns, display.badge);
            usedDebuffIds.Add(display.id);
        }

        foreach (KeyValuePair<string, DebuffSlotView> pair in debuffSlots)
        {
            if (pair.Value != null && !usedDebuffIds.Contains(pair.Key))
                pair.Value.Hide();
        }
    }

    private void HideAllDebuffSlots()
    {
        foreach (DebuffSlotView slot in debuffSlots.Values)
        {
            if (slot != null)
                slot.Hide();
        }
    }

    private DebuffSlotView GetOrCreateSlot(string debuffId)
    {
        if (string.IsNullOrEmpty(debuffId))
            return null;

        if (debuffSlots.TryGetValue(debuffId, out DebuffSlotView existing) && existing != null)
            return existing;

        GameObject slotObject = debuffSlotPrefab != null ? Instantiate(debuffSlotPrefab, debuffContainer) : CreateDefaultDebuffSlot();
        slotObject.name = "Debuff_" + debuffId;
        string capturedId = debuffId;
        TooltipTrigger.Attach(slotObject, () => CombatTooltips.ForDebuff(enemyActor, capturedId));

        DebuffSlotView slot = slotObject.GetComponent<DebuffSlotView>();
        if (slot == null)
            slot = slotObject.AddComponent<DebuffSlotView>();

        slotObject.SetActive(false);
        debuffSlots[debuffId] = slot;
        return slot;
    }

    private GameObject CreateDefaultDebuffSlot()
    {
        GameObject slot = new GameObject("DebuffSlot", typeof(RectTransform), typeof(Image));
        if (debuffContainer != null)
        {
            slot.transform.SetParent(debuffContainer, false);
        }

        var rect = slot.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(28f, 28f);
        return slot;
    }

    private string BuildDebuffSignature()
    {
        var builder = new System.Text.StringBuilder();
        for (int i = 0; i < debuffDisplayBuffer.Count; i++)
        {
            DebuffDisplay display = debuffDisplayBuffer[i];
            builder.Append(display.id);
            builder.Append('|');
            builder.Append(display.stacks);
            builder.Append('|');
            builder.Append(display.turns);
            builder.Append('|');
            builder.Append(display.badge);
            builder.Append(';');
        }

        return builder.ToString();
    }
}
