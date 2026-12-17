using System;
using System.Collections.Generic;

namespace Day10
{
    public partial class Simulation
    {
        bool IsPaving(int cell)
        {
            if (cell < 0 || cell >= L.W * L.H) return false;
            if (L.isFountain[cell]) return false;
            return L.RoadOrTemp(cell) || L.plazaWalk[cell];
        }

        void AddFootprint(Resident r, int cell, double t)
        {
            if (!cfg.marksEnabled || !IsPaving(cell)) return;
            uint baseK = (uint)(r.id * 7919 + 13);
            int seq = r.footSeq;
            double lx = 0.25 + 0.5 * Hash01(baseK, (uint)(seq * 2 + 1));
            double ly = 0.25 + 0.5 * Hash01(baseK, (uint)(seq * 2 + 2));
            string side = (seq & 1) == 0 ? "L" : "R";
            r.footSeq++;
            AddMark("foot", cell, lx, ly, side, "", t);
        }

        void BloodOnHit(Resident r, double t)
        {
            if (!cfg.marksEnabled) return;
            if (r.cell < 0) return;
            double roll = Hash01((uint)(r.id * 131 + 5), (uint)(r.hitSeq * 3 + 1));
            if (roll > cfg.bloodOnHitChance) return;
            AddBloodMark(r.cell, r, t, "hit");
        }

        void AddBloodMark(int cell, Resident r, double t, string cause)
        {
            if (!cfg.marksEnabled || cell < 0 || !IsPaving(cell)) return;
            int n = BloodMarksInCell(cell);
            double lx = 0.2 + 0.6 * Hash01((uint)(r.id * 977 + 9), (uint)(n + 1 + r.hitSeq));
            double ly = 0.2 + 0.6 * Hash01((uint)(r.id * 977 + 9), (uint)(n + 101 + r.hitSeq));
            AddMark("blood", cell, lx, ly, "", cause, t);
        }

        int BloodMarksInCell(int cell)
        {
            List<int> list;
            if (!bloodByCell.TryGetValue(cell, out list)) return 0;
            int n = 0;
            foreach (int id in list) { var m = markById[id]; if (m != null && !m.removed) n++; }
            return n;
        }

        void AddAshMark(int cell, Resident r, double t)
        {
            if (!cfg.marksEnabled || cell < 0 || !IsPaving(cell)) return;
            double lx = 0.25 + 0.5 * Hash01((uint)(r.id * 613 + 3), 7);
            double ly = 0.25 + 0.5 * Hash01((uint)(r.id * 613 + 3), 11);
            AddMark("ash", cell, lx, ly, "", r.cause ?? "", t);
        }

        void MaybeRelic(int cell, Resident r, double t)
        {
            if (!cfg.marksEnabled || cell < 0 || !IsPaving(cell)) return;
            double roll = Hash01((uint)(r.id * 53 + 17), (uint)(cfg.seed + 7));
            if (roll >= cfg.relicChance) return;
            foreach (int id in relicIds)
            {
                var m = markById[id];
                if (m == null || m.removed) continue;
                double dx = CellX(m.cell) - CellX(cell), dy = CellY(m.cell) - CellY(cell);
                if (dx * dx + dy * dy < cfg.relicMinSpacing * cfg.relicMinSpacing) return;
            }
            int active = 0;
            foreach (int id in relicIds) { var m = markById[id]; if (m != null && !m.removed) active++; }
            string variant = (active % 2 == 0) ? "hat" : "handkerchief";
            double lx = 0.3 + 0.4 * Hash01((uint)(r.id * 271 + 1), 3);
            double ly = 0.3 + 0.4 * Hash01((uint)(r.id * 271 + 1), 5);
            AddMark("relic", cell, lx, ly, "", variant, t);
        }

        public Mark AddMark(string kind, int cell, double lx, double ly, string side, string variant, double t)
        {
            var m = new Mark
            {
                id = nextMarkId++, kind = kind, cell = cell, x = lx, y = ly,
                side = side ?? "", variant = variant ?? "", t = t
            };
            marks.Add(m);
            markById[m.id] = m;
            if (kind == "foot") { marksFootCount++; RegisterCellMark(footByCell, cell, m, cfg.maxFootprintsPerCell, t); }
            else if (kind == "blood") { marksBloodCount++; RegisterCellMark(bloodByCell, cell, m, cfg.maxBloodPerCell, t); }
            else if (kind == "ash") { marksAshCount++; RegisterCellMark(ashByCell, cell, m, cfg.maxAshPerCell, t); }
            else if (kind == "relic")
            {
                relicIds.Add(m.id);
                while (relicIds.Count > Math.Max(0, cfg.maxRelics))
                {
                    int oldId = relicIds[0];
                    relicIds.RemoveAt(0);
                    Mark om;
                    if (markById.TryGetValue(oldId, out om) && om != null && !om.removed) RemoveMark(om, t, "cap");
                }
            }
            var e = Ev.Make("mark", t);
            e["id"] = m.id;
            e["kind"] = m.kind;
            e["cell"] = new List<object> { L.X(cell), L.Y(cell) };
            e["x"] = Ev.Round(lx, 3);
            e["y"] = Ev.Round(ly, 3);
            if (!string.IsNullOrEmpty(m.side)) e["side"] = m.side;
            if (!string.IsNullOrEmpty(m.variant)) e["variant"] = m.variant;
            events.Add(e);
            return m;
        }

        void RegisterCellMark(Dictionary<int, List<int>> map, int cell, Mark m, int cap, double t)
        {
            List<int> list;
            if (!map.TryGetValue(cell, out list)) { list = new List<int>(); map[cell] = list; }
            list.Add(m.id);
            while (list.Count > Math.Max(0, cap))
            {
                int oldId = list[0];
                list.RemoveAt(0);
                Mark om;
                if (markById.TryGetValue(oldId, out om) && om != null && !om.removed) RemoveMark(om, t, "cap");
            }
        }

        void RemoveMark(Mark m, double t, string reason)
        {
            if (m.removed) return;
            m.removed = true;
            if (reason == "cap") markEvictions++;
            if (m.kind == "foot") { marksFootCount = Math.Max(0, marksFootCount - 1); DropFromCell(footByCell, m); }
            else if (m.kind == "blood") { marksBloodCount = Math.Max(0, marksBloodCount - 1); DropFromCell(bloodByCell, m); }
            else if (m.kind == "ash") { marksAshCount = Math.Max(0, marksAshCount - 1); DropFromCell(ashByCell, m); }
            else if (m.kind == "relic") { relicIds.Remove(m.id); }
            var e = Ev.Make("mark_remove", t);
            e["id"] = m.id;
            e["reason"] = reason;
            events.Add(e);
        }

        void DropFromCell(Dictionary<int, List<int>> map, Mark m)
        {
            List<int> list;
            if (map.TryGetValue(m.cell, out list)) list.Remove(m.id);
        }

        int ActiveMarks(string kind)
        {
            int n = 0;
            foreach (var m in marks) if (!m.removed && m.kind == kind) n++;
            return n;
        }
    }
}
