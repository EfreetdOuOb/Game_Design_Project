using UnityEditor;
using UnityEngine;

/// <summary>測試用：不用走到石碑，直接打開「角落換不換」畫面。只有播放中能按。</summary>
public static class SkillSlotDebugMenu
{
    private const string Path = "Tools/測試/角落換不換畫面";

    [MenuItem(Path)]
    private static void AddSkillSlot()
    {
        if (GameFlowController.Instance == null || !GameFlowController.Instance.ChooseCorner(null))
            Debug.LogWarning("[測試] 打不開（這局已經選過，或畫面已經開著）");
    }

    [MenuItem(Path, true)]
    private static bool CanAddSkillSlot()
    {
        return Application.isPlaying;
    }
}
