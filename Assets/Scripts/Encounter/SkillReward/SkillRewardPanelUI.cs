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
    [Tooltip("看地圖按鈕：只有事件裡學技能時出現")]
    [SerializeField] private Button _mapButton;
    [Tooltip("大標題（戰鬥勝利／學一個技能）")]
    [SerializeField] private Text _titleText;

    private readonly List<SkillBarUI> bars = new List<SkillBarUI>();
    private readonly System.Random random = new System.Random();
    // 第一次出現過的技能，第二次不再出現
    private readonly HashSet<SkillDefinition> seen = new HashSet<SkillDefinition>();
    private Text noteText;
    private string defaultTitle;
    private System.Action viewMap;
    private bool chosen;
    private UiConfirmPair confirm;
    private SkillDefinition selectedSkill;
    private SkillBarUI selectedBar;
    private string chosenSkillId;
    private bool anyBenched;
    private int round;
    private int roundCount;
    private float roundOpenedAt;

    private SkillDefinition mustPick;

    /// <summary>指定只能選的那一條（教學）；沒有指定是 null</summary>
    public RectTransform MustPickBar { get; private set; }
    /// <summary>教學高亮用：確定按鈕</summary>
    public RectTransform ConfirmRect => confirm?.Rect;
    /// <summary>已經點了一個技能、還沒按確定（教學用）</summary>
    public bool HasSelection => selectedSkill != null;
    /// <summary>這一次已經選好技能了</summary>
    public bool HasChosen => chosen;

    // 換到下一次時，擋掉連點兩下把下一次直接略過
    private const float ContinueGuardSeconds = 0.4f;

    private void Awake()
    {
        _continueButton.onClick.AddListener(Continue);
        _arrangeButton.onClick.AddListener(Arrange);
        if (_mapButton != null)
            _mapButton.onClick.AddListener(() => viewMap?.Invoke());
    }

    /// <param name="fixedRewards">
    /// 這一關指定的技能（可以是空的）。只剩一個還沒擁有時直接送給玩家，多個時讓玩家選一個；
    /// 沒指定或全部都有了，就照一般規則隨機。
    /// </param>
    /// <param name="picks">可以選幾次（菁英 2 次）。第二次不出現第一次看過的技能，沒得出了就跳過。</param>
    /// <param name="note">寫在畫面上的其他獎勵（菁英的遺物），可以是 null</param>
    /// <param name="noteRelic">note 講的那個遺物，旁邊放它的圖示；沒有就是 null</param>
    /// <param name="title">大標題；null 就用場景上原本的字（戰鬥勝利）</param>
    /// <param name="viewMap">要有看地圖按鈕時，按下去做什麼</param>
    /// <param name="mustPick">三個選項裡指定要選的技能，選之前不能略過（教學）</param>
    /// <returns>有沒有打開；沒有任何技能可以給時是 false</returns>
    public bool TryOpen(IReadOnlyList<SkillDefinition> fixedRewards, int picks = 1, string note = null,
        RelicDefinition noteRelic = null, string title = null, System.Action viewMap = null, SkillDefinition mustPick = null)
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
            offers = RandomOffers(pool, null);

        this.mustPick = mustPick != null && !pool.Contains(mustPick.skillId) ? mustPick : null;
        if (this.mustPick != null)
        {
            offers = RandomOffers(pool, new HashSet<SkillDefinition> { mustPick });
            if (offers.Count > _offerCount - 1)
                offers.RemoveRange(_offerCount - 1, offers.Count - (_offerCount - 1));
            offers.Insert(Mathf.Min(1, offers.Count), mustPick);
            giveDirectly = false;
        }

        if (offers.Count == 0)
            return false;

        anyBenched = false;
        seen.Clear();
        seen.UnionWith(offers);
        round = 1;
        roundCount = picks > 1 && SkillRewardGenerator.Candidates(CombatCatalog.Skills, pool, seen).Count > 0 ? 2 : 1;

        ShowNote(note, noteRelic);
        this.viewMap = viewMap;
        if (_mapButton != null)
            _mapButton.gameObject.SetActive(viewMap != null);
        if (_titleText != null)
        {
            defaultTitle ??= _titleText.text;
            _titleText.text = title ?? defaultTitle;
        }

        gameObject.SetActive(true);
        transform.SetAsLastSibling();
        ShowRound(offers, giveDirectly);
        return true;
    }

    private List<SkillDefinition> RandomOffers(PlayerSkillPool pool, ICollection<SkillDefinition> exclude)
    {
        return SkillRewardGenerator.Generate(
            CombatCatalog.Skills, pool, ArchetypeLeaning.Resolve(pool), _leaningChance, _offerCount, random, exclude);
    }

    private void ShowRound(List<SkillDefinition> offers, bool giveDirectly)
    {
        chosen = false;
        chosenSkillId = null;
        roundOpenedAt = Time.unscaledTime;
        _subtitleText.text = roundCount > 1 ? "選擇技能" + RoundLabel : "選擇一個技能";
        _continueLabel.text = "略過";
        ShowArrangeButton(false);
        _continueButton.gameObject.SetActive(mustPick == null);
        BuildBars(offers);
        MustPickBar = mustPick != null ? (RectTransform)bars[offers.IndexOf(mustPick)].transform : null;
        selectedSkill = null;
        selectedBar = null;
        // 第一次用到才複製：進場動效這時已經記好原本的位置，不會把確定按鈕一起甩
        confirm ??= new UiConfirmPair(_continueButton, Confirm);
        confirm.Set(!giveDirectly, false);

        if (giveDirectly)
            Take(offers[0], bars[0], pickedByPlayer: false);
    }

    private string RoundLabel => roundCount > 1 ? $"（{round}／{roundCount}）" : string.Empty;

    // 寫在副標題和技能長條之間；第一次用到時照副標題做一個
    private void ShowNote(string note, RelicDefinition relic)
    {
        if (noteText == null)
        {
            if (string.IsNullOrEmpty(note))
                return;

            noteText = Instantiate(_subtitleText, _subtitleText.transform.parent);
            noteText.name = "Note";
            noteText.fontSize = 28;
            noteText.color = UiPalette.Gold;
            noteText.rectTransform.anchoredPosition += new Vector2(0f, -43f);
        }

        noteText.text = note;
        noteText.gameObject.SetActive(!string.IsNullOrEmpty(note));
        RelicBarUI.ShowBesideText(noteText, relic);
    }

    /// <summary>跳過教學：不再指定要選哪一個，可以略過</summary>
    public void ReleaseMustPick()
    {
        if (mustPick == null)
            return;

        mustPick = null;
        MustPickBar = null;
        _continueButton.gameObject.SetActive(true);
        confirm?.Set(!chosen, selectedSkill != null);
    }

    public void Close()
    {
        ClearBars();
        gameObject.SetActive(false);
    }

    // 第一下只選取，可以改選；按確定才拿
    private void Select(SkillDefinition skill, SkillBarUI bar)
    {
        if (chosen)
            return;

        selectedSkill = skill;
        selectedBar = bar;
        for (int i = 0; i < bars.Count; i++)
            bars[i].SetSelected(bars[i] == bar);
        confirm.Set(true, true);
    }

    private void Confirm()
    {
        if (selectedSkill != null)
            Take(selectedSkill, selectedBar, pickedByPlayer: true);
    }

    private void Take(SkillDefinition skill, SkillBarUI chosenBar, bool pickedByPlayer)
    {
        if (chosen || !PlayerSkillPool.Instance.TryAdd(skill, pickedByPlayer))
            return;

        chosen = true;
        _continueButton.gameObject.SetActive(true);
        confirm.Set(false, false);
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
        anyBenched |= !joined;
        _subtitleText.text = (joined
            ? "獲得技能「" + skill.displayName + "」，已上場 " + pool.Lineup.Count + "／" + pool.LineupLimit
            : "獲得「" + skill.displayName + "」，已加入備用") + RoundLabel;
        _continueLabel.text = "繼續";
        // 還有下一次時不給編排：打開技能書會結束整個獎勵
        ShowArrangeButton(anyBenched && round == roundCount);
        _continueButton.transform.DOPunchScale(Vector3.one * 0.08f, 0.3f, 5, 0.6f).SetUpdate(true).SetLink(gameObject);
    }

    private void Continue()
    {
        if (round > 1 && Time.unscaledTime - roundOpenedAt < ContinueGuardSeconds)
            return;

        if (round < roundCount)
        {
            List<SkillDefinition> offers = RandomOffers(PlayerSkillPool.Instance, seen);
            if (offers.Count > 0)
            {
                round++;
                ShowRound(offers, false);
                return;
            }
        }

        Close();
        GameFlowController.Instance?.ProceedAfterVictory();
    }

    // 先照「繼續」回地圖（節點算完成），再把書蓋上去；關掉書就在地圖上
    private void Arrange()
    {
        // 第二次略過時 chosenSkillId 是空的，技能書照平常打開
        string skillId = chosenSkillId;
        Continue();
        if (gameObject.activeSelf)
            return;

        SkillListPanelUI book = FindAnyObjectByType<SkillListPanelUI>(FindObjectsInactive.Include);
        book?.Open(skillId);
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
            bar.Setup(SkillBarContent.FromSkill(skill), _slant, "選擇", () => Select(skill, bar));
            bar.FitDescription();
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
