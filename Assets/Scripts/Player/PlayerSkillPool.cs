using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 玩家這一局擁有的技能（沒有數量上限），分成「上場」和「備用」。法陣只從上場的抽，戰鬥獎勵把新技能加進這裡。
/// 只負責「擁有什麼、哪些上場、後來選了什麼」；怎麼抽由 GestureActionRouter 決定，獎勵給什麼由 SkillRewardGenerator 決定。
/// </summary>
[DefaultExecutionOrder(-100)]   // 法陣初始化時就會來抽技能，要比它早準備好
public class PlayerSkillPool : MonoBehaviour
{
    public static PlayerSkillPool Instance { get; private set; }

    public const int DefaultLineupLimit = 8;

    [Tooltip("每一局開始時就擁有的技能")]
    [SerializeField] private List<SkillDefinition> startingSkills = new List<SkillDefinition>();

    private readonly List<SkillDefinition> owned = new List<SkillDefinition>();
    private readonly List<SkillDefinition> picked = new List<SkillDefinition>();
    private readonly List<SkillDefinition> lineup = new List<SkillDefinition>();
    private int lineupLimit = DefaultLineupLimit;
    private bool autoFill = true;

    // 這一局拿到、還沒在技能書看過的技能。紅點和「新」標記都讀這裡
    private readonly HashSet<string> unseen = new HashSet<string>();

    public IReadOnlyList<SkillDefinition> Owned => owned;
    /// <summary>玩家自己選進來的技能（不含起始技能），用來判斷玩家想走哪個流派</summary>
    public IReadOnlyList<SkillDefinition> Picked => picked;

    /// <summary>會被抽到法陣上的技能；上場 + 備用 = 擁有的全部</summary>
    public IReadOnlyList<SkillDefinition> Lineup => lineup;
    public int LineupLimit => lineupLimit;

    public IReadOnlyList<SkillDefinition> StartingSkills => startingSkills;

    public event Action<SkillDefinition> OnSkillAdded;
    /// <summary>上場名單或上限改變</summary>
    public event Action OnLineupChanged;
    /// <summary>「有沒有沒看過的技能」可能變了</summary>
    public event Action OnUnseenChanged;

    /// <summary>新技能是否自動上場。教學會暫時關掉，讓玩家自己拖一次；改回 true 時把空位補滿。</summary>
    public bool AutoFill
    {
        get => autoFill;
        set
        {
            autoFill = value;
            if (!value)
                return;

            int before = lineup.Count;
            FillLineup();
            if (lineup.Count != before)
                OnLineupChanged?.Invoke();
        }
    }

    public bool HasUnseen => unseen.Count > 0;
    public bool IsUnseen(string skillId) => unseen.Contains(skillId);

    public void MarkAllSeen()
    {
        if (unseen.Count == 0)
            return;

        unseen.Clear();
        OnUnseenChanged?.Invoke();
    }

    private void Awake()
    {
        Instance = this;
        ResetForNewRun();
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    public void ResetForNewRun()
    {
        owned.Clear();
        picked.Clear();
        lineup.Clear();
        lineupLimit = DefaultLineupLimit;
        autoFill = true;
        for (int i = 0; i < startingSkills.Count; i++)
        {
            if (startingSkills[i] != null && !Contains(startingSkills[i].skillId))
                owned.Add(startingSkills[i]);
        }

        FillLineup();
        unseen.Clear();
        OnLineupChanged?.Invoke();
        OnUnseenChanged?.Invoke();
    }

    /// <summary>測試入口用：擁有和上場整批換成這些技能。</summary>
    public void ReplaceForTest(IReadOnlyList<SkillDefinition> skills)
    {
        owned.Clear();
        picked.Clear();
        lineup.Clear();
        owned.AddRange(skills);
        autoFill = true;
        lineupLimit = Mathf.Max(DefaultLineupLimit, skills.Count);
        FillLineup();
        unseen.Clear();
        OnLineupChanged?.Invoke();
        OnUnseenChanged?.Invoke();
    }

    public bool IsInLineup(string skillId)
    {
        return IndexInLineup(skillId) >= 0;
    }

    /// <summary>備用的技能，照拿到的先後排</summary>
    public List<SkillDefinition> GetReserve()
    {
        List<SkillDefinition> reserve = new List<SkillDefinition>();
        for (int i = 0; i < owned.Count; i++)
        {
            if (!IsInLineup(owned[i].skillId))
                reserve.Add(owned[i]);
        }

        return reserve;
    }

    /// <summary>上場的一個和備用的一個交換；上場不能只拿下來留空格。</summary>
    public bool TrySwap(string lineupSkillId, string reserveSkillId)
    {
        int index = IndexInLineup(lineupSkillId);
        SkillDefinition incoming = Find(reserveSkillId);
        if (index < 0 || incoming == null || IsInLineup(reserveSkillId))
            return false;

        lineup[index] = incoming;
        OnLineupChanged?.Invoke();
        return true;
    }

    /// <summary>備用的一個放進上場的空格。自動上場被關掉時，放過一次就恢復。</summary>
    public bool TryPlace(string reserveSkillId)
    {
        SkillDefinition incoming = Find(reserveSkillId);
        if (incoming == null || IsInLineup(reserveSkillId) || lineup.Count >= lineupLimit)
            return false;

        lineup.Add(incoming);
        autoFill = true;
        OnLineupChanged?.Invoke();
        return true;
    }

    private void FillLineup()
    {
        for (int i = 0; i < owned.Count && lineup.Count < lineupLimit; i++)
        {
            if (!IsInLineup(owned[i].skillId))
                lineup.Add(owned[i]);
        }
    }

    private int IndexInLineup(string skillId)
    {
        for (int i = 0; i < lineup.Count; i++)
        {
            if (lineup[i].skillId == skillId)
                return i;
        }

        return -1;
    }

    public bool Contains(string skillId)
    {
        return Find(skillId) != null;
    }

    public SkillDefinition Find(string skillId)
    {
        for (int i = 0; i < owned.Count; i++)
        {
            if (owned[i].skillId == skillId)
                return owned[i];
        }

        return null;
    }

    /// <summary>獲得一個新技能；已經擁有的會失敗。</summary>
    /// <param name="pickedByPlayer">是不是玩家自己選的；關卡直接送的不算，不影響流派傾向</param>
    public bool TryAdd(SkillDefinition skill, bool pickedByPlayer = true)
    {
        if (skill == null || string.IsNullOrEmpty(skill.skillId) || Contains(skill.skillId))
            return false;

        owned.Add(skill);
        if (pickedByPlayer)
            picked.Add(skill);
        unseen.Add(skill.skillId);
        // 上場沒滿就自動上場；滿了留在備用，不自動換
        if (autoFill && lineup.Count < lineupLimit)
        {
            lineup.Add(skill);
            OnLineupChanged?.Invoke();
        }
        OnSkillAdded?.Invoke(skill);
        OnUnseenChanged?.Invoke();
        return true;
    }
}
