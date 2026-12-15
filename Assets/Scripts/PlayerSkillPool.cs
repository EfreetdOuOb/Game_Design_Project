using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 玩家這一局擁有的技能（沒有數量上限）。法陣每回合從這裡抽 4 個上盤面，戰鬥獎勵把新技能加進這裡。
/// 只負責「擁有什麼、後來選了什麼」；怎麼抽由 GestureActionRouter 決定，獎勵給什麼由 SkillRewardGenerator 決定。
/// </summary>
[DefaultExecutionOrder(-100)]   // 法陣初始化時就會來抽技能，要比它早準備好
public class PlayerSkillPool : MonoBehaviour
{
    public static PlayerSkillPool Instance { get; private set; }

    [Tooltip("每一局開始時就擁有的技能")]
    [SerializeField] private List<SkillDefinition> startingSkills = new List<SkillDefinition>();

    private readonly List<SkillDefinition> owned = new List<SkillDefinition>();
    private readonly List<SkillDefinition> picked = new List<SkillDefinition>();

    public IReadOnlyList<SkillDefinition> Owned => owned;
    /// <summary>玩家自己選進來的技能（不含起始技能），用來判斷玩家想走哪個流派</summary>
    public IReadOnlyList<SkillDefinition> Picked => picked;

    public event Action<SkillDefinition> OnSkillAdded;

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
        for (int i = 0; i < startingSkills.Count; i++)
        {
            if (startingSkills[i] != null && !Contains(startingSkills[i].skillId))
                owned.Add(startingSkills[i]);
        }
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

    /// <summary>玩家選了一個新技能；已經擁有的會失敗。</summary>
    public bool TryAdd(SkillDefinition skill)
    {
        if (skill == null || string.IsNullOrEmpty(skill.skillId) || Contains(skill.skillId))
            return false;

        owned.Add(skill);
        picked.Add(skill);
        OnSkillAdded?.Invoke(skill);
        return true;
    }

    public void CollectSkillIds(List<string> results)
    {
        for (int i = 0; i < owned.Count; i++)
            results.Add(owned[i].skillId);
    }

    public int CountOwned(SkillArchetype archetypes)
    {
        int count = 0;
        for (int i = 0; i < owned.Count; i++)
        {
            if ((owned[i].archetype & archetypes) != 0)
                count++;
        }

        return count;
    }
}
