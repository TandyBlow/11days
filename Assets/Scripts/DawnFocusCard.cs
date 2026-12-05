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
        card.sizeDelta = new Vector2(780f, 256f);
        // 放到底部空带，别挡住村里的房子和第一笔租金气泡
        card.anchoredPosition = new Vector2(0f, -300f);
        UiKit.AddImage(card, UiKit.PanelSprite, new Color(1f, 0.98f, 0.92f, 0.98f));
        CanvasGroup cardGroup = card.gameObject.AddComponent<CanvasGroup>();

        UiKit.CreateText(card, "Title", $"第 {day} 天的镇务方案", 32f, new Vector2(0f, 96f),
            new Vector2(560f, 42f), UiKit.Ink);
        UiKit.CreateText(card, "Hint",
            $"三选一：收益与代价同时生效；{GameManager.DawnChoiceSeconds:0} 秒后自动跳过。", 21f,
            new Vector2(0f, 60f), new Vector2(720f, 30f), new Color(0.45f, 0.39f, 0.32f));

        // 效果行去掉空格与斜杠两侧留白，避免 720p 下“-25%”被拆行
        CreateFocusButton(card, "农田\n作物+40%/商铺-25%", DailyFocus.Farm, -260f);
        CreateFocusButton(card, "商铺\n销售+40%/作物-25%", DailyFocus.Shop, 0f);
        CreateFocusButton(card, "建造\n造价-20%/产销-20%", DailyFocus.Build, 260f);

        string line = recommended == DailyFocus.Shop
            ? "琪拉建议：开市。钱先落袋，田里慢一点没关系。"
            : recommended == DailyFocus.Farm
                ? "琪拉建议：下田。粮食稳了，镇子才稳。"
                : "琪拉建议：动土。今天盖得便宜。";
        TextMeshProUGUI kira = UiKit.CreateText(card, "Kira", line,
            21f, new Vector2(0f, -96f), new Vector2(720f, 30f), new Color(0.2f, 0.5f, 0.42f));
        kira.enableWordWrapping = false;

        instance = card.gameObject.AddComponent<DawnFocusCard>();
        instance.root = card;
        instance.group = cardGroup;
        // 卡上已经有“琪拉建议”，不再额外弹气泡，避免压住每日问候
        return instance;
    }

    private static void CreateFocusButton(RectTransform card, string label, DailyFocus focus, float x)
    {
        UiKit.CreateButton(card, label, new Vector2(240f, 80f), new Vector2(x, -6f),
            () => GameManager.Instance?.ChooseFocus(focus), 20f);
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
