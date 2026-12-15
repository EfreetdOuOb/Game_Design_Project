using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 戰鬥勝利後的「選一個技能」面板，放在勝利畫面上。不選直接按下一步就是跳過。
/// 由 GameFlowController 在進入勝利畫面時打開；選項由 <see cref="SkillRewardGenerator"/> 產生。
/// </summary>
public class SkillRewardPanelUI : MonoBehaviour
{

    [Header("獎勵規則")]
    [SerializeField, Range(1, 4)] private int _offerCount = 3;
    [Tooltip("每一格有多少機率指定從玩家傾向的流派抽。太高會一直看到同一套，太低會湊不齊流派。")]
    [SerializeField, Range(0f, 1f)] private float _leaningChance = 0.25f;

    [Header("顯示")]
    [SerializeField] private GameObject _panelRoot;
    [SerializeField] private Text _titleText;
    [SerializeField] private Transform _cardContainer;
    [SerializeField] private SkillRewardCardUI _cardPrefab;

    private readonly List<SkillRewardCardUI> cards = new List<SkillRewardCardUI>();
    private readonly System.Random random = new System.Random();
    private bool chosen;

    public void Open()
    {
        chosen = false;
        ClearCards();

        PlayerSkillPool pool = PlayerSkillPool.Instance;
        if (pool == null || _cardPrefab == null || _cardContainer == null)
        {
            Debug.LogWarning("[技能獎勵] 缺少 PlayerSkillPool 或面板參考，略過技能獎勵", this);
            Close();
            return;
        }

        List<SkillDefinition> offers = SkillRewardGenerator.Generate(
            CombatCatalog.Skills, pool, ArchetypeLeaning.Resolve(pool), _leaningChance, _offerCount, random);

        // 技能全部拿完了就不顯示，直接是原本的勝利畫面
        if (offers.Count == 0)
        {
            Close();
            return;
        }

        for (int i = 0; i < offers.Count; i++)
        {
            SkillRewardCardUI card = Instantiate(_cardPrefab, _cardContainer);
            card.Setup(offers[i], pool.CountOwned(offers[i].archetype), Choose);
            cards.Add(card);
        }

        SetTitle("選擇一個技能（不想要可以直接按 Next）");
        _panelRoot.SetActive(true);
    }

    public void Close()
    {
        ClearCards();
        if (_panelRoot != null)
            _panelRoot.SetActive(false);
    }

    private void Choose(SkillRewardCardUI card)
    {
        if (chosen || PlayerSkillPool.Instance == null || !PlayerSkillPool.Instance.TryAdd(card.Skill))
            return;

        chosen = true;
        for (int i = 0; i < cards.Count; i++)
            cards[i].ShowResult(cards[i] == card);

        SetTitle("獲得技能「" + card.Skill.displayName + "」");
    }

    private void SetTitle(string text)
    {
        if (_titleText != null)
            _titleText.text = text;
    }

    private void ClearCards()
    {
        for (int i = 0; i < cards.Count; i++)
        {
            if (cards[i] != null)
                Destroy(cards[i].gameObject);
        }

        cards.Clear();
    }
}
