/// <summary>
/// 教學的固定路線（工作單 07 第 4 段）：第 1～7 層各有一個該走的節點，只有它能點，其他是陪襯。
/// 第 8 層起跟正式地圖一樣。走哪一個節點由 <see cref="MapGenerator"/> 決定（相鄰兩層一定有連線）。
/// </summary>
public class TutorialRoute
{
    public const string BattleOneId = "battle_tutorial_01";
    public const string BattleTwoId = "battle_tutorial_02";
    public const string BattleThreeId = "battle_tutorial_03";

    public const int Length = 7;

    private readonly struct Step
    {
        public readonly MapNodeType type;
        public readonly string contentId;

        public Step(MapNodeType type, string contentId)
        {
            this.type = type;
            this.contentId = contentId;
        }
    }

    // None = 照地圖本來的設定（第 5 層的必經事件，每個節點都是）
    private static readonly Step[] Steps =
    {
        new Step(MapNodeType.Enemy, BattleOneId),
        new Step(MapNodeType.Enemy, BattleTwoId),
        new Step(MapNodeType.Treasure, "treasure_default_01"),
        new Step(MapNodeType.Shop, "shop_default_01"),
        new Step(MapNodeType.None, null),
        new Step(MapNodeType.Enemy, BattleThreeId),
        new Step(MapNodeType.Rest, "rest_default_01")
    };

    private readonly int[] path = new int[Length];

    public int NodeAt(int layer) => path[layer];
    public void SetNodeAt(int layer, int node) => path[layer] = node;

    /// <summary>這個節點能不能走（第 8 層起不限制）</summary>
    public bool Allows(int layer, int node) => layer >= Length || path[layer] == node;

    /// <summary>這個節點要固定成什麼類型；None = 不固定</summary>
    public MapNodeType ForcedType(int layer, int node) =>
        layer < Length && path[layer] == node ? Steps[layer].type : MapNodeType.None;

    public static string ForcedContentId(int layer) => Steps[layer].contentId;

    public static bool IsTutorialBattle(string contentId) =>
        contentId == BattleOneId || contentId == BattleTwoId || contentId == BattleThreeId;
}
