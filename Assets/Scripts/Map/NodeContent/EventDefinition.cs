using System.Collections.Generic;
using UnityEngine;

/// <summary>選項給的東西</summary>
public enum EventRewardType
{
    [InspectorName("回復生命（數量＝amount）")] Heal,
    [InspectorName("學一個技能（開技能獎勵畫面）")] LearnSkill,
    [InspectorName("擲三顆骰子（贏了得 amount 金幣）")] Dice,
    [InspectorName("選一個角落變成技能")] PickCorner
}

/// <summary>事件頁上的一顆按鈕：代價、獎勵、按完之後的那句話</summary>
[System.Serializable]
public class EventChoice
{
    [Tooltip("按鈕文字，代價和獎勵要寫在裡面")]
    public string buttonText;
    [Min(0)] public int goldCost;
    [Tooltip("要付的生命；生命不超過這個數字就不能選")]
    [Min(0)] public int hpCost;
    public EventRewardType reward;
    [Min(0)] public int amount;
    [Tooltip("只有骰子用：三顆總和達到這個數字就贏")]
    public int diceWinTotal = 11;
    [Tooltip("按完之後換上的文字；骰子是贏的時候")]
    [TextArea(2, 4)] public string resultText;
    [Tooltip("只有骰子用：輸的時候")]
    [TextArea(2, 4)] public string loseText;
}

/// <summary>
/// 單一事件的內容資料。有填選項的是「有效果的事件」，沒填的是純文字事件（給固定金幣）。
/// 新事件只要建資產就會自動登記到 <see cref="NodeContentDatabase"/>。
/// </summary>
[CreateAssetMenu(menuName = "Game/Node Content/Event", fileName = "Event_")]
public class EventDefinition : ScriptableObject
{
    [Tooltip("唯一識別碼；必經事件靠它跟地圖節點對上")]
    public string contentId;

    [Tooltip("面板上顯示的事件文本")]
    [TextArea(3, 6)]
    public string eventText;

    [Tooltip("面板上顯示的事件圖示")]
    public Sprite icon;

    [Tooltip("還沒有圖的時候，相片紙裡改寫這幾個字")]
    public string photoLabel;

    public List<EventChoice> choices = new();

    [Tooltip("必經事件：不會被隨機抽到，也沒有「離開」")]
    public bool mandatory;

    public bool HasEffect => choices != null && choices.Count > 0;
}
