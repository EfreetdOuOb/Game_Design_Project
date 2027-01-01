using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>標題畫面的「開始遊戲」：每次都先問需不需要教學。</summary>
public class TitleTutorialPrompt : MonoBehaviour
{
    [SerializeField] private string _gameScene = "SampleScene";

    public void Open()
    {
        ChoiceDialogUI.Show("是否先觀看教學？", "開始教學", () => Load(true), "直接開始", () => Load(false));
    }

    private void Load(bool tutorial)
    {
        TutorialDirector.PendingStart = tutorial;
        SceneManager.LoadScene(_gameScene);
    }
}
