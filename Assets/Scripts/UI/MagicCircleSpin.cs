using UnityEngine;

/// <summary>戰鬥法陣的某一圈慢慢轉。點位不是它的子物件，所以不會跟著動。</summary>
public class MagicCircleSpin : MonoBehaviour
{
    [Tooltip("每秒幾度，正的是逆時針、負的是順時針")]
    [SerializeField] private float _degreesPerSecond = -1.2f;

    private void Update()
    {
        transform.Rotate(0f, 0f, _degreesPerSecond * Time.unscaledDeltaTime);
    }
}
