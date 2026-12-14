// CropPicker.cs
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>点击空农田时弹出的作物选择条。</summary>
public class CropPicker : MonoBehaviour
{
    private static CropPicker instance;
    private Canvas canvas;
    private Transform hudParent;
    private RectTransform root;
    private RectTransform dimRect;
    private BuildingInstance target;
    private TextMeshProUGUI title;

    public static bool IsOpen => instance != null && instance.root != null && instance.root.gameObject.activeSelf;

    public static void Show(BuildingInstance farm)
    {
        if (instance == null)
        {
            UIManager ui = UIManager.Instance;
            var canvas = ui != null && ui.MainCanvas != null ? ui.MainCanvas : FindObjectOfType<Canvas>();
            if (canvas == null) return;
            var go = new GameObject("[CropPicker]");
            go.transform.SetParent(canvas.transform, false);
            instance = go.AddComponent<CropPicker>();
            instance.canvas = canvas;
            instance.hudParent = ui != null ? ui.InGameUIParent : canvas.transform;
            instance.Build();
        }
        instance.Open(farm);
    }

    private void Build()
    {
        Transform parent = hudParent != null ? hudParent : canvas.transform;
        var dim = UiKit.CreateRect("Dim", parent);
        dim.anchorMin = Vector2.zero;
        dim.anchorMax = Vector2.one;
        dim.offsetMin = Vector2.zero;
        dim.offsetMax = Vector2.zero;
        var dimImg = UiKit.AddImage(dim, null, new Color(0f, 0f, 0f, 0.22f), true);
        var dimButton = dim.gameObject.AddComponent<Button>();
        dimButton.transition = Selectable.Transition.None;
        dimButton.onClick.AddListener(Close);
        dim.gameObject.SetActive(false);
        dimRect = dim;

        root = UiKit.CreateRect("CropPanel", parent);
        root.sizeDelta = new Vector2(660f, 268f);
        Image panelBg = UiKit.AddImage(root, TownSkin.Panel, Color.white, true);
        panelBg.type = Image.Type.Sliced;
        title = TownSkin.MakeText(root, "Title", "种点什么？", 28f, new Vector2(0f, 96f),
            new Vector2(400f, 40f), TownSkin.Text, TextAlignmentOptions.Center);

        for (int i = 0; i < CropTable.All.Length; i++)
        {
            CropTable.Crop crop = CropTable.All[i];
            float x = -220f + i * 220f;
            int index = i;
            var card = UiKit.CreateRect("Crop_" + crop.Name, root);
            card.anchoredPosition = new Vector2(x, -14f);
            card.sizeDelta = new Vector2(198f, 170f);
            var img = UiKit.AddImage(card, TownSkin.Card, Color.white, true);
            img.type = Image.Type.Sliced;
            var btn = card.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.highlightedColor = new Color(1.14f, 1.18f, 1.22f);
            colors.pressedColor = new Color(0.84f, 0.92f, 1f);
            btn.colors = colors;
            btn.onClick.AddListener(() => Choose(index));
            card.gameObject.AddComponent<UiSound>();

            var icon = UiKit.CreateRect("Icon", card);
            icon.anchoredPosition = new Vector2(0f, 44f);
            icon.sizeDelta = new Vector2(58f, 58f);
            var iconImg = UiKit.AddImage(icon, Resources.Load<Sprite>(crop.Icon), Color.white);
            iconImg.preserveAspect = true;

            TownSkin.MakeText(card, "Name", crop.Name, 24f, new Vector2(0f, -8f),
                new Vector2(160f, 32f), TownSkin.Text, TextAlignmentOptions.Center);
            var info = TownSkin.MakeText(card, "Info",
                $"{crop.Seconds:0} 秒 · {EconomyMath.FarmGoodsPerMinute(crop):0} 货/分\n{crop.Goods} 货/次",
                17f, new Vector2(0f, -46f), new Vector2(186f, 42f),
                TownSkin.Muted, TextAlignmentOptions.Center, false);
            info.lineSpacing = 0f;
        }
        root.gameObject.SetActive(false);
    }

    private void Open(BuildingInstance farm)
    {
        target = farm;
        if (title != null)
            title.text = farm.CurrentState == BuildingInstance.BuildingState.waiting ? "换种什么？" : "种点什么？";
        FindObjectOfType<BuildMenuUI>()?.CloseMenuIfOpen();
        if (dimRect != null) dimRect.gameObject.SetActive(true);
        root.gameObject.SetActive(true);
        root.SetAsLastSibling();
        PositionNear(farm);
    }

    private void PositionNear(BuildingInstance farm)
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        Vector3 screen = cam.WorldToScreenPoint(farm.transform.position + Vector3.up * 0.6f);
        var parentRect = (RectTransform)root.parent;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRect, screen, null, out Vector2 local))
            local = Vector2.zero;
        Vector2 half = parentRect.rect.size * 0.5f;
        local.x = Mathf.Clamp(local.x, -half.x + 340f, half.x - 340f);
        // 面板高 268，留 140 避免顶边出屏
        local.y = Mathf.Clamp(local.y + 120f, -half.y + 140f, half.y - 140f);
        root.anchoredPosition = local;
    }

    private void Choose(int index)
    {
        target?.SwitchCrop(index);
        Close();
    }

    private void Close()
    {
        if (root != null) root.gameObject.SetActive(false);
        if (dimRect != null) dimRect.gameObject.SetActive(false);
        target = null;
    }

    private void Update()
    {
        if (root == null || !root.gameObject.activeSelf) return;
        GameManager gm = GameManager.Instance;
        if (gm == null || gm.CurrentState != GameState.Normal || Time.timeScale <= 0f) Close();
    }
}
