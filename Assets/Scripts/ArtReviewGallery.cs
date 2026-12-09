// ArtReviewGallery.cs
// R44 独立建筑陈列场景：全部建筑类型 + C1/C3 候选，滚轮缩放/拖动平移/R 复位。
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>运行时生成建筑陈列：原版、C1、C3 同场对比；未制作的候选显示灰色缺失牌。</summary>
public class ArtReviewGallery : MonoBehaviour
{
    private static readonly Dictionary<string, string> KeyByChineseName = new Dictionary<string, string>
    {
        { "平房", "bungalow" }, { "高脚屋", "hut" }, { "鱼店", "shop" }, { "瞭望塔", "tower" }
    };

    private Camera cam;
    private static Sprite plaqueSprite;

    private void Start()
    {
        cam = Camera.main;
        if (cam == null)
        {
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            cam = camGo.AddComponent<Camera>();
            camGo.AddComponent<AudioListener>();
        }
        cam.orthographic = true;
        cam.orthographicSize = 8.5f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.93f, 0.90f, 0.83f);
        cam.transform.position = new Vector3(0f, 0f, -10f);

        var camController = cam.gameObject.GetComponent<ArtReviewGalleryCamera>();
        if (camController == null) camController = cam.gameObject.AddComponent<ArtReviewGalleryCamera>();
        camController.Home = cam.transform.position;
        camController.HomeSize = cam.orthographicSize;

        Build();
        BuildHud();
    }

    private void Build()
    {
        var db = Resources.Load<BuildingDatabase>("BuildingDatabase");
        if (db == null || db.allBuildings == null)
        {
            MakeText(transform, "找不到 BuildingDatabase", new Vector3(0f, 0f, 0f), 30f, 8f, 2f,
                TextAlignmentOptions.Center, 0.12f, Color.red);
            return;
        }

        var candidates = new List<BuildingData>();
        var others = new List<BuildingData>();
        foreach (var data in db.allBuildings)
        {
            if (data == null) continue;
            if (KeyByChineseName.ContainsKey(data.buildingName)) candidates.Add(data);
            else others.Add(data);
        }

        float top = 8f;
        MakeText(transform, "四栋候选建筑（原版 / C1 / C3）", new Vector3(0f, top, 0f), 22f, 12f, 1.2f,
            TextAlignmentOptions.Center, 0.13f, new Color(0.14f, 0.30f, 0.28f));
        float y = top - 2.4f;
        foreach (var data in candidates)
        {
            string key = KeyByChineseName[data.buildingName];
            MakeText(transform, $"{data.buildingName}（{data.name}）", new Vector3(-8.8f, y + 0.6f, 0f), 20f, 4f, 1f,
                TextAlignmentOptions.Left, 0.13f, new Color(0.29f, 0.23f, 0.18f));
            MakeCard(data, key, "original", -5.2f, y);
            MakeCard(data, key, "c1", 0f, y);
            MakeCard(data, key, "c3", 5.2f, y);
            y -= 5.0f;
        }

        float otherTop = y - 1.0f;
        MakeText(transform, "其余建筑（仅原版；C1 / C3 未制作）", new Vector3(0f, otherTop, 0f), 22f, 12f, 1.2f,
            TextAlignmentOptions.Center, 0.13f, new Color(0.14f, 0.30f, 0.28f));
        float rowY = otherTop - 2.4f;
        float[] xs = { -5.4f, -1.8f, 1.8f, 5.4f };
        for (int i = 0; i < others.Count; i++)
        {
            float x = xs[i % xs.Length];
            if (i > 0 && i % xs.Length == 0) rowY -= 5.4f;
            MakeOtherCard(others[i], x, rowY);
        }
    }

    private void MakeCard(BuildingData data, string key, string variant, float x, float y)
    {
        Sprite sprite;
        string version;
        string method;
        string status;
        Color color;
        if (variant == "original")
        {
            sprite = OriginalSprite(data);
            version = "原版";
            method = "游戏内置素材";
            status = "可评审";
            color = new Color(0.29f, 0.23f, 0.18f);
        }
        else
        {
            string prefix = variant;
            var tex = Resources.Load<Texture2D>("R43P3/" + prefix + "_" + key);
            sprite = tex != null ? Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height),
                new Vector2(0.5f, 0.0025f), 100f, 0, SpriteMeshType.FullRect) : null;
            version = variant.ToUpperInvariant();
            if (variant == "c1")
            {
                method = "Blender 模型 + FLUX 重绘 + 水彩合成";
                status = "已完成 · 候选";
                color = new Color(0.16f, 0.42f, 0.32f);
            }
            else
            {
                method = "SDXL ControlNet 重绘 + 投影回模型";
                status = "已完成 · 候选（对比度偏低）";
                color = new Color(0.25f, 0.34f, 0.52f);
            }
        }

        if (sprite == null)
        {
            MakePlaque(x, y + 0.7f, $"{version}\n未制作\n缺失");
        }
        else
        {
            var go = new GameObject("Card_" + data.name + "_" + version);
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(x, y + 0.7f, 0f);
            go.transform.localScale = PrefabScale(data);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingLayerID = SortingLayer.NameToID("Building");
            sr.sortingOrder = 0;
        }

        MakeText(transform,
            $"{version} · {data.buildingName}\n{method}\n状态：{status}",
            new Vector3(x, y - 1.05f, 0f), 15f, 4.6f, 2.2f,
            TextAlignmentOptions.Top, 0.13f, color);
    }

    private void MakeOtherCard(BuildingData data, float x, float y)
    {
        Sprite sprite = OriginalSprite(data);
        if (sprite != null)
        {
            var go = new GameObject("Card_" + data.name);
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(x - 0.6f, y + 0.7f, 0f);
            go.transform.localScale = PrefabScale(data);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingLayerID = SortingLayer.NameToID("Building");
        }
        else
        {
            MakePlaque(x - 0.6f, y + 0.7f, "原版\n缺失");
        }
        MakePlaque(x + 0.95f, y + 0.7f, "C1 / C3\n未制作\n缺失");
        MakeText(transform,
            $"{data.buildingName}\n原版 · 游戏内置\n状态：可评审\nC1 / C3：缺失",
            new Vector3(x, y - 1.25f, 0f), 12.5f, 3.8f, 2.6f,
            TextAlignmentOptions.Top, 0.125f, new Color(0.29f, 0.23f, 0.18f));
    }

    private static Sprite OriginalSprite(BuildingData data)
    {
        SpriteRenderer sr = OriginalRenderer(data);
        return sr != null ? sr.sprite : null;
    }

    private static SpriteRenderer OriginalRenderer(BuildingData data)
    {
        if (data == null || data.prefab == null) return null;
        var root = data.prefab.GetComponent<SpriteRenderer>();
        if (root != null && root.sprite != null) return root;
        foreach (var sr in data.prefab.GetComponentsInChildren<SpriteRenderer>(true))
            if (sr.gameObject.name != "InteractionBubble" && sr.sprite != null) return sr;
        return null;
    }

    private static Vector3 PrefabScale(BuildingData data)
    {
        SpriteRenderer sr = OriginalRenderer(data);
        return sr != null ? sr.transform.lossyScale : Vector3.one * 0.2f;
    }

    private void MakePlaque(float x, float y, string text)
    {
        if (plaqueSprite == null)
        {
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            var px = new Color32[64 * 64];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(196, 190, 180, 255);
            tex.SetPixels32(px);
            tex.Apply();
            plaqueSprite = Sprite.Create(tex, new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f), 100f);
        }
        var go = new GameObject("Missing");
        go.transform.SetParent(transform, false);
        go.transform.position = new Vector3(x, y, 0f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = plaqueSprite;
        sr.color = new Color(0.78f, 0.75f, 0.70f, 0.95f);
        sr.sortingLayerID = SortingLayer.NameToID("Building");
        MakeText(transform, text, new Vector3(x, y, -0.01f), 13f, 1.9f, 1.6f,
            TextAlignmentOptions.Center, 0.125f, new Color(0.33f, 0.30f, 0.27f));
    }

    private static TextMeshPro MakeText(Transform parent, string text, Vector3 position, float fontSize,
        float width, float height, TextAlignmentOptions alignment, float scale, Color color)
    {
        var go = new GameObject("Text");
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        go.transform.localScale = Vector3.one * scale;
        var tmp = go.AddComponent<TextMeshPro>();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.color = color;
        tmp.alignment = alignment;
        tmp.enableWordWrapping = true;
        tmp.overflowMode = TextOverflowModes.Overflow;
        if (UiKit.Font != null) tmp.font = UiKit.Font;
        // 尺寸是世界单位，TMP rect 是局部单位，必须先除以缩放
        bool left = alignment == TextAlignmentOptions.Left || alignment == TextAlignmentOptions.TopLeft;
        tmp.rectTransform.pivot = new Vector2(left ? 0f : 0.5f, 1f);
        tmp.rectTransform.sizeDelta = new Vector2(width / scale, height / scale);
        tmp.sortingLayerID = SortingLayer.NameToID("Building");
        tmp.sortingOrder = 100;
        return tmp;
    }

    private void BuildHud()
    {
        var canvasGo = new GameObject("GalleryHud", typeof(Canvas), typeof(CanvasScaler));
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        var bg = UiKit.CreateRect("Bar", canvas.transform);
        bg.anchorMin = bg.anchorMax = new Vector2(0f, 1f);
        bg.pivot = new Vector2(0f, 1f);
        bg.anchoredPosition = new Vector2(24f, -24f);
        bg.sizeDelta = new Vector2(760f, 104f);
        UiKit.AddImage(bg, UiKit.PanelSprite, new Color(0.973f, 0.945f, 0.886f, 0.92f));
        UiKit.CreateText(bg, "Title", "第十一日 · 建筑陈列", 34f, new Vector2(-240f, 22f),
            new Vector2(260f, 48f), UiKit.Ink, TextAlignmentOptions.Left);
        UiKit.CreateText(bg, "Hint", "R44 美术评审 · 滚轮缩放 · 左键拖动 · R 复位 · 缩小看全部", 20f, new Vector2(-118f, -22f),
            new Vector2(500f, 30f), new Color(0.38f, 0.32f, 0.26f, 0.85f), TextAlignmentOptions.Left);
    }
}

/// <summary>陈列场景相机：滚轮缩放、拖动平移、R 复位。</summary>
public class ArtReviewGalleryCamera : MonoBehaviour
{
    public Vector3 Home;
    public float HomeSize = 6.5f;
    private Camera cam;
    private Vector3 dragWorld;
    private bool dragging;

    private void Awake() { cam = GetComponent<Camera>(); }

    private void Update()
    {
        if (cam == null) return;
        float scroll = Input.mouseScrollDelta.y;
        if (Mathf.Abs(scroll) > 0.01f)
            cam.orthographicSize = Mathf.Clamp(cam.orthographicSize - scroll * 0.7f, 1.2f, 22f);

        if (Input.GetKeyDown(KeyCode.R))
        {
            cam.transform.position = Home;
            cam.orthographicSize = HomeSize;
        }

        float speed = cam.orthographicSize * 0.9f * Time.unscaledDeltaTime;
        Vector3 move = Vector3.zero;
        if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) move.x -= speed;
        if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) move.x += speed;
        if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) move.y += speed;
        if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) move.y -= speed;
        if (move != Vector3.zero) cam.transform.position += move;

        if (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(2))
        {
            dragging = true;
            dragWorld = cam.ScreenToWorldPoint(Input.mousePosition);
        }
        if (dragging && (Input.GetMouseButton(0) || Input.GetMouseButton(2)))
        {
            Vector3 now = cam.ScreenToWorldPoint(Input.mousePosition);
            cam.transform.position += dragWorld - now;
            dragWorld = now;
        }
        if (Input.GetMouseButtonUp(0) || Input.GetMouseButtonUp(2)) dragging = false;
    }
}
