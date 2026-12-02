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
        root.sizeDelta = new Vector2(660f, 210f);
        UiKit.AddImage(root, UiKit.PanelSprite, new Color(1f, 0.98f, 0.92f, 0.98f), true);
        title = UiKit.CreateText(root, "Title", "种点什么？", 30f, new Vector2(0f, 66f),
            new Vector2(400f, 40f), UiKit.Ink);

        for (int i = 0; i < CropTable.All.Length; i++)
        {
            CropTable.Crop crop = CropTable.All[i];
            float x = -220f + i * 220f;
            int index = i;
            var card = UiKit.CreateRect("Crop_" + crop.Name, root);
            card.anchoredPosition = new Vector2(x, -6f);
            card.sizeDelta = new Vector2(198f, 132f);
            var img = UiKit.AddImage(card, UiKit.PanelSprite, new Color(1f, 0.99f, 0.95f, 1f), true);
            var btn = card.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            var colors = btn.colors;
            colors.highlightedColor = new Color(0.94f, 1f, 0.96f);
            colors.pressedColor = new Color(0.86f, 0.94f, 0.88f);
            btn.colors = colors;
            btn.onClick.AddListener(() => Choose(index));
            card.gameObject.AddComponent<UiSound>();

            var icon = UiKit.CreateRect("Icon", card);
            icon.anchoredPosition = new Vector2(0f, 30f);
            icon.sizeDelta = new Vector2(62f, 62f);
            var iconImg = UiKit.AddImage(icon, Resources.Load<Sprite>(crop.Icon), Color.white);
            iconImg.preserveAspect = true;

            UiKit.CreateText(card, "Name", crop.Name, 26f, new Vector2(0f, -16f),
                new Vector2(160f, 32f), UiKit.Ink);
            UiKit.CreateText(card, "Info", $"{crop.Seconds:0}秒 · +{crop.Goods}货", 20f, new Vector2(0f, -48f),
                new Vector2(180f, 26f), new Color(0.45f, 0.39f, 0.32f));
        }
        root.gameObject.SetActive(false);
    }

    private void Open(BuildingInstance farm)
    {
        target = farm;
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
        local.y = Mathf.Clamp(local.y + 120f, -half.y + 120f, half.y - 120f);
        root.anchoredPosition = local;
    }

    private void Choose(int index)
    {
        target?.PlantCrop(index);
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
