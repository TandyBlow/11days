using System;
using System.Collections.Generic;
using MobileUIR5;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using D10 = Day10;

namespace Day10R7
{
    // R7.1 player-facing day-10 HUD: MobileUIR5 watercolor style (date plate + moon badge, wave capsules,
    // icon buttons, edge fog, hold-to-skip pill). No management controls.
    public class R7Hud : MonoBehaviour
    {
        public Action OnSkipTriggered;
        public Action OnResumeAuto;
        public Action OnToggleShake;

        R7BattleController ctrl;
        Canvas canvas;
        CanvasGroup canvasGroup;
        RectTransform root, safeRoot, widgets, rightRoot;
        CanvasGroup widgetsGroup, rightGroup, toastGroup, bannerGroup, skipGroup;
        RawImage fogImg;
        Image pauseIcon, speedIcon, speedBadgeBg, skipBg, skipBarFill;
        TextMeshProUGUI dayText, timeText, aliveValue, rescuedValue, secText, toast, banner, skipLabel;
        TextMeshProUGUI speedBadgeText, pauseTitle, resultTitle, resultBody;
        RectTransform resRoot, secRoot, dateRoot, toastRt, bannerRt, skipRoot, skipBarBg, pauseRoot, resultRoot, pauseCard, resultCard;
        Button pauseBtn, speedBtn, resultBtn;
        R7SkipHold skipHold;
        CanvasGroup autoGroup, shakeGroup;
        TextMeshProUGUI autoLabel, shakeLabel;
        bool autoPausedShown, shakeShown = true, camActive;
        public bool AutoPausedShown => autoPausedShown;
        public float AutoGroupAlpha => autoGroup != null ? autoGroup.alpha : -1f;
        public float ShakeGroupAlpha => shakeGroup != null ? shakeGroup.alpha : -1f;
        float u = 1f, W = 1920f, H = 1080f;
        float topY, pillH, leftX, dateW, dateH, rightX, rightW;
        bool showSecondary;
        // state
        bool openingMode, resultShown;
        float widgetsTarget = 1f, fogTarget, skipTarget, skipProgress;
        float toastUntil, bannerUntil, nextSlowTick;
        int rescued, totalResidents, totalReachable, currentWave, waveTotal, stranded, curWaveCount;
        bool buttonsEnabled = true;
        int lastAlive = -1, lastRescued = -1;
        string lastTime = "";
        float rescuePulse, hitPulse;
        float initialSpeed = 1f;
        Texture2D fogTex;

        public bool PausedOverlayVisible => pauseRoot != null && pauseRoot.gameObject.activeSelf;
        public bool ResultVisible => resultRoot != null && resultRoot.gameObject.activeSelf;
        public bool Visible => canvas != null && canvas.enabled;
        public string ResultTitleText => resultTitle != null ? resultTitle.text : "";
        public string ResultBodyText => resultBody != null ? resultBody.text : "";
        public bool SkipVisible => skipTarget > 0.5f;
        public float SkipProgress => skipProgress;
        public bool OpeningLayoutActive => openingMode;

        public void Initialize(R7BattleController c)
        {
            ctrl = c;
            var go = new GameObject("[R7Hud]", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(null, false);
            canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 55;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGroup = go.AddComponent<CanvasGroup>();
            canvasGroup.alpha = 1f;
            canvasGroup.blocksRaycasts = true;

            root = R5UiKit.Stretch(go.transform, "Root");
            fogImg = R5UiKit.Stretch(root, "Fog").gameObject.AddComponent<RawImage>();
            fogTex = BuildFogTexture();
            fogImg.texture = fogTex;
            fogImg.raycastTarget = false;
            fogImg.color = new Color(0.50f, 0.62f, 0.86f, 0f);

            safeRoot = R5UiKit.Stretch(root, "Safe");
            ComputeMetrics();
            BuildWidgets();
            BuildSkip();
            BuildCameraControls();
            BuildOverlays();

            openingMode = ctrl != null && ctrl.openingRequested;
            if (openingMode)
            {
                widgetsTarget = 0f;
                widgetsGroup.alpha = 0f;
                fogTarget = 0f;
                skipTarget = 0f;
                skipGroup.alpha = 0f;
                SetButtonsEnabled(false);
            }
            else
            {
                widgetsGroup.alpha = 1f;
                AudioManager.BeginHeartbeat();
                AudioManager.SetHeartbeatIntensity(0.35f);
            }
            initialSpeed = ctrl != null ? ctrl.speed : 1f;
            OnSpeedChanged(initialSpeed);
        }

        void ComputeMetrics()
        {
            Rect rr = root.rect;
            R5SafeArea.ApplyInset(safeRoot, rr, R5SafeArea.GetNormalized());
            Canvas.ForceUpdateCanvases();
            Rect sr = safeRoot.rect;
            W = sr.width > 10f ? sr.width : 1920f;
            H = sr.height > 10f ? sr.height : 1080f;
            u = Mathf.Min(H / 1080f, W / 1920f);
            if (u <= 0f) u = 1f;
            topY = Mathf.Max(0.014f * H, 12f * u);
            leftX = Mathf.Max(0.028f * W, 40f * u);
            rightX = Mathf.Max(0.040f * W, 56f * u);
            dateH = 200f * u;
            Sprite dsp = R5Sprites.Get("date");
            float aspect = dsp != null && dsp.rect.height > 0f ? dsp.rect.width / dsp.rect.height : 1.956f;
            dateW = dateH * aspect;
            pillH = 108f * u;
            rightW = 126f * u + 124f * u;
            showSecondary = W / Mathf.Max(1f, H) >= 1.55f;
        }

        void BuildWidgets()
        {
            widgets = R5UiKit.Stretch(safeRoot, "Widgets");
            widgetsGroup = R5UiKit.Group(widgets);
            widgetsGroup.blocksRaycasts = true;

            // ---- date plate + moon badge (top-left)
            dateRoot = R5UiKit.Rect(widgets, "Date");
            R5UiKit.Place(dateRoot, R5UiKit.TopLeft, R5UiKit.TopLeft, leftX, -topY, dateW, dateH);
            RectTransform plate = R5UiKit.Stretch(dateRoot, "Plate");
            R5UiKit.AddImage(plate, R5Sprites.Get("date"), Color.white, false);
            float moonSize = 0.52f * dateW;
            RectTransform moonRt = R5UiKit.Rect(dateRoot, "Moon");
            R5UiKit.Place(moonRt, R5UiKit.TopLeft, R5UiKit.Center, 0.247f * dateW, -0.492f * dateH, moonSize, moonSize);
            Image moonImg = R5UiKit.AddImage(moonRt, R5Sprites.Get("day10_moon"), Color.white, false);
            moonImg.preserveAspect = true;
            dayText = R5UiKit.Text(dateRoot, "Day", "第十日", 42f * u, R5Colors.DeepInk, TextAlignmentOptions.Center, true, true);
            R5UiKit.Place(dayText.rectTransform, R5UiKit.TopLeft, R5UiKit.Center, 0.72f * dateW, -0.33f * dateH, 0.52f * dateW, 60f * u);
            dayText.enableAutoSizing = true;
            dayText.fontSizeMin = 26f * u;
            dayText.fontSizeMax = 42f * u;
            dayText.enableWordWrapping = false;
            timeText = R5UiKit.Text(dateRoot, "Time", "23:40", 40f * u, R5Colors.InkSoft, TextAlignmentOptions.Center, true, false);
            R5UiKit.Place(timeText.rectTransform, R5UiKit.TopLeft, R5UiKit.Center, 0.72f * dateW, -0.66f * dateH, 0.52f * dateW, 54f * u);
            timeText.enableAutoSizing = true;
            timeText.fontSizeMin = 24f * u;
            timeText.fontSizeMax = 40f * u;
            timeText.enableWordWrapping = false;

            // ---- two wave capsules (top-center): alive / total, rescued / population
            float gap = 16f * u;
            float pillW = 330f * u;
            resRoot = R5UiKit.Rect(widgets, "Capsules");
            R5UiKit.Place(resRoot, R5UiKit.TopCenter, R5UiKit.TopCenter, 0f, -topY, pillW * 2f + gap, pillH);
            aliveValue = BuildPill(resRoot, "Alive", "cat_home", 0f, pillW, gap);
            rescuedValue = BuildPill(resRoot, "Rescued", "people", pillW + gap, pillW, gap);

            // ---- secondary wave text
            secRoot = R5UiKit.Rect(widgets, "Secondary");
            float secH = 46f * u, secW = 560f * u;
            R5UiKit.Place(secRoot, R5UiKit.TopCenter, R5UiKit.TopCenter, 0f, -(topY + pillH + 10f * u), secW, secH);
            Image secBg = R5UiKit.AddImage(secRoot, R5Glyphs.SoftRect(1f), new Color(0.055f, 0.184f, 0.486f, 0.80f), false);
            secBg.type = Image.Type.Sliced;
            secBg.pixelsPerUnitMultiplier = 1f / (0.8f * u);
            secText = R5UiKit.Text(secRoot, "Text", "夜色渐近", 26f * u, R5Colors.Paper, TextAlignmentOptions.Center, false, true);
            Stretch(secText.rectTransform, 18f * u, 0f);
            secText.enableWordWrapping = false;
            secText.enableAutoSizing = true;
            secText.fontSizeMin = 18f * u;
            secText.fontSizeMax = 26f * u;
            secRoot.gameObject.SetActive(false);

            // ---- right buttons: pause + speed
            float visPx = 94f, hitPx = 124f, step = 126f;
            rightRoot = R5UiKit.Rect(widgets, "Right");
            R5UiKit.Place(rightRoot, R5UiKit.TopRight, R5UiKit.TopRight,
                -(rightX - (hitPx - visPx) * 0.5f * u), -(topY - (hitPx - visPx) * 0.5f * u), step * u + hitPx * u, hitPx * u);
            rightGroup = R5UiKit.Group(rightRoot);
            pauseBtn = R5UiKit.IconButton(rightRoot, "Pause", "pause", visPx, hitPx,
                () => { if (ctrl != null) ctrl.TogglePause(); }, u, "ui_click", 0.7f);
            R5UiKit.Place((RectTransform)pauseBtn.transform, R5UiKit.TopLeft, R5UiKit.TopLeft, 0f, 0f, hitPx * u, hitPx * u);
            pauseIcon = pauseBtn.transform.Find("Visual").GetComponent<Image>();
            speedBtn = R5UiKit.IconButton(rightRoot, "Speed", "speed", visPx, hitPx, CycleSpeed, u, "ui_click", 0.7f);
            R5UiKit.Place((RectTransform)speedBtn.transform, R5UiKit.TopLeft, R5UiKit.TopLeft, step * u, 0f, hitPx * u, hitPx * u);
            speedIcon = speedBtn.transform.Find("Visual").GetComponent<Image>();
            RectTransform speedVisual = (RectTransform)speedBtn.transform.Find("Visual");
            RectTransform badge = R5UiKit.Rect(speedVisual, "SpeedBadge");
            float badgeD = 46f * u;
            R5UiKit.Place(badge, R5UiKit.TopRight, R5UiKit.TopRight, 14f * u, 12f * u, badgeD, badgeD);
            speedBadgeBg = R5UiKit.AddImage(badge, R5Glyphs.Circle(), R5Colors.PaperShade, false);
            RectTransform ringRt = R5UiKit.Stretch(badge, "Ring");
            R5UiKit.AddImage(ringRt, R5Glyphs.Ring(), R5Colors.DeepInk, false);
            speedBadgeText = R5UiKit.Text(badge, "Text", "1×", 22f * u, R5Colors.DeepInk, TextAlignmentOptions.Center, false, true);
            Stretch(speedBadgeText.rectTransform, 0f, 0f);

            // ---- toast + banner
            toastRt = R5UiKit.Rect(safeRoot, "Toast");
            R5UiKit.Place(toastRt, R5UiKit.TopCenter, R5UiKit.TopCenter, 0f, -(topY + pillH + 10f * u + 46f * u + 12f * u), 360f * u, 64f * u);
            Image tbg = R5UiKit.AddImage(toastRt, R5Glyphs.SoftRect(1f), new Color(0.055f, 0.184f, 0.486f, 0.94f), false);
            tbg.type = Image.Type.Sliced;
            tbg.pixelsPerUnitMultiplier = 1f / (1f * u);
            toast = R5UiKit.Text(toastRt, "Text", "", 28f * u, R5Colors.Paper, TextAlignmentOptions.Center, false, true);
            Stretch(toast.rectTransform, 24f * u, 0f);
            toast.enableWordWrapping = false;
            toast.enableAutoSizing = true;
            toast.fontSizeMin = 20f * u;
            toast.fontSizeMax = 28f * u;
            toastGroup = R5UiKit.Group(toastRt);
            toastGroup.alpha = 0f;
            toastGroup.blocksRaycasts = false;

            bannerRt = R5UiKit.Rect(safeRoot, "Banner");
            R5UiKit.Place(bannerRt, R5UiKit.TopCenter, R5UiKit.TopCenter, 0f, -(topY + 200f * u + 40f * u), 620f * u, 84f * u);
            Image bbg = R5UiKit.AddImage(bannerRt, R5Glyphs.SoftRect(1f), new Color(0.055f, 0.184f, 0.486f, 0.9f), false);
            bbg.type = Image.Type.Sliced;
            bbg.pixelsPerUnitMultiplier = 1f / (1.2f * u);
            banner = R5UiKit.Text(bannerRt, "Text", "", 40f * u, R5Colors.Paper, TextAlignmentOptions.Center, true, true);
            Stretch(banner.rectTransform, 24f * u, 0f);
            bannerGroup = R5UiKit.Group(bannerRt);
            bannerGroup.alpha = 0f;
            bannerGroup.blocksRaycasts = false;
        }

        TextMeshProUGUI BuildPill(RectTransform parent, string name, string iconName, float x, float pillW, float gap)
        {
            RectTransform pr = R5UiKit.Rect(parent, "Pill_" + name);
            R5UiKit.Place(pr, R5UiKit.TopLeft, R5UiKit.TopLeft, x, 0f, pillW, pillH);
            RectTransform bg = R5UiKit.Stretch(pr, "Bg");
            R5UiKit.Sliced(bg, "resource", 0.766f * u, Color.white, false);
            Sprite pearl = R5Sprites.Get("pearl_resource");
            if (pearl != null)
            {
                RectTransform prt = R5UiKit.Rect(pr, "Pearl");
                float ph = 43f * 0.766f * u, pw = 60f * 0.766f * u;
                R5UiKit.Place(prt, R5UiKit.BottomCenter, R5UiKit.BottomCenter, 0f, 2f * u, pw, ph);
                R5UiKit.AddImage(prt, pearl, Color.white, false);
            }
            RectTransform iconRt = R5UiKit.Rect(pr, "Icon");
            float iconH = 56f * u;
            R5UiKit.IconNamed(iconRt, iconName, iconH, null);
            R5UiKit.Place(iconRt, R5UiKit.CenterLeft, R5UiKit.CenterLeft, 28f * u, 2f * u, iconRt.sizeDelta.x, iconH);
            TextMeshProUGUI value = R5UiKit.Text(pr, "Value", "0/0", 42f * u, R5Colors.DeepInk, TextAlignmentOptions.Left, true, true);
            float vx = 28f * u + iconRt.sizeDelta.x + 8f * u;
            R5UiKit.Place(value.rectTransform, R5UiKit.CenterLeft, R5UiKit.CenterLeft, vx, 2f * u, pillW - vx - 14f * u, 58f * u);
            value.enableAutoSizing = true;
            value.fontSizeMin = 22f * u;
            value.fontSizeMax = 42f * u;
            value.enableWordWrapping = false;
            value.overflowMode = TextOverflowModes.Ellipsis;
            return value;
        }

        void BuildSkip()
        {
            float sw = 178f * u, sh = 84f * u;
            skipRoot = R5UiKit.Rect(safeRoot, "Skip");
            float skipX = Mathf.Max(0.040f * W, 56f * u);
            float skipY = Mathf.Max(0.030f * H, 32f * u);
            R5UiKit.Place(skipRoot, R5UiKit.BottomRight, R5UiKit.BottomRight, -skipX, skipY, sw, sh);
            skipGroup = R5UiKit.Group(skipRoot);
            skipGroup.alpha = 0f;
            skipGroup.blocksRaycasts = false;
            skipBg = R5UiKit.AddImage(skipRoot, R5Glyphs.SoftRect(1f), new Color(1f, 1f, 1f, 0.94f), true);
            skipBg.type = Image.Type.Sliced;
            skipBg.pixelsPerUnitMultiplier = 1f / (0.8f * u);
            skipHold = skipRoot.gameObject.AddComponent<R7SkipHold>();
            skipLabel = R5UiKit.Text(skipRoot, "Label", "跳过", 30f * u, new Color(0.10f, 0.17f, 0.33f, 1f), TextAlignmentOptions.Left, false, true);
            R5UiKit.Place(skipLabel.rectTransform, R5UiKit.CenterLeft, R5UiKit.CenterLeft, 34f * u, 2f * u, 76f * u, 42f * u);
            RectTransform chev = R5UiKit.Rect(skipRoot, "Chevron");
            R5UiKit.Place(chev, R5UiKit.CenterRight, R5UiKit.CenterRight, -30f * u, 2f * u, 24f * u, 24f * u);
            R5UiKit.AddImage(chev, R5Glyphs.Chevron(0), new Color(0.10f, 0.17f, 0.33f, 1f), false);
            skipBarBg = R5UiKit.Rect(skipRoot, "BarBg");
            R5UiKit.Place(skipBarBg, R5UiKit.BottomLeft, R5UiKit.BottomLeft, 22f * u, 11f * u, sw - 44f * u, 5f * u);
            Image barBg = R5UiKit.AddImage(skipBarBg, R5Glyphs.SoftRect(0.4f), new Color(0.10f, 0.17f, 0.33f, 0.18f), false);
            barBg.type = Image.Type.Sliced;
            barBg.pixelsPerUnitMultiplier = 1f / (0.5f * u);
            RectTransform fillRt = R5UiKit.Rect(skipBarBg, "Fill");
            fillRt.anchorMin = new Vector2(0f, 0f);
            fillRt.anchorMax = new Vector2(0f, 1f);
            fillRt.pivot = new Vector2(0f, 0.5f);
            fillRt.anchoredPosition = Vector2.zero;
            fillRt.sizeDelta = new Vector2(0f, 0f);
            skipBarFill = R5UiKit.AddImage(fillRt, R5Glyphs.SoftRect(1f), new Color(0.98f, 0.70f, 0.34f, 1f), false);
            skipBarFill.type = Image.Type.Sliced;
            skipBarFill.pixelsPerUnitMultiplier = 1f / (0.5f * u);
        }

        void BuildCameraControls()
        {
            float x = Mathf.Max(0.028f * W, 40f * u);
            float y = Mathf.Max(0.030f * H, 32f * u);
            float h = 72f * u;
            autoGroup = BuildCameraPill("AutoCam", "恢复自动镜头", x, y, 268f * u, h, new Color(0.055f, 0.184f, 0.486f, 0.92f), R5Colors.Paper, () => { if (OnResumeAuto != null) OnResumeAuto(); }, out autoLabel);
            shakeGroup = BuildCameraPill("ShakeBtn", "震屏：开", x + 282f * u, y, 210f * u, h, new Color(0.10f, 0.17f, 0.33f, 0.86f), R5Colors.Paper, () => { if (OnToggleShake != null) OnToggleShake(); }, out shakeLabel);
        }

        CanvasGroup BuildCameraPill(string name, string label, float x, float y, float w, float h, Color bg, Color fg, Action onClick, out TextMeshProUGUI txt)
        {
            RectTransform rt = R5UiKit.Rect(safeRoot, name);
            R5UiKit.Place(rt, R5UiKit.BottomLeft, R5UiKit.BottomLeft, x, y, w, h);
            Image bgImg = R5UiKit.AddImage(rt, R5Glyphs.SoftRect(1f), bg, true);
            bgImg.type = Image.Type.Sliced;
            bgImg.pixelsPerUnitMultiplier = 1f / (0.8f * u);
            Image hit = R5UiKit.AddImage(rt, null, new Color(0f, 0f, 0f, 0f), true);
            hit.raycastTarget = true;
            Button btn = R5UiKit.MakeButton(rt, onClick, "ui_click", 0.8f);
            btn.targetGraphic = hit;
            txt = R5UiKit.Text(rt, "Label", label, 28f * u, fg, TextAlignmentOptions.Center, false, true);
            Stretch(txt.rectTransform, 12f * u, 0f);
            txt.enableAutoSizing = true;
            txt.fontSizeMin = 20f * u;
            txt.fontSizeMax = 28f * u;
            CanvasGroup g = R5UiKit.Group(rt);
            g.alpha = 0f;
            g.blocksRaycasts = false;
            return g;
        }

        public void SetCameraState(bool autoPaused, bool shakeOn, bool active)
        {
            autoPausedShown = autoPaused;
            shakeShown = shakeOn;
            camActive = active;
        }

        void BuildOverlays()
        {
            // ---- pause overlay
            pauseRoot = R5UiKit.Stretch(root, "Pause");
            R5UiKit.AddImage(pauseRoot, null, new Color(0.03f, 0.07f, 0.15f, 0.55f), true);
            pauseCard = R5CardRect(pauseRoot, "PauseCard", 560f * u, 380f * u, 32f);
            pauseTitle = R5UiKit.Text(pauseCard, "Title", "已暂停", 40f * u, R5Colors.DeepInk, TextAlignmentOptions.Center, true, true);
            R5UiKit.Place(pauseTitle.rectTransform, R5UiKit.Center, R5UiKit.Center, 0f, 108f * u, 460f * u, 56f * u);
            TextMeshProUGUI ph = R5UiKit.Text(pauseCard, "Hint", "空格 继续 · 1 / 2 / 3 切换速度", 22f * u, R5Colors.InkSoft, TextAlignmentOptions.Center, false, false);
            R5UiKit.Place(ph.rectTransform, R5UiKit.Center, R5UiKit.Center, 0f, 50f * u, 480f * u, 34f * u);
            RectTransform cont = MakeR5Button(pauseCard, "Resume", "继续", new Vector2(0f, -26f * u), new Vector2(240f * u, 68f * u), R5Colors.Teal, R5Colors.Paper, 28f * u,
                () => { if (ctrl != null) ctrl.SetPaused(false); });
            RectTransform back1 = MakeR5Button(pauseCard, "ToMenu", "回到主菜单", new Vector2(0f, -116f * u), new Vector2(280f * u, 64f * u), R5Colors.PaperShade, R5Colors.DeepInk, 26f * u,
                () => { R7Day10Flow.RequestReturnToMenu(); });
            pauseRoot.gameObject.SetActive(false);

            // ---- result sheet
            resultRoot = R5UiKit.Stretch(root, "Result");
            R5UiKit.AddImage(resultRoot, null, new Color(0.03f, 0.07f, 0.15f, 0.6f), true);
            resultCard = R5CardRect(resultRoot, "ResultCard", 860f * u, 560f * u, 32f);
            resultTitle = R5UiKit.Text(resultCard, "Title", "", 44f * u, R5Colors.DeepInk, TextAlignmentOptions.Center, true, true);
            R5UiKit.Place(resultTitle.rectTransform, R5UiKit.Center, R5UiKit.Center, 0f, 190f * u, 760f * u, 60f * u);
            resultBody = R5UiKit.Text(resultCard, "Body", "", 26f * u, R5Colors.InkSoft, TextAlignmentOptions.Center, false, false, true);
            R5UiKit.Place(resultBody.rectTransform, R5UiKit.Center, R5UiKit.Center, 0f, 0f, 740f * u, 280f * u);
            resultBody.lineSpacing = 8f;
            RectTransform back2 = MakeR5Button(resultCard, "ToMenu", "回到主菜单", new Vector2(0f, -206f * u), new Vector2(280f * u, 68f * u), R5Colors.Teal, R5Colors.Paper, 28f * u,
                () => { R7Day10Flow.RequestReturnToMenu(); });
            resultBtn = back2.GetComponent<Button>();
            resultRoot.gameObject.SetActive(false);
        }

        RectTransform R5CardRect(RectTransform parent, string name, float w, float h, float radius)
        {
            RectTransform card = R5UiKit.Rect(parent, name);
            card.sizeDelta = new Vector2(w, h);
            RectTransform sh = R5UiKit.Rect(card, "Shadow");
            sh.anchorMin = Vector2.zero; sh.anchorMax = Vector2.one;
            sh.offsetMin = new Vector2(-6f * u, -9f * u); sh.offsetMax = new Vector2(6f * u, 5f * u);
            Image si = sh.gameObject.AddComponent<Image>();
            si.sprite = R5Glyphs.SoftRect(0.2f); si.type = Image.Type.Sliced;
            si.pixelsPerUnitMultiplier = 1f / (0.6f * u);
            si.color = R5Colors.Shadow; si.raycastTarget = false;
            float ppu = 1f / (Mathf.Max(0.1f, radius / 16f) * u);
            RectTransform fill = R5UiKit.Stretch(card, "Fill");
            Image fi = fill.gameObject.AddComponent<Image>();
            fi.sprite = R5UiKit.SolidRounded; fi.type = Image.Type.Sliced; fi.pixelsPerUnitMultiplier = ppu;
            fi.color = R5Colors.Paper; fi.raycastTarget = true;
            RectTransform outline = R5UiKit.Stretch(card, "Outline");
            Image oi = outline.gameObject.AddComponent<Image>();
            oi.sprite = R5UiKit.OutlineRounded; oi.type = Image.Type.Sliced; oi.pixelsPerUnitMultiplier = ppu;
            oi.color = R5Colors.A(R5Colors.PaperShade, 0.9f); oi.raycastTarget = false;
            return card;
        }

        RectTransform MakeR5Button(Transform parent, string name, string label, Vector2 pos, Vector2 size, Color fillColor, Color textColor, float fontSize, Action onClick)
        {
            RectTransform rt = R5UiKit.Rect(parent, name);
            R5UiKit.Place(rt, R5UiKit.Center, R5UiKit.Center, pos.x, pos.y, size.x, size.y);
            RectTransform sh = R5UiKit.Rect(rt, "Shadow");
            sh.anchorMin = Vector2.zero; sh.anchorMax = Vector2.one;
            sh.offsetMin = new Vector2(0f, -5f * u); sh.offsetMax = new Vector2(0f, -1f * u);
            Image si = sh.gameObject.AddComponent<Image>();
            si.sprite = R5Glyphs.SoftRect(0.3f); si.type = Image.Type.Sliced;
            si.pixelsPerUnitMultiplier = 1f / (size.y * 0.5f / 16f * 1.3f);
            si.color = R5Colors.Shadow; si.raycastTarget = false;
            RectTransform fill = R5UiKit.Stretch(rt, "Fill");
            Image fi = fill.gameObject.AddComponent<Image>();
            fi.sprite = R5UiKit.SolidRounded; fi.type = Image.Type.Sliced;
            fi.pixelsPerUnitMultiplier = 1f / (size.y * 0.5f / 16f * 1.1f);
            fi.color = fillColor;
            fi.raycastTarget = true;
            Image hit = R5UiKit.AddImage(rt, null, new Color(0f, 0f, 0f, 0f), true);
            hit.raycastTarget = true;
            Button btn = R5UiKit.MakeButton(rt, onClick, "ui_click", 0.8f);
            btn.targetGraphic = hit;
            TextMeshProUGUI txt = R5UiKit.Text(rt, "Label", label, fontSize, textColor, TextAlignmentOptions.Center, false, true);
            Stretch(txt.rectTransform, 12f * u, 0f);
            txt.enableAutoSizing = true;
            txt.fontSizeMin = fontSize * 0.7f;
            txt.fontSizeMax = fontSize;
            return rt;
        }

        static void Stretch(RectTransform rt, float padX, float padY)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padX, padY);
            rt.offsetMax = new Vector2(-padX, -padY);
        }

        static Texture2D BuildFogTexture()
        {
            const int w = 256, h = 144;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float fx = (float)x / w, fy = (float)y / h;
                    float n = 0f, amp = 0.55f, tot = 0f;
                    float sx = fx * 4.5f + 0.3f, sy = fy * 2.6f + 1.7f;
                    for (int o = 0; o < 4; o++)
                    {
                        n += ValueNoise(sx, sy, o * 17 + 3) * amp;
                        tot += amp; amp *= 0.55f; sx *= 2.03f; sy *= 2.01f;
                    }
                    n /= tot;
                    float nx = fx * 2f - 1f, ny = fy * 2f - 1f;
                    float edge = Mathf.Max(Mathf.Abs(nx), Mathf.Abs(ny));
                    float mask = Mathf.SmoothStep(0.30f, 1.02f, edge);
                    float corner = Mathf.Clamp01((Mathf.Abs(nx) * Mathf.Abs(ny)) * 2.2f);
                    float a = (0.35f + 0.65f * n) * Mathf.Clamp01(mask * 0.95f + corner * 0.35f);
                    byte a8 = (byte)(Mathf.Clamp01(a) * 255f);
                    px[y * w + x] = new Color32(255, 255, 255, a8);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            return tex;
        }

        static float ValueNoise(float x, float y, int seed)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float tx = x - xi, ty = y - yi;
            tx = tx * tx * (3f - 2f * tx); ty = ty * ty * (3f - 2f * ty);
            float a = Hash01(xi, yi, seed), b = Hash01(xi + 1, yi, seed), c = Hash01(xi, yi + 1, seed), d = Hash01(xi + 1, yi + 1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), ty);
        }

        static float Hash01(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 144665 + 1013904223);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xffff) / 65535f;
            }
        }

        // ============================================================ opening controls

        public void SetWidgetsAlphaTarget(float a) { widgetsTarget = Mathf.Clamp01(a); }
        public void SetFogTarget(float a) { fogTarget = Mathf.Clamp01(a); }

        public void SetSkipVisible(bool v)
        {
            skipTarget = v ? 1f : 0f;
            if (!v)
            {
                skipProgress = 0f;
                if (skipHold != null) skipHold.held = false;
            }
        }

        public void EndOpening()
        {
            openingMode = false;
            widgetsTarget = 1f;
            SetSkipVisible(false);
            OnSkipTriggered = null;
            SetButtonsEnabled(true);
            AudioManager.SetHeartbeatIntensity(0.35f);
        }

        public void SetButtonsEnabled(bool on)
        {
            buttonsEnabled = on;
            if (rightGroup != null) rightGroup.alpha = on ? 1f : 0.5f;
            if (pauseBtn != null) pauseBtn.interactable = on;
            if (speedBtn != null) speedBtn.interactable = on;
        }

        void CycleSpeed()
        {
            if (ctrl == null) return;
            float s = ctrl.speed;
            float next = s < 1.5f ? 2f : s < 2.5f ? 3f : 1f;
            ctrl.SetSpeed(next);
        }

        public void OnSpeedChanged(float s)
        {
            if (speedBadgeText == null) return;
            int idx = s >= 2.5f ? 2 : s >= 1.5f ? 1 : 0;
            string txt = (idx + 1) + "×";
            if (speedBadgeText.text != txt) speedBadgeText.text = txt;
            Color bg = idx > 0 ? R5Colors.Teal : R5Colors.Paper;
            if (speedBadgeBg != null && speedBadgeBg.color != bg) speedBadgeBg.color = bg;
            speedBadgeText.color = idx > 0 ? Color.white : R5Colors.DeepInk;
        }

        public void OnPauseChanged(bool paused)
        {
            if (pauseRoot != null) pauseRoot.gameObject.SetActive(paused);
            if (paused && resultRoot != null && !resultRoot.gameObject.activeSelf) pauseRoot.transform.SetAsLastSibling();
        }

        public void ShowBanner(string text, float hold)
        {
            if (banner == null) return;
            banner.text = text;
            bannerUntil = Time.unscaledTime + hold;
        }

        public void ShowToast(string text, float hold = 2.2f)
        {
            if (toast == null) return;
            toast.text = text;
            toastUntil = Time.unscaledTime + hold;
        }

        public void HandleEvent(Dictionary<string, object> e)
        {
            string type = D10.Json.Str(e, "type", "");
            if (type == "start")
            {
                totalReachable = D10.Json.Int(e, "reachableResidents", 0);
                totalResidents = D10.Json.Int(e, "residentTotal", totalReachable);
                waveTotal = D10.Json.Int(e, "waveCount", 0);
                stranded = D10.Json.Int(e, "strandedResidents", 0);
            }
            else if (type == "wave")
            {
                currentWave = D10.Json.Int(e, "wave", 1);
                curWaveCount = D10.Json.Int(e, "count", 0);
            }
            else if (type == "rescue") { rescued++; rescuePulse = 0.22f; }
            else if (type == "dissipate") { }
            else if (type == "stranded") { stranded++; }
            else if (type == "building_hit") { hitPulse = Mathf.Max(hitPulse, 0.12f); }
            else if (type == "building_damage_stage")
            {
                string stage = D10.Json.Str(e, "damageStage", "");
                string prev = D10.Json.Str(e, "prevStage", "");
                string cause = D10.Json.Str(e, "cause", "");
                bool heart = D10.Json.Str(e, "buildingKind", "") == "ocean_heart";
                string msg = "";
                if (stage == "critical") msg = heart ? "海洋之心濒临破碎" : "建筑濒临倒塌";
                else if (stage == "damaged") msg = heart ? "海洋之心出现裂痕" : "建筑受损";
                else if (stage == "intact" && cause == "repair" && (prev == "damaged" || prev == "critical")) msg = "建筑被修复";
                if (!string.IsNullOrEmpty(msg)) ShowToast(msg, 2.2f);
            }
            else if (type == "building_destroyed")
            {
                bool heart = D10.Json.Str(e, "buildingKind", "") == "ocean_heart";
                if (heart) ShowToast("海洋之心破碎", 2.8f); else ShowToast("建筑倒塌", 2.0f);
            }
            else if (type == "fountain_stage")
            {
                string stage = D10.Json.Str(e, "stage", "");
                if (stage == "damaged") ShowToast("喷泉出现裂痕", 2.2f);
                else if (stage == "critical") ShowToast("喷泉摇摇欲坠", 2.4f);
                else if (stage == "ruined") ShowToast("喷泉即将枯竭", 2.4f);
            }
            else if (type == "fountain_destroyed") { ShowToast("喷泉枯竭", 2.8f); }
        }

        public void OnSimulationEnded()
        {
            if (pauseRoot != null) pauseRoot.gameObject.SetActive(false);
            AudioManager.StopHeartbeat();
        }

        public void ShowResultSheet(string title, string body)
        {
            resultShown = true;
            if (resultTitle != null) resultTitle.text = title;
            if (resultBody != null) resultBody.text = body;
            if (resultRoot != null)
            {
                resultRoot.gameObject.SetActive(true);
                resultRoot.SetAsLastSibling();
            }
            if (pauseRoot != null) pauseRoot.gameObject.SetActive(false);
        }

        public void HideForEnding()
        {
            if (canvas != null) canvas.enabled = false;
        }

        public void Tick()
        {
            if (ctrl == null || canvas == null) return;
            float udt = Time.unscaledDeltaTime;
            float uTime = Time.unscaledTime;

            if (widgetsGroup != null) widgetsGroup.alpha = Mathf.MoveTowards(widgetsGroup.alpha, widgetsTarget, udt / 0.55f);
            if (fogImg != null)
            {
                float fa = Mathf.MoveTowards(fogImg.color.a, fogTarget * 0.8f, udt / 0.7f);
                fogImg.color = new Color(0.50f, 0.62f, 0.86f, fa);
            }
            bool camVisible = camActive && widgetsGroup != null && widgetsGroup.alpha > 0.5f && !openingMode;
            if (autoGroup != null)
            {
                float target = camVisible && autoPausedShown ? 1f : 0f;
                autoGroup.alpha = Mathf.MoveTowards(autoGroup.alpha, target, udt / 0.2f);
                autoGroup.blocksRaycasts = autoGroup.alpha > 0.5f;
            }
            if (shakeGroup != null)
            {
                float target = camVisible ? 1f : 0f;
                shakeGroup.alpha = Mathf.MoveTowards(shakeGroup.alpha, target, udt / 0.25f);
                shakeGroup.blocksRaycasts = shakeGroup.alpha > 0.5f;
                if (shakeLabel != null)
                {
                    string lab = shakeShown ? "震屏：开" : "震屏：关";
                    if (shakeLabel.text != lab) shakeLabel.text = lab;
                }
            }

            bool activeOpening = openingMode && ctrl.openingRequested && ctrl.opening != null && ctrl.opening.Active;
            if (skipGroup != null)
            {
                skipGroup.alpha = Mathf.MoveTowards(skipGroup.alpha, skipTarget, udt / 0.18f);
                skipGroup.blocksRaycasts = skipTarget > 0.5f && activeOpening;
                if (activeOpening && skipTarget > 0.5f)
                {
                    bool held = skipHold != null && skipHold.held;
                    if (held) skipProgress = Mathf.Min(1f, skipProgress + udt / 0.8f);
                    else skipProgress = Mathf.MoveTowards(skipProgress, 0f, udt / 0.18f);
                    if (skipProgress >= 1f)
                    {
                        skipProgress = 0f;
                        if (skipHold != null) skipHold.held = false;
                        Action cb = OnSkipTriggered;
                        OnSkipTriggered = null;
                        if (cb != null) cb();
                    }
                }
                else skipProgress = 0f;
                if (skipBarFill != null)
                {
                    float fullW = skipBarBg != null ? Mathf.Max(1f, skipBarBg.sizeDelta.x) : 1f;
                    skipBarFill.rectTransform.sizeDelta = new Vector2(fullW * skipProgress, 0f);
                }
            }

            if (toastGroup != null)
            {
                float target = uTime < toastUntil ? 1f : 0f;
                toastGroup.alpha = Mathf.MoveTowards(toastGroup.alpha, target, udt * 5f);
            }
            if (bannerGroup != null)
            {
                float target = uTime < bannerUntil ? 1f : 0f;
                bannerGroup.alpha = Mathf.MoveTowards(bannerGroup.alpha, target, udt * 5f);
            }
            rescuePulse = Mathf.Max(0f, rescuePulse - udt);
            hitPulse = Mathf.Max(0f, hitPulse - udt);
            if (rightGroup != null) rightGroup.alpha = Mathf.MoveTowards(rightGroup.alpha, (buttonsEnabled ? 1f : 0.5f) + hitPulse * 0.3f, udt * 4f);

            if (uTime < nextSlowTick) return;
            nextSlowTick = uTime + 0.08f;
            D10.DestroySimulation sim = ctrl.sim;
            if (sim == null) return;
            int alive = 0, total = 0;
            if (sim.L != null && sim.L.attackable != null)
            {
                total = sim.L.attackable.Count;
                foreach (int bi in sim.L.attackable) if (bi >= 0 && bi < sim.bAlive.Length && sim.bAlive[bi]) alive++;
            }
            int popTotal = totalResidents > 0 ? totalResidents : sim.monsters.Count;
            if (aliveValue != null && alive != lastAlive)
            {
                lastAlive = alive;
                aliveValue.text = alive + "/" + total;
            }
            if (rescuedValue != null && (rescued != lastRescued || rescuedValue.text.Length == 0 || rescuedValue.text == "0/0"))
            {
                lastRescued = rescued;
                rescuedValue.text = rescued + "/" + popTotal;
            }
            int mins = (23 * 60 + 40 + (int)sim.now) % 1440;
            string tl = R5Clock.Format(mins / 60, mins % 60);
            if (timeText != null && tl != lastTime)
            {
                lastTime = tl;
                timeText.text = tl;
            }
            int dispWave = 0;
            if (sim.waves != null)
                for (int i = 0; i < sim.waves.Length; i++) if (sim.waves[i].started) dispWave = i + 1;
            int waveCount = sim.waves != null ? sim.waves.Length : waveTotal;
            string sec = "";
            if (dispWave > 0)
            {
                sec = "第 " + dispWave + " / " + waveCount + " 波";
                if (curWaveCount > 0) sec += " · 影子 " + curWaveCount + " 只";
            }
            else sec = "夜色渐近 · 影子将至";
            if (sim.heartBuilt)
                sec += sim.heartDestroyed ? " · 心碎" : " · 海洋之心 " + Mathf.CeilToInt((float)(sim.heartBuildingIndex >= 0 ? sim.bHp[sim.heartBuildingIndex] : 0));
            if (sim.fountainMaxHp > 0.0 && sim.d != null && sim.d.IsMarch)
                sec += sim.fountainDestroyed ? " · 喷泉枯竭" : " · 喷泉 " + Mathf.CeilToInt((float)sim.fountainHp);
            if (secRoot != null)
            {
                bool show = showSecondary && widgetsGroup != null && widgetsGroup.alpha > 0.4f;
                if (secRoot.gameObject.activeSelf != show) secRoot.gameObject.SetActive(show);
                if (show && secText != null && secText.text != sec) secText.text = sec;
            }
            if (sim.ended && !resultShown && pauseRoot != null && pauseRoot.gameObject.activeSelf) pauseRoot.gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            if (canvas != null) Destroy(canvas.gameObject);
            if (fogTex != null) Destroy(fogTex);
            AudioManager.StopHeartbeat();
        }
    }

    public class R7SkipHold : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public bool held;

        public void OnPointerDown(PointerEventData e) { held = true; }
        public void OnPointerUp(PointerEventData e) { held = false; }
        public void OnPointerExit(PointerEventData e) { held = false; }
        void OnDisable() { held = false; }
    }
}
