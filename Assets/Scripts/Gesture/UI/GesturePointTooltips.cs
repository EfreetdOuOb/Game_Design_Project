using UnityEngine;

/// <summary>
/// 法陣上每個點位的懸浮說明：
///   角落（點 1～4，還沒變成技能槽的）→ 目前是攻擊點還是防禦點（和 <see cref="GesturePointValueLabels"/> 一樣看現在放的是哪張圖）
///   技能槽（點 5～8 和變成技能的角落）→ 目前抽到的技能的詳細說明（自動由技能資產產生）
///   點 9    → 轉換點
/// 如果這個點上有炸彈，會在最後補上炸彈的倒數與傷害。
/// 掛在點位物件本身（不另外加圖形），手勢偵測才不會被影響；畫手勢（按住滑鼠）時說明也會顯示，停在點位上 0.35 秒就能看。
/// 由 <see cref="ModeSwitchImageController"/> 自動掛上。
/// </summary>
public class GesturePointTooltips : MonoBehaviour
{
    private ModeSwitchImageController controller;
    private CombatActor player;
    private LightPoint lightPoint;
    private ExposeRing exposeRing;

    private void Awake()
    {
        controller = GetComponent<ModeSwitchImageController>();
    }

    private void Start()
    {
        GestureCombatActionHandler handler = Object.FindAnyObjectByType<GestureCombatActionHandler>();
        if (handler != null)
        {
            player = handler.self;
            lightPoint = handler.Light;
            exposeRing = handler.Ring;
        }

        GesturePointRegistry registry = GesturePointRegistry.Instance;
        if (registry == null)
            return;

        var rules = registry.GetAllRules();
        for (int i = 0; i < rules.Count; i++)
        {
            GesturePointRegistry.PointRule rule = rules[i];
            if (rule == null || rule.point == null)
                continue;

            int pointId = rule.pointId;
            // 畫手勢時（按住滑鼠）也要能看：例如起手轉換、技能剛重抽，想停在技能點上看說明
            TooltipTrigger.Attach(rule.point.gameObject, () => Build(pointId), showWhilePressed: true);
        }
    }

    private TooltipContent Build(int pointId)
    {
        TooltipContent content = BuildBase(pointId);
        if (content == null)
            return null;

        System.Collections.Generic.List<string> sealLines = CombatTooltips.SealLines(pointId);
        if (sealLines.Count > 0)
            content.Gap().Lines(sealLines);

        if (lightPoint != null && lightPoint.PointId == pointId)
            {
            int slot = GesturePointRegistry.Instance != null ? GesturePointRegistry.Instance.SlotOfPoint(pointId) : -1;
            content.Gap().Line(CombatTooltips.LightPointLine(lightPoint.Ordinal, slot >= 0 ? FindShownSkill(slot) : null));
        }

        if (exposeRing != null && exposeRing.PointId == pointId)
            content.Gap().Line(CombatTooltips.ExposeRingLine);

        if (lightPoint != null && BoardInterference.LightMoves
            && (lightPoint.PointId == pointId || lightPoint.MovedPointId == pointId))
            content.Gap().Line(CombatTooltips.LightMoveLine);

        System.Collections.Generic.List<string> bombLines = CombatTooltips.BombLines(pointId, player);
        if (bombLines.Count > 0)
            content.Gap().Lines(bombLines);

        return content;
    }

    private TooltipContent BuildBase(int pointId)
    {
        if (pointId == 9)
            return CombatTooltips.ForTransformPoint();

        GesturePointRegistry registry = GesturePointRegistry.Instance;
        int slot = registry != null ? registry.SlotOfPoint(pointId) : -1;
        if (slot >= 0)
        {
            SkillDefinition skill = FindShownSkill(slot);
            return skill != null ? CombatTooltips.ForSkill(skill, player) : null;
        }

        if (pointId >= 1 && pointId <= 4)
        {
            UnityEngine.UI.Image image = controller != null && controller.attackDefenseImages != null
                ? controller.attackDefenseImages[pointId - 1]
                : null;

            bool isDefense = image != null && image.sprite != null && image.sprite == controller.defenseSprite;
            return isDefense ? CombatTooltips.ForDefensePoint(player) : CombatTooltips.ForAttackPoint(player);
        }

        return null;
    }

    private SkillDefinition FindShownSkill(int slotIndex)
    {
        if (controller == null || controller.gestureRouter == null)
            return null;

        var shown = controller.gestureRouter.ShownSkills;
        if (shown == null || slotIndex < 0 || slotIndex >= shown.Count)
            return null;

        return CombatCatalog.FindSkill(shown[slotIndex]);
    }
}
