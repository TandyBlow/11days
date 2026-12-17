using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using D10 = Day10;

namespace Day10R7
{
    // Separate debug audit overlay (F10 / -r7debug): never part of the player HUD.
    public class R7DebugOverlay : MonoBehaviour
    {
        public static bool ShouldCreate()
        {
            return Debug.isDebugBuild || Application.isEditor || R7Day10Mode.HasArg("-r7debug");
        }

        R7BattleController ctrl;
        D10.Snapshot snap;
        D10.DestroySimulation sim;
        Canvas canvas;
        GameObject panel;
        TextMeshProUGUI text;
        Texture2D white;
        public bool visible;
        bool showRoads = true, showHouses = true, showDefense = true, showFountain = true, showBuildings = true, showPerf = true;
        float nextTextAt;
        int rescues, dissipates, strandedInBattle, attacks, spawns, eventsSeen;
        readonly Dictionary<string, int> eventCounts = new Dictionary<string, int>();

        public void Initialize(R7BattleController c, D10.Snapshot s, D10.DestroySimulation m)
        {
            ctrl = c; snap = s; sim = m;
            visible = R7Day10Mode.HasArg("-r7debug");
            white = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            white.SetPixel(0, 0, Color.white); white.Apply();
            var go = new GameObject("[R7Debug]", typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler), typeof(UnityEngine.UI.GraphicRaycaster));
            go.transform.SetParent(null, false);
            canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 58;
            var sc = go.GetComponent<UnityEngine.UI.CanvasScaler>();
            sc.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920, 1080);
            sc.matchWidthOrHeight = 0.5f;
            var p = UiKit.CreateRect("Panel", go.transform);
            p.anchorMin = new Vector2(0f, 1f); p.anchorMax = new Vector2(0f, 1f); p.pivot = new Vector2(0f, 1f);
            p.anchoredPosition = new Vector2(16f, -250f);
            p.sizeDelta = new Vector2(680f, 760f);
            UiKit.AddImage(p, UiKit.PanelSprite, new Color(0.06f, 0.07f, 0.09f, 0.82f));
            text = UiKit.CreateText(p, "Text", "", 16f, Vector2.zero, new Vector2(660f, 740f), new Color(0.9f, 0.95f, 0.9f), TextAlignmentOptions.TopLeft);
            text.enableWordWrapping = false;
            text.lineSpacing = 1.5f;
            panel = p.gameObject;
            panel.SetActive(visible);
        }

        public void HandleEvent(Dictionary<string, object> e)
        {
            string t = D10.Json.Str(e, "type", "");
            int c;
            eventCounts.TryGetValue(t, out c);
            eventCounts[t] = c + 1;
            eventsSeen++;
            if (t == "rescue") rescues++;
            else if (t == "dissipate") dissipates++;
            else if (t == "stranded") strandedInBattle++;
            else if (t == "building_hit") attacks++;
            else if (t == "spawn") spawns++;
        }

        public void Tick()
        {
            if (Input.GetKeyDown(KeyCode.F10)) { visible = !visible; if (panel != null) panel.SetActive(visible); }
            if (!visible) return;
            if (Input.GetKeyDown(KeyCode.F1)) showRoads = !showRoads;
            if (Input.GetKeyDown(KeyCode.F2)) showHouses = !showHouses;
            if (Input.GetKeyDown(KeyCode.F3)) showDefense = !showDefense;
            if (Input.GetKeyDown(KeyCode.F4)) showFountain = !showFountain;
            if (Input.GetKeyDown(KeyCode.F5)) showBuildings = !showBuildings;
            if (Input.GetKeyDown(KeyCode.F6)) showPerf = !showPerf;
            if (Time.unscaledTime < nextTextAt) return;
            nextTextAt = Time.unscaledTime + 0.2f;
            RefreshText();
        }

        int AliveCount()
        {
            int n = 0;
            if (sim.L != null) foreach (int bi in sim.L.attackable) if (bi >= 0 && bi < sim.bAlive.Length && sim.bAlive[bi]) n++;
            return n;
        }

        void RefreshText()
        {
            if (text == null || ctrl == null || sim == null) return;
            var sb = new StringBuilder(1800);
            sb.AppendLine("[R7 调试审计] F10 关闭 · F1 道路 F2 住宅 F3 防御 F4 喷泉/心 F5 建筑 F6 性能");
            sb.AppendLine("snapshot: " + ctrl.snapshotSourceId + " (" + ctrl.snapshotDescriptor + ")");
            sb.AppendLine("seed=" + ctrl.cfg.seed + " speed=" + ctrl.speed.ToString("0.0") + " paused=" + ctrl.paused + " mode=" + ctrl.cfg.battleMode + " scheme=" + ctrl.cfg.endingScheme);
            sb.AppendLine("sim t=" + sim.now.ToString("0.00") + "s tick=" + sim.tick + " dt=" + sim.dt.ToString("0.0000") + " events=" + eventsSeen + " ended=" + sim.ended);
            int total = sim.L != null ? sim.L.attackable.Count : 0;
            int alive = AliveCount();
            string heart = sim.heartBuilt
                ? " heart=" + (sim.heartDestroyed ? "destroyed" : Mathf.CeilToInt((float)sim.bHp[sim.heartBuildingIndex]) + "/" + Mathf.RoundToInt((float)sim.bMaxHp[sim.heartBuildingIndex]))
                : " heart=none";
            sb.AppendLine("buildings alive=" + alive + "/" + total + " destroyed=" + sim.buildingsDestroyed + heart + " hits=" + attacks + " kira=" + sim.kiraState + " casts=" + sim.kiraCasts + " rescuedByKira=" + sim.kiraRescued);
            int moving = 0, waiting = 0, atk = 0, windup = 0, stuck = 0, strandedFlow = 0;
            foreach (D10.Monster m in sim.monsters)
            {
                if (m.state == "stranded") { strandedFlow++; continue; }
                if (m.resolved) continue;
                if (m.moving) moving++;
                if (m.state == "waiting") waiting++;
                if (m.state == "attacking") atk++;
                if (m.windingUp) windup++;
                if (m.state == "stuck") stuck++;
            }
            sb.AppendLine("pop=" + sim.populationRequested + " alloc=" + sim.populationAllocated + " unassigned=" + sim.populationUnassigned + " basis=" + sim.populationBasis);
            sb.AppendLine("residents total=" + sim.residentsTotal + " reach=" + sim.reachableResidents + " stranded=" + sim.strandedResidents + " (inBattle=" + strandedInBattle + ") spawned=" + spawns + "/" + sim.totalSpawned + " rescued=" + rescues + " dissipated=" + dissipates);
            sb.AppendLine("state moving=" + moving + " waiting=" + waiting + " attacking=" + atk + " windup=" + windup + " stuck=" + stuck + " strandedState=" + strandedFlow + " views=" + (ctrl.world != null ? ctrl.world.ActiveResidentViews : 0) + " fx=" + (ctrl.world != null ? ctrl.world.ActiveFxCount : 0));
            if (showRoads)
            {
                int roads = 0, cells = 0;
                foreach (D10.SnapshotBuilding b in snap.buildings) if (b.kind == D10.BuildingKind.Road) { roads++; cells += b.w * b.h; }
                sb.AppendLine("[F1 道路] road buildings=" + roads + " cells=" + cells + " comps=" + sim.L.compCount + " sharedComp=" + sim.L.sharedComp + " warn=" + (sim.warnings.Count + sim.L.warnings.Count));
                int shownW = 0;
                foreach (string w in sim.L.warnings) { if (shownW++ >= 2) break; sb.AppendLine("  L:" + w); }
                int shownW2 = 0;
                foreach (string w in sim.warnings) { if (shownW2++ >= 2) break; sb.AppendLine("  W:" + w); }
            }
            if (showHouses)
            {
                sb.AppendLine("[F2 住宅] houses=" + sim.houseAllocInfo.Count + " blocked=" + sim.blockedHousesInfo.Count);
                int shown = 0;
                foreach (var h in sim.houseAllocInfo)
                {
                    if (shown++ >= 5) break;
                    var ent = h.ContainsKey("entrance") ? h["entrance"] as List<object> : null;
                    string es = ent != null && ent.Count >= 2 ? Convert.ToInt32(ent[0]) + "," + Convert.ToInt32(ent[1]) : "-";
                    sb.AppendLine("  " + D10.Json.Str(h, "id", "") + " uid=" + D10.Json.Int(h, "uid", 0) + " pop=" + D10.Json.Int(h, "pop", 0) + "/" + D10.Json.Num(h, "capacity", 0).ToString("0") + " ent=" + es + " route=" + D10.Json.Num(h, "routeDistance", 0).ToString("0.0") + " " + D10.Json.Str(h, "blocked", ""));
                }
                int shownB = 0;
                foreach (var bh in sim.blockedHousesInfo) { if (shownB++ >= 3) break; sb.AppendLine("  BLOCKED " + D10.Json.Str(bh, "id", "") + " " + D10.Json.Str(bh, "reason", "")); }
            }
            if (showDefense && ctrl.world != null)
            {
                int decoActive = 0, shopActive = 0, decoTr = 0;
                foreach (var ds in sim.decos) { if (ds.active) decoActive++; if (ds.lastTriggerAt >= 0) decoTr++; }
                foreach (var sh in sim.shops) if (sh.active && !sh.destroyed) shopActive++;
                sb.AppendLine("[F3 防御] deco=" + sim.decos.Count + " active=" + decoActive + " triggered=" + decoTr + " shop=" + sim.shops.Count + " active=" + shopActive + " (range circles on map)");
            }
            if (showBuildings)
            {
                sb.Append("[F5 建筑] total=" + snap.buildings.Count + " targets=" + total + "\n");
                int shown = 0;
                if (sim.L != null)
                {
                    foreach (int bi in sim.L.attackable)
                    {
                        if (shown++ >= 8) break;
                        D10.SnapshotBuilding b = snap.buildings[bi];
                        string info = ctrl.world != null ? ctrl.world.BuildingDebugInfo(bi) : "";
                        sb.AppendLine("  b" + bi + " " + b.id + " " + (sim.bAlive[bi] ? sim.bHp[bi].ToString("0.#") + "/" + sim.bMaxHp[bi].ToString("0.#") + " " + sim.bStage[bi] : "RUIN") + " " + info);
                    }
                }
            }
            if (showPerf)
            {
                sb.AppendLine("[F6 性能] fps=" + ctrl.fpsCurrent.ToString("0.0") + " frame=" + ctrl.frameMsCurrent.ToString("0.0") + "ms gc=" + System.GC.CollectionCount(0) + "/" + System.GC.CollectionCount(1) + "/" + System.GC.CollectionCount(2) + " ws=" + WorkingSetMb().ToString("0") + "MB");
                sb.AppendLine("art02 sprites=" + (ctrl.world != null && ctrl.world.art != null ? ctrl.world.art.LoadedSprites : 0) + " art01 sprites=" + (ctrl.world != null ? ctrl.world.Art01LoadedSprites : 0) + " missing=" + (ctrl.world != null ? ctrl.world.Art01MissingCount : 0));
            }
            sb.Append("events: ");
            int ec = 0;
            foreach (var kv in eventCounts) { if (ec++ >= 14) break; sb.Append(kv.Key + "=" + kv.Value + " "); }
            sb.AppendLine();
            if (sim.ended)
            {
                string mapped = ctrl.summary != null ? ctrl.summary.outcome + "/" + ctrl.summary.ending : "-";
                sb.AppendLine("END rawOutcome=" + sim.outcome + " rawEnding=" + sim.ending + " mapped=" + mapped + " reason=" + sim.outcomeReason + " invalid=" + sim.invalidLayout);
            }
            text.text = sb.ToString();
        }

        static double WorkingSetMb()
        {
            try { return System.Diagnostics.Process.GetCurrentProcess().WorkingSet64 / 1048576.0; }
            catch { return 0; }
        }

        void OnGUI()
        {
            if (!visible || ctrl == null || ctrl.world == null) return;
            if (Event.current.type != EventType.Repaint) return;
            Camera cam = Camera.main;
            if (cam == null) return;
            double now = sim != null ? sim.now : 0;
            if (showRoads)
            {
                foreach (D10.SnapshotBuilding b in snap.buildings)
                {
                    if (b.kind != D10.BuildingKind.Road) continue;
                    DrawCellRect(cam, b.x, b.y, b.w, b.h, new Color(0.2f, 0.95f, 0.85f, 0.7f));
                }
            }
            if (showHouses)
            {
                foreach (var h in sim.houseAllocInfo)
                {
                    int bi = D10.Json.Int(h, "house", -1);
                    if (bi < 0 || bi >= snap.buildings.Count) continue;
                    D10.SnapshotBuilding b = snap.buildings[bi];
                    bool blocked = !string.IsNullOrEmpty(D10.Json.Str(h, "blocked", ""));
                    Color col = blocked ? new Color(1f, 0.25f, 0.2f, 0.9f) : new Color(1f, 0.78f, 0.25f, 0.8f);
                    DrawCellRect(cam, b.x, b.y, b.w, b.h, col);
                    var ent = h.ContainsKey("entrance") ? h["entrance"] as List<object> : null;
                    Vector2 hc = new Vector2(b.x + b.w * 0.5f, b.y + b.h * 0.5f);
                    if (ent != null && ent.Count >= 2)
                    {
                        Vector2 ec = new Vector2(Convert.ToSingle(ent[0]) + 0.5f, Convert.ToSingle(ent[1]) + 0.5f);
                        DrawCellLine(cam, hc, ec, col, 2f);
                    }
                    DrawCellLabel(cam, hc, "h" + bi + " p" + D10.Json.Int(h, "pop", 0), col);
                }
                foreach (D10.Monster r in sim.monsters)
                {
                    if (!r.spawned || r.resolved || r.state == "stranded") continue;
                    double px, py;
                    sim.PosOf(r, now, out px, out py);
                    Vector2 pc = new Vector2((float)px, (float)py);
                    Color rc = r.moving ? new Color(0.4f, 0.95f, 1f, 0.95f) : r.windingUp ? new Color(1f, 0.5f, 0.25f, 0.95f) : r.state == "attacking" ? new Color(1f, 0.35f, 0.25f, 0.95f) : new Color(1f, 0.9f, 0.35f, 0.95f);
                    if (r.moving && r.fromCell >= 0 && r.toCell >= 0)
                        DrawCellLine(cam, new Vector2((float)sim.CellX(r.fromCell), (float)sim.CellY(r.fromCell)),
                            new Vector2((float)sim.CellX(r.toCell), (float)sim.CellY(r.toCell)), rc, 2f);
                    if (r.targetBuilding >= 0 && r.targetBuilding < snap.buildings.Count)
                    {
                        D10.SnapshotBuilding tb = snap.buildings[r.targetBuilding];
                        DrawCellLine(cam, pc, new Vector2(tb.x + tb.w * 0.5f, tb.y + tb.h * 0.5f), new Color(0.9f, 0.4f, 0.3f, 0.45f), 1.5f);
                    }
                    DrawCellCircle(cam, pc, 0.32f, rc, 8);
                    DrawCellLabel(cam, pc, "r" + r.id, rc);
                }
            }
            if (showDefense && ctrl.world != null)
            {
                foreach (var kv in ctrl.world.decoPos)
                {
                    string fam = ctrl.world.decoFamily.ContainsKey(kv.Key) ? ctrl.world.decoFamily[kv.Key] : "passive";
                    float range = fam == "lamp" ? (float)ctrl.cfg.lamp.range : fam == "tree" ? (float)ctrl.cfg.tree.range
                        : fam == "flowerbed" ? (float)ctrl.cfg.flowerbed.range : fam == "angel" ? (float)ctrl.cfg.angel.range : 0f;
                    if (range <= 0f) continue;
                    Color col = fam == "lamp" ? new Color(1f, 0.9f, 0.35f, 0.65f) : fam == "tree" ? new Color(0.45f, 0.9f, 0.4f, 0.65f)
                        : fam == "flowerbed" ? new Color(1f, 0.6f, 0.8f, 0.65f) : new Color(0.55f, 0.8f, 1f, 0.65f);
                    DrawCellCircle(cam, kv.Value, range, col, 24);
                }
                foreach (var kv in ctrl.world.shopPos)
                {
                    string fam = ctrl.world.shopFamily.ContainsKey(kv.Key) ? ctrl.world.shopFamily[kv.Key] : "";
                    float range = fam == "bakery" ? (float)ctrl.cfg.shopSupply.range : fam == "flower_shop" ? (float)ctrl.cfg.shopPurify.range
                        : fam == "cafe" ? (float)ctrl.cfg.shopHaste.range : fam == "clock_shop" ? (float)ctrl.cfg.shopSlow.range : 0f;
                    if (range <= 0f) continue;
                    Color col = fam == "bakery" ? new Color(1f, 0.8f, 0.45f, 0.45f) : fam == "flower_shop" ? new Color(1f, 0.65f, 0.8f, 0.45f)
                        : fam == "cafe" ? new Color(1f, 0.55f, 0.3f, 0.45f) : new Color(0.5f, 0.7f, 1f, 0.45f);
                    DrawCellCircle(cam, kv.Value, range, col, 24);
                }
                foreach (R7DebugLine l in ctrl.world.debugLines)
                {
                    if (l.until < now) continue;
                    DrawCellLine(cam, l.a, l.b, l.color, 2f);
                }
            }
            if (showFountain)
            {
                DrawCellRect(cam, snap.fx, snap.fy, snap.fw, snap.fh, new Color(1f, 0.75f, 0.35f, 0.7f));
                DrawCellLabel(cam, new Vector2(snap.fx + snap.fw * 0.5f, snap.fy + snap.fh * 0.5f), "fountain (non-target)", new Color(1f, 0.8f, 0.45f, 1f));
            }
            if (showBuildings && sim.L != null)
            {
                foreach (int bi in sim.L.attackable)
                {
                    D10.SnapshotBuilding b = snap.buildings[bi];
                    bool alive = sim.bAlive[bi];
                    Color col = !alive ? new Color(1f, 0.25f, 0.2f, 0.9f) : sim.bStage[bi] == "critical" ? new Color(1f, 0.45f, 0.2f, 0.9f)
                        : sim.bStage[bi] == "damaged" ? new Color(1f, 0.8f, 0.25f, 0.85f) : new Color(0.45f, 0.95f, 0.6f, 0.8f);
                    DrawCellRect(cam, b.x, b.y, b.w, b.h, col);
                    DrawCellLabel(cam, new Vector2(b.x + b.w * 0.5f, b.y + b.h * 0.5f),
                        "b" + bi + " " + (alive ? sim.bHp[bi].ToString("0.#") + "/" + sim.bMaxHp[bi].ToString("0.#") : "ruin"), col);
                }
            }
        }

        Vector2 GuiPoint(Camera cam, Vector2 cell)
        {
            Vector3 w = ctrl.world.C2W(cell);
            Vector3 sp = cam.WorldToScreenPoint(w);
            return new Vector2(sp.x, Screen.height - sp.y);
        }

        void DrawCellRect(Camera cam, int x, int y, int w, int h, Color c)
        {
            Vector2 a = GuiPoint(cam, new Vector2(x, y));
            Vector2 b = GuiPoint(cam, new Vector2(x + w, y));
            Vector2 d = GuiPoint(cam, new Vector2(x + w, y + h));
            Vector2 e = GuiPoint(cam, new Vector2(x, y + h));
            DrawGuiLine(a, b, c, 2f); DrawGuiLine(b, d, c, 2f); DrawGuiLine(d, e, c, 2f); DrawGuiLine(e, a, c, 2f);
        }

        void DrawCellLine(Camera cam, Vector2 a, Vector2 b, Color c, float width)
        {
            DrawGuiLine(GuiPoint(cam, a), GuiPoint(cam, b), c, width);
        }

        void DrawCellCircle(Camera cam, Vector2 center, float radiusCells, Color c, int seg)
        {
            Vector2 prev = Vector2.zero;
            for (int i = 0; i <= seg; i++)
            {
                float ang = i / (float)seg * Mathf.PI * 2f;
                Vector2 p = new Vector2(center.x + Mathf.Cos(ang) * radiusCells, center.y + Mathf.Sin(ang) * radiusCells);
                Vector2 g = GuiPoint(cam, p);
                if (i > 0) DrawGuiLine(prev, g, c, 1.5f);
                prev = g;
            }
        }

        void DrawCellLabel(Camera cam, Vector2 cell, string label, Color c)
        {
            if (labelStyle == null)
            {
                labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 12 };
                labelStyle.normal.textColor = Color.white;
            }
            Vector2 g = GuiPoint(cam, cell);
            Color old = GUI.color;
            GUI.color = c;
            GUI.Label(new Rect(g.x + 4f, g.y - 16f, 240f, 18f), label, labelStyle);
            GUI.color = old;
        }
        GUIStyle labelStyle;

        void DrawGuiLine(Vector2 a, Vector2 b, Color c, float width)
        {
            Vector2 d = b - a;
            float len = d.magnitude;
            if (len < 0.5f) return;
            float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            Color old = GUI.color;
            GUI.color = c;
            Matrix4x4 m = GUI.matrix;
            GUIUtility.RotateAroundPivot(ang, a);
            GUI.DrawTexture(new Rect(a.x, a.y - width * 0.5f, len, width), white);
            GUI.matrix = m;
            GUI.color = old;
        }

        void OnDestroy()
        {
            if (canvas != null) Destroy(canvas.gameObject);
            if (white != null) Destroy(white);
        }
    }
}
