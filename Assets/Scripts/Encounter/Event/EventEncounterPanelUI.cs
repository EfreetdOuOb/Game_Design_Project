using UnityEngine;
using UnityEngine.UI;

public class EventEncounterPanelUI : MonoBehaviour
{
    [SerializeField] private NodeContentManager _nodeContentManager;

    [Header("事件內容顯示")]
    [SerializeField] private UiDropCapText _eventText;
    [Tooltip("事件圖自帶白框；這裡只取框裡的畫，範圍在元件的 UV Rect")]
    [SerializeField] private RawImage _eventIcon;

    // NodeContentManager 隨機抽出事件後呼叫，把對應的文本/圖示換上去
    public void Display(EventDefinition eventDefinition)
    {
        if (eventDefinition == null)
            return;

        if (_eventText != null)
            _eventText.SetText(eventDefinition.eventText);

        if (_eventIcon != null)
        {
            _eventIcon.texture = eventDefinition.icon != null ? eventDefinition.icon.texture : null;
            _eventIcon.enabled = eventDefinition.icon != null;
        }
    }

    public void OnClickNextStep()
    {
        _nodeContentManager?.CloseEventPanel();
    }

    public void OnClickViewMap()
    {
        _nodeContentManager?.OnClickViewMap();
    }
}
