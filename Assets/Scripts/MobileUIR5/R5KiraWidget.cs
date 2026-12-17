using System.Collections.Generic;
using EconomyR3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MobileUIR5
{
    public class R5KiraWidget
    {
        private class HistoryEntry
        {
            public string kind;
            public string text;
        }

        private R5MobileUI ui;
        private RectTransform root;
        private CanvasGroup rootGroup;
        private RectTransform avatarRt;
        private RectTransform bubbleRt;
        private CanvasGroup bubbleGroup;
        private Image bubbleBg;
        private Image bubbleTail;
        private TextMeshProUGUI bubbleText;
        private Image bubbleTagBg;
        private TextMeshProUGUI bubbleTag;
        private RectTransform panelRt;
        private CanvasGroup panelGroup;
        private TextMeshProUGUI panelTitle;
        private TextMeshProUGUI panelBody;
        private R5Card panelCard;
        private float avatarBottom, avatarLeft, avatarH, avatarW;
        private float u;

        private bool bubbleVisible;
        private bool visualCovered;
        private float bubbleAnim;
        private float bubbleTimer;
        private bool bubbleIsLocal;
        private string bubbleFullText = "";
        private float shownChars;
        private string currentKind = "";

        private string lastStoryText = "";
        private bool lastSuggestionActive;
        private string lastSuggestionText = "";
        private string lastShownKey = "";
        private readonly List<HistoryEntry> history = new List<HistoryEntry>();
        private readonly Dictionary<string, float> cooldown = new Dictionary<string, float>();
        private float nextWarningCheck;
        private float nextIdleGap;
        private HashSet<string> knownUnlocked;
        private bool panelOpen;
        private float panelAnim;
        private float lastU = -1f;
        private string currentAdvice = "";

        public bool BubbleVisible { get { return bubbleVisible; } }
        public string BubbleText { get { return bubbleFullText; } }
        public bool PanelOpen { get { return panelOpen; } }
        public int HistoryCount { get { return history.Count; } }
        public bool Visible { get { return root != null && root.gameObject.activeSelf && (rootGroup == null || rootGroup.alpha > 0.01f); } }

        public void SetHidden(bool hidden)
        {
            if (root == null) return;
            if (hidden && panelOpen) ClosePanel();
            if (root.gameObject.activeSelf == !hidden) return;
            root.gameObject.SetActive(!hidden);
        }

        public R5KiraWidget(R5MobileUI owner)
        {
            ui = owner;
        }

        private void EnsureRoot()
        {
            if (root != null) return;
            root = R5UiKit.Stretch(ui.hudLayer, "R5Kira");
            rootGroup = R5UiKit.Group(root);
            rootGroup.blocksRaycasts = false;
        }

        public void Layout(R5Metrics m)
        {
            EnsureRoot();
            u = m.u;
            lastU = u;
            for (int i = root.childCount - 1; i >= 0; i--) Object.Destroy(root.GetChild(i).gameObject);
            avatarLeft = Mathf.Max(0.028f * m.W, 36f * u);
            avatarBottom = Mathf.Max(0.028f * m.H, 22f * u);
            avatarH = 300f * u;
            Sprite kiraSp = R5Sprites.Get("kira");
            float aspect = kiraSp != null && kiraSp.rect.height > 0 ? kiraSp.rect.width / kiraSp.rect.height : 1f;
            avatarW = avatarH * aspect;

            avatarRt = R5UiKit.Rect(root, "KiraAvatar");
            R5UiKit.Place(avatarRt, R5UiKit.BottomLeft, R5UiKit.BottomLeft, avatarLeft, avatarBottom, avatarW, avatarH);
            Button avBtn = R5UiKit.MakeButton(avatarRt, TogglePanel, null);
            RectTransform avVisual = R5UiKit.Stretch(avatarRt, "Visual");
            Image avImg = R5UiKit.AddImage(avVisual, kiraSp, Color.white, false);
            avImg.type = Image.Type.Simple;
            avImg.preserveAspect = true;
            R5PressFx avFx = avatarRt.gameObject.AddComponent<R5PressFx>();
            avFx.visual = avVisual;
            avFx.button = avBtn;
            avFx.pressScale = 0.96f;

            // small dialogue button "..." at bottom-right of avatar
            RectTransform dotsRt = R5UiKit.Rect(avatarRt, "DialogueButton");
            float hit = 104f * u;
            R5UiKit.Place(dotsRt, R5UiKit.BottomRight, R5UiKit.Center, -6f * u, 30f * u, hit, hit);
            Button dotsBtn = R5UiKit.MakeButton(dotsRt, TogglePanel, null);
            RectTransform dv = R5UiKit.Stretch(dotsRt, "Visual");
            RectTransform dCircle = R5UiKit.Rect(dv, "Circle");
            dCircle.sizeDelta = new Vector2(70f * u, 70f * u);
            R5UiKit.AddImage(dCircle, R5Glyphs.Circle(), R5Colors.Paper, false);
            Image dRing = R5UiKit.AddImage(R5UiKit.Rect(dCircle, "Ring"), R5Glyphs.Ring(), R5Colors.Teal, false);
            dRing.rectTransform.anchorMin = Vector2.zero; dRing.rectTransform.anchorMax = Vector2.one;
            dRing.rectTransform.offsetMin = Vector2.zero; dRing.rectTransform.offsetMax = Vector2.zero;
            RectTransform dGlyph = R5UiKit.Rect(dCircle, "Glyph");
            dGlyph.sizeDelta = new Vector2(40f * u, 20f * u);
            R5UiKit.AddImage(dGlyph, R5Glyphs.Dots(), R5Colors.DeepInk, false);
            R5PressFx dFx = dotsRt.gameObject.AddComponent<R5PressFx>();
            dFx.visual = dv;
            dFx.button = dotsBtn;
            dFx.pressScale = 0.93f;

            // speech bubble
            bubbleRt = R5UiKit.Rect(root, "KiraBubble");
            R5UiKit.Place(bubbleRt, R5UiKit.BottomLeft, R5UiKit.BottomLeft, avatarLeft + avatarW + 4f * u, avatarBottom + 120f * u, 460f * u, 150f * u);
            bubbleGroup = R5UiKit.Group(bubbleRt);
            bubbleGroup.alpha = 0f;
            bubbleGroup.blocksRaycasts = false;
            Button bBtn = R5UiKit.MakeButton(bubbleRt, TogglePanel, null);
            RectTransform bgRt = R5UiKit.Rect(bubbleRt, "Bg");
            bgRt.anchorMin = Vector2.zero; bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero; bgRt.offsetMax = Vector2.zero;
            bubbleBg = R5UiKit.Sliced(bgRt, "speech", 0.92f * u, Color.white, false);
            Sprite tailSp = R5Sprites.Get("speech_tail");
            if (tailSp != null)
            {
                RectTransform trt = R5UiKit.Rect(bubbleRt, "Tail");
                R5UiKit.Place(trt, R5UiKit.BottomLeft, R5UiKit.BottomCenter, 86f * u, 2f * u, 57f * 0.92f * u, 51f * 0.92f * u);
                bubbleTail = R5UiKit.AddImage(trt, tailSp, Color.white, false);
            }
            RectTransform tagRt = R5UiKit.Rect(bubbleRt, "Tag");
            R5UiKit.Place(tagRt, R5UiKit.TopLeft, R5UiKit.TopLeft, 34f * u, -16f * u, 74f * u, 32f * u);
            bubbleTagBg = R5UiKit.AddImage(tagRt, R5Glyphs.SoftRect(1f), R5Colors.Mint, false);
            bubbleTagBg.type = Image.Type.Sliced;
            bubbleTagBg.pixelsPerUnitMultiplier = 1f / (0.65f * u);
            bubbleTag = R5UiKit.Text(tagRt, "T", "对话", 20f * u, R5Colors.Hex("1E6B3A"), TextAlignmentOptions.Center, false, true);
            bubbleTag.rectTransform.anchorMin = Vector2.zero; bubbleTag.rectTransform.anchorMax = Vector2.one;
            bubbleTag.rectTransform.offsetMin = Vector2.zero; bubbleTag.rectTransform.offsetMax = Vector2.zero;
            bubbleText = R5UiKit.Text(bubbleRt, "Text", "", 30f * u, R5Colors.DeepInk, TextAlignmentOptions.TopLeft, false, false, true);
            bubbleText.lineSpacing = 6f;
            bubbleRt.gameObject.SetActive(false);

            // history / advice panel
            panelCard = R5Card.Build(root, "KiraPanel", 26f, u);
            panelRt = panelCard.root;
            R5UiKit.Place(panelRt, R5UiKit.BottomLeft, R5UiKit.BottomLeft, avatarLeft, avatarBottom + avatarH + 8f * u, 600f * u, 320f * u);
            panelGroup = R5UiKit.Group(panelRt);
            panelGroup.alpha = 0f;
            panelGroup.blocksRaycasts = false;
            panelTitle = R5UiKit.Text(panelRt, "Title", "琪拉的话", 30f * u, R5Colors.DeepInk, TextAlignmentOptions.Left, true, true);
            R5UiKit.Place(panelTitle.rectTransform, R5UiKit.TopLeft, R5UiKit.TopLeft, 30f * u, -24f * u, 500f * u, 42f * u);
            panelBody = R5UiKit.Text(panelRt, "Body", "", 25f * u, R5Colors.DeepInk, TextAlignmentOptions.TopLeft, false, false, true);
            panelBody.lineSpacing = 9f;
            panelRt.gameObject.SetActive(false);

            RefreshPanelText();
            if (bubbleVisible && bubbleRt != null)
            {
                bubbleRt.gameObject.SetActive(true);
                if (bubbleText != null) bubbleText.text = bubbleFullText;
                LayoutBubble();
                bubbleGroup.alpha = bubbleAnim;
                bubbleGroup.blocksRaycasts = true;
            }
            if (panelOpen && panelRt != null)
            {
                panelRt.gameObject.SetActive(true);
                panelAnim = 1f;
                panelGroup.alpha = 1f;
                panelGroup.blocksRaycasts = true;
            }
        }

        public void CollectBounds(List<KeyValuePair<string, Rect>> outList, RectTransform space)
        {
            if (root == null || !root.gameObject.activeInHierarchy) return;
            if (avatarRt != null && avatarRt.gameObject.activeSelf) R5Catalog.AddBounds(outList, "kira.avatar", avatarRt, space);
            if (bubbleRt != null && bubbleRt.gameObject.activeSelf) R5Catalog.AddBounds(outList, "kira.bubble", bubbleRt, space);
            if (panelRt != null && panelRt.gameObject.activeSelf) R5Catalog.AddBounds(outList, "kira.panel", panelRt, space);
        }

        public void TogglePanel()
        {
            if (!ui.Active || !ui.HudVisible) return;
            if (panelOpen) { ClosePanel(); return; }
            ui.topBar.ClosePopover();
            panelOpen = true;
            RefreshPanelText();
            if (panelRt != null) panelRt.gameObject.SetActive(true);
        }

        public void ClosePanel()
        {
            if (!panelOpen) return;
            panelOpen = false;
            if (panelGroup != null) panelGroup.blocksRaycasts = false;
        }

        private void RefreshPanelText()
        {
            if (panelBody == null) return;
            float width = 600f * u - 60f * u;
            string advice = string.IsNullOrEmpty(currentAdvice) ? "暂时没有新的建议。" : currentAdvice;
            string body = "<b>当前建议</b>\n" + advice + "\n\n<b>最近的话</b>";
            int start = Mathf.Max(0, history.Count - 6);
            if (history.Count == 0)
            {
                body += "\n还没有记录。";
            }
            else
            {
                for (int i = history.Count - 1; i >= start; i--)
                {
                    HistoryEntry h = history[i];
                    body += "\n· [" + KindName(h.kind) + "] " + h.text;
                }
            }
            panelBody.text = body;
            float bodyH = Mathf.Min(440f * u, Mathf.Max(120f * u, panelBody.GetPreferredValues(body, width, 1000f).y + 10f * u));
            float panelH = 24f * u + 42f * u + 12f * u + bodyH + 24f * u;
            panelRt.sizeDelta = new Vector2(600f * u, panelH);
            panelRt.anchoredPosition = new Vector2(avatarLeft, avatarBottom + avatarH * 0.86f + 10f * u);
            R5UiKit.Place(panelBody.rectTransform, R5UiKit.TopLeft, R5UiKit.TopLeft, 30f * u, -(24f * u + 42f * u + 8f * u), width, bodyH);
        }

        private static string KindName(string kind)
        {
            switch (kind)
            {
                case "story": return "对话";
                case "suggestion": return "建议";
                case "warning": return "提醒";
                case "unlock": return "解锁";
                default: return "记录";
            }
        }

        private void PushHistory(string kind, string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (history.Count > 0 && history[history.Count - 1].text == text) return;
            history.Add(new HistoryEntry { kind = kind, text = text });
            if (history.Count > 10) history.RemoveAt(0);
            if (panelOpen) RefreshPanelText();
        }

        private void ShowBubble(string text, string kind, bool local, float duration)
        {
            if (string.IsNullOrEmpty(text)) return;
            string key = kind + "|" + text;
            bool isNew = key != lastShownKey;
            lastShownKey = key;
            bubbleFullText = text;
            currentKind = kind;
            if (kind == "suggestion") currentAdvice = text;
            if (isNew) PushHistory(kind, text);
            bubbleIsLocal = local;
            bubbleTimer = duration;
            if (isNew) shownChars = local ? 999f : 0f;
            bubbleVisible = true;
            if (bubbleRt != null && !bubbleRt.gameObject.activeSelf) bubbleRt.gameObject.SetActive(true);
            if (bubbleTag != null)
            {
                bubbleTag.text = KindName(kind);
                bubbleTagBg.color = kind == "warning" ? R5Colors.Coral : (kind == "unlock" ? R5Colors.PaperShade : R5Colors.Mint);
                bubbleTag.color = kind == "warning" ? Color.white : (kind == "unlock" ? R5Colors.DeepInk : R5Colors.Hex("1E6B3A"));
            }
            LayoutBubble();
            if (bubbleGroup != null) bubbleGroup.blocksRaycasts = true;
        }

        private void LayoutBubble()
        {
            if (bubbleRt == null || bubbleText == null) return;
            float maxW = Mathf.Min(580f * u, 0.40f * ui.Meta.W);
            float tagW = 74f * u;
            float padL = 46f * u, padR = 44f * u, padT = 24f * u, padB = 46f * u;
            float textW = maxW - padL - padR;
            Vector2 pref = bubbleText.GetPreferredValues(bubbleFullText, textW, 1000f);
            float w = Mathf.Clamp(pref.x + padL + padR, 280f * u, maxW);
            float h = Mathf.Max(128f * u, pref.y + padT + padB + 22f * u);
            bubbleRt.sizeDelta = new Vector2(w, h);
            bubbleRt.anchoredPosition = new Vector2(avatarLeft + avatarW + 4f * u, avatarBottom + Mathf.Max(110f * u, avatarH * 0.42f));
            R5UiKit.Place(bubbleText.rectTransform, R5UiKit.TopLeft, R5UiKit.TopLeft, padL, -(padT + 26f * u), w - padL - padR, h - padT - padB - 10f * u);
            if (bubbleTagBg != null)
            {
                bubbleTagBg.rectTransform.sizeDelta = new Vector2(tagW, 32f * u);
            }
        }

        private void HideBubble()
        {
            bubbleVisible = false;
            lastShownKey = "";
            if (bubbleGroup != null) bubbleGroup.blocksRaycasts = false;
        }

        private void MirrorExternal()
        {
            KiraController kc = KiraController.Instance;
            if (kc == null) return;
            bool story = kc.SpeechBubbleVisible && kc.SpeechBubbleText != null && !string.IsNullOrEmpty(kc.SpeechBubbleText.text);
            bool suggestion = kc.SuggestionKiraVisual != null && kc.SuggestionKiraVisual.activeSelf
                              && kc.SuggestionText != null && !string.IsNullOrEmpty(kc.SuggestionText.text);
            if (story)
            {
                string txt = kc.SpeechBubbleText.text;
                if (txt != lastStoryText || !bubbleVisible || bubbleIsLocal)
                {
                    lastStoryText = txt;
                    ShowBubble(txt, "story", false, 0f);
                }
                return;
            }
            lastStoryText = "";
            if (suggestion)
            {
                string txt = kc.SuggestionText.text;
                if (txt != lastSuggestionText || !bubbleVisible || bubbleIsLocal)
                {
                    lastSuggestionText = txt;
                    ShowBubble(txt, "suggestion", false, 0f);
                }
                lastSuggestionActive = true;
                return;
            }
            lastSuggestionText = "";
            lastSuggestionActive = false;
            if (bubbleVisible && !bubbleIsLocal) HideBubble();
        }

        private void CheckLocalEvents()
        {
            if (!ui.Active || !ui.HudVisible || ui.dayIntro.Visible) return;
            if (bubbleVisible && !bubbleIsLocal) return;
            if (bubbleVisible && bubbleIsLocal) return;
            float now = Time.unscaledTime;
            if (now < nextWarningCheck) return;
            nextWarningCheck = now + 0.5f;
            if (now < nextIdleGap) return;

            // unlock detection
            if (R5Data.R3)
            {
                var snap = R5Data.Snapshot();
                var unlockedList = snap != null ? J.Arr(snap, "unlocked") : null;
                if (unlockedList != null)
                {
                    var nowSet = new HashSet<string>();
                    foreach (var o in unlockedList)
                    {
                        string id = o as string;
                        if (!string.IsNullOrEmpty(id)) nowSet.Add(id);
                    }
                    if (knownUnlocked == null)
                    {
                        knownUnlocked = nowSet;
                    }
                    else
                    {
                        string newId = null;
                        foreach (string id in nowSet)
                        {
                            if (!knownUnlocked.Contains(id)) { newId = id; break; }
                        }
                        if (newId != null)
                        {
                            knownUnlocked = nowSet;
                            if (!Cooling("unlock", now))
                            {
                                SetCooldown("unlock", now);
                                ShowBubble("新建筑解锁：" + R5Data.UnlockName(newId), "unlock", true, 5f);
                                nextIdleGap = now + 6f;
                                return;
                            }
                        }
                        else if (nowSet.Count < knownUnlocked.Count)
                        {
                            knownUnlocked = nowSet;
                        }
                    }
                }
                // warnings grouped by kind
                var warns = EconomyR3Api.WarningsObjects();
                if (warns != null && warns.Count > 0)
                {
                    var counts = new Dictionary<string, int>();
                    foreach (var wo in warns)
                    {
                        var wd = wo as Dictionary<string, object>;
                        if (wd == null) continue;
                        string kind = J.Str(wd, "kind");
                        if (string.IsNullOrEmpty(kind)) continue;
                        int c;
                        counts.TryGetValue(kind, out c);
                        counts[kind] = c + 1;
                    }
                    string[] order = { "no_road", "food_shortage", "stockout", "road_unconnected", "overflow" };
                    foreach (string k in order)
                    {
                        int c;
                        if (!counts.TryGetValue(k, out c) || c <= 0) continue;
                        if (Cooling(k, now)) continue;
                        SetCooldown(k, now);
                        string msg;
                        switch (k)
                        {
                            case "no_road": msg = c + " 栋住宅/商铺未接入喷泉路网"; break;
                            case "food_shortage": msg = c + " 栋住宅缺粮减收中"; break;
                            case "stockout": msg = c + " 家商铺缺货等待补货"; break;
                            case "road_unconnected": msg = c + " 段道路未连通喷泉"; break;
                            default: msg = "库存已满，多余的货物会溢出"; break;
                        }
                        ShowBubble(msg, "warning", true, 5f);
                        nextIdleGap = now + 6f;
                        return;
                    }
                }
            }
        }

        private bool Cooling(string kind, float now)
        {
            float until;
            return cooldown.TryGetValue(kind, out until) && now < until;
        }

        private void SetCooldown(string kind, float now)
        {
            cooldown[kind] = now + 20f;
        }

        public void Tick(float dt)
        {
            if (root == null) return;
            if (Mathf.Abs(lastU - ui.Meta.u) > 0.0001f) Layout(ui.Meta);
            bool hudOn = ui.Active && ui.HudVisible && !ui.dayIntro.Visible;
            bool covered = ui.catalog != null && ui.catalog.IsOpen;
            if (avatarRt != null && avatarRt.gameObject.activeSelf == covered) avatarRt.gameObject.SetActive(!covered);
            visualCovered = covered;
            float wantA = hudOn ? 1f : 0f;
            if (rootGroup != null)
            {
                rootGroup.alpha = Mathf.MoveTowards(rootGroup.alpha, wantA, dt / 0.18f);
                rootGroup.blocksRaycasts = hudOn;
            }
            if (!hudOn)
            {
                if (panelOpen) ClosePanel();
                if (bubbleVisible && bubbleIsLocal) HideBubble();
                TickAnim(dt);
                return;
            }

            MirrorExternal();
            CheckLocalEvents();

            if (bubbleVisible)
            {
                if (bubbleIsLocal)
                {
                    bubbleTimer -= dt;
                    if (bubbleTimer <= 0f) HideBubble();
                }
                if (bubbleText != null)
                {
                    string full = bubbleFullText;
                    if (shownChars < full.Length)
                    {
                        shownChars += dt * 32f;
                        int n = Mathf.Min(full.Length, Mathf.FloorToInt(shownChars));
                        bubbleText.text = full.Substring(0, n);
                    }
                    else if (bubbleText.text != full)
                    {
                        bubbleText.text = full;
                    }
                }
            }
            TickAnim(dt);
        }

        private void TickAnim(float dt)
        {
            if (bubbleGroup != null)
            {
                bubbleAnim = Mathf.MoveTowards(bubbleAnim, (bubbleVisible && !visualCovered) ? 1f : 0f, dt / 0.16f);
                bubbleGroup.alpha = bubbleAnim;
                if (bubbleRt != null)
                {
                    float s = Mathf.Lerp(0.94f, 1f, 1f - (1f - bubbleAnim) * (1f - bubbleAnim));
                    bubbleRt.localScale = new Vector3(s, s, 1f);
                    if (!bubbleVisible && bubbleAnim <= 0f && bubbleRt.gameObject.activeSelf) bubbleRt.gameObject.SetActive(false);
                }
            }
            if (panelGroup != null && panelRt != null)
            {
                panelAnim = Mathf.MoveTowards(panelAnim, panelOpen ? 1f : 0f, dt / 0.15f);
                panelGroup.alpha = panelAnim;
                panelGroup.blocksRaycasts = panelOpen;
                if (!panelOpen && panelAnim <= 0f && panelRt.gameObject.activeSelf) panelRt.gameObject.SetActive(false);
            }
        }

        // old Kira visuals stay functional but invisible; bubble siblings keep active for state detection
        public static void HideLegacyBubble(KiraController kc)
        {
            if (kc == null) return;
            if (kc.SpeechBubbleRect != null)
            {
                CanvasGroup cg = kc.SpeechBubbleRect.GetComponent<CanvasGroup>();
                if (cg == null) cg = kc.SpeechBubbleRect.gameObject.AddComponent<CanvasGroup>();
                cg.alpha = 0f;
                cg.interactable = false;
                cg.blocksRaycasts = false;
            }
        }
    }
}
