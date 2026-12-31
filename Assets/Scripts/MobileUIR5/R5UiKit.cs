using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MobileUIR5
{
    public static class R5UiKit
    {
        public static readonly Vector2 TopLeft = new Vector2(0f, 1f);
        public static readonly Vector2 TopCenter = new Vector2(0.5f, 1f);
        public static readonly Vector2 TopRight = new Vector2(1f, 1f);
        public static readonly Vector2 CenterLeft = new Vector2(0f, 0.5f);
        public static readonly Vector2 Center = new Vector2(0.5f, 0.5f);
        public static readonly Vector2 CenterRight = new Vector2(1f, 0.5f);
        public static readonly Vector2 BottomLeft = new Vector2(0f, 0f);
        public static readonly Vector2 BottomCenter = new Vector2(0.5f, 0f);
        public static readonly Vector2 BottomRight = new Vector2(1f, 0f);

        private static Sprite solidRounded;
        private static Sprite outlineRounded;

        public static Sprite SolidRounded
        {
            get
            {
                if (solidRounded == null) solidRounded = MenuSpriteFactory.CreateRoundedRect(16, 1, 1f, 1f);
                return solidRounded;
            }
        }

        public static Sprite OutlineRounded
        {
            get
            {
                if (outlineRounded == null) outlineRounded = MenuSpriteFactory.CreateRoundedRect(16, 3, 0f, 1f);
                return outlineRounded;
            }
        }

        public static RectTransform Rect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = Center;
            rt.pivot = Center;
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = Vector2.zero;
            return rt;
        }

        public static RectTransform Stretch(Transform parent, string name)
        {
            var rt = Rect(parent, name);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = Center;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return rt;
        }

        public static void Place(RectTransform rt, Vector2 anchor, Vector2 pivot, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }

        public static Image AddImage(RectTransform rt, Sprite sprite, Color color, bool raycast = false)
        {
            Image img = rt.gameObject.GetComponent<Image>();
            if (img == null) img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = raycast;
            img.type = sprite != null && sprite.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple;
            return img;
        }

        // scale = sprite pixels -> canvas units per 1 design unit factor (already multiplied by u)
        public static Image Sliced(RectTransform rt, string spriteName, float scale, Color color, bool raycast = false)
        {
            Sprite sp = R5Sprites.Get(spriteName);
            Image img = AddImage(rt, sp, color, raycast);
            if (sp != null && sp.border.sqrMagnitude > 0f)
            {
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 1f / Mathf.Max(0.01f, scale);
            }
            else
            {
                img.type = Image.Type.Simple;
            }
            return img;
        }

        public static Image SlicedSprite(RectTransform rt, Sprite sp, float scale, Color color, bool raycast = false)
        {
            Image img = AddImage(rt, sp, color, raycast);
            if (sp != null && sp.border.sqrMagnitude > 0f)
            {
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 1f / Mathf.Max(0.01f, scale);
            }
            else
            {
                img.type = Image.Type.Simple;
            }
            return img;
        }

        // Icon image sized from sprite aspect: height given, width derived.
        public static Image Icon(RectTransform rt, Sprite sprite, float height, Color? tint = null)
        {
            Image img = AddImage(rt, sprite, tint ?? Color.white, false);
            img.type = Image.Type.Simple;
            float aspect = sprite != null && sprite.rect.height > 0f ? sprite.rect.width / sprite.rect.height : 1f;
            rt.sizeDelta = new Vector2(height * aspect, height);
            return img;
        }

        public static Image IconNamed(RectTransform rt, string spriteName, float height, Color? tint = null)
        {
            return Icon(rt, R5Sprites.Get(spriteName), height, tint);
        }

        public static TextMeshProUGUI Text(Transform parent, string name, string text, float size,
            Color color, TextAlignmentOptions align, bool serif = false, bool bold = false, bool wrap = false)
        {
            RectTransform rt = Rect(parent, name);
            TextMeshProUGUI t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            TMP_FontAsset font = serif ? R5Fonts.Serif : R5Fonts.Round;
            if (font != null) t.font = font;
            t.text = text ?? "";
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.enableWordWrapping = wrap;
            t.overflowMode = TextOverflowModes.Overflow;
            t.raycastTarget = false;
            t.richText = true;
            t.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            t.extraPadding = true;
            t.lineSpacing = 4f;
            return t;
        }

        public static Button MakeButton(RectTransform root, Action onClick, string sfx = "ui_click", float sfxVol = 0.8f)
        {
            Image hit = root.gameObject.GetComponent<Image>();
            if (hit == null)
            {
                hit = root.gameObject.AddComponent<Image>();
                hit.color = new Color(0f, 0f, 0f, 0f);
            }
            hit.raycastTarget = true;
            Button btn = root.gameObject.AddComponent<Button>();
            btn.targetGraphic = hit;
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() =>
            {
                if (sfx != null) AudioManager.PlaySfx(sfx, sfxVol);
                if (onClick != null) onClick();
            });
            return btn;
        }

        // Round icon button: hit root + centered visual child scaled by press feedback.
        public static Button IconButton(Transform parent, string name, string spriteName, float visualPx, float hitPx,
            Action onClick, float u, string sfx = "ui_click", float sfxVol = 0.8f)
        {
            return IconButton(parent, name, R5Sprites.Get(spriteName), visualPx, hitPx, onClick, u, sfx, sfxVol);
        }

        public static Button IconButton(Transform parent, string name, Sprite sprite, float visualPx, float hitPx,
            Action onClick, float u, string sfx = "ui_click", float sfxVol = 0.8f)
        {
            RectTransform root = Rect(parent, name);
            root.sizeDelta = new Vector2(hitPx * u, hitPx * u);
            Button btn = MakeButton(root, onClick, sfx, sfxVol);
            RectTransform visual = Rect(root, "Visual");
            visual.sizeDelta = new Vector2(visualPx * u, visualPx * u);
            Image img = AddImage(visual, sprite, Color.white, false);
            img.type = Image.Type.Simple;
            img.preserveAspect = true;
            R5PressFx fx = root.gameObject.AddComponent<R5PressFx>();
            fx.visual = visual;
            fx.button = btn;
            return btn;
        }

        public static CanvasGroup Group(RectTransform rt)
        {
            CanvasGroup g = rt.gameObject.GetComponent<CanvasGroup>();
            if (g == null) g = rt.gameObject.AddComponent<CanvasGroup>();
            return g;
        }

        // Returns the 4 corners in safeRoot bottom-left local coordinates: bl, tl, tr, br.
        public static void CornersIn(RectTransform rt, RectTransform space, Vector4? insets, Vector3[] buf)
        {
            rt.GetWorldCorners(buf);
            for (int i = 0; i < 4; i++)
            {
                Vector3 local = space.InverseTransformPoint(buf[i]);
                buf[i] = new Vector3(local.x + space.rect.width * 0.5f, local.y + space.rect.height * 0.5f, 0f);
            }
        }

        public static Vector2 SafeLocal(RectTransform target, RectTransform safeRoot, Vector2 normalizedInTarget)
        {
            Rect r = target.rect;
            Vector3 world = target.TransformPoint(new Vector3(r.xMin + normalizedInTarget.x * r.width,
                r.yMin + normalizedInTarget.y * r.height, 0f));
            Vector3 local = safeRoot.InverseTransformPoint(world);
            return new Vector2(local.x + safeRoot.rect.width * 0.5f, local.y + safeRoot.rect.height * 0.5f);
        }
    }

    public class R5PressFx : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public RectTransform visual;
        public Button button;
        public float pressScale = 0.95f;
        public float downSeconds = 0.08f;
        public float upSeconds = 0.12f;
        private bool pressed;
        private float current = 1f;
        private float target = 1f;

        public void OnPointerDown(PointerEventData eventData)
        {
            if (button != null && !button.interactable) return;
            pressed = true;
            target = pressScale;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            pressed = false;
            target = 1f;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            pressed = false;
            target = 1f;
        }

        private void OnDisable()
        {
            pressed = false;
            current = target = 1f;
            if (visual != null) visual.localScale = Vector3.one;
        }

        private void Update()
        {
            if (visual == null) return;
            float dur = target < current ? downSeconds : upSeconds;
            current = Mathf.MoveTowards(current, target, Time.unscaledDeltaTime / Mathf.Max(0.01f, dur));
            visual.localScale = new Vector3(current, current, 1f);
        }
    }
}
