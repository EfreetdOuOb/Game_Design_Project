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

    [Tooltip("第 1 個 = 場上的位置，後面依序是等候的位置。在場景裡直接移動這些物件就能調整站位。")]
    [SerializeField] private List<Transform> _slots = new List<Transform>();
    [Tooltip("敵人比站位多時，多出來的每一隻再往後排多遠")]
    [SerializeField] private Vector3 _overflowStep = new Vector3(-0.6f, 0f, -1.8f);

    [Header("上前")]
    [Tooltip("前面的敵人倒下後，隔多久下一隻才走上來（秒）")]
    [SerializeField, Min(0f)] private float _delayAfterDeath = 1.1f;
    [SerializeField, Min(0.05f)] private float _walkDuration = 0.75f;
    [Tooltip("走上來時踏幾步")]
    [SerializeField, Min(1)] private int _steps = 3;
    [Tooltip("每一步抬多高（公尺）")]
    [SerializeField, Min(0f)] private float _stepHeight = 0.14f;

    private readonly List<CombatActor> line = new List<CombatActor>();
    private Coroutine advancing;
    private bool lineChanged;

    /// <summary>有敵人正在走上來（或正要走上來）</summary>
    public bool IsAdvancing => advancing != null;

    private void Awake()
    {
        Instance = this;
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

    /// <summary>開戰時呼叫，依照順序排好隊伍</summary>
    public void Deploy(IReadOnlyList<EnemyDead> enemies)
    {
        Clear();
        for (int i = 0; i < enemies.Count; i++)
        {
            CombatActor actor = enemies[i] != null ? enemies[i].enemyActor : null;
            if (actor == null)
                continue;

            actor.transform.position = GetSlotPosition(line.Count);
            actor.OnDeath += HandleDeath;
            line.Add(actor);
        }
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
        if (advancing != null)
            StopCoroutine(advancing);
        advancing = null;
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

            bool moved = false;
            for (int i = 0; i < line.Count; i++)
                moved |= CombatTargetQuery.IsAlive(line[i]) && Walk(line[i].transform, GetSlotPosition(i));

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
