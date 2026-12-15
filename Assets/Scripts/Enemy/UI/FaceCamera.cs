using UnityEngine;

/// <summary>讓 3D 世界裡的 UI（敵人頭上的血條）永遠正對鏡頭，鏡頭繞到側面時才不會歪掉。</summary>
[DefaultExecutionOrder(1000)]   // 等 Cinemachine 移動完鏡頭再轉
public class FaceCamera : MonoBehaviour
{
    private Camera view;

    private void LateUpdate()
    {
        if (view == null)
            view = Camera.main;

        if (view != null)
            transform.rotation = view.transform.rotation;
    }
}
