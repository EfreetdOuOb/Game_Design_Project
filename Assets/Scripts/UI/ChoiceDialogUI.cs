using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 一句話加一到兩顆按鈕的詢問框。外觀在 Resources/Ui/ChoiceDialog（自己帶畫布，蓋在最上面）。
/// 用 <see cref="Show"/> 打開，按了任何一顆、或點框外都會關掉；一次只有一個。
/// </summary>
public class ChoiceDialogUI : MonoBehaviour
{
    private const string PrefabPath = "Ui/ChoiceDialog";

    [SerializeField] private Text _message;
    [SerializeField] private Button _primary;
    [SerializeField] private Button _secondary;
    [SerializeField] private Button _dim;

    private static ChoiceDialogUI current;

    public static bool IsOpen => current != null;

    /// <param name="secondaryLabel">null = 只有一顆按鈕</param>
    public static void Show(string message, string primaryLabel, Action onPrimary,
        string secondaryLabel = null, Action onSecondary = null)
    {
        CloseCurrent();

        ChoiceDialogUI prefab = Resources.Load<ChoiceDialogUI>(PrefabPath);
        if (prefab == null)
        {
            Debug.LogWarning("[詢問框] 找不到 Resources/" + PrefabPath);
            return;
        }

        current = Instantiate(prefab);
        current.Build(message, primaryLabel, onPrimary, secondaryLabel, onSecondary);
    }

    public static void CloseCurrent()
    {
        if (current == null)
            return;

        current.gameObject.SetActive(false);
        Destroy(current.gameObject);
        current = null;
    }

    private void Build(string message, string primaryLabel, Action onPrimary, string secondaryLabel, Action onSecondary)
    {
        _message.text = message;
        Bind(_primary, primaryLabel, onPrimary);

        bool two = secondaryLabel != null;
        _secondary.gameObject.SetActive(two);
        if (two)
        {
            Bind(_secondary, secondaryLabel, onSecondary);
        }
        else
        {
            RectTransform rect = (RectTransform)_primary.transform;
            rect.anchoredPosition = new Vector2(0f, rect.anchoredPosition.y);
        }

        _dim.onClick.AddListener(CloseCurrent);
    }

    private static void Bind(Button button, string label, Action onClick)
    {
        button.GetComponentInChildren<Text>(true).text = label;
        button.onClick.AddListener(() =>
        {
            CloseCurrent();
            onClick?.Invoke();
        });
    }

    private void OnDestroy()
    {
        if (current == this)
            current = null;
    }
}
