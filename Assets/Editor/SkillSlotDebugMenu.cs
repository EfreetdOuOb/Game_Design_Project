using UnityEditor;
using UnityEngine;

/// <summary>測試用：另一個技能槽要等必經事件（工作單 07），先用選單打開選角落畫面。只有播放中能按。</summary>
public static class SkillSlotDebugMenu
{
    private const string Path = "Tools/測試/增加一個技能槽";

    [MenuItem(Path)]
    private static void AddSkillSlot()
    {
        if (GameFlowController.Instance == null || !GameFlowController.Instance.PickSkillCorner(null))
            Debug.LogWarning("[測試] 沒辦法再增加技能槽（已經 6 格，或選角落畫面開著）");
    }

    [MenuItem(Path, true)]
    private static bool CanAddSkillSlot()
    {
        return Application.isPlaying;
    }
}
