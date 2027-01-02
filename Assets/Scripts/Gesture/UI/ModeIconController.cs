using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

/// <summary>
/// 模式切换 UI 控制器
/// 管理攻击/防御/技能的 UI 显示和状态切换
/// </summary>
public class ModeSwitchImageController : MonoBehaviour
{
    #region ========== 序列化字段 ==========
    
    [Header("▶ 图片组件引用")]
    public Image[] attackDefenseImages = new Image[4];  // 点1-4的Image（攻击/防御切换）
    public Image[] skillImages = new Image[4];           // 点5-8的Image（技能显示）
    
    [Header("▶ 攻击/防御 精灵")]
    public Sprite attackSprite;   // 攻击模式时的图标
    public Sprite defenseSprite;  // 防御模式时的图标
    
    [Header("▶ 必要组件")]
    public ui_thread uiThread;  // UI绘制线程控制器
    public GestureActionRouter gestureRouter;  // 手势路由器（获取技能）
    
    #endregion

    #region ========== 常量定义 ==========
    
    private const int ATTACK_POINT_START = 1;   // 攻击点开始（1）
    private const int ATTACK_POINT_END = 4;     // 攻击点结束（4）
    private const int SKILL_POINT_START = 5;    // 技能点开始（5）
    private const int SKILL_POINT_END = 8;      // 技能点结束（8）
    private const int MODE_SWITCH_POINT = 9;    // 模式转换点（9）
    
    #endregion

    #region ========== 私有字段 ==========
    
    private HashSet<int> usedAttackPoints = new HashSet<int>();  // 已使用过的攻击点位（需要固定）
    private List<int> previousPointIds = new List<int>();  // 上一帧的点位列表（用于历史追踪）
    private bool isDefenseMode = false;  // 当前是否为防御模式
    private readonly Dictionary<Image, Text> skillNameLabels = new Dictionary<Image, Text>();  // 沒有圖示的技能，用文字顯示名稱
    private readonly Dictionary<Image, Image> emptyShades = new Dictionary<Image, Image>();    // 沒有技能的格子蓋一層暗色
    private Vector2[] cornerSizes;   // 角落原本的大小；變成技能槽時縮成跟技能點一樣
    
    #endregion

    #region ========== 生命周期 ==========
    
    private void Start()
    {
        初始化检查();
        cornerSizes = new Vector2[attackDefenseImages.Length];
        for (int i = 0; i < cornerSizes.Length; i++)
            cornerSizes[i] = attackDefenseImages[i] != null ? attackDefenseImages[i].rectTransform.sizeDelta : Vector2.zero;

        初始化UI();
        订阅事件();
        if (GesturePointRegistry.Instance != null)
            GesturePointRegistry.Instance.OnSkillSlotsChanged += 套用角落外观;

        // 每個攻擊／防禦點旁標出實際數值（預設版本，沒有就自動掛上）
        if (GetComponent<GesturePointValueLabels>() == null)
            gameObject.AddComponent<GesturePointValueLabels>();

        // 游標移到點位上的說明（攻擊／防禦點、技能詳細、轉換點、炸彈）
        if (GetComponent<GesturePointTooltips>() == null)
            gameObject.AddComponent<GesturePointTooltips>();
    }

    private void OnDestroy()
    {
        取消订阅事件();
        if (GesturePointRegistry.Instance != null)
            GesturePointRegistry.Instance.OnSkillSlotsChanged -= 套用角落外观;
    }

    private void Update()
    {
        更新模式状态();
        更新技能显示();
    }
    
    #endregion

    #region ========== 初始化 ==========
    
    /// <summary>
    /// 检查必要的组件是否已指派
    /// </summary>
    private void 初始化检查()
    {
        if (attackDefenseImages == null || attackDefenseImages.Length != 4)
        {
            //Debug.LogError("[模式切换控制器] attackDefenseImages 未正确指派！");
            enabled = false;
            return;
        }

        if (uiThread == null)
        {
            //Debug.LogError("[模式切换控制器] uiThread 未指派！");
            enabled = false;
            return;
        }

        if (attackSprite == null || defenseSprite == null)
        {
            //Debug.LogError("[模式切换控制器] 攻击/防御精灵未指派！");
            enabled = false;
            return;
        }

        if (gestureRouter == null)
        {
            Debug.LogWarning("[模式切换控制器] gestureRouter 未指派！技能显示功能将不可用");
        }
    }

    /// <summary>
    /// 初始化 UI 显示
    /// </summary>
    private void 初始化UI()
    {
        isDefenseMode = false;
        usedAttackPoints.Clear();
        previousPointIds.Clear();
        刷新所有Image();
    }

    /// <summary>
    /// 订阅游戏事件
    /// </summary>
    private void 订阅事件()
    {
        if (TurnManager.Instance != null)
        {
            TurnManager.Instance.OnPlayerTurnStart += 重置回合状态;
        }
    }

    /// <summary>
    /// 取消订阅游戏事件
    /// </summary>
    private void 取消订阅事件()
    {
        if (TurnManager.Instance != null)
        {
            TurnManager.Instance.OnPlayerTurnStart -= 重置回合状态;
        }
    }
    
    #endregion

    #region ========== 主逻辑更新 ==========
    
    /// <summary>
    /// 每帧检查并更新攻击/防御模式
    /// </summary>
    private void 更新模式状态()
    {
        if (uiThread == null) return;

        List<int> 当前点位列表 = uiThread.GetSelectedPointIds();
        
        // 追踪所有曾经出现过的点位（包括已离开的）
        追踪所有经过的点位(当前点位列表);
        
        bool 应该防御模式 = 检查是否应该防御(当前点位列表);

        // 模式发生变化时更新UI
        if (应该防御模式 != isDefenseMode)
        {
            isDefenseMode = 应该防御模式;
            刷新未锁定Image();
            
            string 模式文本 = isDefenseMode ? "防御" : "攻击";
            //Debug.Log($"[模式切换] 切换为：{模式文本}");
        }
    }

    /// <summary>
    /// 实时更新技能显示
    /// 每个技能槽（点5-8，以及变成技能的角落）显示 GestureActionRouter 抽到的技能
    /// </summary>
    private void 更新技能显示()
    {
        if (skillImages == null || skillImages.Length == 0) return;
        if (gestureRouter == null) return;

        // 从 GestureActionRouter 获取技能列表
        var 技能列表 = gestureRouter.ShownSkills;

        if (技能列表 == null || 技能列表.Count == 0) return;

        for (int i = 0; i < 技能列表.Count; i++)
        {
            Image image = 技能槽图片(i);
            if (image == null) continue;

            // 圖片與名稱都直接取自技能資產，新增技能不用在這裡登記
            SkillDefinition 技能 = CombatCatalog.FindSkill(技能列表[i]);
            image.sprite = 技能 != null ? 技能.icon : null;
            显示技能名称(image, 技能 != null && 技能.icon == null ? 技能.displayName : null);
            显示空格(image, 技能 == null);
        }
    }

    private Image 技能槽图片(int slot)
    {
        if (slot < skillImages.Length)
            return skillImages[slot];

        GesturePointRegistry registry = GesturePointRegistry.Instance;
        int point = registry != null ? registry.PointOfSlot(slot) : -1;
        return point >= ATTACK_POINT_START && point <= ATTACK_POINT_END ? attackDefenseImages[point - ATTACK_POINT_START] : null;
    }

    private static bool 是技能槽(int 点位)
    {
        return GesturePointRegistry.Instance != null && GesturePointRegistry.Instance.SlotOfPoint(点位) >= 0;
    }

    // 角落变成技能槽、或开新的一局改回攻击
    private void 套用角落外观()
    {
        for (int i = 0; i < attackDefenseImages.Length; i++)
        {
            Image image = attackDefenseImages[i];
            if (image == null) continue;

            bool skill = 是技能槽(ATTACK_POINT_START + i);
            image.rectTransform.sizeDelta = skill && skillImages[0] != null ? skillImages[0].rectTransform.sizeDelta : cornerSizes[i];
            if (skill) continue;

            // 先換回攻擊／防禦圖再決定透不透明：這格原本可能是沒有圖示、只顯示文字的技能
            刷新单个Image(image, ATTACK_POINT_START + i);
            显示技能名称(image, null);
            显示空格(image, false);
        }

        更新技能显示();
    }

    /// <summary>
    /// 技能還沒有圖示時，點位上改顯示技能名稱（空的 Image 會變成白色方塊，所以把圖隱藏、只留文字）。
    /// 圖片仍保留原本的射線偵測，手勢照樣連得到。skillName 傳 null = 有圖，正常顯示。
    /// </summary>
    private void 显示技能名称(Image image, string skillName)
    {
        bool showName = !string.IsNullOrEmpty(skillName);
        image.canvasRenderer.SetAlpha(image.sprite != null ? 1f : 0f);

        if (!skillNameLabels.TryGetValue(image, out Text label))
        {
            if (!showName)
                return;
            label = skillNameLabels[image] = 建立技能名称文字(image);
        }

        if (label.enabled != showName)
            label.enabled = showName;
        if (showName && label.text != skillName)
            label.text = skillName;
    }

    // 沒有技能的格子：變暗，手勢那邊也連不上
    private void 显示空格(Image image, bool empty)
    {
        if (!emptyShades.TryGetValue(image, out Image shade))
        {
            if (!empty)
                return;

            GameObject go = new GameObject("EmptyShade", typeof(RectTransform), typeof(Image));
            go.layer = image.gameObject.layer;
            RectTransform rect = (RectTransform)go.transform;
            rect.SetParent(image.transform.parent, false);
            rect.position = image.rectTransform.position;
            rect.sizeDelta = image.rectTransform.rect.size;
            shade = go.GetComponent<Image>();
            shade.sprite = CombatUiSprites.Disc;
            shade.color = new Color(0.04f, 0.03f, 0.08f, 0.75f);
            shade.raycastTarget = false;
            emptyShades[image] = shade;
        }

        if (shade.enabled != empty)
            shade.enabled = empty;
    }

    private static Text 建立技能名称文字(Image image)
    {
        GameObject go = new GameObject("SkillName", typeof(RectTransform), typeof(Text), typeof(Outline));
        go.layer = image.gameObject.layer;
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(image.transform, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        Text label = go.GetComponent<Text>();
        label.font = UiFonts.Regular;
        label.fontSize = Mathf.RoundToInt(((RectTransform)image.transform).rect.height * 0.32f);
        label.fontStyle = FontStyle.Bold;
        label.alignment = TextAnchor.MiddleCenter;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        label.raycastTarget = false;

        Outline outline = go.GetComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.95f);
        outline.effectDistance = new Vector2(2f, -2f);
        return label;
    }
    
    #endregion

    #region ========== 检查判断 ==========
    
    /// <summary>
    /// 检查当前是否应该处于防御模式
    /// 条件：只要接触到点9就进入防御模式（不管从哪个点开始）
    /// </summary>
    private bool 检查是否应该防御(List<int> 点位列表)
    {
        int 次数 = 点位列表.FindAll(点位 => 点位 == MODE_SWITCH_POINT).Count;
        // 轉換動作：第二次過中心換回攻擊（沒開放時第二次只會是鐵壁連回起點，圖示不變）
        return 次数 == 1 || (次数 > 1 && (StyleActions.Open & SkillArchetype.Shift) == 0);
    }

    /// <summary>
    /// 检查某个点位是否已被使用过
    /// </summary>
    private bool 点位已使用(int 点位)
    {
        return usedAttackPoints.Contains(点位);
    }
    
    #endregion

    #region ========== UI 更新 ==========
    
    /// <summary>
    /// 刷新所有攻击/防御 Image
    /// </summary>
    private void 刷新所有Image()
    {
        for (int i = 0; i < attackDefenseImages.Length; i++)
        {
            if (attackDefenseImages[i] == null) continue;

            int 点位 = ATTACK_POINT_START + i;
            if (是技能槽(点位)) continue;
            刷新单个Image(attackDefenseImages[i], 点位);
        }
    }

    /// <summary>
    /// 只刷新未被锁定的 Image
    /// （已使用过的点位图像保持不变）
    /// </summary>
    private void 刷新未锁定Image()
    {
        for (int i = 0; i < attackDefenseImages.Length; i++)
        {
            if (attackDefenseImages[i] == null) continue;

            int 点位 = ATTACK_POINT_START + i;
            
            // 跳过已使用的点位（保持锁定）
            if (点位已使用(点位) || 是技能槽(点位))
            {
                continue;
            }

            刷新单个Image(attackDefenseImages[i], 点位);
        }
    }

    /// <summary>
    /// 刷新单个 Image 的显示
    /// </summary>
    private void 刷新单个Image(Image image, int 点位)
    {
        image.sprite = isDefenseMode ? defenseSprite : attackSprite;
    }
    
    #endregion

    #region ========== 点位记录 ==========
    
    /// <summary>
    /// 追踪所有曾经经过过的攻击点
    /// 通过比较当前点位和上一帧点位，记录新出现的点位
    /// 这样即使点1已经离开，也不会被漏掉
    /// </summary>
    private void 追踪所有经过的点位(List<int> 当前点位列表)
    {
        // 如果当前点位列表为空（用户释放了所有点），则清除已使用的攻击点记录
        if (当前点位列表.Count == 0)
        {
            if (usedAttackPoints.Count > 0)
            {
                Debug.Log($"[已使用点] 用户释放所有点，清除已记录的点位: {string.Join(", ", usedAttackPoints)}");
                usedAttackPoints.Clear();
            }
        }
        else
        {
            // 退回掉的角落解除鎖定，換回目前模式的圖
            if (usedAttackPoints.RemoveWhere(点位 => !当前点位列表.Contains(点位)) > 0)
                刷新未锁定Image();

            // 记录当前帧的所有点位
            foreach (int 点位 in 当前点位列表)
            {
                if (点位 >= ATTACK_POINT_START && 点位 <= ATTACK_POINT_END)
                {
                    if (!usedAttackPoints.Contains(点位))
                    {
                        usedAttackPoints.Add(点位);
                        Debug.Log($"[已使用点] 点位 {点位} 已被记录");
                    }
                }
            }
        }
        
        // 更新历史记录（下一帧比较用）
        previousPointIds = new List<int>(当前点位列表);
    }
    
    #endregion

    #region ========== 回合管理 ==========
    
    /// <summary>
    /// 新回合开始时重置状态
    /// </summary>
    private void 重置回合状态()
    {
        usedAttackPoints.Clear();
        previousPointIds.Clear();
        isDefenseMode = false;
        刷新所有Image();
        
        //Debug.Log("[模式切换] 新回合开始，已重置所有状态");
    }
    
    #endregion
}