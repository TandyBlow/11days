using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

/// <summary>Day 1 视觉总控：cel 材质、镜头构图、暖光/暗角与三套配色方案。</summary>
public class Day1ArtDirector : MonoBehaviour
{
    public static int Profile { get; private set; }

    private Camera cam;
    private Image grade;
    private Image vignette;
    private Image sun;
    private Canvas canvas;
    private Day1ColorGrade colorGrade;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            if (scene.name != "SampleScene") return;
            var go = new GameObject("[Day1ArtDirector]");
            go.AddComponent<Day1ArtDirector>();
        };
        if (SceneManager.GetActiveScene().name == "SampleScene")
        {
            var go = new GameObject("[Day1ArtDirector]");
            go.AddComponent<Day1ArtDirector>();
        }
    }

    private void Start()
    {
        cam = Camera.main;
        if (cam != null)
        {
            colorGrade = cam.GetComponent<Day1ColorGrade>();
            if (colorGrade == null) colorGrade = cam.gameObject.AddComponent<Day1ColorGrade>();
        }
        BuildOverlay();
        Apply(0);
    }

    public static void SetProfile(int index)
    {
        var director = FindObjectOfType<Day1ArtDirector>();
        if (director != null) director.Apply(index);
        else Day1CelSprite.ApplyProfile(index);
    }

    public void Apply(int index)
    {
        Profile = Mathf.Clamp(index, 0, 2);
        Day1CelSprite.ApplyProfile(Profile);
        if (colorGrade != null) colorGrade.SetProfile(Profile);

        if (cam != null)
        {
            // 村庄在画面右半侧，镜头略向右上，给琪拉留出左侧空间
            cam.orthographicSize = Profile == 1 ? 4.30f : (Profile == 2 ? 4.45f : 4.40f);
            Vector3 p = cam.transform.position;
            p.x = Profile == 2 ? 0.70f : 0.55f;
            p.y = Profile == 2 ? 0.55f : 0.35f;
            cam.transform.position = p;
        }

        if (grade != null)
        {
            if (Profile == 1) grade.color = new Color(1f, 0.83f, 0.68f, 0.030f);
            else if (Profile == 2) grade.color = new Color(0.34f, 0.42f, 0.72f, 0.060f);
            else grade.color = new Color(1f, 0.82f, 0.60f, 0.016f);
        }
        if (vignette != null)
        {
            vignette.color = Profile == 2
                ? new Color(0.10f, 0.10f, 0.22f, 0.34f)
                : new Color(0.16f, 0.13f, 0.10f, 0.12f);
        }
        if (sun != null)
        {
            sun.color = Profile == 2
                ? new Color(1f, 0.62f, 0.42f, 0.09f)
                : new Color(1f, 0.88f, 0.62f, 0.10f);
        }
    }

    private void BuildOverlay()
    {
        var go = new GameObject("[Day1Grade]", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        go.transform.SetParent(transform, false);
        canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = -10;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        grade = MakeFullScreen("WarmGrade", Color.clear, null);
        sun = MakeFullScreen("SunBloom", Color.clear, RadialSprite(256, 2.2f));
        var rt = sun.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0.15f, 0.85f);
        rt.anchoredPosition = new Vector2(120f, -80f);
        rt.sizeDelta = new Vector2(1600f, 1600f);

        vignette = MakeFullScreen("Vignette", Color.white, VignetteSprite(256));
        grade.raycastTarget = false;
        sun.raycastTarget = false;
        vignette.raycastTarget = false;
    }

    private Image MakeFullScreen(string name, Color color, Sprite sprite)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(canvas.transform, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        var img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private static Sprite RadialSprite(int size, float power)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[size * size];
        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(half, half)) / half;
            float a = Mathf.Clamp01(1f - d);
            px[y * size + x] = new Color(1f, 1f, 1f, Mathf.Pow(a, power));
        }
        tex.SetPixels32(px);
        tex.Apply(false, false);
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    private static Sprite VignetteSprite(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[size * size];
        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = (x + 0.5f - half) / half;
            float dy = (y + 0.5f - half) / half;
            float d = Mathf.Sqrt(dx * dx * 0.75f + dy * dy) / 1.25f;
            float a = Mathf.SmoothStep(0.42f, 1f, d) * 0.9f;
            px[y * size + x] = new Color(1f, 1f, 1f, a);
        }
        tex.SetPixels32(px);
        tex.Apply(false, false);
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }
}
