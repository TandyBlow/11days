using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using MobileUIR5;

// 存档失败重试 / 读档恢复提示 / 双档损坏阻断的全局模态框
public static class SaveDialog
{
    public class Option
    {
        public string label;
        public bool primary;
        public Action onClick;
    }

    private static GameObject root;
    private static TextMeshProUGUI titleText;
    private static TextMeshProUGUI messageText;
    private static readonly List<Button> buttons = new List<Button>();

    public static bool Visible { get { return root != null; } }
    public static string Title { get { return titleText != null ? titleText.text : ""; } }
    public static string Message { get { return messageText != null ? messageText.text : ""; } }

    public static Option Button(string label, bool primary, Action onClick)
    {
        return new Option { label = label, primary = primary, onClick = onClick };
    }

    public static void Show(string title, string message, Option[] options)
    {
        Hide();
        root = Build(title, message, options);
        if (root != null)
        {
            root.AddComponent<SaveDialogKeeper>();
            R5TimeControl.ModalHold = true;
        }
        Debug.Log("[SaveDialog] show title=" + title + " msg=" + (message ?? "").Replace("\n", " "));
    }

    private static GameObject Build(string title, string message, Option[] options)
    {
        var cgo = new GameObject("SaveDialogCanvas", typeof(RectTransform));
        Canvas canvas = cgo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 9000;
        CanvasScaler scaler = cgo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 1f;
        cgo.AddComponent<GraphicRaycaster>();

        var rt = UiKit.CreateRect("SaveDialogOverlay", cgo.transform);
        R1237Ui.Stretch(rt);
        var blocker = UiKit.CreateRect("Blocker", rt);
        R1237Ui.Stretch(blocker);
        var bImg = blocker.gameObject.AddComponent<Image>();
        bImg.color = new Color(0.05f, 0.08f, 0.12f, 0.62f);
        bImg.raycastTarget = true;

        var panel = UiKit.CreateRect("SaveDialogPanel", rt);
        panel.sizeDelta = new Vector2(880f, 520f);
        var fit = panel.gameObject.AddComponent<R1237FitPanel>();
        fit.design = new Vector2(880f, 520f);

        var shadow = UiKit.CreateRect("PanelShadow", panel);
        shadow.anchoredPosition = new Vector2(0f, -8f);
        shadow.sizeDelta = new Vector2(896f, 534f);
        Image shadowImg = R5UiKit.AddImage(shadow, R1237Art.Bubble(), new Color(0.02f, 0.12f, 0.18f, 0.28f), false);
        shadowImg.type = Image.Type.Sliced;
        var bgRt = UiKit.CreateRect("Bg", panel);
        R1237Ui.Stretch(bgRt);
        Image bg = R5UiKit.AddImage(bgRt, R1237Art.Panel(), Color.white, true);
        bg.type = Image.Type.Sliced;

        titleText = R1237Ui.Label(panel, "Title", title ?? "", 44f, new Vector2(0f, 176f), new Vector2(780f, 62f),
            R5Colors.DeepInk, TextAlignmentOptions.Center);
        messageText = R1237Ui.Label(panel, "Message", message ?? "", 28f, new Vector2(0f, 26f), new Vector2(780f, 190f),
            R5Colors.DeepInk, TextAlignmentOptions.Center, false);
        messageText.enableWordWrapping = true;
        messageText.lineSpacing = 8f;

        buttons.Clear();
        int n = options != null ? options.Length : 0;
        for (int i = 0; i < n; i++)
        {
            Option o = options[i];
            float x = n == 1 ? 0f : (i - (n - 1) * 0.5f) * 320f;
            float w = n == 1 ? 280f : 300f;
            Button b = R1237Ui.BubbleButton(panel, o.label, new Vector2(x, -168f), new Vector2(w, 64f), o.primary, o.onClick, 30f);
            buttons.Add(b);
        }
        return cgo;
    }

    public static void Hide()
    {
        if (root != null) UnityEngine.Object.Destroy(root);
        root = null;
        titleText = null;
        messageText = null;
        buttons.Clear();
        R5TimeControl.ModalHold = false;
    }

    public static void SetMessage(string message)
    {
        if (messageText != null) messageText.text = message ?? "";
    }

    public static Button ButtonByText(string label)
    {
        for (int i = 0; i < buttons.Count; i++)
        {
            if (buttons[i] == null) continue;
            TextMeshProUGUI t = buttons[i].GetComponentInChildren<TextMeshProUGUI>(true);
            if (t != null && t.text == label) return buttons[i];
        }
        return null;
    }

    public static bool Click(string label)
    {
        Button b = ButtonByText(label);
        if (b == null) return false;
        b.onClick.Invoke();
        return true;
    }
}

public class SaveDialogKeeper : MonoBehaviour
{
    private void LateUpdate()
    {
        if (transform.parent == null) return;
        if (transform.GetSiblingIndex() != transform.parent.childCount - 1) transform.SetAsLastSibling();
    }
}
