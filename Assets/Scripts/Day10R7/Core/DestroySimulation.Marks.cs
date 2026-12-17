using System;
using System.Collections.Generic;

namespace Day10
{
    public partial class DestroySimulation
    {
        bool IsPaving(int cell)
        {
            if (cell < 0 || cell >= L.W * L.H) return false;
            return L.walkable[cell];
        }

        void AddFootprint(Monster m, int cell, double t)
        {
            if (!cfg.marksEnabled || !IsPaving(cell)) return;
            uint baseK = (uint)(m.id * 7919 + 13);
            int seq = m.footSeq;
            double lx = 0.25 + 0.5 * Hash01(baseK, (uint)(seq * 2 + 1));
            double ly = 0.25 + 0.5 * Hash01(baseK, (uint)(seq * 2 + 2));
            string side = (seq & 1) == 0 ? "L" : "R";
            m.footSeq++;
            AddMark("foot", cell, lx, ly, side, "", t);
        }

        void AddBloodMark(int cell, Monster m, double t, string cause)
        {
            if (!cfg.marksEnabled || cell < 0 || !IsPaving(cell)) return;
            int n = BloodMarksInCell(cell);
            double lx = 0.2 + 0.6 * Hash01((uint)(m.id * 977 + 9), (uint)(n + 1 + m.hitSeq));
            double ly = 0.2 + 0.6 * Hash01((uint)(m.id * 977 + 9), (uint)(n + 101 + m.hitSeq));
            AddMark("blood", cell, lx, ly, "", cause, t);
        }

        int BloodMarksInCell(int cell)
        {
            List<int> list;
            if (!bloodByCell.TryGetValue(cell, out list)) return 0;
            int n = 0;
            foreach (int id in list) { var mk = markById[id]; if (mk != null && !mk.removed) n++; }
            return n;
        }

        void AddAshMark(int cell, Monster m, double t)
        {
            if (!cfg.marksEnabled || cell < 0 || !IsPaving(cell)) return;
            double lx = 0.25 + 0.5 * Hash01((uint)(m.id * 613 + 3), 7);
            double ly = 0.25 + 0.5 * Hash01((uint)(m.id * 613 + 3), 11);
            AddMark("ash", cell, lx, ly, "", m.cause ?? "", t);
        }

        void MaybeRelic(int cell, Monster m, double t)
        {
            if (!cfg.marksEnabled || cell < 0 || !IsPaving(cell)) return;
            double roll = Hash01((uint)(m.id * 53 + 17), (uint)(cfg.seed + 7));
            if (roll >= cfg.relicChance) return;
            foreach (int id in relicIds)
            {
                var mk = markById[id];
                if (mk == null || mk.removed) continue;
                double dx = CellX(mk.cell) - CellX(cell), dy = CellY(mk.cell) - CellY(cell);
                if (dx * dx + dy * dy < cfg.relicMinSpacing * cfg.relicMinSpacing) return;
            }
            int active = 0;
            foreach (int id in relicIds) { var mk = markById[id]; if (mk != null && !mk.removed) active++; }
            string variant = (active % 2 == 0) ? "hat" : "handkerchief";
            double lx = 0.3 + 0.4 * Hash01((uint)(m.id * 271 + 1), 3);
            double ly = 0.3 + 0.4 * Hash01((uint)(m.id * 271 + 1), 5);
            AddMark("relic", cell, lx, ly, "", variant, t);
        }

        public Mark AddMark(string kind, int cell, double lx, double ly, string side, string variant, double t)
        {
            var mk = new Mark
            {
                id = nextMarkId++, kind = kind, cell = cell, x = lx, y = ly,
                side = side ?? "", variant = variant ?? "", t = t
            };
            marks.Add(mk);
            markById[mk.id] = mk;
            if (kind == "foot") { marksFootCount++; RegisterCellMark(footByCell, cell, mk, cfg.maxFootprintsPerCell, t); }
            else if (kind == "blood") { marksBloodCount++; RegisterCellMark(bloodByCell, cell, mk, cfg.maxBloodPerCell, t); }
            else if (kind == "ash") { marksAshCount++; RegisterCellMark(ashByCell, cell, mk, cfg.maxAshPerCell, t); }
            else if (kind == "relic")
            {
                relicIds.Add(mk.id);
                while (relicIds.Count > Math.Max(0, cfg.maxRelics))
                {
                    int oldId = relicIds[0];
                    relicIds.RemoveAt(0);
                    Mark om;
                    if (markById.TryGetValue(oldId, out om) && om != null && !om.removed) RemoveMark(om, t, "cap");
                }
            }
            var e = Ev.Make("mark", t);
            e["id"] = mk.id;
            e["kind"] = mk.kind;
            e["cell"] = new List<object> { L.X(cell), L.Y(cell) };
            e["x"] = Ev.Round(lx, 3);
            e["y"] = Ev.Round(ly, 3);
            if (!string.IsNullOrEmpty(mk.side)) e["side"] = mk.side;
            if (!string.IsNullOrEmpty(mk.variant)) e["variant"] = mk.variant;
            EmitEvent(e);
            return mk;
        }

        void RegisterCellMark(Dictionary<int, List<int>> map, int cell, Mark mk, int cap, double t)
        {
            List<int> list;
            if (!map.TryGetValue(cell, out list)) { list = new List<int>(); map[cell] = list; }
            list.Add(mk.id);
            while (list.Count > Math.Max(0, cap))
            {
                int oldId = list[0];
                list.RemoveAt(0);
                Mark om;
                if (markById.TryGetValue(oldId, out om) && om != null && !om.removed) RemoveMark(om, t, "cap");
            }
        }

        void RemoveMark(Mark mk, double t, string reason)
        {
            if (mk.removed) return;
            mk.removed = true;
            if (reason == "cap") markEvictions++;
            if (mk.kind == "foot") { marksFootCount = Math.Max(0, marksFootCount - 1); DropFromCell(footByCell, mk); }
            else if (mk.kind == "blood") { marksBloodCount = Math.Max(0, marksBloodCount - 1); DropFromCell(bloodByCell, mk); }
            else if (mk.kind == "ash") { marksAshCount = Math.Max(0, marksAshCount - 1); DropFromCell(ashByCell, mk); }
            else if (mk.kind == "relic") { relicIds.Remove(mk.id); }
            var e = Ev.Make("mark_remove", t);
            e["id"] = mk.id;
            e["reason"] = reason;
            EmitEvent(e);
        }

        void DropFromCell(Dictionary<int, List<int>> map, Mark mk)
        {
            List<int> list;
            if (map.TryGetValue(mk.cell, out list)) list.Remove(mk.id);
        }

        int ActiveMarks(string kind)
        {
            int n = 0;
            foreach (var mk in marks) if (!mk.removed && mk.kind == kind) n++;
            return n;
        }
    }
}
