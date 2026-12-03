// DawnFocusCard.cs
using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>晨间镇务焦点卡：三个方向选一个，8 秒未选按超时跳过。</summary>
public class DawnFocusCard : MonoBehaviour
{
    private static DawnFocusCard instance;
    private RectTransform root;
    private CanvasGroup group;

    public static DawnFocusCard Show(int day, DailyFocus recommended)
    {
        if (instance != null) instance.Close();
        UIManager ui = UIManager.Instance;
        Transform parent = ui != null ? ui.InGameUIParent : null;
        if (parent == null)
        {
            Canvas canvas = FindObjectOfType<Canvas>();
            if (canvas == null) return null;
            parent = canvas.transform;
        }

        RectTransform card = UiKit.CreateRect("DawnFocusCard", parent);
        card.sizeDelta = new Vector2(720f, 220f);
        card.anchoredPosition = new Vector2(60f, -100f);
        UiKit.AddImage(card, UiKit.PanelSprite, new Color(1f, 0.98f, 0.92f, 0.98f), true);
        CanvasGroup cardGroup = card.gameObject.AddComponent<CanvasGroup>();

        UiKit.CreateText(card, "Title", $"第 {day} 天的镇务焦点", 32f, new Vector2(0f, 78f),
            new Vector2(520f, 42f), UiKit.Ink);
        UiKit.CreateText(card, "Hint",
            $"选一个方向，今天它会更快；{GameManager.DawnChoiceSeconds:0} 秒后自动跳过。", 21f,
            new Vector2(0f, 44f), new Vector2(660f, 30f), new Color(0.45f, 0.39f, 0.32f));

        CreateFocusButton(card, "农田", DailyFocus.Farm, -230f);
        CreateFocusButton(card, "商铺", DailyFocus.Shop, 0f);
        CreateFocusButton(card, "建造", DailyFocus.Build, 230f);

        TextMeshProUGUI kira = UiKit.CreateText(card, "Kira", "琪拉建议：" + GameManager.FocusName(recommended),
            23f, new Vector2(0f, -76f), new Vector2(520f, 30f), new Color(0.2f, 0.5f, 0.42f));
        kira.enableWordWrapping = false;

        instance = card.gameObject.AddComponent<DawnFocusCard>();
        instance.root = card;
        instance.group = cardGroup;
        instance.StartCoroutine(instance.Announce(recommended));
        return instance;
    }

    private static void CreateFocusButton(RectTransform card, string label, DailyFocus focus, float x)
    {
        UiKit.CreateButton(card, label, new Vector2(190f, 64f), new Vector2(x, 0f),
            () => GameManager.Instance?.ChooseFocus(focus), 28f);
    }

    private IEnumerator Announce(DailyFocus recommended)
    {
        // 延后到 Start 之后再让琪拉说话
        yield return new WaitForSecondsRealtime(0.2f);
        if (KiraController.Instance == null) yield break;
        KiraController.Instance.ShowComment(RecommendLine(recommended), 3.6f);
    }

    private static string RecommendLine(DailyFocus focus)
    {
        switch (focus)
        {
            case DailyFocus.Farm: return "今天多看着农田。货不够，店再多也卖不动。";
            case DailyFocus.Shop: return "今天让店铺转起来。货堆着，不会自己变成钱。";
            case DailyFocus.Build: return "今天该动土了。钱留在手里，岛不会自己长大。";
            default: return "今天先稳一稳。";
        }
    }

    private void Update()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || !gm.DawnChoicePending || gm.CurrentState == GameState.Finale)
        {
            Close();
            return;
        }
        // 暂停/设置面板打开时让位，组件保持激活以便恢复
        if (group != null)
        {
            bool visible = Time.timeScale > 0f;
            group.alpha = visible ? 1f : 0f;
            group.blocksRaycasts = visible;
            group.interactable = visible;
        }
    }

    private void Close()
    {
        if (instance == this) instance = null;
        if (root != null) Destroy(root.gameObject);
        else Destroy(gameObject);
    }
}
