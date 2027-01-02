using DG.Tweening;
using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// 出招時用的鏡頭：從主角側後方看過去，把主角和場上的敵人一起放在畫面中央。
/// 平常關著，<see cref="Focus"/> 時打開並由 Cinemachine 平滑移動過去，<see cref="Release"/> 後再移回原本的鏡頭。
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(CinemachineCamera))]
public class BattleActionCamera : MonoBehaviour
{
    [Header("移動時間（秒）")]
    [SerializeField, Min(0f)] private float _moveDuration = 0.9f;
    [SerializeField, Min(0f)] private float _returnDuration = 0.8f;

    [Header("取景")]
    [Tooltip("從主角正後方往右繞幾度。0 = 正後方，90 = 正側面")]
    [SerializeField, Range(-90f, 90f)] private float _sideAngle = 48f;
    [Tooltip("鏡頭離戰鬥中心多遠；雙方站得遠、敵人很高時會自動再拉遠")]
    [SerializeField, Min(1f)] private float _distance = 6f;
    [SerializeField] private float _height = 1.55f;
    [Tooltip("看向多高的地方")]
    [SerializeField] private float _lookHeight = 0.5f;
    [Tooltip("畫面中心偏向誰：0 = 主角，0.5 = 正中間，1 = 敵人")]
    [SerializeField, Range(0f, 1f)] private float _focusBias = 0.4f;

    [Header("多怪取景（看整群）")]
    [SerializeField, Min(1f)] private float _groupDistance = 7f;
    [SerializeField] private float _groupHeight = 1.9f;
    [SerializeField] private float _groupLookHeight = 1.2f;
    [SerializeField, Range(0f, 1f)] private float _groupFocusBias = 0.5f;

    public const float RetargetTime = 0.45f;

    private CinemachineCamera view;

    /// <summary>出招鏡頭是否開著（敵人頭上資訊要換排法）</summary>
    public static bool Framing { get; private set; }

    public float MoveDuration => _moveDuration;
    public float ReturnDuration => _returnDuration;

    private void Awake()
    {
        view = GetComponent<CinemachineCamera>();
        view.enabled = false;
    }

    private void OnEnable()
    {
        CinemachineCore.GetBlendOverride += ResolveBlend;
    }

    private void OnDisable()
    {
        CinemachineCore.GetBlendOverride -= ResolveBlend;
        Framing = false;
    }

    /// <param name="enemyHeight">敵人的身高，高大的敵人會把鏡頭拉遠一點</param>
    /// <param name="group">多怪：enemy 是整群的中心，用多怪的取景數字</param>
    public void Focus(Vector3 player, Vector3 enemy, float enemyHeight, bool group = false)
    {
        Vector3 line = Vector3.ProjectOnPlane(enemy - player, Vector3.up);
        if (line.sqrMagnitude < 0.01f)
            return;

        float distance = Mathf.Max(_distance, line.magnitude, enemyHeight * 2f);
        if (group)
            distance = _groupDistance;
        Vector3 center = Vector3.Lerp(player, enemy, group ? _groupFocusBias : _focusBias);
        Vector3 back = Quaternion.AngleAxis(-_sideAngle, Vector3.up) * -line.normalized;
        Vector3 position = center + back * distance + Vector3.up * (group ? _groupHeight : _height);
        Vector3 lookAt = center + Vector3.up * (group ? _groupLookHeight : Mathf.Max(_lookHeight, enemyHeight * 0.25f));

        Quaternion rotation = Quaternion.LookRotation(lookAt - position);
        transform.DOKill();
        if (view.enabled)
        {
            // 已經在出招鏡頭裡（敵人回合換人拍）：滑過去
            transform.DOMove(position, RetargetTime).SetEase(Ease.InOutSine).SetLink(gameObject);
            transform.DORotateQuaternion(rotation, RetargetTime).SetEase(Ease.InOutSine).SetLink(gameObject);
        }
        else
        {
            transform.SetPositionAndRotation(position, rotation);
        }

        view.enabled = true;
        Framing = true;
    }

    public void Release()
    {
        transform.DOKill();
        view.enabled = false;
        Framing = false;
    }

    // 只有進出這個鏡頭時用自己的時間，其他鏡頭（例如寶箱）照 CinemachineBrain 的設定
    private CinemachineBlendDefinition ResolveBlend(ICinemachineCamera from, ICinemachineCamera to,
        CinemachineBlendDefinition defaultBlend, Object owner)
    {
        if (ReferenceEquals(to, view))
            return new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, _moveDuration);

        if (ReferenceEquals(from, view))
            return new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, _returnDuration);

        return defaultBlend;
    }
}
