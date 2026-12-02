using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

/// <summary>经营界面三套构图：镜头、琪拉尺寸、喷泉比例与 HUD 排布。</summary>
public class Day1Composition : MonoBehaviour
{
    public static int Layout { get; private set; }

    private Canvas canvas;
    private Transform panel;
    private KiraController kira;
    private FountainController fountain;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            if (scene.name == "SampleScene") new GameObject("[Day1Composition]").AddComponent<Day1Composition>();
        };
        if (SceneManager.GetActiveScene().name == "SampleScene")
            new GameObject("[Day1Composition]").AddComponent<Day1Composition>();
    }

    public static void SetLayout(int index)
    {
        var c = FindObjectOfType<Day1Composition>();
        if (c != null) c.Apply(index);
    }

    public void Apply(int index)
    {
        Layout = Mathf.Clamp(index, 0, 2);
        if (canvas == null)
        {
            var ui = UIManager.Instance;
            if (ui == null || ui.MainCanvas == null) return;
            canvas = ui.MainCanvas;
            panel = canvas.transform.Find("mama/Panel");
        }
        kira = FindObjectOfType<KiraController>();
        fountain = FindObjectOfType<FountainController>();

        Camera cam = Camera.main;
        if (cam == null) return;
        if (fountain != null) fountain.transform.localScale = Vector3.one * 0.10f;
        if (kira != null)
        {
            float kiraScale = Layout == 1 ? 0.66f : (Layout == 2 ? 0.70f : 0.75f);
            KiraIdle.LayoutScale = kiraScale;
            KiraIdle.LayoutOffset = new Vector2(Layout == 1 ? -30f : 6f, Layout == 1 ? -40f : -20f);
        }

        if (Layout == 0)
        {
            cam.orthographicSize = 3.75f;
            cam.transform.position = new Vector3(0.55f, -0.05f, -10f);
            Move("Day_icon", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -16f), new Vector2(300f, 206f));
            Move("Day_text", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(58f, -50f), new Vector2(150f, 120f));
            SetResourcesTopCenter();
            Move("PopulationChip", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-120f, -24f), new Vector2(180f, 70f));
            Move("ObjectiveCard", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -118f), new Vector2(640f, 62f));
        }
        else if (Layout == 1)
        {
            cam.orthographicSize = 5.0f;
            cam.transform.position = new Vector3(0.35f, 0.35f, -10f);
            Move("Day_icon", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-16f, -16f), new Vector2(280f, 194f));
            Move("Day_text", new Vector2(1f, 1f), new Vector2(0f, 0.5f), new Vector2(-250f, -52f), new Vector2(140f, 60f));
            SetResourcesTopLeft(-70f);
            Move("PopulationChip", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-70f, -230f), new Vector2(180f, 70f));
            Move("ObjectiveCard", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -120f), new Vector2(640f, 62f));
            Move("PauseButton", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-300f, -24f), new Vector2(78f, 78f));
        }
        else
        {
            cam.orthographicSize = 4.15f;
            cam.transform.position = new Vector3(1.25f, 0.05f, -10f);
            Move("Day_icon", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -16f), new Vector2(300f, 206f));
            Move("Day_text", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(58f, -50f), new Vector2(150f, 120f));
            SetResourcesTopLeft(-250f);
            Move("PopulationChip", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-120f, -24f), new Vector2(180f, 70f));
            Move("ObjectiveCard", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 370f), new Vector2(640f, 62f));
        }
    }

    private void SetResourcesTopCenter()
    {
        Move("MoneyPill", new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-120f, -66f), new Vector2(320f, 88f));
        Move("GoodsPill", new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(420f, -66f), new Vector2(320f, 88f));
        Move("Money_icon", new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-240f, -38f), new Vector2(64f, 64f));
        Move("Goods_icon", new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(300f, -38f), new Vector2(64f, 64f));
        Move("Money_text", new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-112f, -40f), new Vector2(170f, 46f));
        Move("Goods_text", new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(428f, -40f), new Vector2(170f, 46f));
        Move("MoneyLabel", new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-112f, -78f), new Vector2(150f, 24f));
        Move("GoodsLabel", new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(428f, -78f), new Vector2(150f, 24f));
    }

    private void SetResourcesTopLeft(float top)
    {
        Move("MoneyPill", new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(22f, top), new Vector2(300f, 84f));
        Move("GoodsPill", new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(22f, top - 100f), new Vector2(300f, 84f));
        Move("Money_icon", new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(40f, top + 8f), new Vector2(56f, 56f));
        Move("Goods_icon", new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(40f, top - 92f), new Vector2(56f, 56f));
        Move("Money_text", new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(108f, top + 14f), new Vector2(190f, 44f));
        Move("Goods_text", new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(108f, top - 86f), new Vector2(190f, 44f));
        Move("MoneyLabel", new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(108f, top - 20f), new Vector2(150f, 22f));
        Move("GoodsLabel", new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(108f, top - 120f), new Vector2(150f, 22f));
    }

    private IEnumerator Start()
    {
        // 等 Day1UiSkin 先完成布局，再按当前方案覆盖
        yield return new WaitForSeconds(2.2f);
        Apply(Layout);
    }

    private void Move(string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        Transform t = Find(panel, name);
        if (t == null) t = Find(canvas.transform, name);
        if (t == null) return;
        var rt = (RectTransform)t;
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    private static Transform Find(Transform root, string name)
    {
        if (root == null) return null;
        if (root.name == name) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = Find(root.GetChild(i), name);
            if (found != null) return found;
        }
        return null;
    }
}
