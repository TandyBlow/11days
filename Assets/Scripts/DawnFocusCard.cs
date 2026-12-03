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
        // 放到底部空带，别挡住村里的房子和第一笔租金气泡
        card.anchoredPosition = new Vector2(0f, -300f);
        UiKit.AddImage(card, UiKit.PanelSprite, new Color(1f, 0.98f, 0.92f, 0.98f));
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
        // 卡上已经有“琪拉建议”，不再额外弹气泡，避免压住每日问候
        return instance;
    }

    private static void CreateFocusButton(RectTransform card, string label, DailyFocus focus, float x)
    {
        UiKit.CreateButton(card, label, new Vector2(190f, 64f), new Vector2(x, 0f),
            () => GameManager.Instance?.ChooseFocus(focus), 28f);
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
