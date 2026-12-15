using UnityEngine;

/// <summary>
/// 一種戰鬥狀態（易傷、虛弱、麻痺…）的資料。建好資產就會自動被 <see cref="CombatCatalog"/> 收錄，
/// 層數上限、狀態列圖示、跳字、懸浮說明都從這裡讀，不用再去每個敵人 prefab 上設定。
/// 狀態「實際造成什麼影響」仍由使用它的程式決定（例如易傷在 CombatActor 裡增傷）。
/// </summary>
[CreateAssetMenu(menuName = "GestureCombat/Status", fileName = "ST_")]
public class StatusDefinition : ScriptableObject
{
    [Tooltip("程式用的 id，對應 CombatActor.ApplyDebuff 的 debuffId")]
    public string statusId;
    public string displayName;
    [Tooltip("狀態列圖示；留空就不會出現在狀態列")]
    public Sprite icon;
    [Min(0), Tooltip("層數上限，0 = 沒有上限")]
    public int maxStacks = 0;
    [Tooltip("勾選後不會隨回合到期，累積到滿才發作（麻痺），狀態列會顯示「目前/上限」")]
    public bool persistent = false;

    public int ClampStacks(int stacks)
    {
        return maxStacks > 0 ? Mathf.Min(stacks, maxStacks) : stacks;
    }
}
