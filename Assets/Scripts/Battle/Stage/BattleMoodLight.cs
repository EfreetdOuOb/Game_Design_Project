using UnityEngine;

/// <summary>
/// 戰鬥中把背景壓暗，畫線時再暗一點。只改背景材質的亮度（見 DungeonToon 的 _BattleDim），
/// 不動任何燈，角色的亮度不變。
/// </summary>
public class BattleMoodLight : MonoBehaviour
{
    private static readonly int BattleDim = Shader.PropertyToID("_BattleDim");

    [SerializeField] private ui_thread _board;

    [Tooltip("背景平常壓暗多少（0＝原樣，1＝全黑）")]
    [SerializeField, Range(0f, 1f)] private float _normalDim = 0.5f;
    [Tooltip("畫線時背景壓暗多少")]
    [SerializeField, Range(0f, 1f)] private float _drawingDim = 0.7f;
    [SerializeField, Min(0.01f)] private float _fadeSeconds = 0.25f;

    private float drawing;

    private void Update()
    {
        bool isDrawing = _board != null && _board.isActiveAndEnabled && _board.SelectedPoints.Count > 0;
        drawing = Mathf.MoveTowards(drawing, isDrawing ? 1f : 0f, Time.unscaledDeltaTime / _fadeSeconds);
        Shader.SetGlobalFloat(BattleDim, Mathf.Lerp(_normalDim, _drawingDim, drawing));
    }

    private void OnDisable()
    {
        drawing = 0f;
        Shader.SetGlobalFloat(BattleDim, 0f);
    }
}
