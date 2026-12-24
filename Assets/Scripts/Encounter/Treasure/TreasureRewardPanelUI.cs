using UnityEngine;
using UnityEngine.UI;

public class TreasureRewardPanelUI : MonoBehaviour
{
    [SerializeField] private NodeContentManager _nodeContentManager;
    [SerializeField] private Text _rewardText;

    /// <summary>金幣獎勵：大數字＋小字「金幣」</summary>
    public void ShowGold(int gold)
    {
        if (_rewardText != null)
        {
            _rewardText.resizeTextForBestFit = false;
            _rewardText.text = $"<size=84><color=#F7E6CC>{gold}</color></size>  <size=52><color=#D6A360>金幣</color></size>";
        }

        gameObject.SetActive(true);
    }

    /// <summary>其他獎勵文字（例如遺物名稱）：太長會換行、縮小，不超出框</summary>
    public void ShowReward(string rewardText)
    {
        if (_rewardText != null)
        {
            _rewardText.resizeTextForBestFit = true;
            _rewardText.text = rewardText;
        }

        gameObject.SetActive(true);
    }

    public void OnClickNextStep()
    {
        if (_nodeContentManager != null)
        {
            _nodeContentManager.CloseTreasureReward();
        }
    }

    public void OnClickViewMap()
    {
        _nodeContentManager?.OnClickViewMap();
    }
}