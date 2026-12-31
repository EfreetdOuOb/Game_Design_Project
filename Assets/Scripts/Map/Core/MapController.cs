using System.Collections.Generic;
using System.Linq;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

public class MapController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private MapSettings _mapSettings;
    [SerializeField] private GameObject _mapNode;
    [SerializeField] private RectTransform _mapNodeParentRect;
    [SerializeField] private GameObject _mapPanel;

    [Header("路線（虛線）")]
    [Tooltip("已經走過的路")]
    [SerializeField] private MapLines.Style _walkedLine = new MapLines.Style(new Color32(0xC8, 0x28, 0x1E, 0xFF), 11f, 22f, 14f);
    [Tooltip("已經走完第一步、現在可以選的連線（下一步的選項）")]
    [SerializeField] private MapLines.Style _availableLine = new MapLines.Style(new Color32(0x2A, 0x1D, 0x0E, 0xFF), 10f, 22f, 14f);
    [Tooltip("還沒走、也還不能選的連線")]
    [SerializeField] private MapLines.Style _idleLine = new MapLines.Style(new Color32(0xB9, 0x9C, 0x70, 0xFF), 6f, 14f, 14f);
    [Tooltip("路線中段往旁邊彎多少")]
    [SerializeField] private float _lineBend = 14f;
    [Tooltip("線停在離節點中心多遠的地方")]
    [SerializeField] private float _lineClearance = 60f;
    [Tooltip("可以走的節點（有紅圈）要停得更遠")]
    [SerializeField] private float _selectableLineClearance = 66f;
    [Tooltip("王節點放大的倍數（點擊範圍、叉叉、紅圈一起放大）")]
    [SerializeField] private float _bossScale = 1.6f;
    [SerializeField] private float _bossLineClearance = 92f;
    [SerializeField] private float _bossSelectableLineClearance = 104f;
    // 同層節點中心至少相隔這麼遠
    private const int MinNodeSpacing = 125;

    [Header("自動捲動")]
    [Tooltip("打開地圖時，自動把畫面捲到目前進度的位置")]
    [SerializeField] private bool _autoFocusProgress = true;
    [SerializeField, Min(0f)] private float _focusDuration = 0f;

    private MapGraphData _mapGraphData;
    private MapNode[][] _mapNodeArray;
    private MapProgressData _progress;
    private readonly List<MapLineView> _lineViews = new List<MapLineView>();
    private MapLines _mapLines;
    private Tween _focusTween;
    private bool _nodeInteractionLocked;
    // 教學中：只有路線上的節點能走
    private TutorialRoute _route;

    private enum LineState
    {
        Idle,       // 還沒走
        Available,  // 下一步可以選的路
        Traveled    // 已走過
    }

    private class MapLineView
    {
        public int fromLayer;
        public int fromNode;
        public int toLayer;
        public int toNode;
    }

    private void Start()
    {
        InitializeMap();
    }

    public void InitializeMap()
    {
        ClearMapView();
        _route = TutorialDirector.Instance != null ? TutorialDirector.Instance.Route : null;
        GenerateMapData();
        SetView();
        CreateMapView();
        SetNodeLines();
        MapNodeTooltip.Create(_mapNodeParentRect);
        InitializeProgress();
        RefreshNodeStates();
        ResetScrollPosition();
        OpenMap();
        TutorialUIControl.Instance?.NotifyMapDisplayed();
    }

    public void ResetRun()
    {
        InitializeMap();
    }

    private void ClearMapView()
    {
        if (_mapNodeParentRect == null)
        {
            return;
        }

        for (int i = _mapNodeParentRect.childCount - 1; i >= 0; i--)
        {
            Destroy(_mapNodeParentRect.GetChild(i).gameObject);
        }

        _nodeInteractionLocked = false;
        _mapNodeArray = null;
        _mapGraphData = null;
        _progress = null;
        _lineViews.Clear();
        _focusTween?.Kill();
    }

    private void GenerateMapData()
    {
        MapGenerator generator = new MapGenerator(_mapSettings);
        _mapGraphData = generator.Generate(_route);

        _mapNodeArray = new MapNode[_mapGraphData.layers.Count][];
        for (int i = 0; i < _mapGraphData.layers.Count; i++)
        {
            _mapNodeArray[i] = new MapNode[_mapGraphData.layers[i].nodes.Count];
        }
    }

    private void SetView()
    {
        float layerLength = _mapSettings.mapNodeHeight * (_mapSettings.layerCount - 1) + _mapSettings.padding * 2;

        if (!IsHorizontal)
        {
            var size = _mapNodeParentRect.sizeDelta;
            size.y = layerLength;
            _mapNodeParentRect.sizeDelta = size;
            ConfigureScrollRect();
            return;
        }

        // 橫向：內容區貼著左邊、上下撐滿可視範圍，寬度就是整張地圖的長度。
        // 原點（localPosition 0,0）在內容區的左側正中間，節點才能以它為中心上下展開。
        _mapNodeParentRect.anchorMin = new Vector2(0f, 0f);
        _mapNodeParentRect.anchorMax = new Vector2(0f, 1f);
        _mapNodeParentRect.pivot = new Vector2(0f, 0.5f);
        _mapNodeParentRect.sizeDelta = new Vector2(layerLength, 0f);
        _mapNodeParentRect.anchoredPosition = Vector2.zero;

        ConfigureScrollRect();
    }

    private bool IsHorizontal => _mapSettings.orientation == MapOrientation.Horizontal;

    // 卷動方向跟著地圖方向走：橫向只能左右拖，直向只能上下拖
    private void ConfigureScrollRect()
    {
        ScrollRect scrollRect = _mapNodeParentRect.GetComponentInParent<ScrollRect>();
        if (scrollRect == null)
            return;

        scrollRect.horizontal = IsHorizontal;
        scrollRect.vertical = !IsHorizontal;

        // 原本只有直向捲軸；橫向用不到它，關掉並把原本為它讓出的可視範圍還回來
        if (IsHorizontal && scrollRect.verticalScrollbar != null)
        {
            scrollRect.verticalScrollbar.gameObject.SetActive(false);
            scrollRect.verticalScrollbar = null;

            RectTransform viewport = scrollRect.viewport;
            if (viewport != null)
            {
                viewport.anchorMin = Vector2.zero;
                viewport.anchorMax = Vector2.one;
                viewport.offsetMin = Vector2.zero;
                viewport.offsetMax = Vector2.zero;
            }
        }
    }

    // 座標用「層方向（along）」和「同層展開方向（cross）」兩個軸來算，最後才依地圖方向換成畫面座標：
    //   直向：cross = 左右、along = 由下往上
    //   橫向：cross = 上下（第 0 個在最上面）、along = 由左往右
    private void CreateMapView()
    {
        int offsetAlong = _mapSettings.padding;

        for (int i = 0; i < _mapGraphData.layers.Count; i++)
        {
            var layer = _mapGraphData.layers[i];
            int offsetCross = -(layer.nodes.Count - 1) * _mapSettings.mapNodeWidth / 2;

            for (int j = 0; j < layer.nodes.Count; j++)
            {
                GameObject nodeObject = Instantiate(_mapNode, _mapNodeParentRect);
                MapNode mapNode = nodeObject.GetComponent<MapNode>();
                _mapNodeArray[i][j] = mapNode;

                MapNodeData mapNodeData = layer.nodes[j];
                mapNode.SetMapNodeType(mapNodeData);
                mapNode.SetIcon(GetNodeSprite(mapNodeData.mapNodeType));
                if (mapNodeData.mapNodeType == MapNodeType.Elite && !HasDedicatedSprite(MapNodeType.Elite))
                    mapNode.SetEliteFrame();

                Button button = nodeObject.GetComponent<Button>();
                int capturedLayer = i;
                int capturedNode = j;

                if (button != null)
                {
                    mapNode._button = button;
                    button.onClick.RemoveAllListeners();
                    button.onClick.AddListener(() => OnNodeClicked(capturedLayer, capturedNode));
                }

                if (mapNodeData.mapNodeType == MapNodeType.Boss)
                    ((RectTransform)nodeObject.transform).sizeDelta *= _bossScale;

                // 左右晃動不能大到讓同層兩個可走節點的紅圈碰在一起
                int jitter = Mathf.Min(_mapSettings.mapNodeWidth / 8,
                    Mathf.Max(0, (_mapSettings.mapNodeWidth - MinNodeSpacing) / 2));
                int roomCross = offsetCross + Random.Range(-jitter, jitter);
                int roomAlong = offsetAlong;

                if (i != 0 && i != _mapSettings.layerCount - 1)
                {
                    roomAlong = offsetAlong + Random.Range(-_mapSettings.mapNodeHeight / 10, _mapSettings.mapNodeHeight / 10);
                }

                nodeObject.transform.localPosition = IsHorizontal
                    ? new Vector3(roomAlong, -roomCross)
                    : new Vector3(roomCross, roomAlong);
                nodeObject.SetActive(true);

                offsetCross += _mapSettings.mapNodeWidth;
            }

            offsetAlong += _mapSettings.mapNodeHeight;
        }
    }

    private void SetNodeLines()
    {
        var linesObject = new GameObject("MapLines", typeof(RectTransform), typeof(CanvasRenderer), typeof(MapLines));
        linesObject.layer = _mapNodeParentRect.gameObject.layer;

        // 撐滿內容區、支點跟內容區一樣，線的座標就能直接用節點的 localPosition
        RectTransform rect = (RectTransform)linesObject.transform;
        rect.SetParent(_mapNodeParentRect, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = _mapNodeParentRect.pivot;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        // 第一個 sibling = 畫在所有節點下面
        rect.SetAsFirstSibling();

        _mapLines = linesObject.GetComponent<MapLines>();
        _mapLines.raycastTarget = false;

        for (int i = 0; i < _mapGraphData.layers.Count - 1; i++)
        {
            for (int j = 0; j < _mapGraphData.layers[i].nodes.Count; j++)
            {
                foreach (int nextIndex in _mapGraphData.layers[i].nodes[j].nextLayerConnectedNodes)
                {
                    _lineViews.Add(new MapLineView { fromLayer = i, fromNode = j, toLayer = i + 1, toNode = nextIndex });
                }
            }
        }
    }

    /// <summary>目前這一關在地圖上的戰鬥圖示（普通、菁英、王）；不是戰鬥關就給普通怪的圖示。</summary>
    public Sprite CurrentBattleIcon
    {
        get
        {
            MapNodeType type = MapNodeType.Enemy;
            if (_progress != null && _progress.currentLayer >= 0 && _progress.currentNodeIndex >= 0)
            {
                MapNodeType current = _mapGraphData.layers[_progress.currentLayer].nodes[_progress.currentNodeIndex].mapNodeType;
                if (current == MapNodeType.Elite || current == MapNodeType.Boss)
                    type = current;
            }

            return GetNodeSprite(type);
        }
    }

    private Sprite GetNodeSprite(MapNodeType nodeType)
    {
        MapNodeSpriteSetting setting = _mapSettings.mapNodeSpriteSettings
            .FirstOrDefault(x => x.nodeType == nodeType);

        if (setting != null && setting.icon != null)
            return setting.icon;

        // 菁英還沒有專屬圖示時先借普通戰鬥的圖示（再由 MapNode 加紅框）
        if (nodeType == MapNodeType.Elite)
            return GetNodeSprite(MapNodeType.Enemy);

        return _mapSettings.defaultNodeSprite;
    }

    private bool HasDedicatedSprite(MapNodeType nodeType)
    {
        MapNodeSpriteSetting setting = _mapSettings.mapNodeSpriteSettings
            .FirstOrDefault(x => x.nodeType == nodeType);
        return setting != null && setting.icon != null;
    }

    private void InitializeProgress()
    {
        _progress = new MapProgressData();

        if (_mapGraphData == null || _mapGraphData.layers.Count == 0)
            return;

        for (int i = 0; i < _mapGraphData.layers[0].nodes.Count; i++)
        {
            _progress.unlockedNodes.Add(_progress.GetKey(0, i));
        }
    }

    private void RefreshNodeStates()
    {
        for (int i = 0; i < _mapNodeArray.Length; i++)
        {
            for (int j = 0; j < _mapNodeArray[i].Length; j++)
            {
                string key = _progress.GetKey(i, j);
                bool unlocked = IsOpen(i, j);
                bool completed = _progress.completedNodes.Contains(key);

                _mapNodeArray[i][j].SetState(unlocked, completed);
            }
        }

        RefreshLineStates();
    }

    private void OnNodeClicked(int layerIndex, int nodeIndex)
    {
        // 偷看地圖時節點不能選（按鈕已經停用，這裡再擋一次，程式直接觸發也不會重開節點）
        if (_nodeInteractionLocked) return;

        string key = _progress.GetKey(layerIndex, nodeIndex);

        if (!IsOpen(layerIndex, nodeIndex)) return;
        if (_progress.completedNodes.Contains(key)) return;

        _progress.currentLayer = layerIndex;
        _progress.currentNodeIndex = nodeIndex;

        LockOtherNodesInSameLayer(layerIndex, nodeIndex);
        RefreshNodeStates();

        MapNodeData selectedNode = _mapGraphData.layers[layerIndex].nodes[nodeIndex]; 
        GameFlowController.Instance.StartNode(selectedNode);
    }

    private void LockOtherNodesInSameLayer(int selectedLayer, int selectedNode)
    {
        for (int i = 0; i < _mapGraphData.layers[selectedLayer].nodes.Count; i++)
        {
            if (i == selectedNode) continue;

            string key = _progress.GetKey(selectedLayer, i);
            _progress.unlockedNodes.Remove(key);
        }
    }

    public void CompleteCurrentNode()
    {
        if (_progress == null) return;
        if (_progress.currentLayer < 0 || _progress.currentNodeIndex < 0) return;

        string currentKey = _progress.GetKey(_progress.currentLayer, _progress.currentNodeIndex);
        _progress.completedNodes.Add(currentKey);

        MapNodeData currentNodeData = _mapGraphData.layers[_progress.currentLayer].nodes[_progress.currentNodeIndex];

        int nextLayer = _progress.currentLayer + 1;
        if (nextLayer < _mapGraphData.layers.Count)
        {
            foreach (int nextIndex in currentNodeData.nextLayerConnectedNodes)
            {
                string nextKey = _progress.GetKey(nextLayer, nextIndex);
                _progress.unlockedNodes.Add(nextKey);
            }
        }

        RefreshNodeStates();
    }

    public void OpenMap()
    {
        if (_mapPanel != null)
            _mapPanel.SetActive(true);

        FocusProgress();
    }

    public void CloseMap()
    {
        if (_mapPanel != null)
            _mapPanel.SetActive(false);
    }

    public void ToggleMap()
    {
        if (_mapPanel == null)
            return;

        bool opening = !_mapPanel.activeSelf;
        _mapPanel.SetActive(opening);

        if (opening)
            FocusProgress();
    }

    // 節點面板呼叫「觀看當前地圖」時，暫時關閉節點按鈕互動，
    // 避免玩家在偷看地圖時誤觸目前節點（例如再次打開已開過的寶箱面板）。
    public void SetNodeInteractionEnabled(bool enabled)
    {
        _nodeInteractionLocked = !enabled;

        if (_mapNodeArray == null)
            return;

        if (enabled)
        {
            RefreshNodeStates();
            return;
        }

        for (int i = 0; i < _mapNodeArray.Length; i++)
        {
            for (int j = 0; j < _mapNodeArray[i].Length; j++)
            {
                MapNode node = _mapNodeArray[i][j];
                if (node != null && node._button != null)
                    node._button.interactable = false;
            }
        }
    }

    // ---- 教學 ----

    private bool IsOpen(int layer, int node) =>
        _progress.unlockedNodes.Contains(_progress.GetKey(layer, node)) && (_route == null || _route.Allows(layer, node));

    private bool IsSelectable(int layer, int node) =>
        IsOpen(layer, node) && !_progress.completedNodes.Contains(_progress.GetKey(layer, node));

    /// <summary>目前走到的層（還沒出發是 -1）</summary>
    public int CurrentLayer => _progress != null ? _progress.currentLayer : -1;

    public bool IsMapShown => _mapPanel != null && _mapPanel.activeInHierarchy;

    public bool IsCurrentNodeCompleted =>
        _progress != null && _progress.currentLayer >= 0
        && _progress.completedNodes.Contains(_progress.GetKey(_progress.currentLayer, _progress.currentNodeIndex));

    public RectTransform NodeRect(int layer, int node) => (RectTransform)_mapNodeArray[layer][node].transform;

    /// <summary>現在能點的節點</summary>
    public List<RectTransform> SelectableNodeRects()
    {
        var result = new List<RectTransform>();
        for (int i = 0; i < _mapNodeArray.Length; i++)
        {
            for (int j = 0; j < _mapNodeArray[i].Length; j++)
            {
                if (IsSelectable(i, j))
                    result.Add(NodeRect(i, j));
            }
        }

        return result;
    }

    /// <summary>教學結束或跳過：解除路線限制，還沒走到的教學戰換成一般戰鬥</summary>
    public void ReleaseTutorialRoute()
    {
        if (_route == null || _mapGraphData == null || _progress == null)
            return;

        _route = null;
        var generator = new MapGenerator(_mapSettings);
        for (int i = _progress.currentLayer + 1; i < _mapGraphData.layers.Count; i++)
        {
            foreach (MapNodeData node in _mapGraphData.layers[i].nodes)
            {
                if (TutorialRoute.IsTutorialBattle(node.contentId))
                    node.contentId = generator.PickNormalBattle(i);
            }
        }

        // 偷看地圖時節點維持不能點
        if (!_nodeInteractionLocked)
            RefreshNodeStates();
    }

    // ---- 進度提示 ----

    // 依目前進度決定每一條路線的樣式；走過和可以走的畫在未走的上面
    private void RefreshLineStates()
    {
        if (_progress == null || _mapLines == null)
            return;

        var idle = new List<MapLines.Line>();
        var active = new List<MapLines.Line>();

        foreach (MapLineView view in _lineViews)
        {
            LineState state = GetLineState(view);
            // 彎的方向由層和編號決定，重開地圖不會變，相鄰的線方向交錯
            float side = (view.fromLayer + view.fromNode + view.toNode) % 2 == 0 ? 1f : -1f;
            var line = new MapLines.Line
            {
                from = _mapNodeArray[view.fromLayer][view.fromNode].transform.localPosition,
                to = _mapNodeArray[view.toLayer][view.toNode].transform.localPosition,
                bend = _lineBend * side,
                fromClearance = LineClearance(view.fromLayer, view.fromNode),
                toClearance = LineClearance(view.toLayer, view.toNode),
                style = state == LineState.Traveled ? _walkedLine
                    : state == LineState.Available ? _availableLine
                    : _idleLine
            };
            (state == LineState.Idle ? idle : active).Add(line);
        }

        idle.AddRange(active);
        _mapLines.SetLines(idle);
    }

    private float LineClearance(int layer, int node)
    {
        bool selectable = IsSelectable(layer, node);
        if (_mapNodeArray[layer][node]._mapNodeType == MapNodeType.Boss)
            return selectable ? _bossSelectableLineClearance : _bossLineClearance;
        return selectable ? _selectableLineClearance : _lineClearance;
    }

    private LineState GetLineState(MapLineView line)
    {
        bool fromDone = _progress.completedNodes.Contains(_progress.GetKey(line.fromLayer, line.fromNode));
        if (!fromDone)
            return LineState.Idle;

        string toKey = _progress.GetKey(line.toLayer, line.toNode);
        bool toDone = _progress.completedNodes.Contains(toKey);
        bool toInProgress = _progress.currentLayer == line.toLayer && _progress.currentNodeIndex == line.toNode;
        if (toDone || toInProgress)
            return LineState.Traveled;

        return IsOpen(line.toLayer, line.toNode) ? LineState.Available : LineState.Idle;
    }

    // 把畫面捲到「目前進度」：還沒完成的可選節點所在的最前面一層；全走完就停在最後一層。
    // 這樣回到地圖時，玩家一眼就在目前位置，不用自己拖。
    private void FocusProgress()
    {
        if (!_autoFocusProgress || _progress == null || _mapNodeArray == null || _mapNodeParentRect == null)
            return;

        ScrollRect scrollRect = _mapNodeParentRect.GetComponentInParent<ScrollRect>();
        if (scrollRect == null || scrollRect.viewport == null || !scrollRect.gameObject.activeInHierarchy)
            return;

        // 地圖剛被打開，版面要先更新，才量得到正確的內容區與可視範圍大小
        Canvas.ForceUpdateCanvases();

        if (!TryGetProgressFocusPoint(out Vector2 focusPoint))
            return;

        Vector2 contentSize = _mapNodeParentRect.rect.size;
        Vector2 viewportSize = scrollRect.viewport.rect.size;
        Vector2 pivot = _mapNodeParentRect.pivot;

        _focusTween?.Kill();

        if (IsHorizontal)
        {
            float scrollable = contentSize.x - viewportSize.x;
            float distanceFromLeft = focusPoint.x + pivot.x * contentSize.x;
            float target = scrollable <= 0f ? 0f : Mathf.Clamp01((distanceFromLeft - viewportSize.x * 0.5f) / scrollable);
            _focusTween = _focusDuration > 0f
                ? scrollRect.DOHorizontalNormalizedPos(target, _focusDuration).SetEase(Ease.OutCubic).SetLink(scrollRect.gameObject)
                : null;
            if (_focusDuration <= 0f)
                scrollRect.horizontalNormalizedPosition = target;
        }
        else
        {
            float scrollable = contentSize.y - viewportSize.y;
            float distanceFromBottom = focusPoint.y + pivot.y * contentSize.y;
            float target = scrollable <= 0f ? 0f : Mathf.Clamp01((distanceFromBottom - viewportSize.y * 0.5f) / scrollable);
            _focusTween = _focusDuration > 0f
                ? scrollRect.DOVerticalNormalizedPos(target, _focusDuration).SetEase(Ease.OutCubic).SetLink(scrollRect.gameObject)
                : null;
            if (_focusDuration <= 0f)
                scrollRect.verticalNormalizedPosition = target;
        }
    }

    private bool TryGetProgressFocusPoint(out Vector2 point)
    {
        point = Vector2.zero;

        int focusLayer = _mapNodeArray.Length - 1;
        for (int i = 0; i < _mapNodeArray.Length; i++)
        {
            if (HasSelectableNode(i))
            {
                focusLayer = i;
                break;
            }
        }

        Vector2 sum = Vector2.zero;
        int count = 0;
        for (int j = 0; j < _mapNodeArray[focusLayer].Length; j++)
        {
            MapNode node = _mapNodeArray[focusLayer][j];
            if (node == null)
                continue;

            // 該層有可選節點時只看可選的，沒有（例如全走完）就取整層
            if (HasSelectableNode(focusLayer) && !IsSelectable(focusLayer, j))
                continue;

            sum += (Vector2)node.transform.localPosition;
            count++;
        }

        if (count == 0)
            return false;

        point = sum / count;
        return true;
    }

    private bool HasSelectableNode(int layer)
    {
        for (int j = 0; j < _mapNodeArray[layer].Length; j++)
        {
            if (IsSelectable(layer, j))
                return true;
        }

        return false;
    }

    // 回到起點：直向是最下面、橫向是最左邊
    private void ResetScrollPosition()
    {
        ScrollRect scrollRect = _mapNodeParentRect.GetComponentInParent<ScrollRect>();
        if (scrollRect == null)
            return;

        // 內容區剛改過大小，先讓版面更新完，再設定捲動位置才會對
        Canvas.ForceUpdateCanvases();

        if (IsHorizontal)
            scrollRect.horizontalNormalizedPosition = 0f;
        else
            scrollRect.verticalNormalizedPosition = 0f;
    }
}