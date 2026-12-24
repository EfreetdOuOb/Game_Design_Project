using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 教學手冊的外觀：書籤目前／其他／未解鎖的樣子、同一章的翻頁箭頭和頁碼。
/// 換頁和解鎖的規則在 <see cref="TutorialReplayPanel"/>，這裡只照它的結果畫。
/// </summary>
public class TutorialBookView : MonoBehaviour
{
    [Serializable]
    public class Chapter
    {
        public Button bookmark;
        public Image tab;
        public Text label;
        public GameObject[] pages;
    }

    [SerializeField] private Chapter[] _chapters;
    [Tooltip("最上面的紙；目前這頁的書籤排在它前面，其他排在後面")]
    [SerializeField] private RectTransform _paper;
    [SerializeField] private Transform _behindPaper;
    [SerializeField] private Transform _frontOfPaper;
    [SerializeField] private Sprite _currentTab;
    [SerializeField] private Sprite _otherTab;
    [SerializeField] private Sprite _lockedTab;
    [SerializeField] private Color _currentColor = new Color32(0x74, 0x1A, 0x1A, 0xFF);
    [SerializeField] private Color _otherColor = new Color32(0x2A, 0x1D, 0x0E, 0xFF);
    [SerializeField] private Color _lockedColor = new Color32(0x5E, 0x50, 0x40, 0xFF);
    [Tooltip("目前這頁的書籤高出多少")]
    [SerializeField] private float _raise = 16f;
    [SerializeField] private Button _previousArrow;
    [SerializeField] private Button _nextArrow;
    [SerializeField] private Text _pageText;

    private float[] restY;

    private void OnEnable()
    {
        transform.SetAsLastSibling();
        Refresh();
    }

    private void LateUpdate()
    {
        Refresh();
    }

    private void Refresh()
    {
        if (restY == null)
        {
            restY = new float[_chapters.Length];
            for (int i = 0; i < _chapters.Length; i++)
                restY[i] = ((RectTransform)_chapters[i].bookmark.transform).anchoredPosition.y;
        }

        for (int i = 0; i < _chapters.Length; i++)
        {
            Chapter chapter = _chapters[i];
            int page = Array.FindIndex(chapter.pages, p => p.activeSelf);
            bool current = page >= 0;
            bool locked = !chapter.bookmark.interactable;

            chapter.tab.sprite = current ? _currentTab : locked ? _lockedTab : _otherTab;
            chapter.label.color = current ? _currentColor : locked ? _lockedColor : _otherColor;

            var rect = (RectTransform)chapter.bookmark.transform;
            Transform parent = current ? _frontOfPaper : _behindPaper;
            if (rect.parent != parent)
                rect.SetParent(parent, false);
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, restY[i] + (current ? _raise : 0f));

            if (!current)
                continue;

            bool several = chapter.pages.Length > 1;
            _previousArrow.gameObject.SetActive(several && page > 0);
            _nextArrow.gameObject.SetActive(several && page < chapter.pages.Length - 1);
            _pageText.gameObject.SetActive(several);
            _pageText.text = (page + 1) + " / " + chapter.pages.Length;
        }
    }
}
