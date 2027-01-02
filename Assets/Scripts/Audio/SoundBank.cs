using UnityEngine;

/// <summary>
/// 全遊戲預設的音效表，放在 Resources/SoundBank。想換某個聲音，點進對應的 SoundCue 換檔案就好；
/// 欄位留空 = 那件事不發聲。個別按鈕、面板、技能、敵人可以在自己身上指定別的聲音，沒指定才用這裡的。
/// </summary>
[CreateAssetMenu(menuName = "GestureCombat/Audio/Sound Bank", fileName = ResourceName)]
public class SoundBank : ScriptableObject
{
    public const string ResourceName = "SoundBank";

    [Header("介面")]
    public SoundCue buttonClick;
    public SoundCue buttonHover;
    public SoundCue panelOpen;
    public SoundCue panelClose;
    [Tooltip("做不到的操作，例如金幣不足")]
    public SoundCue error;
    public SoundCue mapOpen;
    public SoundCue mapClose;
    public SoundCue bookOpen;
    public SoundCue bookClose;
    public SoundCue pageFlip;
    [Tooltip("戰鬥中跳出來的教學卡片")]
    public SoundCue tutorialPopup;

    [Header("獲得")]
    public SoundCue coinsGained;
    public SoundCue coinsSpent;
    public SoundCue skillAcquired;
    [Tooltip("冥想強化（技能、攻擊、防禦）")]
    public SoundCue upgraded;
    public SoundCue relicAcquired;

    [Header("法陣")]
    [Tooltip("連到一個點；越後面的點音越高")]
    public SoundCue pointConnect;
    [Tooltip("照順位踩中光點")]
    public SoundCue pointLight;
    [Tooltip("拉出去再碰回最後連的點，取消它")]
    public SoundCue pointRemove;
    public SoundCue transformPoint;
    public SoundCue circleCollapse;
    public SoundCue circleRestore;

    [Header("出招")]
    public SoundCue playerAttack;
    [Tooltip("技能沒有指定施放音效時用這個")]
    public SoundCue skillCast;
    public SoundCue enemyAttack;
    public SoundCue enemyEmpower;

    [Header("角色")]
    public SoundCue hitEnemy;
    public SoundCue hitPlayer;
    [Tooltip("攻擊全被護盾擋下")]
    public SoundCue blocked;
    public SoundCue shieldGained;
    public SoundCue healed;
    public SoundCue debuffed;
    public SoundCue poiseHit;
    public SoundCue stunned;
    public SoundCue enemyDeath;
    public SoundCue playerDeath;
    public SoundCue enemyStep;
    [Tooltip("王進場和進第二階段時的吼聲")]
    public SoundCue bossRoar;

    [Header("炸彈")]
    public SoundCue bombPlaced;
    public SoundCue bombTick;
    public SoundCue bombExplode;

    [Header("短旋律")]
    public SoundCue victory;
    public SoundCue bossVictory;
    public SoundCue defeat;

    [Header("背景音樂")]
    public SoundCue mapMusic;
    public SoundCue battleMusic;
    public SoundCue bossMusic;
    [Tooltip("王的第二階段")]
    public SoundCue bossEnrageMusic;
}
