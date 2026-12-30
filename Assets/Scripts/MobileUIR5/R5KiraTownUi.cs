using System.Collections.Generic;
using EconomyR3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MobileUIR5
{
    // R12.1.3 Kira town advisor: Joy/Think/Map/Sleepy poses, day eye patches, real-trigger queue and daily cap.
    public class R5KiraTownUi
    {
        private class Ev
        {
            public string pose, key, line;
            public int priority, seq;
            public float notBefore, expiry;
        }

        public const int DailyCap = 2;
        private readonly R5MobileUI ui;
        private readonly R5KiraWidget host;
        private RectTransform root, captionRt;
        private CanvasGroup group;
        private Image art;
        private TextMeshProUGUI caption;
        private float u;
        private float captionW, portraitW, portraitH, leftX, bottomY;
        private bool built;
        private bool bound;
        private readonly Queue<Ev> queue = new Queue<Ev>();
        private Ev active;
        private float activeTimer, anim, blockedTime, nextAllowedAt;
        private int seq;
        private int lastDay = -1;
        private int lastCheckedKey = -1;
        private float checkAt;
        private bool wasBlocked, hasShownThisFrame;
        private readonly HashSet<string> shownKeysToday = new HashSet<string>();
        private readonly Dictionary<string, float> dismissUntil = new Dictionary<string, float>();
        private readonly Dictionary<string, float> keyCooldown = new Dictionary<string, float>();
        private readonly Dictionary<string, int> variantIndex = new Dictionary<string, int>();
        private readonly Dictionary<string, string[]> lines = new Dictionary<string, string[]>();
        private readonly List<string> log = new List<string>();
        private int readyTotal;
        private float roadBadSince = -1f, serviceBadSince = -1f, stockBadSince = -1f;
        private string lastSleepyDay = "";

        public string ActivePose { get { return active != null ? active.pose : ""; } }
        public string ActiveLine { get { return active != null ? active.line : ""; } }
        public bool AnyShowing { get { return active != null && anim > 0.05f && !wasBlocked; } }
        public int TodayShown { get; private set; }
        public int TotalShown { get; private set; }
        public int TodayJoy { get; private set; }
        public int TodayThink { get; private set; }
        public int TodayMap { get; private set; }
        public int TodaySleepy { get; private set; }
        public int QueuedCount { get { return queue.Count; } }
        public IList<string> EventLog { get { return log; } }
        public string LastDismissedKey { get; private set; }
        public float Duration = 4.6f;

        public bool IsVisible { get { return root != null && root.gameObject.activeInHierarchy && !wasBlocked && anim > 0.4f; } }

        public void ResetForTest()
        {
            queue.Clear();
            active = null;
            activeTimer = 0f;
            anim = 0f;
            blockedTime = 0f;
            nextAllowedAt = 0f;
            TodayShown = TodayJoy = TodayThink = TodayMap = TodaySleepy = 0;
            shownKeysToday.Clear();
            dismissUntil.Clear();
            keyCooldown.Clear();
            lastDay = -1;
            log.Clear();
            if (group != null) { group.alpha = 0f; group.blocksRaycasts = false; }
            if (root != null) root.gameObject.SetActive(false);
        }

        public void ForceShowForTest(string pose, int day, string line)
        {
            Sprite sp = R5TownArt.KiraSprite(pose, Mathf.Clamp(day, 1, 9));
            if (sp == null) return;
            active = new Ev { pose = pose, key = "test_" + pose + "_" + day, line = line ?? "" };
            activeTimer = 30f;
            anim = 1f;
            art.sprite = sp;
            art.enabled = true;
            caption.text = active.line;
            FitCaption(active.line);
            captionRt.gameObject.SetActive(!string.IsNullOrEmpty(active.line));
            root.gameObject.SetActive(true);
            group.alpha = 1f;
            group.blocksRaycasts = false;
            root.anchoredPosition = new Vector2(leftX, bottomY);
        }

        public R5KiraTownUi(R5MobileUI owner, R5KiraWidget widget)
        {
            ui = owner;
            host = widget;
            InitLines();
        }

        private void InitLines()
        {
            lines["joy_combo"] = new[] { "组合凑齐啦，街坊们都在夸这条街！", "看，这条街热闹起来了，真好呀。" };
            lines["joy_renovation"] = new[] { "这里收拾得真舒服，大家走过都会多看两眼。", "改得很顺手呢，路也通畅多了。" };
            lines["joy_milestone"] = new[] { "又有新建筑落成啦，小镇又往前迈了一步！", "看着一栋栋建起来，真让人开心。" };
            lines["think_plan"] = new[] { "先别急着动工，我帮你把路线再看一遍。", "这么挪一下，会不会更顺路呢？" };
            lines["think_missing"] = new[] { "好像还差一样建筑，就能凑成组合了。", "要是再补上它，这条街就更完整了。" };
            lines["think_reconsider"] = new[] { "别灰心，换个位置再试试看。", "我们再想想，也许还有更合适的摆法。" };
            lines["map_service"] = new[] { "这里买东西不太方便，要不要在附近添家店？", "住宅离商店有点远，大家跑一趟可累了。" };
            lines["map_stock"] = new[] { "仓库快装不下啦，多开几家店怎么样？", "货堆得满满的，得让它们卖出去才行。" };
            lines["sleepy_evening"] = new[] { "天快黑了，今天辛苦啦，早点歇一会儿吧。", "呼……忙了一天，剩下的交给明天吧。" };
        }

        public void Dispose()
        {
            if (!bound) return;
            EconomyR3Runtime rt = EconomyR3Runtime.Instance;
            if (rt != null)
            {
                rt.ComboFirstDiscovered -= OnComboDiscovered;
                rt.PlanCommitted -= OnPlanCommitted;
                rt.BuildingReady -= OnBuildingReady;
            }
            bound = false;
        }

        private void Bind()
        {
            if (bound) return;
            EconomyR3Runtime rt = EconomyR3Runtime.Instance;
            if (rt == null) return;
            rt.ComboFirstDiscovered += OnComboDiscovered;
            rt.PlanCommitted += OnPlanCommitted;
            rt.BuildingReady += OnBuildingReady;
            bound = true;
        }

        public void Layout(RectTransform parent, R5Metrics m, float avatarLeft, float avatarBottom, float avatarW)
        {
            float nu = m.u;
            u = nu;
            bottomY = avatarBottom;
            portraitH = 560f * u;
            portraitW = portraitH;
            captionW = Mathf.Min(360f * u, m.W * 0.26f);
            leftX = avatarLeft + avatarW + 12f * u;
            float actionLeft = R5KiraWidget.ActionLeft(ui, u) - 10f * u;
            float capAvail = actionLeft - (leftX + portraitW + 10f * u);
            if (capAvail < captionW) captionW = Mathf.Max(60f * u, capAvail);
            root = R5UiKit.Rect(parent, "KiraTownPortrait");
            R5UiKit.Place(root, R5UiKit.BottomLeft, R5UiKit.BottomLeft, leftX, bottomY, portraitW + 10f * u + captionW, portraitH);
            group = R5UiKit.Group(root);
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;
            RectTransform artRt = R5UiKit.Rect(root, "Art");
            R5UiKit.Place(artRt, R5UiKit.BottomLeft, R5UiKit.BottomLeft, 0f, 0f, portraitW, portraitH);
            art = R5UiKit.AddImage(artRt, null, Color.white, false);
            art.preserveAspect = true;
            artRt.anchorMin = Vector2.zero; artRt.anchorMax = Vector2.zero;
            captionRt = R5UiKit.Rect(root, "Caption");
            R5UiKit.Place(captionRt, R5UiKit.BottomLeft, R5UiKit.BottomLeft, portraitW + 10f * u, 40f * u, captionW, 96f * u);
            Image capBg = R5UiKit.Sliced(captionRt, "speech", 0.8f * u, Color.white, false);
            caption = R5UiKit.Text(captionRt, "Text", "", 22f * u, R5Colors.DeepInk, TextAlignmentOptions.Center, false, false, true);
            caption.enableAutoSizing = true;
            caption.fontSizeMin = 15f * u;
            caption.fontSizeMax = 22f * u;
            caption.rectTransform.anchorMin = Vector2.zero;
            caption.rectTransform.anchorMax = Vector2.one;
            caption.rectTransform.offsetMin = new Vector2(16f * u, 10f * u);
            caption.rectTransform.offsetMax = new Vector2(-16f * u, -10f * u);
            root.gameObject.SetActive(false);
            built = true;
            anim = 0f;
        }

        private void FitCaption(string line)
        {
            if (captionRt == null || caption == null) return;
            caption.fontSize = 22f * u;
            float innerW = Mathf.Max(40f * u, captionW - 32f * u);
            float pref = caption.GetPreferredValues(line ?? "", innerW, 1000f).y;
            float h = Mathf.Clamp(pref + 28f * u, 96f * u, 240f * u);
            captionRt.sizeDelta = new Vector2(captionW, h);
        }

        public void Tick(float dt, bool hudOn, bool oldFullShowing, bool panelOpen)
        {
            Bind();
            if (!built || root == null) return;
            hasShownThisFrame = false;
            CheckDay();
            bool blocked = Blocked(hudOn, oldFullShowing, panelOpen);
            if (blocked)
            {
                if (active != null)
                {
                    blockedTime += dt;
                    if (blockedTime > 8f) CancelActive();
                }
            }
            else if (active != null)
            {
                blockedTime = 0f;
                activeTimer -= dt;
                if (activeTimer <= 0f) FinishActive();
            }
            if (active == null && !blocked)
            {
                float now = Time.unscaledTime;
                if (now >= nextAllowedAt) TryStartNext(now);
            }
            wasBlocked = blocked;
            bool want = active != null && !blocked;
            anim = Mathf.MoveTowards(anim, want ? 1f : 0f, dt / 0.2f);
            if (group != null)
            {
                group.alpha = anim;
                group.blocksRaycasts = false;
                group.interactable = false;
            }
            if (root.gameObject.activeSelf != (anim > 0.001f || want)) root.gameObject.SetActive(anim > 0.001f || want);
            if (root.gameObject.activeSelf)
            {
                float y = Mathf.Lerp(-14f * u, 0f, anim);
                root.anchoredPosition = new Vector2(leftX, bottomY + y);
            }
            if (!blocked) CheckTriggers();
        }

        private bool Blocked(bool hudOn, bool oldFullShowing, bool panelOpen)
        {
            if (!hudOn || ui.dayIntro.Visible) return true;
            if (ui.catalog != null && ui.catalog.IsOpen) return true;
            if (ui.detail != null && ui.detail.IsOpen) return true;
            if (ui.planUi != null && ui.planUi.Active) return true;
            if (ui.placement != null && (ui.placement.CurrentMode != R5PlacementUi.Mode.None || ui.placement.ModalOpen)) return true;
            if (ui.comboBook != null && ui.comboBook.IsOpen) return true;
            if (panelOpen || ui.PausedNow || oldFullShowing) return true;
            if (host != null && host.StoryBusy) return true;
            if (PrologueBridge.SessionActive || PrologueBridge.TailActive || PrologueBridge.TutorialActive) return true;
            GameManager gm = GameManager.Instance;
            if (gm == null || (gm.CurrentState != GameState.Normal && gm.CurrentState != GameState.Building)) return true;
            return false;
        }

        private void CheckDay()
        {
            int day = R5Data.CurrentDay();
            if (day == lastDay) return;
            lastDay = day;
            TodayShown = TodayJoy = TodayThink = TodayMap = TodaySleepy = 0;
            shownKeysToday.Clear();
            queue.Clear();
            CancelActive();
            roadBadSince = serviceBadSince = stockBadSince = -1f;
        }

        private static int PosePriority(string key)
        {
            if (key.StartsWith("joy")) return 3;
            if (key.StartsWith("map")) return 2;
            if (key.StartsWith("think")) return 1;
            return 0;
        }

        private string PickLine(string key)
        {
            string[] arr;
            if (!lines.TryGetValue(key, out arr) || arr == null || arr.Length == 0) return "";
            int idx;
            variantIndex.TryGetValue(key, out idx);
            variantIndex[key] = idx + 1;
            return arr[idx % arr.Length];
        }

        private void Enqueue(string pose, string key, float delay, float priorityBoost = 0f)
        {
            // 城镇规划与组合相关台词不在正式界面弹出
            if (key == "joy_combo" || key == "think_plan" || key == "think_reconsider" || key == "think_missing") return;
            if (R5Data.CurrentDay() < 1 || R5Data.CurrentDay() > 9) return;
            if (TodayShown >= DailyCap || shownKeysToday.Contains(key)) return;
            float now = Time.unscaledTime;
            float cd;
            if ((keyCooldown.TryGetValue(key, out cd) && now < cd) || (dismissUntil.TryGetValue(key, out cd) && now < cd)) return;
            if (active != null && active.key == key) return;
            foreach (var e in queue) if (e.key == key) return;
            if (queue.Count >= 6) return;
            float nb = now + delay;
            if (nb < nextAllowedAt) nb = nextAllowedAt;
            queue.Enqueue(new Ev
            {
                pose = pose, key = key, line = PickLine(key), priority = PosePriority(key), seq = seq++,
                notBefore = nb, expiry = now + 14f,
            });
        }

        public void NotifyThink(string reason)
        {
            string key = reason == "plan" ? "think_plan" : reason == "reconsider" ? "think_reconsider" : reason == "missing_combo" ? "think_missing" : "think_" + reason;
            Enqueue("Think", key, 0.15f);
        }

        public void NotifyMap(string reason)
        {
            // 道路断开不再由琪拉播报，只保留建筑头顶提示（R12.3 #12）
            if (reason == "road") return;
            string key = reason == "stock" ? "map_stock" : "map_service";
            Enqueue("Map", key, 0.1f);
        }

        public void NotifyJoy(string reason)
        {
            string key = reason == "combo" ? "joy_combo" : reason == "milestone" ? "joy_milestone" : "joy_renovation";
            Enqueue("Joy", key, reason == "combo" ? 1.75f : 0.4f);
        }

        public void NotifySleepy()
        {
            Enqueue("Sleepy", "sleepy_evening", 0.1f);
        }

        public void NotifyForTest(string pose, string key)
        {
            if (keyCooldown.ContainsKey(key)) keyCooldown.Remove(key);
            if (dismissUntil.ContainsKey(key)) dismissUntil.Remove(key);
            shownKeysToday.Remove(key);
            Enqueue(pose, key, 0f);
        }

        private void OnComboDiscovered(List<Dictionary<string, object>> list)
        {
            if (list == null || list.Count == 0) return;
            NotifyJoy("combo");
        }

        private void OnBuildingReady(int uid, string bid)
        {
            readyTotal++;
            if (readyTotal == 1 || readyTotal == 5 || readyTotal == 10 || readyTotal == 20 || readyTotal == 30)
                NotifyJoy("milestone");
        }

        private void OnPlanCommitted(Dictionary<string, object> res)
        {
            if (res == null) return;
            int moved = J.Int(res, "moved_count");
            if (moved <= 0) return;
            var sd = res.ContainsKey("summary_delta") ? res["summary_delta"] as Dictionary<string, object> : null;
            double inc = sd != null ? J.Num(sd, "income_per_min") : 0;
            var cn = J.Arr(res, "combos_new");
            var rn = J.Arr(res, "road_newly_connected");
            if (inc > 0.001 || (cn != null && cn.Count > 0) || (rn != null && rn.Count > 0) || moved >= 2)
                NotifyJoy("renovation");
        }

        private void TryStartNext(float now)
        {
            if (TodayShown >= DailyCap)
            {
                queue.Clear();
                return;
            }
            while (queue.Count > 0 && (now > queue.Peek().expiry || shownKeysToday.Contains(queue.Peek().key) || active != null && active.key == queue.Peek().key))
                queue.Dequeue();
            Ev pick = null;
            Ev[] arr = queue.ToArray();
            for (int i = 0; i < arr.Length; i++)
            {
                var e = arr[i];
                if (now < e.notBefore || now > e.expiry) continue;
                if (shownKeysToday.Contains(e.key)) continue;
                if (pick == null || e.priority > pick.priority || (e.priority == pick.priority && e.seq < pick.seq)) pick = e;
            }
            if (pick == null) return;
            var kept = new Queue<Ev>();
            bool removed = false;
            foreach (var e in arr)
            {
                if (!removed && ReferenceEquals(e, pick)) { removed = true; continue; }
                kept.Enqueue(e);
            }
            queue.Clear();
            foreach (var e in kept) queue.Enqueue(e);
            int day = R5Data.CurrentDay();
            if (day < 1 || day > 9) return;
            Sprite sp = R5TownArt.KiraSprite(pick.pose, Mathf.Clamp(day, 1, 9));
            if (sp == null) return;
            active = pick;
            activeTimer = Duration;
            blockedTime = 0f;
            anim = 0f;
            art.sprite = sp;
            art.enabled = true;
            caption.text = pick.line;
            FitCaption(pick.line);
            captionRt.gameObject.SetActive(!string.IsNullOrEmpty(pick.line));
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            root.anchoredPosition = new Vector2(leftX, bottomY - 14f * u);
            group.alpha = 0f;
            TodayShown++;
            TotalShown++;
            shownKeysToday.Add(pick.key);
            if (pick.key.StartsWith("joy")) TodayJoy++;
            else if (pick.key.StartsWith("think")) TodayThink++;
            else if (pick.key.StartsWith("map")) TodayMap++;
            else TodaySleepy++;
            keyCooldown[pick.key] = now + 75f;
            log.Add("d" + day + ":" + pick.pose + ":" + pick.key);
            if (log.Count > 200) log.RemoveAt(0);
        }

        private void FinishActive()
        {
            if (active == null) return;
            active = null;
            activeTimer = 0f;
            nextAllowedAt = Time.unscaledTime + 0.8f;
        }

        private void CancelActive()
        {
            active = null;
            activeTimer = 0f;
            blockedTime = 0f;
        }

        public void DismissActive()
        {
            if (active == null || wasBlocked) return;
            LastDismissedKey = active.key;
            dismissUntil[active.key] = Time.unscaledTime + 50f;
            nextAllowedAt = Time.unscaledTime + 2.5f;
            active = null;
            activeTimer = 0f;
            anim = 0f;
            if (group != null) { group.alpha = 0f; group.blocksRaycasts = false; }
            if (root != null) root.gameObject.SetActive(false);
        }

        private void CheckTriggers()
        {
            float now = Time.unscaledTime;
            if (now < checkAt) return;
            checkAt = now + 0.8f;
            ER3Engine e = R5Data.Engine;
            if (e == null || e.r12 == null) return;
            int day = R5Data.CurrentDay();
            if (day < 1 || day > 9) return;
            e.EnsureComputed();
            int cuts = 0, unconnected = 0, noShop = 0, tooFar = 0, fullShop = 0, noRes = 0;            foreach (var b in e.buildings)
            {
                if (b.is_road) { if (!b.accessible) cuts++; continue; }
                if (b.state != 1) continue;
                if (b.d.cat != "residence" && b.d.cat != "commerce") continue;
                if (!b.accessible) { unconnected++; continue; }
                var st = e.StatusOf(b.uid);
                string code = (string)st["code"];
                if (b.d.cat == "residence")
                {
                    if (code == ER3Engine.StNoShops) noShop++;
                    else if (code == ER3Engine.StTooFar) tooFar++;
                    else if (code == ER3Engine.StShopsFull) fullShop++;
                }
                else
                {
                    if (code == ER3Engine.StNoResidences) noRes++;
                    else if (code == ER3Engine.StTooFar) tooFar++;
                }
            }
            bool roadBad = false;
            bool serviceBad = noShop + tooFar + fullShop + noRes >= 2;
            if (serviceBad) { if (serviceBadSince < 0) serviceBadSince = now; if (now - serviceBadSince >= 5f) { NotifyMap("service"); serviceBadSince = now + 20f; } }
            else serviceBadSince = -1f;
            bool stockBad = e.stock >= e.cap - 1e-6 || (e.stock <= ER3Engine.EPS && e.active_shop.Count > 0);
            if (stockBad) { if (stockBadSince < 0) stockBadSince = now; if (now - stockBadSince >= 4f) { NotifyMap("stock"); stockBadSince = now + 20f; } }
            else stockBadSince = -1f;
            float ds = R5Data.DaySeconds();
            float de = R5Data.DayElapsed();
            string sd = "d" + day;
            if (ds > 0f && de >= ds * 0.80f && lastSleepyDay != sd)
            {
                lastSleepyDay = sd;
                NotifySleepy();
            }
        }

        public void CollectBounds(List<KeyValuePair<string, Rect>> outList, RectTransform space)
        {
            if (root == null || !root.gameObject.activeInHierarchy || group == null || group.alpha < 0.05f) return;
            R5Catalog.AddBounds(outList, "kira.town", root, space);
        }
    }
}
