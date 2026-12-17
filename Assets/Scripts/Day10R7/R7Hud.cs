using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using D10 = Day10;

namespace Day10R7
{
    // Player-facing day-10 HUD: watercolor paper style, safe area aware, no management controls.
    public class R7Hud : MonoBehaviour
    {
        R7BattleController ctrl;
        Canvas canvas;
        CanvasGroup canvasGroup;
        RectTransform safe;
        Image tint, barBg, barFill;
        TextMeshProUGUI fountainState, waveText, resTitle, resDetail, hintText;
        TextMeshProUGUI banner, toast;
        CanvasGroup bannerGroup, toastGroup;
        float bannerUntil, toastUntil;
        float tintPulse;
        float nextSlowTick;
        int rescued, dissipated, stranded, totalResidents, totalReachable, currentWave, waveTotal;
        float introUntil;
        Button pauseBtn, speed1, speed2, speed3;
        TextMeshProUGUI pauseLabel;
        GameObject pauseRoot;
        GameObject resultRoot;
        TextMeshProUGUI resultTitle, resultBody;
        Button resultBtn;
        bool resultShown;
        float simTimeView;

        public bool PausedOverlayVisible => pauseRoot != null && pauseRoot.activeSelf;
        public bool ResultVisible => resultRoot != null && resultRoot.activeSelf;
        public bool Visible => canvas != null && canvas.enabled;
        public string ResultTitleText => resultTitle != null ? resultTitle.text : "";
        public string ResultBodyText => resultBody != null ? resultBody.text : "";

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

            var safeRt = UiKit.CreateRect("Safe", go.transform);
            safeRt.anchorMin = Vector2.zero; safeRt.anchorMax = Vector2.one;
            safeRt.offsetMin = Vector2.zero; safeRt.offsetMax = Vector2.zero;
            safe = safeRt;
            UpdateSafeArea();

            var tintRt = UiKit.CreateRect("WorldTint", go.transform);
            tintRt.anchorMin = Vector2.zero; tintRt.anchorMax = Vector2.one;
            tintRt.offsetMin = Vector2.zero; tintRt.offsetMax = Vector2.zero;
            tint = UiKit.AddImage(tintRt, UiKit.DotSprite, new Color(1f, 0.63f, 0.24f, 0.02f));
            tint.raycastTarget = false;

            // top-left fountain panel
            RectTransform fp = Panel(safe, "FountainPanel", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -24f), new Vector2(430f, 132f));
            Text(fp, "Title", "城镇建筑", 28f, new Vector2(-fp.sizeDelta.x * 0.5f + 22f + 100f, fp.sizeDelta.y * 0.5f - 20f - 18f), new Vector2(200f, 36f), TextAlignmentOptions.Left, UiKit.Ink);
            fountainState = Text(fp, "State", "存活 0/0", 22f, new Vector2(fp.sizeDelta.x * 0.5f - 16f - 110f, fp.sizeDelta.y * 0.5f - 20f - 18f), new Vector2(220f, 32f), TextAlignmentOptions.Right, new Color(0.36f, 0.3f, 0.24f));
            var bgRt = UiKit.CreateRect("BarBg", fp);
            bgRt.anchoredPosition = new Vector2(0f, 2f);
            bgRt.sizeDelta = new Vector2(fp.sizeDelta.x - 44f, 18f);
            barBg = UiKit.AddImage(bgRt, UiKit.InsetSprite, new Color(0.3f, 0.25f, 0.2f, 0.25f));
            barBg.type = Image.Type.Sliced;
            var fillRt = UiKit.CreateRect("BarFill", bgRt);
            fillRt.anchorMin = new Vector2(0f, 0f); fillRt.anchorMax = new Vector2(0f, 1f);
            fillRt.pivot = new Vector2(0f, 0.5f);
            fillRt.anchoredPosition = new Vector2(2f, 0f);
            fillRt.sizeDelta = new Vector2(bgRt.sizeDelta.x - 4f, -4f);
            barFill = UiKit.AddImage(fillRt, UiKit.InsetSprite, UiKit.Teal);
            barFill.type = Image.Type.Sliced;
            waveText = Text(fp, "Wave", "准备中", 20f, new Vector2(-fp.sizeDelta.x * 0.5f + 22f + 193f, -fp.sizeDelta.y * 0.5f + 14f + 14f), new Vector2(386f, 28f), TextAlignmentOptions.Left, new Color(0.42f, 0.36f, 0.3f));

            // top-right residents panel
            RectTransform rp = Panel(safe, "ResidentPanel", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -24f), new Vector2(360f, 106f));
            resTitle = Text(rp, "ResTitle", "居民 0", 26f, new Vector2(-rp.sizeDelta.x * 0.5f + 20f + 160f, rp.sizeDelta.y * 0.5f - 14f - 17f), new Vector2(320f, 34f), TextAlignmentOptions.Left, UiKit.Ink);
            resDetail = Text(rp, "ResDetail", "获救 0 · 消散 0 · 滞留 0", 20f, new Vector2(-rp.sizeDelta.x * 0.5f + 20f + 160f, -18f), new Vector2(330f, 30f), TextAlignmentOptions.Left, new Color(0.4f, 0.34f, 0.28f));

            // bottom control bar
            RectTransform bar = Panel(safe, "ControlBar", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(520f, 92f));
            pauseBtn = UiKit.CreateButton(bar, "暂停", new Vector2(124f, 58f), new Vector2(-186f, 0f), () => { if (ctrl != null) ctrl.TogglePause(); }, 26f);
            pauseLabel = pauseBtn.GetComponentInChildren<TextMeshProUGUI>();
            speed1 = UiKit.CreateButton(bar, "1×", new Vector2(82f, 54f), new Vector2(-52f, 0f), () => SetSpeed(1f), 24f);
            speed2 = UiKit.CreateButton(bar, "2×", new Vector2(82f, 54f), new Vector2(42f, 0f), () => SetSpeed(2f), 24f);
            speed3 = UiKit.CreateButton(bar, "3×", new Vector2(82f, 54f), new Vector2(136f, 0f), () => SetSpeed(3f), 24f);
            hintText = Text(safe, "Hint", "观察模式 · 拖动画面 / 滚轮或双指缩放", 18f, new Vector2(0f, 122f), new Vector2(700f, 26f), TextAlignmentOptions.Center, new Color(0.96f, 0.92f, 0.84f, 0.85f));
            hintText.rectTransform.anchorMin = new Vector2(0.5f, 0f); hintText.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            hintText.rectTransform.anchoredPosition = new Vector2(0f, 126f);

            // banner + toast
            RectTransform bn = UiKit.CreateRect("Banner", safe);
            bn.anchorMin = new Vector2(0.5f, 1f); bn.anchorMax = new Vector2(0.5f, 1f);
            bn.anchoredPosition = new Vector2(0f, -150f); bn.sizeDelta = new Vector2(640f, 84f);
            UiKit.AddImage(bn, UiKit.PanelSprite, new Color(0.98f, 0.95f, 0.88f, 0.9f));
            banner = Text(bn, "BannerText", "", 40f, Vector2.zero, new Vector2(600f, 70f), TextAlignmentOptions.Center, UiKit.Ink);
            bannerGroup = bn.gameObject.AddComponent<CanvasGroup>();
            bannerGroup.alpha = 0f; bannerGroup.blocksRaycasts = false;
            RectTransform tst = UiKit.CreateRect("Toast", safe);
            tst.anchorMin = new Vector2(0.5f, 0f); tst.anchorMax = new Vector2(0.5f, 0f);
            tst.anchoredPosition = new Vector2(0f, 190f); tst.sizeDelta = new Vector2(460f, 52f);
            UiKit.AddImage(tst, UiKit.PanelSprite, new Color(0.32f, 0.16f, 0.12f, 0.85f));
            toast = Text(tst, "ToastText", "", 26f, Vector2.zero, new Vector2(430f, 44f), TextAlignmentOptions.Center, new Color(1f, 0.93f, 0.85f));
            toastGroup = tst.gameObject.AddComponent<CanvasGroup>();
            toastGroup.alpha = 0f; toastGroup.blocksRaycasts = false;

            BuildPauseOverlay(go.transform);
            BuildResultSheet(go.transform);
            AudioManager.BeginHeartbeat();
            AudioManager.SetHeartbeatIntensity(0.35f);
            initialSpeed = ctrl.speed;
            OnSpeedChanged(ctrl.speed);
            ShowBanner("第 十 日", 2.6f);
            introUntil = Time.unscaledTime + 2.6f;
        }

        float initialSpeed = 1f;

        RectTransform Panel(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var rt = UiKit.CreateRect(name, parent);
            rt.anchorMin = anchor; rt.anchorMax = anchor; rt.pivot = pivot;
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            var sh = UiKit.CreateRect(name + "_Shadow", parent);
            sh.anchorMin = anchor; sh.anchorMax = anchor; sh.pivot = pivot;
            sh.anchoredPosition = pos + new Vector2(0f, -6f); sh.sizeDelta = size + new Vector2(10f, 12f);
            UiKit.AddImage(sh, UiKit.PanelSprite, new Color(0.16f, 0.12f, 0.09f, 0.22f));
            sh.SetSiblingIndex(rt.GetSiblingIndex());
            UiKit.AddImage(rt, UiKit.PanelSprite, new Color(0.984f, 0.957f, 0.894f, 0.95f), true);
            return rt;
        }

        TextMeshProUGUI Text(Transform parent, string name, string text, float size, Vector2 pos, Vector2 rectSize,
            TextAlignmentOptions align, Color color)
        {
            var t = UiKit.CreateText(parent, name, text, size, pos, rectSize, color, align);
            return t;
        }

        void BuildPauseOverlay(Transform parent)
        {
            var root = UiKit.CreateRect("PauseRoot", parent);
            root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one;
            root.offsetMin = Vector2.zero; root.offsetMax = Vector2.zero;
            var dim = UiKit.AddImage(root, UiKit.DotSprite, new Color(0.08f, 0.06f, 0.05f, 0.5f), true);
            dim.raycastTarget = true;
            var p = UiKit.CreateRect("PausePanel", root);
            p.sizeDelta = new Vector2(520f, 340f);
            UiKit.AddImage(p, UiKit.PanelSprite, new Color(0.984f, 0.957f, 0.894f, 0.98f), true);
            UiKit.CreateText(p, "PauseTitle", "已暂停", 40f, new Vector2(0f, 100f), new Vector2(420f, 56f), UiKit.Ink);
            var hint = UiKit.CreateText(p, "PauseHint", "空格 继续 · 1 / 2 / 3 切换速度", 22f, new Vector2(0f, 44f), new Vector2(460f, 32f), new Color(0.42f, 0.36f, 0.3f));
            UiKit.CreateButton(p, "继续", new Vector2(220f, 64f), new Vector2(0f, -34f), () => { if (ctrl != null) ctrl.SetPaused(false); }, 28f);
            UiKit.CreateButton(p, "回到主菜单", new Vector2(260f, 64f), new Vector2(0f, -116f), () => { R7Day10Flow.RequestReturnToMenu(); }, 26f);
            pauseRoot = root.gameObject;
            pauseRoot.SetActive(false);
        }

        void BuildResultSheet(Transform parent)
        {
            var root = UiKit.CreateRect("ResultRoot", parent);
            root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one;
            root.offsetMin = Vector2.zero; root.offsetMax = Vector2.zero;
            var dim = UiKit.AddImage(root, UiKit.DotSprite, new Color(0.08f, 0.06f, 0.05f, 0.62f), true);
            dim.raycastTarget = true;
            var p = UiKit.CreateRect("ResultPanel", root);
            p.sizeDelta = new Vector2(820f, 560f);
            UiKit.AddImage(p, UiKit.PanelSprite, new Color(0.984f, 0.957f, 0.894f, 0.98f), true);
            resultTitle = UiKit.CreateText(p, "ResultTitle", "", 44f, new Vector2(0f, 190f), new Vector2(720f, 60f), UiKit.Ink);
            resultBody = UiKit.CreateText(p, "ResultBody", "", 26f, new Vector2(0f, 0f), new Vector2(700f, 260f), new Color(0.3f, 0.25f, 0.2f));
            resultBody.alignment = TextAlignmentOptions.Center;
            resultBtn = UiKit.CreateButton(p, "回到主菜单", new Vector2(280f, 68f), new Vector2(0f, -190f), () => { R7Day10Flow.RequestReturnToMenu(); }, 28f);
            resultRoot = root.gameObject;
            resultRoot.SetActive(false);
        }

        void SetSpeed(float s)
        {
            if (ctrl != null) ctrl.SetSpeed(s);
        }

        public void OnSpeedChanged(float s)
        {
            if (speed1 == null) return;
            Color active = new Color(0.18f, 0.7f, 0.66f, 1f);
            Color normal = Color.white;
            SetSpeedColor(speed1, Mathf.Abs(s - 1f) < 0.01f ? active : normal);
            SetSpeedColor(speed2, Mathf.Abs(s - 2f) < 0.01f ? active : normal);
            SetSpeedColor(speed3, Mathf.Abs(s - 3f) < 0.01f ? active : normal);
        }

        void SetSpeedColor(Button b, Color c)
        {
            if (b == null) return;
            var img = b.GetComponent<Image>();
            if (img != null) img.color = c;
        }

        public void OnPauseChanged(bool paused)
        {
            if (pauseRoot != null) pauseRoot.SetActive(paused);
            if (pauseLabel != null) pauseLabel.text = paused ? "继续" : "暂停";
            if (paused && canvas != null) pauseRoot.transform.SetAsLastSibling();
        }

        void UpdateSafeArea()
        {
            if (safe == null) return;
            float w = Mathf.Max(1, Screen.width), h = Mathf.Max(1, Screen.height);
            Rect sa = Screen.safeArea;
            safe.anchorMin = new Vector2(sa.xMin / w, sa.yMin / h);
            safe.anchorMax = new Vector2(sa.xMax / w, sa.yMax / h);
            safe.offsetMin = Vector2.zero; safe.offsetMax = Vector2.zero;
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
                int count = D10.Json.Int(e, "count", 0);
                ShowBanner(currentWave >= waveTotal && waveTotal > 1 ? "最后的夜 · 影子 " + count + " 只" : "第 " + currentWave + " 波 · 影子 " + count + " 只", 2.4f);
            }
            else if (type == "rescue") rescued++;
            else if (type == "dissipate") dissipated++;
            else if (type == "stranded") stranded++;
            else if (type == "building_hit")
            {
                tintPulse = Mathf.Max(tintPulse, 0.07f);
            }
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
                tintPulse = Mathf.Max(tintPulse, stage == "critical" ? 0.16f : 0.08f);
            }
            else if (type == "building_destroyed")
            {
                bool heart = D10.Json.Str(e, "buildingKind", "") == "ocean_heart";
                if (heart) ShowToast("海洋之心破碎", 2.8f); else ShowToast("建筑倒塌", 2.0f);
                tintPulse = 0.18f;
            }
            else if (type == "ocean_heart_destroyed") tintPulse = 0.26f;
        }

        public void OnSimulationEnded()
        {
            if (pauseRoot != null) pauseRoot.SetActive(false);
            AudioManager.StopHeartbeat();
        }

        public void ShowResultSheet(string title, string body)
        {
            resultShown = true;
            if (resultTitle != null) resultTitle.text = title;
            if (resultBody != null) resultBody.text = body;
            if (resultRoot != null)
            {
                resultRoot.SetActive(true);
                resultRoot.transform.SetAsLastSibling();
            }
            if (pauseRoot != null) pauseRoot.SetActive(false);
        }

        public void HideForEnding()
        {
            if (canvas != null) canvas.enabled = false;
        }

        public void Tick()
        {
            if (ctrl == null || canvas == null) return;
            UpdateSafeArea();
            double now = ctrl.sim != null ? ctrl.sim.now : 0;
            simTimeView = (float)now;
            float udt = Time.unscaledDeltaTime;
            float uTime = Time.unscaledTime;
            // tint overlay
            float k = Mathf.Clamp01(simTimeView / 20f);
            Color amber = new Color(1f, 0.63f, 0.24f, 0.02f + 0.10f * k);
            Color ember = new Color(1f, 0.32f, 0.16f, 0.10f + 0.12f * k);
            Color tc = Color.Lerp(amber, ember, k);
            tintPulse = Mathf.Max(0f, tintPulse - udt * 0.35f);
            tc.a += tintPulse;
            if (tint != null) tint.color = tc;
            // banner / toast fades
            if (bannerGroup != null)
            {
                float target = uTime < bannerUntil ? 1f : 0f;
                bannerGroup.alpha = Mathf.MoveTowards(bannerGroup.alpha, target, udt * 5f);
            }
            if (toastGroup != null)
            {
                float target = uTime < toastUntil ? 1f : 0f;
                toastGroup.alpha = Mathf.MoveTowards(toastGroup.alpha, target, udt * 5f);
            }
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
            float ratio = total > 0 ? Mathf.Clamp01(alive / (float)total) : 1f;
            string state = "存活 " + alive + "/" + total;
            if (sim.heartBuilt) state += sim.heartDestroyed ? " · 心碎" : " · 心 " + Mathf.CeilToInt((float)(sim.heartBuildingIndex >= 0 ? sim.bHp[sim.heartBuildingIndex] : 0));
            if (fountainState != null) fountainState.text = state;
            if (barFill != null)
            {
                float w = Mathf.Max(0f, barBg.rectTransform.rect.width - 4f);
                barFill.rectTransform.sizeDelta = new Vector2(w * ratio, barFill.rectTransform.sizeDelta.y);
                barFill.color = ratio > 0.66f ? UiKit.Teal : ratio > 0.33f ? new Color(1f, 0.75f, 0.35f) : new Color(0.95f, 0.45f, 0.28f);
            }
            int dispWave = 0, started = 0;
            if (sim.waves != null)
            {
                for (int i = 0; i < sim.waves.Length; i++) if (sim.waves[i].started) started = i + 1;
                dispWave = started;
            }
            if (waveText != null) waveText.text = dispWave > 0 ? "第 " + dispWave + " / " + (sim.waves != null ? sim.waves.Length : 0) + " 波" : "准备中";
            if (resTitle != null) resTitle.text = "居民 " + (totalResidents > 0 ? totalResidents : sim.monsters.Count);
            if (resDetail != null) resDetail.text = "获救 " + rescued + " · 消散 " + dissipated + " · 滞留 " + stranded;
            if (sim.ended && !resultShown && pauseRoot != null && pauseRoot.activeSelf) pauseRoot.SetActive(false);
        }

        void OnDestroy()
        {
            if (canvas != null) Destroy(canvas.gameObject);
            AudioManager.StopHeartbeat();
        }
    }
}
