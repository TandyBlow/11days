using System.Collections.Generic;
using EconomyR3;
using UnityEngine;
using UnityEngine.UI;

namespace MobileUIR5
{
    public class R5MeshGraphic : MaskableGraphic
    {
        private readonly List<Vector3> verts = new List<Vector3>();
        private readonly List<Color32> cols = new List<Color32>();
        private readonly List<int> tris = new List<int>();

        public int VertexCount { get { return verts.Count; } }

        public void Clear()
        {
            verts.Clear();
            cols.Clear();
            tris.Clear();
            SetVerticesDirty();
        }

        public void AddQuad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 col)
        {
            int i = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
            cols.Add(col); cols.Add(col); cols.Add(col); cols.Add(col);
            tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
            SetVerticesDirty();
        }

        public void AddTri(Vector2 a, Vector2 b, Vector2 c, Color32 col)
        {
            int i = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c);
            cols.Add(col); cols.Add(col); cols.Add(col);
            tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            for (int i = 0; i < verts.Count; i++) vh.AddVert(verts[i], cols[i], new Vector2(0f, 0f));
            for (int i = 0; i < tris.Count; i += 3) vh.AddTriangle(tris[i], tris[i + 1], tris[i + 2]);
        }
    }

    public class R5WorldOverlay
    {
        private R5MobileUI ui;
        private RectTransform root;
        private R5MeshGraphic staticMesh;
        private R5MeshGraphic pulseMesh;
        private CanvasGroup pulseGroup;
        private R5MeshGraphic comboMesh;
        private CanvasGroup comboGroup;
        private float comboUntil;
        private float comboDuration = 1f;

        public R5WorldOverlay(R5MobileUI owner)
        {
            ui = owner;
            root = R5UiKit.Stretch(owner.overlayLayer, "R5WorldOverlay");
            root.pivot = new Vector2(0f, 0f);
            staticMesh = NewMesh(root, "Static");
            RectTransform pulse = R5UiKit.Stretch(root, "Pulse");
            pulse.pivot = new Vector2(0f, 0f);
            pulseMesh = NewMesh(pulse, "PulseMesh");
            pulseGroup = pulse.gameObject.AddComponent<CanvasGroup>();
            pulseGroup.blocksRaycasts = false;
            pulseGroup.interactable = false;
            RectTransform combo = R5UiKit.Stretch(root, "Combo");
            combo.pivot = new Vector2(0f, 0f);
            comboMesh = NewMesh(combo, "ComboMesh");
            comboGroup = combo.gameObject.AddComponent<CanvasGroup>();
            comboGroup.blocksRaycasts = false;
            comboGroup.interactable = false;
            comboGroup.alpha = 0f;
        }

        private static R5MeshGraphic NewMesh(RectTransform parent, string name)
        {
            RectTransform rt = R5UiKit.Stretch(parent, name);
            rt.pivot = new Vector2(0f, 0f);
            R5MeshGraphic g = rt.gameObject.AddComponent<R5MeshGraphic>();
            g.raycastTarget = false;
            g.color = Color.white;
            return g;
        }

        public void Tick()
        {
            if (pulseGroup != null)
                pulseGroup.alpha = 0.68f + 0.32f * Mathf.Sin(Time.unscaledTime * 3.2f);
            if (comboGroup != null)
            {
                float left = comboUntil - Time.unscaledTime;
                if (left <= 0f)
                {
                    if (comboMesh != null && comboMesh.VertexCount > 0) comboMesh.Clear();
                    comboGroup.alpha = 0f;
                }
                else
                {
                    float t = Mathf.Clamp01(1f - left / Mathf.Max(0.01f, comboDuration));
                    comboGroup.alpha = Mathf.Clamp01(left / 0.35f) * (0.65f + 0.35f * Mathf.Sin(t * Mathf.PI));
                }
            }
        }

        public void ShowComboHighlight(List<int> uids, Color color, float seconds)
        {
            if (comboMesh == null || ui.Grid == null || uids == null) return;
            comboMesh.Clear();
            ER3Engine e = R5Data.Engine;
            if (e == null) return;
            float u = ui.Meta.u;
            foreach (int uid in uids)
            {
                ER3Building rb;
                if (!e.by_uid.TryGetValue(uid, out rb)) continue;
                AddSelectionTo(comboMesh, ui.Grid, rb.x, rb.y, rb.w, rb.h, 3.5f * u, color, new Color(color.r, color.g, color.b, 0.14f));
            }
            comboDuration = Mathf.Max(0.1f, seconds);
            comboUntil = Time.unscaledTime + comboDuration;
            if (comboGroup != null) comboGroup.alpha = 0.8f;
        }

        public bool ComboHighlightVisible { get { return comboGroup != null && comboGroup.alpha > 0.05f; } }

        public bool HasStatic { get { return staticMesh != null && staticMesh.VertexCount > 0; } }

        public void ClearStatic()
        {
            staticMesh.Clear();
        }

        public void ClearPulse()
        {
            pulseMesh.Clear();
        }

        public void ClearAll()
        {
            staticMesh.Clear();
            pulseMesh.Clear();
            if (comboMesh != null) comboMesh.Clear();
            comboUntil = 0f;
            if (comboGroup != null) comboGroup.alpha = 0f;
        }

        // -------- geometry helpers

        private bool WorldToLocal(Vector3 world, out Vector2 local)
        {
            local = Vector2.zero;
            Camera cam = Camera.main;
            if (cam == null) return false;
            Vector3 sp = cam.WorldToScreenPoint(world);
            if (sp.z < -1f) return false;
            return ui.ScreenToSafe(sp, out local);
        }

        private bool CellQuad(GridSystem grid, float x, float y, float w, float h, out Vector2 a, out Vector2 b, out Vector2 c, out Vector2 d)
        {
            a = b = c = d = Vector2.zero;
            if (grid == null) return false;
            Vector3 p0 = grid.GetWorldPosition(Mathf.RoundToInt(x), Mathf.RoundToInt(y));
            Vector3 ex = grid.GetWorldPosition(Mathf.RoundToInt(x) + 1, Mathf.RoundToInt(y)) - p0;
            Vector3 ey = grid.GetWorldPosition(Mathf.RoundToInt(x), Mathf.RoundToInt(y) + 1) - p0;
            Vector3 p1 = p0 + ex * w;
            Vector3 p2 = p0 + ex * w + ey * h;
            Vector3 p3 = p0 + ey * h;
            if (!WorldToLocal(p0, out a) || !WorldToLocal(p1, out b) || !WorldToLocal(p2, out c) || !WorldToLocal(p3, out d)) return false;
            return true;
        }

        private void AddOutline(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float thickness, Color col)
        {
            AddLine(a, b, thickness, col);
            AddLine(b, c, thickness, col);
            AddLine(c, d, thickness, col);
            AddLine(d, a, thickness, col);
        }

        private void AddLine(Vector2 p0, Vector2 p1, float thickness, Color col)
        {
            Vector2 dir = p1 - p0;
            if (dir.sqrMagnitude < 0.0001f) return;
            dir.Normalize();
            Vector2 n = new Vector2(-dir.y, dir.x) * (thickness * 0.5f);
            staticMesh.AddQuad(p0 - n, p0 + n, p1 + n, p1 - n, col);
        }

        private void AddBrackets(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float len, float thickness, Color col)
        {
            AddCorner(a, b, len, thickness, col);
            AddCorner(b, c, len, thickness, col);
            AddCorner(c, d, len, thickness, col);
            AddCorner(d, a, len, thickness, col);
        }

        private void AddCorner(Vector2 corner, Vector2 towardA, float len, float thickness, Color col)
        {
            // placed around corner using the two adjacent edges
            Vector2 toA = towardA - corner;
            if (toA.sqrMagnitude < 0.001f) return;
            toA.Normalize();
            Vector2 n = new Vector2(-toA.y, toA.x) * (thickness * 0.5f);
            Vector2 mid = corner + toA * (len * 0.5f);
            staticMesh.AddQuad(corner - n, corner + n, mid + n, mid - n, col);
        }

        private void AddCornerPair(Vector2 corner, Vector2 toward1, Vector2 toward2, float len, float thickness, Color col)
        {
            AddCornerRay(corner, toward1, len, thickness, col);
            AddCornerRay(corner, toward2, len, thickness, col);
        }

        private void AddCornerRay(Vector2 corner, Vector2 toward, float len, float thickness, Color col)
        {
            Vector2 dir = toward - corner;
            if (dir.sqrMagnitude < 0.001f) return;
            dir.Normalize();
            Vector2 n = new Vector2(-dir.y, dir.x) * (thickness * 0.5f);
            Vector2 end = corner + dir * len;
            staticMesh.AddQuad(corner - n, corner + n, end + n, end - n, col);
        }

        private void AddSelectionTo(R5MeshGraphic mesh, GridSystem grid, int x, int y, int w, int h, float thickness, Color line, Color fill)
        {
            Vector2 a, b, c, d;
            if (!CellQuad(grid, x, y, w, h, out a, out b, out c, out d)) return;
            if (fill.a > 0f) mesh.AddQuad(a, b, c, d, fill);
            AddLineTo(mesh, a, b, thickness, line);
            AddLineTo(mesh, b, c, thickness, line);
            AddLineTo(mesh, c, d, thickness, line);
            AddLineTo(mesh, d, a, thickness, line);
        }

        private void AddLineTo(R5MeshGraphic mesh, Vector2 p0, Vector2 p1, float thickness, Color col)
        {
            Vector2 dir = p1 - p0;
            if (dir.sqrMagnitude < 0.0001f) return;
            dir.Normalize();
            Vector2 n = new Vector2(-dir.y, dir.x) * (thickness * 0.5f);
            mesh.AddQuad(p0 - n, p0 + n, p1 + n, p1 - n, col);
        }

        // -------- preview

        public void ShowPlacementPreview(GridSystem grid, BuildingData data, Vector2Int cell, bool valid, bool roadMode, List<Vector2Int> roadCells, List<Vector2Int> roadInvalidCells, bool showEntrance, int footprintW = 0, int footprintH = 0, Color? accent = null, List<int> highlightUids = null)
        {
            staticMesh.Clear();
            if (grid == null || data == null) return;
            float u = ui.Meta.u;
            int w = footprintW > 0 ? footprintW : data.width;
            int h = footprintH > 0 ? footprintH : data.height;
            Color okLine = accent ?? R5Colors.MintLine;
            Color badLine = R5Colors.Coral;
            Color okFill = accent.HasValue ? new Color(accent.Value.r, accent.Value.g, accent.Value.b, 0.22f) : new Color(0.56f, 0.95f, 0.72f, 0.20f);
            Color badFill = new Color(1f, 0.44f, 0.35f, 0.24f);
            Color gridLine = new Color(1f, 1f, 1f, 0.30f);
            Color gridFill = new Color(1f, 1f, 1f, 0.07f);

            if (roadMode)
            {
                AddRoadHints(grid, w, h);
            }
            if (roadMode && roadCells != null && roadCells.Count > 0)
            {
                var seen = new HashSet<Vector2Int>();
                foreach (Vector2Int rc in roadCells)
                {
                    if (!seen.Add(rc)) continue;
                    bool cellOk = roadInvalidCells == null || !roadInvalidCells.Contains(rc);
                    Vector2 a, b, c, d;
                    if (!CellQuad(grid, rc.x, rc.y, w, h, out a, out b, out c, out d)) continue;
                    staticMesh.AddQuad(a, b, c, d, cellOk ? okFill : badFill);
                    AddOutline(a, b, c, d, 3.5f * u, cellOk ? okLine : badLine);
                }
                return;
            }

            // grid around footprint (+-4 cells), only buildable / inside bounds
            int gx0 = Mathf.Max(0, cell.x - 4), gy0 = Mathf.Max(0, cell.y - 4);
            int gx1 = Mathf.Min(grid.width - 1, cell.x + w + 3), gy1 = Mathf.Min(grid.height - 1, cell.y + h + 3);
            for (int y = gy0; y <= gy1; y++)
            {
                for (int x = gx0; x <= gx1; x++)
                {
                    GridObject go = grid.GetGridObject(x, y);
                    if (go == null || !go.isBuildable) continue;
                    Vector2 a, b, c, d;
                    if (!CellQuad(grid, x, y, 1, 1, out a, out b, out c, out d)) continue;
                    staticMesh.AddQuad(a, b, c, d, gridFill);
                    AddOutline(a, b, c, d, 1.2f * u, gridLine);
                }
            }

            Vector2 pa, pb, pc, pd;
            if (!CellQuad(grid, cell.x, cell.y, w, h, out pa, out pb, out pc, out pd)) return;
            staticMesh.AddQuad(pa, pb, pc, pd, valid ? okFill : badFill);

            // conflict cells inside footprint
            if (!valid)
            {
                for (int y = 0; y < h; y++)
                {
                    for (int x = 0; x < w; x++)
                    {
                        int cx = cell.x + x, cy = cell.y + y;
                        bool bad = cx < 0 || cy < 0 || cx >= grid.width || cy >= grid.height;
                        if (!bad)
                        {
                            GridObject go = grid.GetGridObject(cx, cy);
                            bad = go == null || !go.CanBuild();
                        }
                        if (!bad) continue;
                        Vector2 a, b, c, d;
                        if (!CellQuad(grid, cx, cy, 1, 1, out a, out b, out c, out d)) continue;
                        staticMesh.AddQuad(a, b, c, d, new Color(1f, 0.42f, 0.34f, 0.42f));
                    }
                }
            }

            AddOutline(pa, pb, pc, pd, (accent.HasValue ? 5f : 4f) * u, valid ? okLine : badLine);
            if (valid && accent.HasValue && highlightUids != null && highlightUids.Count > 0)
            {
                ER3Engine e = R5Data.Engine;
                if (e != null)
                    foreach (int hu in highlightUids)
                    {
                        ER3Building hb;
                        if (!e.by_uid.TryGetValue(hu, out hb)) continue;
                        AddSelectionTo(staticMesh, grid, hb.x, hb.y, hb.w, hb.h, 3f * u, okLine, new Color(okLine.r, okLine.g, okLine.b, 0.14f));
                    }
            }
            float brLen = 26f * u;
            float brW = 5.5f * u;
            AddCornerPair(pa, pb, pd, brLen, brW, Color.white);
            AddCornerPair(pb, pa, pc, brLen, brW, Color.white);
            AddCornerPair(pc, pb, pd, brLen, brW, Color.white);
            AddCornerPair(pd, pa, pc, brLen, brW, Color.white);

            if (showEntrance)
            {
                // front edge is the south edge (pa -> pb), arrow points into it
                Vector2 mid = (pa + pb) * 0.5f;
                Vector2 edge = pb - pa;
                if (edge.sqrMagnitude > 0.001f)
                {
                    edge.Normalize();
                    Vector2 outDir = (pa + pd) * 0.5f - mid;
                    if (outDir.sqrMagnitude < 0.001f) outDir = new Vector2(0, -1);
                    outDir.Normalize();
                    Vector2 tip = mid + outDir * (4f * u);
                    Vector2 baseCenter = mid + outDir * (42f * u);
                    Vector2 side = edge * (19f * u);
                    staticMesh.AddTri(tip, baseCenter + side, baseCenter - side, R5Colors.GlyphBlue);
                    staticMesh.AddTri(tip, baseCenter - side, baseCenter + side, R5Colors.GlyphBlue);
                }
            }
        }

        public void ShowRoadHints(GridSystem grid, int w, int h)
        {
            staticMesh.Clear();
            AddRoadHints(grid, w, h);
        }

        private void AddRoadHints(GridSystem grid, int w, int h)
        {
            if (grid == null) return;
            float u = ui.Meta.u;
            ER3Engine e = R5Data.Engine;
            if (e != null) e.EnsureComputed();
            Color hintFill = new Color(0.25f, 0.85f, 0.85f, 0.13f);
            Color hintLine = new Color(0.25f, 0.85f, 0.85f, 0.35f);
            w = Mathf.Max(1, w); h = Mathf.Max(1, h);
            int x0 = FountainZone.CenterX - FountainZone.Radius - 2, x1 = FountainZone.CenterX + FountainZone.Radius + 1;
            int y0 = FountainZone.CenterY - FountainZone.Radius - 2, y1 = FountainZone.CenterY + FountainZone.Radius + 1;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    bool inside = true, touches = false;
                    for (int dx = 0; dx < w && inside; dx++)
                        for (int dy = 0; dy < h; dy++)
                        {
                            int cx = x + dx, cy = y + dy;
                            if (FountainZone.IsPlazaCell(cx, cy)) { inside = false; break; }
                            if (FountainZone.IsAdjacentToPlaza(cx, cy)) touches = true;
                        }
                    if (!inside || !touches) continue;
                    bool ok = e != null ? e.CanPlace("road", x, y) : grid.CanBuildArea(x, y, w, h);
                    if (!ok) continue;
                    Vector2 a, b, c, d;
                    if (!CellQuad(grid, x, y, w, h, out a, out b, out c, out d)) continue;
                    staticMesh.AddQuad(a, b, c, d, hintFill);
                    AddOutline(a, b, c, d, 2f * u, hintLine);
                }
            if (e != null && e.buildings != null)
            {
                foreach (ER3Building rb in e.buildings)
                {
                    if (!rb.is_road || rb.road_cells == null) continue;
                    Color fill = rb.accessible ? new Color(0.30f, 0.85f, 0.65f, 0.07f) : new Color(1f, 0.44f, 0.35f, 0.22f);
                    Color line = rb.accessible ? new Color(0.30f, 0.85f, 0.65f, 0.25f) : new Color(1f, 0.44f, 0.35f, 0.65f);
                    foreach (int i in rb.road_cells)
                    {
                        int rx = i % e.w, ry = i / e.w;
                        Vector2 a, b, c, d;
                        if (!CellQuad(grid, rx, ry, 1, 1, out a, out b, out c, out d)) continue;
                        staticMesh.AddQuad(a, b, c, d, fill);
                        if (!rb.accessible) AddOutline(a, b, c, d, 2.5f * u, line);
                    }
                }
            }
        }

        public void ShowRoadPreview(GridSystem grid, Vector2Int cell, int w, int h, bool ok, bool invalid)
        {
            Vector2 a, b, c, d;
            if (!CellQuad(grid, cell.x, cell.y, w, h, out a, out b, out c, out d)) return;
            Color fill = invalid ? new Color(1f, 0.44f, 0.35f, 0.42f) : (ok ? new Color(0.56f, 0.95f, 0.72f, 0.30f) : new Color(0.56f, 0.95f, 0.72f, 0.18f));
            staticMesh.AddQuad(a, b, c, d, fill);
            AddOutline(a, b, c, d, 3.5f * ui.Meta.u, invalid ? R5Colors.Coral : R5Colors.MintLine);
        }

        // -------- selection

        public void ShowSelection(GridSystem grid, int uid, List<int> related)
        {
            pulseMesh.Clear();
            if (comboMesh != null) comboMesh.Clear();
            comboUntil = 0f;
            if (comboGroup != null) comboGroup.alpha = 0f;
            ER3Engine e = R5Data.Engine;
            if (grid == null || e == null) return;
            float u = ui.Meta.u;
            ER3Building self;
            if (e.by_uid.TryGetValue(uid, out self))
            {
                Color line = R5Colors.Teal;
                Color fill = new Color(0.06f, 0.75f, 0.78f, 0.14f);
                AddSelectionTo(pulseMesh, grid, self.x, self.y, self.w, self.h, 4f * u, line, fill);
                Vector2 a, b, c, d;
                if (CellQuad(grid, self.x, self.y, self.w, self.h, out a, out b, out c, out d))
                {
                    AddCornerPairTo(pulseMesh, a, b, d, 22f * u, 4.5f * u, Color.white);
                    AddCornerPairTo(pulseMesh, b, a, c, 22f * u, 4.5f * u, Color.white);
                    AddCornerPairTo(pulseMesh, c, b, d, 22f * u, 4.5f * u, Color.white);
                    AddCornerPairTo(pulseMesh, d, a, c, 22f * u, 4.5f * u, Color.white);
                }
            }
            if (related != null)
            {
                foreach (int rid in related)
                {
                    ER3Building rb;
                    if (!e.by_uid.TryGetValue(rid, out rb)) continue;
                    AddSelectionTo(pulseMesh, grid, rb.x, rb.y, rb.w, rb.h, 2.5f * u, R5Colors.Teal, new Color(0.06f, 0.75f, 0.78f, 0.07f));
                }
            }
        }

        private void AddCornerPairTo(R5MeshGraphic mesh, Vector2 corner, Vector2 toward1, Vector2 toward2, float len, float thickness, Color col)
        {
            AddCornerRayTo(mesh, corner, toward1, len, thickness, col);
            AddCornerRayTo(mesh, corner, toward2, len, thickness, col);
        }

        private void AddCornerRayTo(R5MeshGraphic mesh, Vector2 corner, Vector2 toward, float len, float thickness, Color col)
        {
            Vector2 dir = toward - corner;
            if (dir.sqrMagnitude < 0.001f) return;
            dir.Normalize();
            Vector2 n = new Vector2(-dir.y, dir.x) * (thickness * 0.5f);
            Vector2 end = corner + dir * len;
            mesh.AddQuad(corner - n, corner + n, end + n, end - n, col);
        }

        public void ShowDemolishTarget(GridSystem grid, int uid)
        {
            pulseMesh.Clear();
            ER3Engine e = R5Data.Engine;
            if (grid == null || e == null) return;
            ER3Building b;
            if (!e.by_uid.TryGetValue(uid, out b)) return;
            AddSelectionTo(pulseMesh, grid, b.x, b.y, b.w, b.h, 4f * ui.Meta.u, R5Colors.Coral, new Color(1f, 0.44f, 0.35f, 0.24f));
        }

        public void ShowMoveTarget(GridSystem grid, int x, int y, int w, int h, bool valid, Color? accent = null, List<int> highlightUids = null)
        {
            staticMesh.Clear();
            if (grid == null) return;
            Vector2 a, b, c, d;
            if (!CellQuad(grid, x, y, w, h, out a, out b, out c, out d)) return;
            float u = ui.Meta.u;
            Color line = valid ? (accent ?? R5Colors.MintLine) : R5Colors.Coral;
            Color fill = valid ? (accent.HasValue ? new Color(accent.Value.r, accent.Value.g, accent.Value.b, 0.22f) : new Color(0.56f, 0.95f, 0.72f, 0.20f)) : new Color(1f, 0.44f, 0.35f, 0.24f);
            staticMesh.AddQuad(a, b, c, d, fill);
            AddOutline(a, b, c, d, (accent.HasValue ? 5f : 4f) * u, line);
            if (valid && accent.HasValue && highlightUids != null && highlightUids.Count > 0)
            {
                ER3Engine e = R5Data.Engine;
                if (e != null)
                    foreach (int hu in highlightUids)
                    {
                        ER3Building hb;
                        if (!e.by_uid.TryGetValue(hu, out hb)) continue;
                        AddSelectionTo(staticMesh, grid, hb.x, hb.y, hb.w, hb.h, 3f * u, line, new Color(line.r, line.g, line.b, 0.14f));
                    }
            }
            AddCornerPair(a, b, d, 24f * u, 5f * u, Color.white);
            AddCornerPair(b, a, c, 24f * u, 5f * u, Color.white);
            AddCornerPair(c, b, d, 24f * u, 5f * u, Color.white);
            AddCornerPair(d, a, c, 24f * u, 5f * u, Color.white);
        }
    }
}
