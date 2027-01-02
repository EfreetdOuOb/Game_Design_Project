using System.Collections;
using UnityEngine;

/// <summary>
/// 一回合的演出順序：
///   玩家畫完 → 法陣收進主角身上 → 停一下 → 鏡頭移到戰鬥中央 → 停一下 → 雙方出招
///   → 停一下 → 鏡頭移回來 → 法陣放回畫面，換玩家畫
/// 每一段停頓都可以在這裡調；鏡頭和法陣自己的速度在 <see cref="BattleActionCamera"/> 與 <see cref="MagicCircleMotion"/>。
/// 只管演出，不影響回合規則；場景裡沒有這個物件時，戰鬥照常進行。
/// </summary>
public class BattleStageDirector : MonoBehaviour
{
    public static BattleStageDirector Instance { get; private set; }

    [SerializeField] private MagicCircleMotion _circle;
    [SerializeField] private BattleActionCamera _camera;
    [SerializeField] private CombatActor _player;
    [Tooltip("法陣縮進主角身上的哪個高度（離腳底幾公尺）")]
    [SerializeField, Min(0f)] private float _bodyHeight = 1.05f;

    [Header("停頓（秒）")]
    [Tooltip("法陣收進身體後，隔多久鏡頭才開始移動")]
    [SerializeField, Min(0f)] private float _beforeCameraMove = 0.15f;
    [Tooltip("鏡頭到位後，隔多久主角才出招")]
    [SerializeField, Min(0f)] private float _beforePlayerAction = 0.25f;
    [Tooltip("主角打完後，隔多久換敵人出招")]
    [SerializeField, Min(0f)] private float _beforeEnemyAction = 0.4f;
    [Tooltip("雙方都打完後，隔多久鏡頭才移回去")]
    [SerializeField, Min(0f)] private float _beforeCameraReturn = 0.5f;
    [Tooltip("鏡頭回來後，隔多久法陣才放出來")]
    [SerializeField, Min(0f)] private float _beforeCircleReturn = 0.1f;

    private bool inAction;
    private GestureCombatActionHandler handler;

    // 多怪時鏡頭從整群中心往要拍的那隻靠多少
    private const float GroupTargetBias = 0.65f;

    /// <summary>法陣收起來、正在演出招</summary>
    public bool InAction => inAction;

    private void Awake()
    {
        Instance = this;
    }

    private void OnDisable()
    {
        inAction = false;
        BattleSpeed.SetPlaying(false);
    }

    /// <summary>玩家畫完一筆：收法陣、把鏡頭移到戰鬥中央</summary>
    public IEnumerator EnterAction()
    {
        inAction = true;
        BattleSpeed.SetPlaying(true);
        if (_circle != null)
            yield return _circle.Collapse(PlayerScreenPoint());

        EnemyCombatAI enemy = CombatTargetQuery.FrontEnemy;
        if (_camera != null && _player != null && enemy != null)
        {
            yield return new WaitForSeconds(_beforeCameraMove);
            // 多怪時拍玩家選中的那隻
            if (handler == null)
                handler = FindAnyObjectByType<GestureCombatActionHandler>();
            CombatActor target = handler != null ? handler.CurrentTarget : null;
            FocusCamera(target != null && target.TryGetComponent(out EnemyCombatAI chosen) ? chosen : enemy);
            yield return new WaitForSeconds(_camera.MoveDuration);
        }

        yield return new WaitForSeconds(_beforePlayerAction);
    }

    /// <summary>敵人回合：鏡頭轉去拍準備出手的那隻（單怪時不用動）</summary>
    public IEnumerator FocusAttacker(EnemyCombatAI attacker)
    {
        if (!inAction || _camera == null || _player == null || attacker == null
            || BattleFormation.Instance == null || !BattleFormation.Instance.IsSpread)
            yield break;

        FocusCamera(attacker);
        yield return new WaitForSeconds(BattleActionCamera.RetargetTime);
    }

    private void FocusCamera(EnemyCombatAI enemy)
    {
        Vector3 focus = enemy.transform.position;
        Vector3 center = default;
        bool group = BattleFormation.Instance != null && BattleFormation.Instance.TryGetGroupCenter(out center);
        if (group)
            focus = Vector3.Lerp(center, focus, GroupTargetBias);
        _camera.Focus(_player.transform.position, focus, HeightOf(enemy), group);
    }

    /// <summary>主角打完、敵人出招之前的停頓</summary>
    public IEnumerator PauseBetweenSides()
    {
        if (inAction)
            yield return new WaitForSeconds(_beforeEnemyAction);
    }

    /// <summary>雙方都打完：鏡頭移回來、放出法陣</summary>
    public IEnumerator ExitAction()
    {
        if (!inAction)
            yield break;

        yield return new WaitForSeconds(_beforeCameraReturn);
        if (_camera != null)
        {
            _camera.Release();
            yield return new WaitForSeconds(_camera.ReturnDuration + _beforeCircleReturn);
        }

        if (_circle != null)
            yield return _circle.Restore(PlayerScreenPoint());

        inAction = false;
        BattleSpeed.SetPlaying(false);
    }

    /// <summary>不播演出直接回到玩家回合的樣子（開戰、戰鬥結束、陣亡）</summary>
    public void ResetStage()
    {
        inAction = false;
        BattleSpeed.SetPlaying(false);
        if (_camera != null)
            _camera.Release();
        if (_circle != null)
            _circle.ShowImmediately();
    }

    private Vector2 PlayerScreenPoint()
    {
        Camera cam = Camera.main;
        if (cam == null || _player == null)
            return new Vector2(Screen.width, Screen.height) * 0.5f;

        return cam.WorldToScreenPoint(_player.transform.position + Vector3.up * _bodyHeight);
    }

    private static float HeightOf(EnemyCombatAI enemy)
    {
        EnemyTintController body = enemy.GetComponent<EnemyTintController>();
        if (body == null)
            return 1.7f;

        body.EnsureCache();
        return body.BoundsReady ? body.ModelBounds.size.y : 1.7f;
    }
}
