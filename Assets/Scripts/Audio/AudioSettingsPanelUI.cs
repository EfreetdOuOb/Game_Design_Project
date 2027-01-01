using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>音量設定畫面：音樂、音效分開調，調完立刻生效並記住。按 Esc 或「關閉」收起來。</summary>
public class AudioSettingsPanelUI : MonoBehaviour
{
    [SerializeField] private Slider _musicSlider;
    [SerializeField] private Text _musicValue;
    [SerializeField] private Slider _sfxSlider;
    [SerializeField] private Text _sfxValue;
    [Tooltip("從設定裡打開、蓋在上面的教學手冊；它開著時 Esc 只關它")]
    [SerializeField] private TutorialReplayPanel _manual;

    private void OnEnable()
    {
        _musicSlider.SetValueWithoutNotify(GameAudio.MusicVolume);
        _sfxSlider.SetValueWithoutNotify(GameAudio.SfxVolume);
        _musicSlider.onValueChanged.AddListener(HandleMusicChanged);
        _sfxSlider.onValueChanged.AddListener(HandleSfxChanged);
        RefreshLabels();
    }

    private void OnDisable()
    {
        ChoiceDialogUI.CloseCurrent();
        _musicSlider.onValueChanged.RemoveListener(HandleMusicChanged);
        _sfxSlider.onValueChanged.RemoveListener(HandleSfxChanged);
    }

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            CloseTopLayer();
    }

    /// <summary>Esc：一次只關最上面那層</summary>
    public void CloseTopLayer()
    {
        if (ChoiceDialogUI.IsOpen)
            ChoiceDialogUI.CloseCurrent();
        else if (_manual != null && _manual.IsOpen)
            _manual.ClosePanel();
        else
            Close();
    }

    /// <summary>「重看教學」：放棄目前這一局，用教學模式重開</summary>
    public void AskReplayTutorial()
    {
        ChoiceDialogUI.Show("會放棄目前這一局，確定嗎？", "確定", ReplayTutorial, "取消");
    }

    private void ReplayTutorial()
    {
        // 出招動畫、敵人回合中重開會留下跑到一半的流程
        if (BattleTestSession.BlockedReason() != null)
        {
            ChoiceDialogUI.Show("目前正在出招，請於你的回合再試一次。", "確定", null);
            return;
        }

        Close();
        TutorialDirector.Begin();
    }

    public void Toggle()
    {
        gameObject.SetActive(!gameObject.activeSelf);
    }

    public void Close()
    {
        gameObject.SetActive(false);
    }

    private void HandleMusicChanged(float value)
    {
        GameAudio.MusicVolume = value;
        RefreshLabels();
    }

    private void HandleSfxChanged(float value)
    {
        GameAudio.SfxVolume = value;
        RefreshLabels();
        GameAudio.Play(GameAudio.Sounds.buttonHover);
    }

    private void RefreshLabels()
    {
        _musicValue.text = Mathf.RoundToInt(GameAudio.MusicVolume * 100f).ToString();
        _sfxValue.text = Mathf.RoundToInt(GameAudio.SfxVolume * 100f).ToString();
    }
}
