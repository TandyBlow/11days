using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EconomyR3
{
    // Runtime R3 UI: economy summary card, selected-building detail (with income breakdown and crop
    // picker) and a development-only debug panel compiled out of release builds.
    public class EconomyR3Panel : MonoBehaviour
    {
        private const string TitleColorHex = "#3d3226";
        private Transform parent;
        private RectTransform summaryRoot;
        private TextMeshProUGUI summaryText;
        private TextMeshProUGUI noticeText;
        private GameObject noticeRoot;
        private float noticeUntil;

        private RectTransform detailRoot;
        private TextMeshProUGUI detailTitle;
        private TextMeshProUGUI detailBody;
        private RectTransform cropRow;
        private int detailUid = -1;
        private float nextSummary;
        private float nextDetail;
        private string lastSummary = "";
        private string lastDetail = "";

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private RectTransform debugRoot;
        private TextMeshProUGUI debugText;
        private bool debugVisible;
        private float nextDebug;
#endif

        public bool IsBuilt { get; private set; }
        public int DetailUid => detailUid;
        public string SummaryText => summaryText != null ? summaryText.text : "";
        public string DetailText => detailBody != null ? detailBody.text : "";

        static string N(double v, string fmt = "0.##") => v.ToString(fmt, CultureInfo.InvariantCulture);

        public void Build()
        {
            UIManager ui = UIManager.Instance;
            Transform hud = ui != null && ui.InGameUIParent != null ? ui.InGameUIParent
                : (ui != null && ui.MainCanvas != null ? ui.MainCanvas.transform : null);
            if (hud == null) return;
            parent = hud;

            // ---------------- summary card (top-right, under the legacy supply strip)
            summaryRoot = UiKit.CreateRect("R3Summary", parent);
            summaryRoot.anchorMin = summaryRoot.anchorMax = new Vector2(1f, 1f);
            summaryRoot.pivot = new Vector2(1f, 1f);
            summaryRoot.anchoredPosition = new Vector2(-22f, -132f);
            summaryRoot.sizeDelta = new Vector2(470f, 186f);
            var bg = UiKit.AddImage(summaryRoot, TownSkin.Panel, Color.white, false);
            bg.type = Image.Type.Sliced;
            summaryText = UiKit.CreateText(summaryRoot, "Text", "", 19f, new Vector2(0f, 0f),
                new Vector2(440f, 166f), new Color(0.93f, 0.97f, 1f, 0.96f), TextAlignmentOptions.TopLeft);
            summaryText.lineSpacing = 4f;
            summaryText.raycastTarget = false;

            // ---------------- notice banner (top-center)
            noticeRoot = UiKit.CreateRect("R3Notice", parent).gameObject;
            var nrt = (RectTransform)noticeRoot.transform;
            nrt.anchorMin = nrt.anchorMax = new Vector2(0.5f, 1f);
            nrt.pivot = new Vector2(0.5f, 1f);
            nrt.anchoredPosition = new Vector2(0f, -220f);
            nrt.sizeDelta = new Vector2(880f, 54f);
            var nbg = UiKit.AddImage((RectTransform)noticeRoot.transform, TownSkin.Pill, Color.white, false);
            nbg.type = Image.Type.Sliced;
            nbg.color = new Color(1f, 0.94f, 0.82f, 0.96f);
            noticeText = UiKit.CreateText(noticeRoot.transform, "Text", "", 20f, Vector2.zero,
                new Vector2(840f, 44f), new Color(0.28f, 0.22f, 0.16f, 1f), TextAlignmentOptions.Center);
            noticeText.font = TownSkin.HeadingFont;
            noticeRoot.SetActive(false);

            // ---------------- building detail panel (bottom-left)
            detailRoot = UiKit.CreateRect("R3Detail", parent);
            detailRoot.anchorMin = detailRoot.anchorMax = new Vector2(0f, 0f);
            detailRoot.pivot = new Vector2(0f, 0f);
            detailRoot.anchoredPosition = new Vector2(22f, 22f);
            detailRoot.sizeDelta = new Vector2(620f, 500f);
            var dbg = UiKit.AddImage(detailRoot, TownSkin.Panel, Color.white, true);
            dbg.type = Image.Type.Sliced;
            detailTitle = UiKit.CreateText(detailRoot, "Title", "", 26f, new Vector2(0f, 214f),
                new Vector2(570f, 36f), new Color(0.96f, 0.98f, 1f, 1f), TextAlignmentOptions.Left);
            detailTitle.font = TownSkin.HeadingFont;
            detailTitle.enableWordWrapping = false;
            detailBody = UiKit.CreateText(detailRoot, "Body", "", 19f, new Vector2(0f, 8f),
                new Vector2(572f, 372f), new Color(0.88f, 0.94f, 1f, 0.96f), TextAlignmentOptions.TopLeft);
            detailBody.lineSpacing = 2f;
            cropRow = UiKit.CreateRect("CropRow", detailRoot);
            cropRow.anchoredPosition = new Vector2(0f, -214f);
            cropRow.sizeDelta = new Vector2(572f, 46f);
            UiKit.CreateButton(detailRoot, "关闭", new Vector2(96f, 40f), new Vector2(250f, -214f), CloseDetail, 20f);
            detailRoot.gameObject.SetActive(false);

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            debugRoot = UiKit.CreateRect("R3Debug", parent);
            debugRoot.anchorMin = debugRoot.anchorMax = new Vector2(0f, 0.5f);
            debugRoot.pivot = new Vector2(0f, 0.5f);
            debugRoot.anchoredPosition = new Vector2(16f, 40f);
            debugRoot.sizeDelta = new Vector2(380f, 240f);
            var dbg2 = UiKit.AddImage(debugRoot, TownSkin.Panel, Color.white, false);
            dbg2.type = Image.Type.Sliced;
            dbg2.color = new Color(0.08f, 0.1f, 0.12f, 0.86f);
            debugText = UiKit.CreateText(debugRoot, "Text", "", 17f, Vector2.zero,
                new Vector2(356f, 224f), new Color(0.85f, 0.97f, 0.9f, 0.95f), TextAlignmentOptions.TopLeft);
            debugText.enableWordWrapping = false;
            debugVisible = EconomyR3Mode.HasArg("-r3debug");
            debugRoot.gameObject.SetActive(debugVisible);
#endif
            IsBuilt = true;
        }

        public void OnDayStarted(int day)
        {
            nextSummary = 0f;
            nextDetail = 0f;
            if (panelVisible()) RefreshSummary();
        }

        private bool panelVisible()
        {
            var gm = GameManager.Instance;
            return gm != null && gm.CurrentState != GameState.Finale && !FreeBuildMode.Active && parent != null && parent.gameObject.activeInHierarchy;
        }

        public void Frame()
        {
            if (!IsBuilt) return;
            var gm = GameManager.Instance;
            bool show = gm != null && gm.CurrentState != GameState.Finale && !FreeBuildMode.Active;
            if (summaryRoot != null && summaryRoot.gameObject.activeSelf != show) summaryRoot.gameObject.SetActive(show);
            if (noticeRoot != null && noticeRoot.activeSelf && Time.unscaledTime >= noticeUntil) noticeRoot.SetActive(false);
            if (detailRoot != null && detailRoot.gameObject.activeSelf && (!show || detailUid < 0 || !parent.gameObject.activeInHierarchy))
                detailRoot.gameObject.SetActive(false);
            if (!show) return;
            if (!parent.gameObject.activeInHierarchy) return;
            float now = Time.unscaledTime;
            if (now >= nextSummary)
            {
                nextSummary = now + 0.25f;
                RefreshSummary();
            }
            if (detailUid >= 0 && now >= nextDetail)
            {
                nextDetail = now + 0.2f;
                RefreshDetail();
            }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (Input.GetKeyDown(KeyCode.F7))
            {
                debugVisible = !debugVisible;
                if (debugRoot != null) debugRoot.gameObject.SetActive(debugVisible);
            }
            if (debugVisible && debugRoot != null && now >= nextDebug)
            {
                nextDebug = now + 0.25f;
                RefreshDebug();
            }
#endif
        }

        private void RefreshSummary()
        {
            var s = EconomyR3Api.Snapshot();
            if (!J.Bool(s, "available")) { summaryText.text = "R3 未启动"; return; }
            var e = EconomyR3Api.Engine;
            double rem = J.Num(s, "day_time_remaining");
            int mm = (int)(Math.Max(0, rem) / 60);
            int ss = (int)(Math.Max(0, rem) % 60);
            string night = J.Bool(s, "is_night") ? "夜晚" : "白天";
            var sb = new StringBuilder();
            sb.Append("<b>R2 经营</b> · 第 ").Append(J.Int(s, "day")).Append("/").Append(J.Int(s, "days")).Append(" 天 · ")
              .Append(night).Append(" ").Append(mm.ToString("00")).Append(":").Append(ss.ToString("00"));
            if (J.Int(s, "playthrough") == 2) sb.Append(" · 二周目");
            sb.Append("\n现金 ").Append(N(J.Num(s, "funds"), "0.00"))
              .Append(" · 货物 ").Append(N(J.Num(s, "stock"), "0.00")).Append("/").Append(N(J.Num(s, "cap"), "0"))
              .Append(" · 人口 ").Append(J.Int(s, "pop"));
            sb.Append("\n收入 ").Append(N(J.Num(s, "income_per_min") + J.Num(s, "shop_income_per_min"), "0.0")).Append("/分")
              .Append(" · 今日实收 ").Append(N(J.Num(s, "today_gross_res") + J.Num(s, "today_gross_shop"), "0.0"))
              .Append("（").Append(N(J.Num(s, "today_income_per_min"), "0.0")).Append("/分）");
            sb.Append("\n生产 +").Append(N(J.Num(s, "prod_per_min"), "0.0")).Append("/分")
              .Append(" · 生活 -").Append(N(J.Num(s, "consume_per_min"), "0.0")).Append("/分")
              .Append(" · 销售 ").Append(N(J.Num(s, "sales_per_min"), "0.0")).Append("/分");
            string warn = "";
            var wl = J.Arr(s, "warnings");
            int warnCount = wl != null ? wl.Count : 0;
            if (warnCount > 0)
            {
                var wsb = new StringBuilder();
                int shown = 0;
                foreach (var o in wl)
                {
                    var wd = J.Obj(o);
                    if (wd == null) continue;
                    if (shown < 2) { if (shown > 0) wsb.Append("；"); wsb.Append(J.Str(wd, "text")); }
                    shown++;
                }
                if (warnCount > 2) wsb.Append(" 等 ").Append(warnCount).Append(" 条");
                sb.Append("\n<color=#FFD08A>").Append(wsb).Append("</color>");
            }
            else
            {
                sb.Append("\n<color=#9FD8C8>状态正常 · 点击建筑查看收支明细</color>");
            }
            string text = sb.ToString();
            if (text != lastSummary) { lastSummary = text; summaryText.text = text; }
        }

        public void ShowNotice(string msg)
        {
            if (!IsBuilt || noticeRoot == null) return;
            noticeText.text = msg;
            noticeRoot.SetActive(true);
            noticeUntil = Time.unscaledTime + 9f;
        }

        public void ShowBuilding(int uid)
        {
            if (!IsBuilt) return;
            detailUid = uid;
            detailRoot.gameObject.SetActive(true);
            nextDetail = 0f;
            RefreshDetail();
            EconomyR3Api.RaiseSelection(uid);
        }

        public void CloseDetail()
        {
            detailUid = -1;
            if (detailRoot != null) detailRoot.gameObject.SetActive(false);
            EconomyR3Api.RaiseSelection(-1);
        }

        private void RefreshDetail()
        {
            var e = EconomyR3Api.Engine;
            if (e == null || detailUid < 0) return;
            var d = EconomyR3Api.BuildingDetail(detailUid);
            if (d == null) { CloseDetail(); return; }
            e.by_uid.TryGetValue(detailUid, out var b);
            string title = J.Str(d, "name") + "  [" + J.Str(d, "bid") + "]";
            if (J.Bool(d, "is_true")) title += " · 真建筑";
            if (J.Bool(d, "is_placeholder")) title += " · 临时占位表现";
            detailTitle.text = title;
            string body = FormatDetail(e, d, b);
            if (body != lastDetail) { lastDetail = body; detailBody.text = body; }
            BuildCropButtons(e, d, b);
        }

        private void BuildCropButtons(ER3Engine e, Dictionary<string, object> d, ER3Building b)
        {
            bool farm = b != null && b.bid == "farm" && b.state == 1;
            int want = farm ? 4 : 0;
            if (cropRow.childCount != want)
            {
                UiKit.DestroyChildren(cropRow);
                if (farm)
                {
                    var crops = J.Arr(d, "crops");
                    for (int i = 0; i < crops.Count && i < 4; i++)
                    {
                        var c = J.Obj(crops[i]);
                        string cid = J.Str(c, "id");
                        string label = J.Str(c, "name") + " " + N(J.Num(c, "cycle"), "0") + "s/" + N(J.Num(c, "yield"), "0");
                        int uid = detailUid;
                        var btn = UiKit.CreateButton(cropRow, label, new Vector2(134f, 40f), new Vector2(-210f + i * 140f, 0f),
                            () => OnCropClick(uid, cid), 17f);
                        bool current = b.crop == cid;
                        btn.GetComponent<Image>().color = current ? new Color(0.72f, 0.95f, 0.82f, 1f) : Color.white;
                    }
                }
            }
        }

        private void OnCropClick(int uid, string crop)
        {
            var rt = EconomyR3Runtime.Instance;
            if (rt == null) return;
            var e = rt.engine;
            if (e == null || !e.by_uid.TryGetValue(uid, out var b)) return;
            if (e.SetCrop(uid, crop))
            {
                rt.SyncAllVisuals();
                HudDirector.Toast("改种：" + e.config.cropById[crop].name);
            }
            EconomyR3Api.RaiseStateChanged();
            nextDetail = 0f;
        }

        // ------------------------------------------------------------------ formatting

        static string UidList(ER3Engine e, object uidsObj)
        {
            var arr = uidsObj as List<object>;
            if (arr == null || arr.Count == 0) return "";
            var sb = new StringBuilder();
            foreach (var o in arr)
            {
                int uid = (int)J.Num(o);
                if (sb.Length > 0) sb.Append(",");
                if (e.by_uid.TryGetValue(uid, out var src)) sb.Append("#").Append(uid).Append(" ").Append(src.d.name);
                else sb.Append("#").Append(uid);
            }
            return sb.ToString();
        }

        static void AppendTerms(StringBuilder sb, ER3Engine e, List<object> terms, bool priceTerms)
        {
            if (terms == null) return;
            foreach (var o in terms)
            {
                var t = J.Obj(o);
                if (t == null) continue;
                string key = J.Str(t, "key");
                string label = J.Str(t, "label", key);
                if (priceTerms && key == "base_price") continue;
                if (!priceTerms && key == "base") continue;
                double pct = J.Num(t, "pct");
                double bonus = J.Num(t, "bonus");
                double perMin = J.Num(t, "per_min");
                var src = UidList(e, t.ContainsKey("source_uids") ? t["source_uids"] : null);
                if (pct <= 0 && bonus <= 0 && perMin <= 0) continue;
                sb.Append("\n  · ").Append(label).Append("：");
                if (pct > 0) sb.Append("+").Append(N(pct * 100.0, "0.#")).Append("%");
                if (bonus > 0) sb.Append("+").Append(N(bonus, "0.#")).Append(" 格");
                if (perMin > 0 && !priceTerms) sb.Append(" ").Append(N(perMin, "+0.0")).Append("/分");
                if (src.Length > 0) sb.Append("（来源 ").Append(src).Append("）");
            }
        }

        static string FormatDetail(ER3Engine e, Dictionary<string, object> d, ER3Building b)
        {
            var sb = new StringBuilder();
            string cat = J.Str(d, "cat");
            sb.Append(EconomyR3Text.CatName(cat)).Append(" · 位置 (").Append(J.Int(d, "x")).Append(",").Append(J.Int(d, "y"))
              .Append(") · 占地 ").Append(J.Int(d, "w")).Append("×").Append(J.Int(d, "h"));
            if (b != null && b.is_gift) sb.Append(" · 赠送");
            if (b != null && b.is_true) sb.Append(" · 真建筑");
            sb.Append("\n");
            if (J.Int(d, "state") != 1)
            {
                sb.Append("施工中：还需 ").Append(N(J.Num(d, "remaining_construct"), "0.0")).Append(" 秒（自动完工）");
                return sb.ToString();
            }
            sb.Append("今日收入 ").Append(N(J.Num(d, "day_income"), "0.0"))
              .Append(" · 累计 ").Append(N(J.Num(d, "income_total"), "0.0"));
            if (b != null && (cat == "residence" || cat == "commerce"))
                sb.Append(" · 道路").Append(b.accessible ? "已连通" : "未连通");
            sb.Append("\n").Append(EconomyR3Text.ListEffect(b != null ? b.d : e.Def(J.Str(d, "bid"))));

            if (cat == "residence")
            {
                sb.Append("\n人口 ").Append(J.Int(d, "pop")).Append("（");
                var pb = J.Arr(d, "pop_breakdown_named");
                if (pb != null)
                {
                    bool first = true;
                    foreach (var o in pb)
                    {
                        var pd = J.Obj(o);
                        string k = J.Str(pd, "key");
                        if (k == "total") continue;
                        if (!first) sb.Append("，");
                        first = false;
                        sb.Append(k).Append(" ").Append(N(J.Num(pd, "value"), "+0.#"));
                    }
                }
                sb.Append("）");
                sb.Append("\n收入 ").Append(N(J.Num(d, "income_per_min"), "0.0")).Append("/分（基础 ")
                  .Append(N(J.Num(d, "base_income_per_min"), "0.0")).Append(" × ").Append(N(J.Num(d, "mult"), "0.###")).Append("）");
                AppendTerms(sb, e, J.Arr(d, "terms"), false);
                sb.Append("\n生活消耗 ").Append(N(J.Num(d, "life_per_min"), "0.0")).Append("/分 · 购物需求 ")
                  .Append(N(J.Num(d, "demand_per_min"), "0.0")).Append("/分 · 景观 ").Append(N(J.Num(d, "scenery"), "0.0"));
                if (J.Bool(d, "coast")) sb.Append(" · 靠海");
                if (J.Bool(d, "shortage_active")) sb.Append("\n<color=#FFB487>缺粮中：收入正在按短缺惩罚打折</color>");
            }
            else if (cat == "commerce")
            {
                sb.Append("\n售价 ").Append(N(J.Num(d, "price"), "0.##")).Append("（基础 ").Append(N(J.Num(d, "base_price"), "0.##")).Append("）");
                AppendTerms(sb, e, J.Arr(d, "terms"), true);
                sb.Append("\n销量 ").Append(N(J.Num(d, "sales_per_min"), "0.0")).Append("/分（基础 ").Append(N(b != null ? b.d.sales : 0, "0")
                  ).Append("）· 夜间倍率 ").Append(N(J.Num(d, "night_mult"), "0.##")).Append(" · 服务距离 ").Append(N(J.Num(d, "dist"), "0.#")).Append(" 格");
                AppendTerms(sb, e, J.Arr(d, "sales_terms"), false);
                sb.Append("\n实际顾客：").Append(J.Int(d, "customer_residences")).Append(" 栋住宅 / ")
                  .Append(J.Int(d, "customer_population")).Append(" 人（沿路网可达）· 理论销量上限 ")
                  .Append(N(J.Num(d, "potential_sales_per_min"), "0.0")).Append("/分");
                if (b != null && b.stocked_out) sb.Append("\n<color=#FFB487>缺货中：等待补货</color>");
                if (b != null && !b.accessible) sb.Append("\n<color=#FFB487>未接入喷泉路网：顾客无法到达</color>");
            }
            else if (cat == "production")
            {
                string crop = J.Str(d, "crop");
                if (!string.IsNullOrEmpty(crop)) sb.Append("\n作物 ").Append(CropName(e, crop));
                sb.Append(" · 产量 ").Append(N(J.Num(d, "yield"), "0.##")).Append(" 货 / 周期 ").Append(N(J.Num(d, "cycle"), "0.#"))
                  .Append(" 秒（").Append(N(J.Num(d, "output_per_min"), "0.0")).Append("/分）");
                double? ny = J.NumOrNull(d, "next_yield");
                if (ny.HasValue) sb.Append(" · 下次产出 ").Append(N(Math.Max(0, ny.Value - e.t), "0.0")).Append(" 秒后");
                if (J.Num(d, "ranch_farms") > 0) sb.Append(" · 覆盖农田 ").Append(J.Int(d, "ranch_farms")).Append(" 块");
                if (b != null && b.bid == "farm")
                {
                    sb.Append("\n种植中可随时换作物（进度按原周期折算）；生长进度 ")
                      .Append(N(b.b.cycle > 0 ? b.b.yield : 0, "0.##")).Append(" 货/").Append(N(b.b.cycle, "0.#")).Append("秒");
                }
            }
            else
            {
                if (b != null && b.d.cat == "scenery") sb.Append("\n景观值 ").Append(N(J.Num(d, "scenery"), "0.0"));
                if (b != null && b.d.cat == "public") sb.Append("\n服务半径 ").Append(N(b.d.radius, "0")).Append(" 格");
            }
            var effs = J.Arr(d, "effects");
            if (effs != null && effs.Count > 0)
            {
                sb.Append("\n效果：");
                bool first = true;
                foreach (var o in effs)
                {
                    if (!first) sb.Append("、");
                    first = false;
                    sb.Append(o as string);
                }
            }
            var srcs = J.Arr(d, "sources");
            if (srcs != null && srcs.Count > 0 && cat != "residence" && cat != "commerce")
            {
                sb.Append("\n受益来源：");
                int n = 0;
                foreach (var o in srcs)
                {
                    var sd = J.Obj(o);
                    if (sd == null) continue;
                    if (n >= 4) { sb.Append(" 等"); break; }
                    if (n > 0) sb.Append("、");
                    sb.Append("#").Append(J.Int(sd, "uid")).Append(" ").Append(J.Str(sd, "bid"))
                      .Append("(").Append(N(J.Num(sd, "value"), "0.###")).Append(")");
                    n++;
                }
            }
            return sb.ToString();
        }

        static string CropName(ER3Engine e, string crop)
        {
            return e.config.cropById.TryGetValue(crop, out var c) ? c.name : crop;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private void RefreshDebug()
        {
            var e = EconomyR3Api.Engine;
            var rt = EconomyR3Runtime.Instance;
            if (e == null || rt == null) { debugText.text = "R3 engine: null"; return; }
            var sb = new StringBuilder();
            sb.Append("[R3 Debug F7] 仅开发版\n");
            sb.Append("t=").Append(e.t).Append(" day=").Append(e.day).Append(" local=").Append(N(EconomyR3Api.DayElapsedSeconds(e), "0")).Append("\n");
            sb.Append("funds=").Append(N(e.funds, "0.0000")).Append(" stock=").Append(N(e.stock, "0.0000")).Append(" cap=").Append(e.cap).Append("\n");
            sb.Append("buildings=").Append(e.buildings.Count).Append(" pop=").Append(e.TotalPop()).Append(" softlock=").Append(e.DiagnoseSoftlock()).Append("\n");
            sb.Append("dirty=").Append(e.dirty).Append(" clock=").Append(N(rt.clock.totalTime, "0.###")).Append("/").Append(rt.clock.ticksDone).Append("\n");
            sb.Append("map=").Append(rt.map.kind).Append(" ").Append(rt.map.terrainHash).Append(" mismatch=").Append(rt.mapMismatches).Append("\n");
            sb.Append("events=").Append(e.events.Count).Append(" daily rows=").Append(e.daily.Count).Append(" actions=").Append(e.actions).Append("\n");
            sb.Append("flow spend=").Append(N(e.flow["spend"], "0.0")).Append(" income=").Append(N(e.flow["income_res"] + e.flow["income_shop"], "0.0")).Append("\n");
            sb.Append("state=").Append(GameManager.Instance != null ? GameManager.Instance.CurrentState.ToString() : "-").Append("\n");
            debugText.text = sb.ToString();
        }
#endif
    }
}
