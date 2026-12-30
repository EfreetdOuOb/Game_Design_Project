using System;

[Serializable]
public class GestureLimitPolicy
{
    [UnityEngine.Tooltip("測試用：打開才限制點數。關閉 = 9 個點都能連，不設上限")]
    public bool limitPoints = false;
    public int maxPointsWithoutMiddle = 3;
    public int extraPointsWhenTouchMiddle = 1;

    public bool CanAddPoint(int selectedPointCount, bool touchedMiddlePoint)
    {
        return !limitPoints || selectedPointCount < MaxPoints(touchedMiddlePoint);
    }

    public bool CanPreviewFingerLine(int selectedPointCount, bool touchedMiddlePoint)
    {
        return CanAddPoint(selectedPointCount, touchedMiddlePoint);
    }

    private int MaxPoints(bool touchedMiddlePoint)
    {
        return maxPointsWithoutMiddle + (touchedMiddlePoint ? extraPointsWhenTouchMiddle : 0);
    }
}
