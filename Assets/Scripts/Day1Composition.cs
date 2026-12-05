using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>经营界面三套镜头构图；HUD 排布交给 HudSkin19。</summary>
public class Day1Composition : MonoBehaviour
{
    public static int Layout { get; private set; }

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
        kira = FindObjectOfType<KiraController>();
        fountain = FindObjectOfType<FountainController>();

        Camera cam = Camera.main;
        if (cam == null) return;
        if (fountain != null) fountain.transform.localScale = Vector3.one * 0.08f;
        if (kira != null)
        {
            float kiraScale = 0.56f;
            KiraIdle.LayoutScale = kiraScale;
            KiraIdle.LayoutOffset = new Vector2(Layout == 1 ? -30f : 6f, Layout == 1 ? -40f : -20f);
        }

        if (Layout == 0)
        {
            // 把可建造区中心 (3.03,-0.10) 放进 Kira/HUD 之间的安全框中心
            cam.orthographicSize = 3.75f;
            cam.transform.position = new Vector3(1.97f, 0.40f, -10f);
        }
        else if (Layout == 1)
        {
            cam.orthographicSize = 5.0f;
            cam.transform.position = new Vector3(0.35f, 0.35f, -10f);
        }
        else
        {
            cam.orthographicSize = 4.15f;
            cam.transform.position = new Vector3(1.25f, 0.05f, -10f);
        }
    }

    private IEnumerator Start()
    {
        yield return new WaitForSeconds(1.2f);
        Apply(Layout);
    }
}
