using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

/// <summary>
/// 敵人的站位：第一個站位是「場上」，其他是排隊等候的位置。前面的倒下後，後面的依序往前走一格。
/// 這裡只管站在哪裡和走上來的動作；誰在場上由 <see cref="CombatTargetQuery.FrontEnemy"/> 決定。
/// </summary>
public class BattleFormation : MonoBehaviour
{
    public static BattleFormation Instance { get; private set; }

    /// <summary>多怪時一隻敵人站哪裡</summary>
    [System.Serializable]
    public struct Spot
    {
        public Vector3 position;
        /// <summary>第幾隻（開戰時填，0 最前面）；頭上資訊會疊到時，後面的往上錯開</summary>
        [System.NonSerialized] public int row;

        public Spot(float x, float y, float z)
        {
            position = new Vector3(x, y, z);
            row = 0;
        }
    }

    [Tooltip("第 1 個 = 場上的位置，後面依序是等候的位置。在場景裡直接移動這些物件就能調整站位。")]
    [SerializeField] private List<Transform> _slots = new List<Transform>();
    [Tooltip("敵人比站位多時，多出來的每一隻再往後排多遠")]
    [SerializeField] private Vector3 _overflowStep = new Vector3(-0.6f, 0f, -1.8f);

    [Header("多怪站位（依敵人順序，剛好 2 或 3 隻時使用）")]
    [SerializeField] private Spot[] _duo =
    {
        new Spot(844.84f, 305.18f, -559.79f),
        new Spot(843.81f, 305.18f, -561.39f),
    };
    [SerializeField] private Spot[] _trio =
    {
        new Spot(846.31f, 305.18f, -560.39f),
        new Spot(844.9f, 305.18f, -561.19f),
        new Spot(843.37f, 305.18f, -561.99f),
    };
    [Tooltip("2 隻時主角往旁邊讓多少")]
    [SerializeField] private Vector3 _playerShift = new Vector3(0.32f, 0f, 0.01f);
    [Tooltip("3 隻時主角往左後退，怪物才不用縮小就排得下")]
    [SerializeField] private Vector3 _trioPlayerShift = new Vector3(0.95f, 0f, -0.74f);

    [Header("上前")]
    [Tooltip("前面的敵人倒下後，隔多久下一隻才走上來（秒）")]
    [SerializeField, Min(0f)] private float _delayAfterDeath = 1.1f;
    [SerializeField, Min(0.05f)] private float _walkDuration = 0.75f;
    [Tooltip("走上來時踏幾步")]
    [SerializeField, Min(1)] private int _steps = 3;
    [Tooltip("每一步抬多高（公尺）")]
    [SerializeField, Min(0f)] private float _stepHeight = 0.14f;

    private readonly List<CombatActor> line = new List<CombatActor>();
    private readonly Dictionary<CombatActor, Spot> spread = new Dictionary<CombatActor, Spot>();
    private Transform player;
    private Vector3 playerHome;
    private Coroutine advancing;
    private bool lineChanged;

    /// <summary>有敵人正在走上來（或正要走上來）</summary>
    public bool IsAdvancing => advancing != null;

    private void Awake()
    {
        Instance = this;
        gameObject.AddComponent<MultiEnemySelection>();
        gameObject.AddComponent<IncomingDamageText>();
    }

    private void OnDisable()
    {
        Clear();
    }

    public Vector3 GetSlotPosition(int index)
    {
        if (_slots.Count == 0)
            return transform.position;

        int last = _slots.Count - 1;
        return index <= last
            ? _slots[index].position
            : _slots[last].position + _overflowStep * (index - last);
    }

    /// <summary>現在是不是多怪站位（打到剩一隻就不是）</summary>
    public bool IsSpread => spread.Count > 0;

    /// <summary>這隻敵人是不是多怪戰的一員；是的話給出牠的站位</summary>
    public bool TryGetSpot(CombatActor actor, out Spot spot)
    {
        spot = default;
        return actor != null && spread.TryGetValue(actor, out spot);
    }

    /// <summary>多怪戰時整群的中心（出招鏡頭看這裡）</summary>
    public bool TryGetGroupCenter(out Vector3 center)
    {
        center = Vector3.zero;
        foreach (Spot spot in spread.Values)
            center += spot.position;
        if (spread.Count == 0)
            return false;

        center /= spread.Count;
        return true;
    }

    /// <summary>開戰時呼叫，依照順序排好隊伍</summary>
    public void Deploy(IReadOnlyList<EnemyDead> enemies)
    {
        Clear();
        Spot[] spots = SpotsFor(enemies.Count);
        MovePlayer(ShiftFor(enemies.Count), false);
        for (int i = 0; i < enemies.Count; i++)
        {
            CombatActor actor = enemies[i] != null ? enemies[i].enemyActor : null;
            if (actor == null)
                continue;

            if (spots != null)
                SetSpot(actor, spots, line.Count);
            actor.transform.position = spots != null ? spots[line.Count].position : GetSlotPosition(line.Count);
            actor.OnDeath += HandleDeath;
            line.Add(actor);
        }
    }

    private Spot[] SpotsFor(int count)
    {
        return count == 2 ? _duo : count == 3 ? _trio : null;
    }

    private Vector3 ShiftFor(int count)
    {
        return count == 2 ? _playerShift : count == 3 ? _trioPlayerShift : Vector3.zero;
    }

    private void SetSpot(CombatActor actor, Spot[] spots, int index)
    {
        Spot spot = spots[index];
        spot.row = index;
        spread[actor] = spot;
    }

    public IEnumerator WaitUntilReady()
    {
        while (IsAdvancing)
            yield return null;
    }

    private void Clear()
    {
        for (int i = 0; i < line.Count; i++)
        {
            if (line[i] != null)
                line[i].OnDeath -= HandleDeath;
        }

        line.Clear();
        spread.Clear();
        if (advancing != null)
            StopCoroutine(advancing);
        advancing = null;
    }

    private void MovePlayer(Vector3 shift, bool walk)
    {
        if (player == null)
        {
            PlayerAnimator found = FindFirstObjectByType<PlayerAnimator>(FindObjectsInactive.Include);
            if (found == null)
                return;
            player = found.transform;
            playerHome = player.position;
        }

        player.DOKill();
        if (walk)
            player.DOMove(playerHome + shift, _walkDuration).SetEase(Ease.InOutSine).SetLink(player.gameObject);
        else
            player.position = playerHome + shift;
    }

    private void HandleDeath()
    {
        lineChanged = true;
        if (advancing == null && isActiveAndEnabled)
            advancing = StartCoroutine(Advance());
    }

    private IEnumerator Advance()
    {
        while (lineChanged)
        {
            lineChanged = false;
            line.RemoveAll(actor => !CombatTargetQuery.IsAlive(actor));
            if (line.Count == 0)
                break;

            yield return new WaitForSeconds(_delayAfterDeath);

            // 多怪戰死了一隻：剩下的照人數重新排開；只剩一隻就回到單怪的位置和畫面
            Spot[] spots = null;
            if (spread.Count > 0)
            {
                line.RemoveAll(actor => !CombatTargetQuery.IsAlive(actor));
                spots = SpotsFor(line.Count);
                spread.Clear();
                for (int i = 0; spots != null && i < line.Count; i++)
                    SetSpot(line[i], spots, i);
                MovePlayer(ShiftFor(line.Count), true);
            }

            bool moved = false;
            for (int i = 0; i < line.Count; i++)
                moved |= CombatTargetQuery.IsAlive(line[i])
                    && Walk(line[i].transform, spots != null ? spots[i].position : GetSlotPosition(i));

            if (moved)
                yield return new WaitForSeconds(_walkDuration);
        }

        advancing = null;
    }

    private bool Walk(Transform enemy, Vector3 destination)
    {
        if ((enemy.position - destination).sqrMagnitude < 0.0001f)
            return false;

        enemy.DOKill();
        enemy.DOJump(destination, _stepHeight, _steps, _walkDuration).SetEase(Ease.InOutSine).SetLink(enemy.gameObject);

        // 每一步落地時一聲腳步
        for (int i = 1; i <= _steps; i++)
            DOVirtual.DelayedCall(_walkDuration * i / _steps, () => GameAudio.Play(GameAudio.Sounds.enemyStep)).SetLink(enemy.gameObject);
        return true;
    }
}
