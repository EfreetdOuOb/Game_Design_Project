using UnityEngine;

/// <summary>
/// 物件打開、關掉時各播一個聲音，給沒有 <see cref="PanelIntroMotion"/> 的介面用（例如地圖）。
/// 只有它自己被打開或關掉時才響；整個場景切換時跟著父物件一起關掉的不算。
/// </summary>
public class UiOpenCloseSound : MonoBehaviour
{
    [SerializeField] private SoundCue _openSound;
    [SerializeField] private SoundCue _closeSound;

    private void OnEnable()
    {
        GameAudio.Play(_openSound);
    }

    private void OnDisable()
    {
        if (transform.parent == null || transform.parent.gameObject.activeInHierarchy)
            GameAudio.Play(_closeSound);
    }
}
