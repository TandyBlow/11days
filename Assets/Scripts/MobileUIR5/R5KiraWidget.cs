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
        private string lastShownKey = "";
        private readonly List<HistoryEntry> history = new List<HistoryEntry>();
        private readonly Dictionary<string, float> cooldown = new Dictionary<string, float>();
        private float nextWarningCheck;
        private float nextIdleGap;
        private HashSet<string> knownUnlocked;
        private float lastU = -1f;

        // 经营期短暂出现的完整立绘（复用序章 Idle / Board）
        private RectTransform fullRt;
        private CanvasGroup fullGroup;
        private RawImage fullArt;
        private TextMeshProUGUI fullLine1, fullLine2, fullCaption;
        private RectTransform fullCaptionRt;
        private bool fullShowing;
        private float fullTimer, fullAnim, fullCooldownUntil;
        private int lastMorningDay = -1;
        public R5KiraTownUi town;

        public bool StoryBusy { get { return IsStoryBusy(); } }
        public void Dispose() { if (town != null) town.Dispose(); }

        public bool BubbleVisible { get { return bubbleVisible; } }
        public string BubbleText { get { return bubbleFullText; } }
        public bool PanelOpen { get { return false; } }
        public int HistoryCount { get { return history.Count; } }
        public bool Visible { get { return root != null && root.gameObject.activeSelf && (rootGroup == null || rootGroup.alpha > 0.01f); } }

        // 右下操作栏最左缘，供琪拉气泡/台词避让
        public static float ActionLeft(R5MobileUI ui, float u)
        {
            if (ui == null) return 0f;
            float W = ui.Meta.W;
            float rightX = Mathf.Max(0.040f * W, 44f * u);
            float buildHit = 196f * u, smallHit = 150f * u, step = smallHit + 2f * u;
            return W - rightX - buildHit * 0.86f - step * 2f - smallHit;
        }

        public void SetHidden(bool hidden)
        {
            if (root == null) return;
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
            rootGroup.blocksRaycasts = true;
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
            R5UiKit.MakeButton(avatarRt, OnAvatarClick, "ui_click", 0.5f);
            RectTransform avVisual = R5UiKit.Stretch(avatarRt, "Visual");
            Image avImg = R5UiKit.AddImage(avVisual, kiraSp, Color.white, false);
            avImg.type = Image.Type.Simple;
            avImg.preserveAspect = true;

            // speech bubble
            bubbleRt = R5UiKit.Rect(root, "KiraBubble");
            R5UiKit.Place(bubbleRt, R5UiKit.BottomLeft, R5UiKit.BottomLeft, avatarLeft + avatarW + 10f * u, avatarBottom, 460f * u, 120f * u);
            bubbleGroup = R5UiKit.Group(bubbleRt);
            bubbleGroup.alpha = 0f;
            bubbleGroup.blocksRaycasts = false;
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

            BuildFullBody();
            fullShowing = false;
            fullAnim = 0f;
            if (town == null) town = new R5KiraTownUi(ui, this);
            town.Layout(root, m, avatarLeft, avatarBottom, avatarW);

            if (bubbleVisible && bubbleRt != null)
            {
                bubbleRt.gameObject.SetActive(true);
                if (bubbleText != null) bubbleText.text = bubbleFullText;
                LayoutBubble();
                bubbleGroup.alpha = bubbleAnim;
                bubbleGroup.blocksRaycasts = false;
            }
        }

        private void BuildFullBody()
        {
            float fullH = 600f * u;
            float fullW = fullH * 1024f / 1536f;
            fullRt = R5UiKit.Rect(root, "KiraFullBody");
            R5UiKit.Place(fullRt, R5UiKit.BottomLeft, R5UiKit.BottomLeft, avatarLeft, avatarBottom, fullW, fullH);
            R5UiKit.MakeButton(fullRt, OnFullBodyClick, "ui_click", 0.35f);
            fullGroup = R5UiKit.Group(fullRt);
            fullGroup.alpha = 0f;
            fullGroup.blocksRaycasts = false;
            RectTransform artRt = R5UiKit.Rect(fullRt, "Art");
            artRt.anchorMin = Vector2.zero; artRt.anchorMax = Vector2.one;
            artRt.offsetMin = Vector2.zero; artRt.offsetMax = Vector2.zero;
            fullArt = artRt.gameObject.AddComponent<RawImage>();
            fullArt.raycastTarget = false;
            fullArt.uvRect = new Rect(0f, 0f, 1f, 1f);
            fullArt.color = Color.white;
            float s = fullH / 1536f;
            fullLine1 = R5UiKit.Text(fullRt, "BoardLine1", "", 52f * s, R5Colors.DeepInk, TextAlignmentOptions.Center, false, true);
            fullLine2 = R5UiKit.Text(fullRt, "BoardLine2", "", 52f * s, R5Colors.DeepInk, TextAlignmentOptions.Center, false, true);
            for (int i = 0; i < 2; i++)
            {
                var t = i == 0 ? fullLine1 : fullLine2;
                R5UiKit.Place(t.rectTransform, R5UiKit.TopLeft, R5UiKit.TopLeft, 120f * s, -(58f + 8f + i * 78f) * s, 784f * s, 78f * s);
                t.enableWordWrapping = false;
                t.enableAutoSizing = true;
                t.fontSizeMin = 30f * s;
                t.fontSizeMax = 52f * s;
            }
            fullCaptionRt = R5UiKit.Rect(fullRt, "Caption");
            R5UiKit.Place(fullCaptionRt, R5UiKit.BottomLeft, R5UiKit.BottomLeft, 0f, 0f, fullW, 74f * u);
            R5UiKit.Sliced(fullCaptionRt, "speech", 0.92f * u, Color.white, false);
            fullCaption = R5UiKit.Text(fullCaptionRt, "Text", "", 28f * u, R5Colors.DeepInk, TextAlignmentOptions.Center, false, true);
            fullCaption.rectTransform.anchorMin = Vector2.zero; fullCaption.rectTransform.anchorMax = Vector2.one;
            fullCaption.rectTransform.offsetMin = new Vector2(20f * u, 0f); fullCaption.rectTransform.offsetMax = new Vector2(-20f * u, 0f);
            fullCaption.enableWordWrapping = false;
            fullCaption.enableAutoSizing = true;
            fullCaption.fontSizeMin = 20f * u;
            fullCaption.fontSizeMax = 28f * u;
            fullRt.gameObject.SetActive(false);
        }

        private void OnFullBodyClick()
        {
            if (!fullShowing) return;
            fullShowing = false;
        }

        private void OnAvatarClick()
        {
            if (!ui.Active || !ui.HudVisible || ui.dayIntro.Visible) return;
            if (IsStoryBusy()) return;
            if (bubbleVisible)
            {
                if (bubbleIsLocal) HideBubble();
                return;
            }
            ShowBubble("把路接到喷泉，建筑才能正常营业；点右下角「建造」继续规划小镇。", "idle", true, 4.5f);
        }

        private bool IsStoryBusy()
        {
            KiraController kc = KiraController.Instance;
            return kc != null && kc.SpeechBubbleVisible;
        }

        private bool FullBodyBlocked()
        {
            if (!ui.Active || !ui.HudVisible || ui.dayIntro.Visible) return true;
            if (ui.planUi != null && ui.planUi.Active) return true;
            if (ui.comboBook != null && ui.comboBook.IsOpen) return true;
            if (town != null && (town.AnyShowing || town.IsVisible)) return true;
            if (ui.placement != null && ui.placement.CurrentMode != R5PlacementUi.Mode.None) return true;
            if (ui.catalog != null && ui.catalog.IsOpen) return true;
            if (ui.detail != null && ui.detail.IsOpen) return true;
            if (ui.PausedNow) return true;
            if (IsStoryBusy()) return true;
            return false;
        }

        private void ShowFullBody(int mode, string caption, string line1, string line2, float duration)
        {
            if (fullRt == null || FullBodyBlocked()) return;
            if (town != null && (town.AnyShowing || town.IsVisible)) return;
            if (fullShowing) return;
            float now = Time.unscaledTime;
            if (now < fullCooldownUntil) return;
            fullShowing = true;
            fullTimer = duration;
            fullCooldownUntil = now + duration + 2.5f;
            var tex = Resources.Load<Texture2D>(mode == 0 ? "Prologue/Kira/Idle" : "Prologue/Kira/Board");
            fullArt.texture = tex;
            fullArt.enabled = tex != null;
            fullLine1.text = line1 ?? "";
            fullLine2.text = line2 ?? "";
            fullLine1.gameObject.SetActive(mode == 1);
            fullLine2.gameObject.SetActive(mode == 1 && !string.IsNullOrEmpty(line2));
            fullCaption.text = caption ?? "";
            fullCaptionRt.gameObject.SetActive(mode == 0 && !string.IsNullOrEmpty(caption));
            if (!fullRt.gameObject.activeSelf) fullRt.gameObject.SetActive(true);
            fullRt.SetAsLastSibling();
        }

        private void TickFullBody(float dt, bool hudOn)
        {
            if (fullRt == null) return;
            bool blocked = !hudOn || FullBodyBlocked();
            if (fullShowing)
            {
                fullTimer -= dt;
                if (fullTimer <= 0f || blocked) fullShowing = false;
            }
            bool want = fullShowing && !blocked;
            fullAnim = Mathf.MoveTowards(fullAnim, want ? 1f : 0f, dt / 0.18f);
            if (fullGroup != null)
            {
                fullGroup.alpha = fullAnim;
                fullGroup.blocksRaycasts = want && fullAnim > 0.5f;
            }
            if (!want && fullAnim <= 0f && fullRt.gameObject.activeSelf) fullRt.gameObject.SetActive(false);
        }

        public bool FullBodyVisible { get { return fullShowing && fullAnim > 0.5f; } }

        public void CollectBounds(List<KeyValuePair<string, Rect>> outList, RectTransform space)
        {
            if (root == null || !root.gameObject.activeInHierarchy) return;
            if (avatarRt != null && avatarRt.gameObject.activeSelf) R5Catalog.AddBounds(outList, "kira.avatar", avatarRt, space);
            if (bubbleRt != null && bubbleRt.gameObject.activeSelf) R5Catalog.AddBounds(outList, "kira.bubble", bubbleRt, space);
            if (town != null) town.CollectBounds(outList, space);
        }

        public void TogglePanel() { }

        public void ClosePanel() { }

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
        }

        public void ShowBubble(string text, string kind, bool local, float duration)
        {
            if (string.IsNullOrEmpty(text)) return;
            string key = kind + "|" + text;
            bool isNew = key != lastShownKey;
            lastShownKey = key;
            bubbleFullText = text;
            currentKind = kind;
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
            if (bubbleGroup != null) bubbleGroup.blocksRaycasts = false;
        }

        private void LayoutBubble()
        {
            if (bubbleRt == null || bubbleText == null) return;
            float left = avatarLeft + avatarW + 10f * u;
            float rightLimit = ActionLeft(ui, u) - 12f * u;
            float maxW = Mathf.Max(180f * u, Mathf.Min(580f * u, rightLimit - left));
            float tagW = 74f * u;
            float padL = 46f * u, padR = 44f * u, padT = 24f * u, padB = 30f * u;
            float textW = Mathf.Max(60f * u, maxW - padL - padR);
            Vector2 pref = bubbleText.GetPreferredValues(bubbleFullText, textW, 1000f);
            float minW = Mathf.Min(240f * u, maxW);
            float w = Mathf.Clamp(pref.x + padL + padR, minW, maxW);
            float h = Mathf.Max(96f * u, pref.y + padT + padB + 16f * u);
            bubbleRt.anchorMin = bubbleRt.anchorMax = R5UiKit.BottomLeft;
            bubbleRt.pivot = R5UiKit.BottomLeft;
            bubbleRt.sizeDelta = new Vector2(w, h);
            bubbleRt.anchoredPosition = new Vector2(left, avatarBottom);
            R5UiKit.Place(bubbleText.rectTransform, R5UiKit.TopLeft, R5UiKit.TopLeft, padL, -(padT + 26f * u), w - padL - padR, h - padT - padB - 8f * u);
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
                                ShowFullBody(1, null, "新建筑解锁", R5Data.UnlockName(newId), 4.4f);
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
                    // 道路断开/未接入不再用琪拉气泡提醒（R12.3 #12）
                    string[] order = { "food_shortage", "stockout", "overflow" };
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
                rootGroup.blocksRaycasts = true;
            }
            if (!hudOn)
            {
                if (bubbleVisible && bubbleIsLocal) HideBubble();
                TickFullBody(dt, false);
                if (town != null) town.Tick(dt, false, fullShowing || fullAnim > 0.5f, false);
                TickAnim(dt);
                return;
            }

            MirrorExternal();
            CheckLocalEvents();
            if (!fullShowing && !FullBodyBlocked() && (town == null || (!town.AnyShowing && !town.IsVisible)))
            {
                int day = R5Data.CurrentDay();
                if (day != lastMorningDay)
                {
                    lastMorningDay = day;
                    ShowFullBody(0, "早上好，第 " + day + " 天开始啦", null, null, 3.6f);
                }
            }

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
            TickFullBody(dt, hudOn);
            if (town != null) town.Tick(dt, hudOn && !covered, fullShowing || fullAnim > 0.5f, false);
            TickAnim(dt);
        }

        private void TickAnim(float dt)
        {
            if (bubbleGroup != null)
            {
                bool placementOn = ui.placement != null && (ui.placement.CurrentMode != R5PlacementUi.Mode.None || ui.placement.ModalOpen);
                bool planOn = ui.planUi != null && ui.planUi.Active;
                bool comboOn = ui.comboBook != null && ui.comboBook.IsOpen;
                bool hideForFull = fullShowing || fullAnim > 0.5f || placementOn || planOn || comboOn
                    || (town != null && (town.AnyShowing || town.IsVisible));
                bubbleAnim = Mathf.MoveTowards(bubbleAnim, (bubbleVisible && !visualCovered && !hideForFull) ? 1f : 0f, dt / 0.16f);
                bubbleGroup.alpha = bubbleAnim;
                bubbleGroup.blocksRaycasts = false;
                if (bubbleRt != null)
                {
                    float s = Mathf.Lerp(0.94f, 1f, 1f - (1f - bubbleAnim) * (1f - bubbleAnim));
                    bubbleRt.localScale = new Vector3(s, s, 1f);
                    if (!bubbleVisible && bubbleAnim <= 0f && bubbleRt.gameObject.activeSelf) bubbleRt.gameObject.SetActive(false);
                }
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
