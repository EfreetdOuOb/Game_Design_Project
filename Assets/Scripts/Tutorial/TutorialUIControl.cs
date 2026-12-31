using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 彈出式教學頁，只剩炸彈這一頁：第一次遇到炸彈時跳一次，看過就存起來，之後開新局也不再跳。
/// </summary>
public class TutorialUIControl : MonoBehaviour
{
    private const string BombSeenKey = "TutorialPopup.Bomb";

    public static TutorialUIControl Instance { get; private set; }

    [Header("彈出式教學畫面")]
    [SerializeField] private GameObject _bombPage;
    [Tooltip("可選的共用繼續按鈕；也可以在畫面的 Button OnClick 呼叫 ContinueTutorial。")]
    [SerializeField] private Button _continueButton;

    [Header("顯示設定")]
    [Tooltip("彈出教學的最外層容器。每次顯示畫面時會把它移到 Canvas 最上層，避免被其他面板蓋住；留空則使用繼續按鈕的父物件。")]
    [SerializeField] private Transform _popupRoot;
    [Tooltip("畫面出現後，這段時間內忽略「繼續」點擊，避免玩家剛好連點而不小心跳過教學。")]
    [SerializeField, Min(0f)] private float _continueInputDelay = 0.35f;
    [Tooltip("教學頁從畫面下方彈入所需的時間。")]
    [SerializeField, Min(0.01f)] private float _pageEnterDuration = 0.55f;
    [Tooltip("教學頁關閉時向下落出所需的時間。")]
    [SerializeField, Min(0.01f)] private float _pageExitDuration = 0.3f;

    private GameObject _currentPage;
    private BattleBombManager _subscribedBombManager;
    private bool _pending;
    private float _pageShownTime;
    private bool _holdUntilPlayerTurn;
    private Tween _pageTransition;
    private RectTransform _currentMotionRoot;
    private Vector2 _currentMotionHomePosition;
    private bool _isTransitioning;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetInstance()
    {
        Instance = null;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }

        Instance = this;
        HidePage();
        SetContinueButtonVisible(false);

        if (_continueButton != null)
            _continueButton.onClick.AddListener(ContinueTutorial);
    }

    private void OnEnable()
    {
        TrySubscribeToBombManager();
    }

    private void Start()
    {
        TrySubscribeToBombManager();
    }

    private void OnDisable()
    {
        UnsubscribeFromBombManager();
    }

    private void OnDestroy()
    {
        UnsubscribeFromBombManager();
        StopPageTransition();

        if (_continueButton != null)
            _continueButton.onClick.RemoveListener(ContinueTutorial);

        if (Instance == this)
            Instance = null;
    }

    public void NotifyPlayerTurnStarted()
    {
        // 炸彈是敵人回合放的，延到玩家回合才彈
        if (_pending)
            ShowBombPage();
    }

    public void ResetForNewRun()
    {
        StopPageTransition();
        _pending = false;
        _currentPage = null;
        _currentMotionRoot = null;
        SetContinueButtonVisible(false);
        HidePage();
    }

    public void ContinueTutorial()
    {
        // 剛彈出的前一小段時間忽略點擊，避免玩家原本在點的那下（或連點）直接把教學跳掉
        if (_isTransitioning
            || (_currentPage != null && Time.unscaledTime - _pageShownTime < _continueInputDelay))
            return;

        SetContinueButtonVisible(false);

        if (_currentPage != null)
        {
            if (_currentMotionRoot != null)
            {
                _isTransitioning = true;
                _pageTransition = _currentMotionRoot
                    .DOAnchorPos(_currentMotionHomePosition - Vector2.up * GetPopupHeight(), _pageExitDuration)
                    .SetEase(Ease.InCubic)
                    .SetUpdate(true)
                    .SetLink(_currentPage)
                    .OnComplete(FinishClosingCurrentPage);
                return;
            }

            _currentPage.SetActive(false);
            _currentPage = null;
        }
    }

    private void FinishClosingCurrentPage()
    {
        _pageTransition = null;
        _isTransitioning = false;

        if (_currentPage != null)
        {
            _currentPage.SetActive(false);
            _currentPage = null;
        }

        RestoreCurrentMotionPosition();
        _currentMotionRoot = null;
    }

    private void StopPageTransition()
    {
        if (_pageTransition != null)
        {
            _pageTransition.Kill();
            _pageTransition = null;
        }

        _isTransitioning = false;
        RestoreCurrentMotionPosition();
    }

    private void RestoreCurrentMotionPosition()
    {
        if (_currentMotionRoot != null)
            _currentMotionRoot.anchoredPosition = _currentMotionHomePosition;
    }

    private float GetPopupHeight()
    {
        RectTransform popupRect = _popupRoot as RectTransform;
        return popupRect != null && popupRect.rect.height > 0f
            ? popupRect.rect.height
            : Screen.height;
    }

    private void TriggerBomb()
    {
        // 高亮教學進行中不跳圖片頁
        if (TutorialDirector.IsRunning || _currentPage != null || PlayerPrefs.GetInt(BombSeenKey, 0) == 1)
            return;

        // 炸彈是敵人在「敵人回合中」放下的。若這時馬上彈出教學，會蓋住敵人的行動與炸彈出現的動畫，
        // 所以等回到玩家回合再彈，玩家才看得到炸彈出現在法陣上。
        if (TurnManager.Instance != null && TurnManager.Instance.CurrentPhase != TurnPhase.PlayerTurn)
        {
            _pending = true;
            return;
        }

        ShowBombPage();
    }

    private void ShowBombPage()
    {
        _pending = false;
        if (_bombPage == null)
            return;

        // 真的彈出來才記成看過
        PlayerPrefs.SetInt(BombSeenKey, 1);
        PlayerPrefs.Save();

        BringPopupToFront();

        _currentPage = _bombPage;
        TutorialPageContent content = _currentPage.GetComponent<TutorialPageContent>();
        _currentMotionRoot = content != null ? content.MotionRoot : null;
        if (_currentMotionRoot != null)
        {
            _currentMotionHomePosition = _currentMotionRoot.anchoredPosition;
            _currentMotionRoot.anchoredPosition = _currentMotionHomePosition - Vector2.up * GetPopupHeight();
            _isTransitioning = true;
        }

        _currentPage.SetActive(true);

        if (content != null)
            content.SetProgress(1, 1);

        SetContinueButtonVisible(true);
        _pageShownTime = Time.unscaledTime;

        if (_currentMotionRoot != null)
        {
            _pageTransition = _currentMotionRoot
                .DOAnchorPos(_currentMotionHomePosition, _pageEnterDuration)
                .SetEase(Ease.OutBack)
                .SetUpdate(true)
                .SetLink(_currentPage)
                .OnComplete(() =>
                {
                    _pageTransition = null;
                    _isTransitioning = false;
                });
        }
    }

    // 其他面板（事件、休息、勝利…）在 Canvas 裡排在教學容器後面，會蓋住教學；每次顯示前先拉到最上層
    private void BringPopupToFront()
    {
        Transform root = _popupRoot != null
            ? _popupRoot
            : (_continueButton != null ? _continueButton.transform.parent : null);

        if (root != null)
            root.SetAsLastSibling();

        // 「點擊任意處繼續」的全螢幕按鈕要在各頁面之上，才接得到點擊
        if (_continueButton != null)
            _continueButton.transform.SetAsLastSibling();
    }

    private void SetContinueButtonVisible(bool visible)
    {
        if (_continueButton != null)
            _continueButton.gameObject.SetActive(visible);
    }

    private void HidePage()
    {
        if (_bombPage != null)
            _bombPage.SetActive(false);
    }

    private void TrySubscribeToBombManager()
    {
        if (_subscribedBombManager != null || BattleBombManager.Instance == null)
            return;

        _subscribedBombManager = BattleBombManager.Instance;
        _subscribedBombManager.OnBombRegistered += HandleBombRegistered;

        if (_subscribedBombManager.ActiveBombCount > 0)
            TriggerBomb();
    }

    private void UnsubscribeFromBombManager()
    {
        if (_subscribedBombManager == null)
            return;

        _subscribedBombManager.OnBombRegistered -= HandleBombRegistered;
        _subscribedBombManager = null;
    }

    private void HandleBombRegistered(int pointId, int remainingTurns)
    {
        TriggerBomb();
    }
}
