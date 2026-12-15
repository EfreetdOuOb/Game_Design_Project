using UnityEngine;

/// <summary>背景法陣裝飾：出現時快速轉開並放大到定位，之後慢慢自轉。暫停遊戲時也會轉。</summary>
public class SlowSpin : MonoBehaviour
{
    [SerializeField] private float _degreesPerSecond = 4f;

    [Header("出現時")]
    [SerializeField] private float _openDegreesPerSecond = 420f;
    [SerializeField, Min(0.01f)] private float _openDuration = 0.8f;
    [SerializeField, Range(0f, 1f)] private float _openScale = 0.6f;

    private Vector3 homeScale;
    private float openTime;

    private void Awake()
    {
        homeScale = transform.localScale;
    }

    private void OnEnable()
    {
        openTime = 0f;
        transform.localScale = homeScale * _openScale;
    }

    private void Update()
    {
        openTime += Time.unscaledDeltaTime;
        float left = 1f - Mathf.Clamp01(openTime / _openDuration);
        float remaining = left * left * left;

        transform.localScale = homeScale * Mathf.Lerp(1f, _openScale, remaining);
        transform.Rotate(0f, 0f, Mathf.Lerp(_degreesPerSecond, _openDegreesPerSecond, remaining) * Time.unscaledDeltaTime);
    }
}
