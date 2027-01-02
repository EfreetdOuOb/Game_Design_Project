using System;
using System.Collections.Generic;

public enum PointFunction
{
    None = 0,
    Attack = 1,
    Skill = 2,
    Transform = 3,
    Defense = 4
}

[Serializable]
public class GesturePointSnapshot
{
    public int pointId;
    public PointFunction baseFunction = PointFunction.None;
    public PointFunction finalFunction = PointFunction.None;
    public bool lockedBeforeTransform;
    public string resolvedSkillId = string.Empty;

    // ---- 流派動作（畫線時決定好，預覽和實際結算讀同一份） ----

    /// <summary>破綻：從缺口那一側連進破綻圈</summary>
    public bool ringHit;
    /// <summary>連擊：走到這點的那一段跟之前的線交叉</summary>
    public bool crossing;
    /// <summary>蝕毒：走到這點的那一段是上回合走過的</summary>
    public bool replay;
    /// <summary>轉換：第二次過中心</summary>
    public bool secondCenter;
    /// <summary>鐵壁：連回起點</summary>
    public bool closing;
    /// <summary>這個點另外多加幾倍（破綻、轉換；跟光點用加的）</summary>
    public float extraBonus;
}

[Serializable]
public class GestureResult
{
    public PointFunction resolvedFunction = PointFunction.None;
    public List<int> pointIds = new List<int>();
    public bool hasTransform;
    public int transformPointIndex = -1;
    public List<GesturePointSnapshot> pointSnapshots = new List<GesturePointSnapshot>();
    /// <summary>破韌開放中：照順位連到光點時韌性再 -1</summary>
    public bool breakOpen;
    /// <summary>破韌：另外多算的光點順位（0 = 沒選）</summary>
    public int extraOrdinal;
    /// <summary>能連的點全部連到了（充能、反制封點和牆）</summary>
    public bool fullBoard;
}

public interface IGestureActionHandler
{
    void OnGestureResolved(GestureResult result);
}

public interface IGestureRuntimeActionHandler
{
    void OnTransformActivated(GestureResult previewResult);
}

public interface ISkillSlotProvider
{
    bool TryGetSkillIdForPoint(int pointId, out string skillId);
}
