using DG.Tweening;
using UnityEngine;

/// <summary>技能書按鈕右上角的紅點：有還沒看過的技能就亮，出現時彈一下。</summary>
public class SkillBookDot : MonoBehaviour
{
    [SerializeField] private RectTransform _dot;

    private PlayerSkillPool pool;

    private void Start()
    {
        pool = PlayerSkillPool.Instance;
        if (pool != null)
            pool.OnUnseenChanged += Refresh;
        Refresh();
    }

    private void OnDestroy()
    {
        if (pool != null)
            pool.OnUnseenChanged -= Refresh;
    }

    private void Refresh()
    {
        bool show = pool != null && pool.HasUnseen;
        if (show == _dot.gameObject.activeSelf)
            return;

        _dot.DOKill();
        _dot.localScale = Vector3.one;
        _dot.gameObject.SetActive(show);
        if (show)
            _dot.DOPunchScale(Vector3.one * 0.6f, 0.45f, 6, 0.6f).SetUpdate(true).SetLink(_dot.gameObject);
    }
}
