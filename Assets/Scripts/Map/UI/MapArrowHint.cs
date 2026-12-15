using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class MapArrowHint : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private ScrollRect mapScrollRect;
    [SerializeField] private GameObject mapPanel;
    [SerializeField] private RectTransform mapNodeContainer;
    [SerializeField] private Graphic[] arrowGraphics;

    [Header("Hint Animation")]
    [SerializeField, Min(0f)] private float moveDistance = 16f;
    [SerializeField, Min(0f)] private float movesPerSecond = 1.5f;
    [SerializeField, Range(0.5f, 1f)] private float hideAtScrollPosition = 0.98f;
    [Tooltip("勾選：完成至少一個關卡後才顯示箭頭。不勾：只要右邊還有路就顯示")]
    [SerializeField] private bool onlyAfterFirstNode = false;

    private readonly List<MapNode> mapNodes = new List<MapNode>();
    private RectTransform[] arrowRects;
    private Vector2[] arrowStartPositions;
    private int cachedNodeContainerChildCount = -1;
    private bool isHintVisible;

    private void Awake()
    {
        ResolveReferences();

        if (arrowGraphics == null || arrowGraphics.Length == 0)
        {
            Graphic ownGraphic = GetComponent<Graphic>();
            if (ownGraphic != null)
            {
                arrowGraphics = new[] { ownGraphic };
            }
        }

        int arrowCount = arrowGraphics != null ? arrowGraphics.Length : 0;
        arrowRects = new RectTransform[arrowCount];
        arrowStartPositions = new Vector2[arrowCount];

        for (int i = 0; i < arrowCount; i++)
        {
            Graphic arrow = arrowGraphics[i];
            if (arrow == null)
            {
                continue;
            }

            arrow.raycastTarget = false;
            arrow.enabled = false;
            arrowRects[i] = arrow.rectTransform;
            arrowStartPositions[i] = arrowRects[i].anchoredPosition;
        }
    }

    private void Start()
    {
        ResolveReferences();
        RefreshMapNodeCache();
    }

    private void Update()
    {
        if (mapScrollRect == null || mapScrollRect.content == null
            || mapScrollRect.viewport == null || arrowGraphics == null || arrowGraphics.Length == 0)
        {
            SetHintVisible(false);
            return;
        }

        RefreshMapNodeCacheIfNeeded();
        bool allowedByProgress = !onlyAfterFirstNode || HasCompletedNode();
        RectTransform content = mapScrollRect.content;
        RectTransform viewport = mapScrollRect.viewport;
        bool canScrollRight = mapScrollRect.horizontal
            && content.rect.width > viewport.rect.width + 1f
            && mapScrollRect.horizontalNormalizedPosition < hideAtScrollPosition;
        bool mapIsVisible = mapPanel == null
            ? mapScrollRect.gameObject.activeInHierarchy
            : mapPanel.activeInHierarchy;

        SetHintVisible(mapIsVisible && allowedByProgress && canScrollRight);

        if (isHintVisible)
        {
            float movement = (Mathf.Sin(Time.unscaledTime * movesPerSecond * Mathf.PI * 2f) + 1f) * 0.5f;
            for (int i = 0; i < arrowRects.Length; i++)
            {
                if (arrowRects[i] != null)
                {
                    arrowRects[i].anchoredPosition = arrowStartPositions[i] + Vector2.right * (movement * moveDistance);
                }
            }
        }
    }

    private void OnDisable()
    {
        if (arrowRects == null)
        {
            return;
        }

        for (int i = 0; i < arrowRects.Length; i++)
        {
            if (arrowRects[i] != null)
            {
                arrowRects[i].anchoredPosition = arrowStartPositions[i];
            }
        }
    }

    private void ResolveReferences()
    {
        if (mapScrollRect == null)
        {
            mapScrollRect = GetComponentInParent<ScrollRect>();
        }

        if (mapScrollRect == null)
        {
            mapScrollRect = FindAnyObjectByType<ScrollRect>();
        }

        if (mapScrollRect != null && mapNodeContainer == null)
        {
            mapNodeContainer = mapScrollRect.content;
        }

    }

    private void RefreshMapNodeCacheIfNeeded()
    {
        if (mapNodeContainer == null)
        {
            return;
        }

        bool hasDestroyedNode = false;
        for (int i = 0; i < mapNodes.Count; i++)
        {
            if (mapNodes[i] == null)
            {
                hasDestroyedNode = true;
                break;
            }
        }

        if (cachedNodeContainerChildCount != mapNodeContainer.childCount || hasDestroyedNode)
        {
            RefreshMapNodeCache();
        }
    }

    private void RefreshMapNodeCache()
    {
        mapNodes.Clear();
        cachedNodeContainerChildCount = mapNodeContainer != null ? mapNodeContainer.childCount : -1;

        if (mapNodeContainer != null)
        {
            mapNodeContainer.GetComponentsInChildren(true, mapNodes);
        }
    }

    private bool HasCompletedNode()
    {
        for (int i = 0; i < mapNodes.Count; i++)
        {
            if (mapNodes[i] != null && mapNodes[i].isCompleted)
            {
                return true;
            }
        }

        return false;
    }

    private void SetHintVisible(bool visible)
    {
        if (isHintVisible == visible)
        {
            return;
        }

        isHintVisible = visible;
        if (arrowGraphics == null || arrowRects == null)
        {
            return;
        }

        for (int i = 0; i < arrowGraphics.Length; i++)
        {
            if (arrowGraphics[i] != null)
            {
                arrowGraphics[i].enabled = visible;
            }

            if (!visible && arrowRects[i] != null)
            {
                arrowRects[i].anchoredPosition = arrowStartPositions[i];
            }
        }
    }
}
