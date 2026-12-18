using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using MobileUIR5;

namespace Day10R7
{
    // R7.2 overlay: instant blackout plate and the NG+ heart Kira callout.
    public class R72Overlay : IDisposable
    {
        GameObject canvasGo;
        Image black;
        RectTransform kiraRoot;
        TextMeshProUGUI bubbleText;
        public bool BubbleShown { get; private set; }
        public string BubbleText => bubbleText != null ? bubbleText.text : "";

        public R72Overlay()
        {
            canvasGo = new GameObject("[R72Overlay]", typeof(Canvas), typeof(CanvasScaler));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 65;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            RectTransform root = R5UiKit.Stretch(canvasGo.transform, "Root");
            kiraRoot = R5UiKit.Rect(root, "KiraCallout");
            R5UiKit.Stretch(kiraRoot, "Fill");
            BuildKira(kiraRoot);
            kiraRoot.gameObject.SetActive(false);

            black = R5UiKit.Stretch(root, "Black").gameObject.AddComponent<Image>();
            black.color = Color.black;
            black.raycastTarget = false;
            black.gameObject.SetActive(true);
        }

        void BuildKira(RectTransform root)
        {
            float u = 1f;
            float refW = 1920f, refH = 1080f;
            float avatarLeft = Mathf.Max(0.028f * refW, 36f * u);
            float avatarBottom = Mathf.Max(0.028f * refH, 22f * u);
            float avatarH = 300f * u;
            Sprite kiraSp = R5Sprites.Get("kira");
            float aspect = kiraSp != null && kiraSp.rect.height > 0f ? kiraSp.rect.width / kiraSp.rect.height : 1f;
            float avatarW = avatarH * aspect;

            RectTransform avatarRt = R5UiKit.Rect(root, "Avatar");
            R5UiKit.Place(avatarRt, R5UiKit.BottomLeft, R5UiKit.BottomLeft, avatarLeft, avatarBottom, avatarW, avatarH);
            Image avImg = R5UiKit.AddImage(R5UiKit.Stretch(avatarRt, "Visual"), kiraSp, Color.white, false);
            avImg.preserveAspect = true;

            RectTransform bubbleRt = R5UiKit.Rect(root, "Bubble");
            float bw = 470f * u, bh = 150f * u;
            R5UiKit.Place(bubbleRt, R5UiKit.BottomLeft, R5UiKit.BottomLeft, avatarLeft + avatarW + 4f * u, avatarBottom + 120f * u, bw, bh);
            RectTransform bgRt = R5UiKit.Rect(bubbleRt, "Bg");
            bgRt.anchorMin = Vector2.zero; bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero; bgRt.offsetMax = Vector2.zero;
            R5UiKit.Sliced(bgRt, "speech", 0.92f * u, Color.white, false);
            Sprite tailSp = R5Sprites.Get("speech_tail");
            if (tailSp != null)
            {
                RectTransform trt = R5UiKit.Rect(bubbleRt, "Tail");
                R5UiKit.Place(trt, R5UiKit.BottomLeft, R5UiKit.BottomCenter, 86f * u, 2f * u, 57f * 0.92f * u, 51f * 0.92f * u);
                R5UiKit.AddImage(trt, tailSp, Color.white, false);
            }
            RectTransform tagRt = R5UiKit.Rect(bubbleRt, "Tag");
            R5UiKit.Place(tagRt, R5UiKit.TopLeft, R5UiKit.TopLeft, 34f * u, -16f * u, 74f * u, 32f * u);
            Image tagBg = R5UiKit.AddImage(tagRt, R5Glyphs.SoftRect(1f), R5Colors.Mint, false);
            tagBg.type = Image.Type.Sliced;
            tagBg.pixelsPerUnitMultiplier = 1f / (0.65f * u);
            TextMeshProUGUI tag = R5UiKit.Text(tagRt, "T", "对话", 20f * u, R5Colors.Hex("1E6B3A"), TextAlignmentOptions.Center, false, true);
            tag.rectTransform.anchorMin = Vector2.zero; tag.rectTransform.anchorMax = Vector2.one;
            tag.rectTransform.offsetMin = Vector2.zero; tag.rectTransform.offsetMax = Vector2.zero;

            bubbleText = R5UiKit.Text(bubbleRt, "Text", "", 30f * u, R5Colors.DeepInk, TextAlignmentOptions.TopLeft, false, false, true);
            bubbleText.rectTransform.anchorMin = Vector2.zero; bubbleText.rectTransform.anchorMax = Vector2.one;
            bubbleText.rectTransform.offsetMin = new Vector2(46f * u, 26f * u);
            bubbleText.rectTransform.offsetMax = new Vector2(-40f * u, -52f * u);
            bubbleText.enableWordWrapping = false;
        }

        public void SetBlack(bool on)
        {
            if (black == null) return;
            black.gameObject.SetActive(on);
            if (on) black.transform.SetAsLastSibling();
        }

        public void ShowKira(string text)
        {
            BubbleShown = true;
            if (bubbleText != null) bubbleText.text = text;
            if (kiraRoot != null)
            {
                kiraRoot.gameObject.SetActive(true);
                kiraRoot.SetAsLastSibling();
                if (black != null && black.gameObject.activeSelf) black.transform.SetAsLastSibling();
            }
        }

        public void HideKira()
        {
            BubbleShown = false;
            if (kiraRoot != null) kiraRoot.gameObject.SetActive(false);
        }

        public void Dispose()
        {
            if (canvasGo != null) UnityEngine.Object.Destroy(canvasGo);
            canvasGo = null;
        }
    }
}
