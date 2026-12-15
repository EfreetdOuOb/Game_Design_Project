using DG.Tweening;
using UnityEngine;

/// <summary>一個 UI 物件「擺好的樣子」。動效播完或中途被打斷，都靠它回到原位，字才不會停在歪的地方。</summary>
public readonly struct UiPose
{
    public readonly RectTransform Target;
    private readonly Vector2 position;
    private readonly float angle;

    public UiPose(RectTransform target)
    {
        Target = target;
        position = target.anchoredPosition;
        angle = target.localEulerAngles.z;
    }

    public void Restore()
    {
        Apply(Vector2.zero, 0f);
    }

    /// <param name="center">轉軸在哪裡，從物件自己的位置算起（像素）</param>
    /// <param name="offsetAngle">離擺好的樣子還差幾度</param>
    public void Apply(Vector2 center, float offsetAngle)
    {
        if (Target == null)
            return;

        Vector2 arm = Quaternion.Euler(0f, 0f, offsetAngle) * -center;
        Target.anchoredPosition = position + center + arm;
        Target.localRotation = Quaternion.Euler(0f, 0f, angle + offsetAngle);
    }
}

/// <summary>介面共用的「旋轉甩進來」動效：物件繞著一個轉軸沿弧線轉到定位，停下來時一定是正的。</summary>
public static class UiSwing
{
    /// <param name="fromAngle">從差幾度的地方開始轉</param>
    /// <returns>還沒設定 id 的 tween；呼叫的人負責 SetId，關掉畫面時 Kill 再 <see cref="UiPose.Restore"/></returns>
    public static Tween In(UiPose home, Vector2 center, float fromAngle, float duration, float delay = 0f, Ease ease = Ease.OutBack)
    {
        home.Apply(center, fromAngle);
        return DOVirtual.Float(fromAngle, 0f, duration, angle => home.Apply(center, angle))
            .SetEase(ease, 1.1f).SetDelay(delay).SetUpdate(true).SetLink(home.Target.gameObject);
    }
}
