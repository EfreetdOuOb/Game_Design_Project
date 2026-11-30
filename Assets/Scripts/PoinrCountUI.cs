using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class PoinrCountUI : MonoBehaviour, IGestureActionHandler, IGestureRuntimeActionHandler
{
    [Serializable]
    private class ConnectionIndicator
    {
        public Image image = null;
        public Color initialColor = Color.white;
        public Color connectedColor = new Color(0.45f, 0.45f, 0.45f, 1f);
    }

    [Header("Connection Indicators")]
    [SerializeField, Min(0)] private int baseConnectionCount = 3;
    [SerializeField] private ConnectionIndicator[] indicators =
    {
        new ConnectionIndicator(),
        new ConnectionIndicator(),
        new ConnectionIndicator(),
        new ConnectionIndicator()
    };

    [Header("Dependencies")]
    [SerializeField] private GestureActionDispatcher actionDispatcher;
    [SerializeField] private ui_thread gestureInput;

    private readonly HashSet<int> connectedPointIds = new HashSet<int>();
    private GestureActionDispatcher registeredDispatcher;
    private TurnManager subscribedTurnManager;
    private bool hasTransformPoint;
    private bool warnedAboutDispatcher;

    private void Awake()
    {
        if (gestureInput == null)
        {
            gestureInput = FindAnyObjectByType<ui_thread>();
        }

        RefreshIndicators();
    }

    private void OnEnable()
    {
        if (!Application.isPlaying)
        {
            return;
        }

        SubscribeToTurnManager();
        RegisterWithDispatcher();
    }

    private void Start()
    {
        SubscribeToTurnManager();
        RegisterWithDispatcher();
    }

    private void LateUpdate()
    {
        if (gestureInput != null)
        {
            AddPointIds(gestureInput.GetSelectedPointIds());
        }

        RefreshIndicators();
    }

    private void OnDisable()
    {
        UnsubscribeFromTurnManager();
        UnregisterFromDispatcher();
    }

    public void OnGestureResolved(GestureResult result)
    {
        if (result == null)
        {
            return;
        }

        bool changed = AddPointIds(result.pointIds);
        changed |= AddSnapshotPointIds(result.pointSnapshots);

        if (changed)
        {
            RefreshIndicators();
        }
    }

    public void OnTransformActivated(GestureResult previewResult)
    {
        hasTransformPoint = true;

        if (previewResult != null)
        {
            AddPointIds(previewResult.pointIds);
            AddSnapshotPointIds(previewResult.pointSnapshots);
        }

        RefreshIndicators();
    }

    private void SubscribeToTurnManager()
    {
        if (subscribedTurnManager != null || TurnManager.Instance == null)
        {
            return;
        }

        subscribedTurnManager = TurnManager.Instance;
        subscribedTurnManager.OnPlayerTurnStart += ResetIndicators;
        subscribedTurnManager.OnPlayerTurnEnd += ResetIndicators;
    }

    private void UnsubscribeFromTurnManager()
    {
        if (subscribedTurnManager == null)
        {
            return;
        }

        subscribedTurnManager.OnPlayerTurnStart -= ResetIndicators;
        subscribedTurnManager.OnPlayerTurnEnd -= ResetIndicators;
        subscribedTurnManager = null;
    }

    private void RegisterWithDispatcher()
    {
        if (registeredDispatcher != null)
        {
            return;
        }

        if (actionDispatcher == null)
        {
            actionDispatcher = FindAnyObjectByType<GestureActionDispatcher>();
        }

        if (actionDispatcher == null)
        {
            if (!warnedAboutDispatcher)
            {
                Debug.LogWarning("[PoinrCountUI] 找不到 GestureActionDispatcher，無法接收連線狀態。", this);
                warnedAboutDispatcher = true;
            }

            return;
        }

        if (actionDispatcher.actionHandlers == null)
        {
            Debug.LogError("[PoinrCountUI] GestureActionDispatcher 的 actionHandlers 尚未初始化。", actionDispatcher);
            return;
        }

        if (!actionDispatcher.actionHandlers.Contains(this))
        {
            actionDispatcher.actionHandlers.Add(this);
        }

        registeredDispatcher = actionDispatcher;
    }

    private void UnregisterFromDispatcher()
    {
        if (registeredDispatcher == null)
        {
            return;
        }

        if (registeredDispatcher.actionHandlers != null)
        {
            registeredDispatcher.actionHandlers.Remove(this);
        }

        registeredDispatcher = null;
    }

    private bool AddPointIds(List<int> pointIds)
    {
        if (pointIds == null)
        {
            return false;
        }

        bool changed = false;
        for (int i = 0; i < pointIds.Count; i++)
        {
            if (pointIds[i] > 0)
            {
                changed |= connectedPointIds.Add(pointIds[i]);
            }
        }

        return changed;
    }

    private bool AddSnapshotPointIds(List<GesturePointSnapshot> snapshots)
    {
        if (snapshots == null)
        {
            return false;
        }

        bool changed = false;
        for (int i = 0; i < snapshots.Count; i++)
        {
            GesturePointSnapshot snapshot = snapshots[i];
            if (snapshot != null && snapshot.pointId > 0)
            {
                changed |= connectedPointIds.Add(snapshot.pointId);
            }
        }

        return changed;
    }

    private void ResetIndicators()
    {
        connectedPointIds.Clear();
        hasTransformPoint = false;
        RefreshIndicators();
    }

    private void RefreshIndicators()
    {
        if (indicators == null)
        {
            return;
        }

        int baseCount = Mathf.Clamp(baseConnectionCount, 0, indicators.Length);
        int visibleCount = hasTransformPoint ? indicators.Length : baseCount;

        for (int i = 0; i < indicators.Length; i++)
        {
            ConnectionIndicator indicator = indicators[i];
            if (indicator == null || indicator.image == null)
            {
                continue;
            }

            bool isVisible = i < visibleCount;
            if (indicator.image.gameObject.activeSelf != isVisible)
            {
                indicator.image.gameObject.SetActive(isVisible);
            }

            indicator.image.color = i < connectedPointIds.Count
                ? indicator.connectedColor
                : indicator.initialColor;
        }
    }
}
