// MusicCredits.cs
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>主菜单角落的素材鸣谢；CC BY 4.0 要求可查到的署名与许可链接。</summary>
public class MusicCredits : MonoBehaviour
{
    private Canvas canvas;
    private GameObject panel;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            if (scene.name != "MainMenu") return;
            var go = new GameObject("[MusicCredits]");
            go.AddComponent<MusicCredits>();
        };
        if (SceneManager.GetActiveScene().name == "MainMenu")
        {
            var go = new GameObject("[MusicCredits]");
            go.AddComponent<MusicCredits>();
        }
    }

    private void Start()
    {
        canvas = FindObjectOfType<Canvas>();
        if (canvas == null) return;
        var button = UiKit.CreateButton(canvas.transform, "素材鸣谢", new Vector2(176f, 42f),
            Vector2.zero, Toggle, 18f);
        var rt = (RectTransform)button.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(1f, 0f);
        rt.pivot = new Vector2(1f, 0f);
        rt.anchoredPosition = new Vector2(-28f, 24f);
    }

    private void Toggle()
    {
        if (panel != null)
        {
            panel.SetActive(!panel.activeSelf);
            return;
        }
        BuildPanel();
    }

    private void BuildPanel()
    {
        var root = UiKit.CreateRect("CreditsPanel", canvas.transform);
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = Vector2.zero;
        root.offsetMax = Vector2.zero;
        panel = root.gameObject;

        var dim = UiKit.AddImage(root, null, new Color(0.03f, 0.03f, 0.04f, 0.78f));
        dim.raycastTarget = true;

        var card = UiKit.CreateRect("Card", root);
        card.sizeDelta = new Vector2(1180f, 620f);
        UiKit.AddImage(card, UiKit.PanelSprite, new Color(1f, 0.98f, 0.93f, 0.98f));

        UiKit.CreateText(card, "Title", "素材鸣谢", 40f, new Vector2(0f, 240f),
            new Vector2(800f, 60f), UiKit.Ink);

        const string body =
            "音乐\n" +
            "Dreamy Flashback · Floating Cities · Darkest Child\n" +
            "Five Armies · Heartbreaking · Virtutes Instrumenti\n" +
            "作曲：Kevin MacLeod（incompetech.com）\n" +
            "授权：Creative Commons Attribution 4.0\n" +
            "https://creativecommons.org/licenses/by/4.0/\n\n" +
            "环境声与音效\n" +
            "本项目程序化生成（Tools/audio_gen.py）\n\n" +
            "字体：MaoKenZhuYuanTi";
        var text = UiKit.CreateText(card, "Body", body, 24f, new Vector2(0f, -10f),
            new Vector2(1040f, 430f), new Color(0.26f, 0.22f, 0.18f));
        text.lineSpacing = 10f;

        var close = UiKit.CreateButton(card, "关闭", new Vector2(220f, 60f), new Vector2(0f, -250f), Toggle, 24f);
        var label = close.GetComponentInChildren<TextMeshProUGUI>();
        if (label != null) label.color = UiKit.Ink;
    }
}
