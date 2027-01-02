using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 休息區：場景裡有一個營火（休息、回血）和一個帳棚（冥想、升級技能），玩家用滑鼠點選其中一個，另一個就不能再選。
/// 這個面板本身只剩標題、結果文字、離開和地圖按鈕；兩個選項是 3D 物件（<see cref="RestSpotSelectable"/>）。
/// 面板開著時才顯示 3D 物件，關掉（含偷看地圖）就一起收起來。
/// </summary>
public class RestNodePanelUI : MonoBehaviour
{
    [SerializeField] private NodeContentManager _nodeContentManager;

    [Header("3D 互動")]
    [Tooltip("休息區的 3D 場景物件根節點（帳棚、營火、火光…）。面板開著才顯示。")]
    [SerializeField] private GameObject _sceneRoot;
    [SerializeField] private RestSpotSelectable _campfireSpot;
    [SerializeField] private RestSpotSelectable _tentSpot;
    [Tooltip("標籤用的字型，留空就用標題文字的字型")]
    [SerializeField] private Font _labelFont;

    [Header("舊的 2D 按鈕（改成 3D 物件後不再使用，會自動隱藏）")]
    [SerializeField] private Button _restButton;
    [SerializeField] private Button _meditateButton;

    [Header("冥想（技能升級）")]
    [SerializeField] private SkillUpgradePanelUI _skillUpgradePanel;

    [Header("文字顯示")]
    [SerializeField] private Text _resultText;

    [Tooltip("「離開」按鈕；確定按鈕照它複製")]
    [SerializeField] private Button _leaveButton;

    private bool labelsBuilt;
    private UiConfirmPair confirm;
    private RestSpotSelectable selectedSpot;

    /// <summary>按下確定、真的用掉這次選擇時（教學用）</summary>
    public event System.Action Confirmed;
    public RectTransform ConfirmRect => confirm?.Rect;

    // 教學高亮和判斷玩家選了沒
    public RestSpotSelectable CampfireSpot => _campfireSpot;
    public RestSpotSelectable TentSpot => _tentSpot;
    public List<RectTransform> LabelRects { get; } = new List<RectTransform>();

    private void OnEnable()
    {
        if (_sceneRoot != null)
            _sceneRoot.SetActive(true);

        // 偷看地圖回來：選取的外框補回去
        if (selectedSpot != null)
            selectedSpot.SetSelected(true);
    }

    private void OnDisable()
    {
        if (_sceneRoot != null)
            _sceneRoot.SetActive(false);
    }

    private void OnDestroy()
    {
        if (_campfireSpot != null)
            _campfireSpot.Clicked -= HandleSpotClicked;

        if (_tentSpot != null)
            _tentSpot.Clicked -= HandleSpotClicked;
    }

    public void Show()
    {
        gameObject.SetActive(true);

        // 舊的 2D 按鈕已經被 3D 物件取代
        if (_restButton != null)
            _restButton.gameObject.SetActive(false);

        if (_meditateButton != null)
            _meditateButton.gameObject.SetActive(false);

        if (_skillUpgradePanel != null)
            _skillUpgradePanel.Close();

        if (_resultText != null)
            _resultText.text = string.Empty;

        SetupSpots();

        confirm ??= new UiConfirmPair(_leaveButton, Confirm);
        Select(null);
    }

    private void SetupSpots()
    {
        if (_campfireSpot == null || _tentSpot == null)
            return;

        int healPercent = _nodeContentManager != null ? Mathf.RoundToInt(_nodeContentManager.RestHealPercent * 100f) : 50;
        _campfireSpot.SetTexts("營火｜休息", $"回復 {healPercent}% 最大生命");
        _tentSpot.SetTexts("帳棚｜冥想", "升級一個技能");
        _campfireSpot.SetState(RestSpotState.Available);
        _tentSpot.SetState(RestSpotState.Available);

        if (labelsBuilt)
            return;

        labelsBuilt = true;
        _campfireSpot.Clicked += HandleSpotClicked;
        _tentSpot.Clicked += HandleSpotClicked;

        Font font = _labelFont;
        if (font == null)
        {
            Text title = GetComponentInChildren<Text>(true);
            font = title != null ? title.font : null;
        }

        RectTransform root = (RectTransform)transform;
        LabelRects.Add(RestSpotLabelUI.Create(root, _campfireSpot, font).TitleRect);
        LabelRects.Add(RestSpotLabelUI.Create(root, _tentSpot, font).TitleRect);
    }

    private void HandleSpotClicked(RestSpotSelectable spot)
    {
        Select(spot);
    }

    // 第一下只選取，可以改選；按確定才生效
    private void Select(RestSpotSelectable spot)
    {
        selectedSpot = spot;
        _campfireSpot?.SetSelected(spot == _campfireSpot);
        _tentSpot?.SetSelected(spot == _tentSpot);

        bool available = _campfireSpot != null && _campfireSpot.State == RestSpotState.Available;
        confirm.Set(available, spot != null);
    }

    private void Confirm()
    {
        RestSpotSelectable spot = selectedSpot;
        if (spot == null)
            return;

        if (spot == _campfireSpot)
            OnClickRest();
        else
            OnClickMeditate();
        Confirmed?.Invoke();
    }

    public void OnClickRest()
    {
        if (_nodeContentManager == null)
            return;

        int healed = _nodeContentManager.RestHealPlayer();

        if (_resultText != null)
            _resultText.text = $"你在營火旁休息，回復了 {healed} 點生命";

        // 二選一：休息了就不能再冥想
        _campfireSpot?.SetState(RestSpotState.Done);
        _tentSpot?.SetState(RestSpotState.Locked);
        selectedSpot = null;
        confirm?.Set(false, false);

        if (_restButton != null)
            _restButton.interactable = false;

        if (_meditateButton != null)
            _meditateButton.interactable = false;
    }

    public void OnClickMeditate()
    {
        if (_skillUpgradePanel != null)
        {
            _skillUpgradePanel.Open(this);
        }
        else if (_resultText != null)
        {
            _resultText.text = "冥想面板未設定";
        }
    }

    // 由 SkillUpgradePanelUI 在玩家實際升級一個技能後回呼：這次休息的冥想機會用掉了
    public void NotifyMeditateUsed()
    {
        // 二選一：冥想了就不能再休息
        _tentSpot?.SetState(RestSpotState.Done);
        _campfireSpot?.SetState(RestSpotState.Locked);
        selectedSpot = null;
        confirm?.Set(false, false);

        if (_meditateButton != null)
            _meditateButton.interactable = false;

        if (_restButton != null)
            _restButton.interactable = false;

        if (_resultText != null)
            _resultText.text = "你在帳棚裡冥想，領悟了新的技巧";
    }

    public void OnClickNextStep()
    {
        _nodeContentManager?.CloseRestPanel();
    }

    public void OnClickViewMap()
    {
        _nodeContentManager?.OnClickViewMap();
    }
}
