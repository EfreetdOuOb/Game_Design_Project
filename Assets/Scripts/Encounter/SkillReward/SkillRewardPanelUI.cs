using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 戰鬥勝利後的全螢幕「獲得技能」畫面，直接取代原本的勝利小卡片。
/// 由 GameFlowController 呼叫 <see cref="TryOpen"/>；沒有技能可以給的時候回傳 false，改走原本的勝利畫面。
/// 選項由 <see cref="SkillRewardGenerator"/> 產生，這裡只管顯示和點擊。進場動效在同一個物件的 PanelIntroMotion。
/// </summary>
public class SkillRewardPanelUI : MonoBehaviour
{
    [Header("獎勵規則")]
    [SerializeField, Range(1, 4)] private int _offerCount = 3;
    [Tooltip("每一格有多少機率指定從玩家傾向的流派抽。太高會一直看到同一套，太低會湊不齊流派。")]
    [SerializeField, Range(0f, 1f)] private float _leaningChance = 0.25f;

    [Header("技能長條")]
    [SerializeField] private RectTransform _barContainer;
    [SerializeField] private SkillBarUI _barPrefab;
    [SerializeField] private Vector2 _firstBarSize = new Vector2(1060f, 180f);
    [Tooltip("每往下一條就長一點，排成階梯")]
    [SerializeField] private float _widthStep = 76f;
    [SerializeField] private float _spacing = 24f;
    [Tooltip("右邊斜切的寬度，也是三角形按鈕的寬度")]
    [SerializeField] private float _slant = 170f;

    [Header("文字與按鈕")]
    [SerializeField] private Text _subtitleText;
    [SerializeField] private Button _continueButton;
    [SerializeField] private Text _continueLabel;
    [Tooltip("新技能進了備用時才出現：直接打開技能書編排")]
    [SerializeField] private Button _arrangeButton;
    [Tooltip("兩顆按鈕並排時，各自離中間多遠")]
    [SerializeField] private float _pairedButtonOffset = 185f;

    private readonly List<SkillBarUI> bars = new List<SkillBarUI>();
    private readonly System.Random random = new System.Random();
    private bool chosen;
    private string chosenSkillId;

    private void Awake()
    {
        _continueButton.onClick.AddListener(Continue);
        _arrangeButton.onClick.AddListener(Arrange);
    }

    /// <param name="fixedRewards">
    /// 這一關指定的技能（可以是空的）。只剩一個還沒擁有時直接送給玩家，多個時讓玩家選一個；
    /// 沒指定或全部都有了，就照一般規則隨機。
    /// </param>
    /// <returns>有沒有打開；沒有任何技能可以給時是 false</returns>
    public bool TryOpen(IReadOnlyList<SkillDefinition> fixedRewards)
    {
        PlayerSkillPool pool = PlayerSkillPool.Instance;
        if (pool == null)
        {
            Debug.LogWarning("[技能獎勵] 找不到 PlayerSkillPool，略過技能獎勵", this);
            return false;
        }

        List<SkillDefinition> offers = SkillRewardGenerator.FilterUnowned(fixedRewards, pool);
        bool giveDirectly = offers.Count == 1;
        if (offers.Count == 0)
        {
            offers = SkillRewardGenerator.Generate(
                CombatCatalog.Skills, pool, ArchetypeLeaning.Resolve(pool), _leaningChance, _offerCount, random);
        }

        if (offers.Count == 0)
            return false;

        chosen = false;
        _subtitleText.text = "選擇一個技能";
        _continueLabel.text = "略過";
        ShowArrangeButton(false);
        gameObject.SetActive(true);
        transform.SetAsLastSibling();
        TutorialUIControl.Instance?.NotifySkillRewardDisplayed();
        BuildBars(offers);

        if (giveDirectly)
            Take(offers[0], bars[0], pickedByPlayer: false);
        return true;
    }

    public void Close()
    {
        ClearBars();
        gameObject.SetActive(false);
    }

    private void Take(SkillDefinition skill, SkillBarUI chosenBar, bool pickedByPlayer)
    {
        if (chosen || !PlayerSkillPool.Instance.TryAdd(skill, pickedByPlayer))
            return;

        chosen = true;
        for (int i = 0; i < bars.Count; i++)
        {
            if (bars[i] == chosenBar)
                bars[i].ShowChosen("獲得");
            else
                bars[i].ShowRejected(0.4f);
        }

        chosenSkillId = skill.skillId;
        PlayerSkillPool pool = PlayerSkillPool.Instance;
        bool joined = pool.IsInLineup(skill.skillId);
        _subtitleText.text = joined
            ? "獲得技能「" + skill.displayName + "」，已上場 " + pool.Lineup.Count + "／" + pool.LineupLimit
            : "獲得「" + skill.displayName + "」，已放進備用";
        _continueLabel.text = "繼續";
        ShowArrangeButton(!joined);
        _continueButton.transform.DOPunchScale(Vector3.one * 0.08f, 0.3f, 5, 0.6f).SetUpdate(true).SetLink(gameObject);
    }

    private void Continue()
    {
        Close();
        GameFlowController.Instance?.ProceedAfterVictory();
    }

    // 先照「繼續」回地圖（節點算完成），再把書蓋上去；關掉書就在地圖上
    private void Arrange()
    {
        Continue();
        SkillListPanelUI book = FindAnyObjectByType<SkillListPanelUI>(FindObjectsInactive.Include);
        book?.Open(chosenSkillId);
    }

    private void ShowArrangeButton(bool show)
    {
        _arrangeButton.gameObject.SetActive(show);
        MoveX((RectTransform)_continueButton.transform, show ? -_pairedButtonOffset : 0f);
        MoveX((RectTransform)_arrangeButton.transform, _pairedButtonOffset);
    }

    private static void MoveX(RectTransform rect, float x)
    {
        rect.anchoredPosition = new Vector2(x, rect.anchoredPosition.y);
    }

    private void BuildBars(List<SkillDefinition> offers)
    {
        ClearBars();
        for (int i = 0; i < offers.Count; i++)
        {
            SkillDefinition skill = offers[i];
            SkillBarUI bar = Instantiate(_barPrefab, _barContainer);
            RectTransform rect = (RectTransform)bar.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.sizeDelta = new Vector2(_firstBarSize.x + _widthStep * i, _firstBarSize.y);
            rect.anchoredPosition = new Vector2(0f, -(_firstBarSize.y + _spacing) * i);
            bar.Setup(SkillBarContent.FromSkill(skill), _slant, "選擇", () => Take(skill, bar, pickedByPlayer: true));
            bar.PlayEnter(0.2f + 0.1f * i);
            bars.Add(bar);
        }
    }

    private void ClearBars()
    {
        for (int i = 0; i < bars.Count; i++)
        {
            if (bars[i] != null)
                Destroy(bars[i].gameObject);
        }

        bars.Clear();
    }
}
