using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class MapNode : MonoBehaviour
{
    public int layerIndex;
    public int nodeIndex;
    public Image _image;
    public MapNodeType _mapNodeType;
    public List<int> nextLayerConnectedNodes = new();
    public Button _button;
    public bool isUnlocked;
    public bool isCompleted;
    // 這些類型的節點即使還不能選，外觀也和可選節點一樣（純白、不套用按鈕的半透明停用色）。
    // 只影響顯示，能不能點、解鎖、完成的流程都照原本的設定。目前只有休息區；商店不在內。
    // 刻意寫成程式碼常數而不是 Inspector 欄位：欄位會被 Unity 序列化進編輯器記憶體，
    // 改預設值時舊的值可能還殘留，造成「改了程式但畫面沒變」。要增減類型直接改這裡。
    private static readonly MapNodeType[] AlwaysClearTypes = { MapNodeType.Rest };

    /// <summary>這個節點的外觀是否要和可選節點一樣（休息區）；只影響顯示</summary>
    public bool IsAlwaysClear => System.Array.IndexOf(AlwaysClearTypes, _mapNodeType) >= 0;

    private void Awake()
    {
        BuildIcon();

        // 可點提示、完成標記、名稱提示都由這個元件負責（預設版本，不用改 prefab）
        if (GetComponent<MapNodeEffects>() == null)
            gameObject.AddComponent<MapNodeEffects>();
    }

    // 地圖面板關著時生成的節點，Awake 要到打開才會跑，所以誰先用到圖示誰就建立。
    // 節點下面還要墊底圖和紅圈，子物件只能畫在父物件上面，所以圖示移到子物件；
    // 自己身上的 Image 變透明，只負責接點擊
    private void BuildIcon()
    {
        if (_image == null || _image.gameObject != gameObject)
            return;

        GameObject go = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        go.layer = gameObject.layer;
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(transform, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        Image icon = go.GetComponent<Image>();
        icon.sprite = _image.sprite;
        icon.raycastTarget = false;

        _image.color = Color.clear;
        _image = icon;
    }

    public void SetMapNodeType(MapNodeData mapNodeData)
    {
        layerIndex = mapNodeData.layerIndex;
        nodeIndex = mapNodeData.nodeIndex;
        _mapNodeType = mapNodeData.mapNodeType;
        nextLayerConnectedNodes = new List<int>(mapNodeData.nextLayerConnectedNodes);
    }

    public void SetIcon(Sprite iconSprite)
    {
        BuildIcon();
        if (_image == null) return;

        _image.sprite = iconSprite;
        _image.enabled = iconSprite != null;
    }
    /// <summary>
    /// 在圖示外加一圈紅框（沿著圖案輪廓）。菁英節點還沒有專屬圖示時，用普通戰鬥圖示加這個區分；
    /// 組員畫好專屬圖示後，不再呼叫它就好。
    /// </summary>
    public void SetEliteFrame()
    {
        BuildIcon();
        if (_image == null || _image.GetComponent<UnityEngine.UI.Outline>() != null)
            return;

        UnityEngine.UI.Outline outline = _image.gameObject.AddComponent<UnityEngine.UI.Outline>();
        outline.effectColor = new Color(0.9f, 0.1f, 0.1f, 1f);
        outline.effectDistance = new Vector2(5f, 5f);
        outline.useGraphicAlpha = true;
    }

    public void SetState(bool unlocked, bool completed)
    {
        isUnlocked = unlocked;
        isCompleted = completed;

        if (_button != null)
        {
            _button.interactable = unlocked && !completed;
            ApplyButtonTint();
        }

        RefreshVisual();
    }
    // 按鈕的停用色（預設半透明灰）會疊在圖案上，換成純白；透明度只由 RefreshVisual 決定
    private void ApplyButtonTint()
    {
        ColorBlock colors = _button.colors;
        colors.disabledColor = Color.white;
        _button.colors = colors;
    }

    private void RefreshVisual()
    {
        BuildIcon();
        if (_image == null) return;

        // 走過（原色，另外蓋叉叉）、可以走、休息區：原色；未開放：淡一些
        _image.color = isCompleted || isUnlocked || IsAlwaysClear ? Color.white : new Color(1f, 1f, 1f, 0.7f);
    }
}

public enum MapNodeType
{
    None,
    Enemy,
    Shop,
    Treasure,
    Event,
    Rest,
    Boss,
    // 加在最後面：設定檔裡存的是數字，插在中間會讓舊資料全部錯位
    Elite
}