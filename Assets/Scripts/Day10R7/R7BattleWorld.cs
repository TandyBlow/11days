using System;
using System.Collections.Generic;
using UnityEngine;
using D10 = Day10;

namespace Day10R7
{
    public struct R7DebugLine
    {
        public Vector2 a, b;
        public Color color;
        public double until;
    }

    // View layer for day-10 battle: Art02.1 sprites + procedural fx driven only by simulation events.
    public class R7BattleWorld : MonoBehaviour
    {
        class ResView
        {
            public int id, charIdx, house;
            public string variant = "";
            public GameObject go;
            public SpriteRenderer sr;
            public bool ghost, active, frontOfHouse;
            public Vector3 fromW, toW;
            public string mode = "walk", dir = "SE";
            public double modeStart, modeEnd;
            public double windupStart, windupEnd;
            public float frameSeed;
            public int doorIdx = -1;
        }

        class FxView
        {
            public int kind;
            public GameObject go;
            public SpriteRenderer sr;
            public string clipA, clipB, clipC;
            public float fps = 12f, scale = 1f, thickness = 0.05f, radius = 0.5f;
            public double t0, t1, t2;
            public bool arrived, active, dead;
            public Vector3 from, to, v0;
            public Color color = Color.white;
            public int dbgKind;
            public int order = int.MinValue;
        }

        class HouseView
        {
            public int index;
            public D10.SnapshotBuilding b;
            public string key = "", dir = "SE";
            public bool hasVisual;
            public Vector2 door;
            public Vector3 anchor, doorWorld;
            public Vector3[] doorWorlds = new Vector3[0];
            public int baseOrder;
            public SpriteRenderer warnSr, openSr;
            public bool r72Handled;
            public bool infected, warnOn, openOn, emptyOn, ghostVisible = true, openPending, deferred;
            public float showWarnAt = -1f, showOpenAt = -1f, showEmptyAt = -1f, forceOpenAt = -1f, warnShownAt = -1f, openShownAt = -1f;
            public int seq;
        }

        class BuildingView
        {
            public int index;
            public D10.SnapshotBuilding b;
            public BuildingInstance inst;
            public string rid = "";
            public string dir = "SE";
            public bool heart;
            public GameObject overlayGo;
            public SpriteRenderer overlaySr;
            public SpriteRenderer[] renderers;
            public Color[] baseColors;
            public bool[] baseEnabled;
            public bool originalsHidden;
            public bool missingArt, fallbackDot;
            public bool damageMissingLogged, ruinMissingLogged;
            public string artState = "intact";
            public float flashUntil = -1f;
            public double collapseStart = -1, collapseEnd = -1;
            public bool collapseDone, destroyed;
            public float collapseTilt;
            public R7CollapseSequenceLibrary.Seq seq;
            public string seqVariant = "";
            public bool seqCollapse, seqWanted;
            public bool inspectLegacy;
            public int seqFrame = -1;
            public SpriteRenderer glowSr;
            public float glowBase = 0.28f, glowFade = 1f;
            public bool residualSpawned;
            public double seqFirstFrameWaitMs = -1, seqStallSince = -1;
            public int seqStallFrames;
            public double seqStallMs;
        }

        public R7Art02Library art;
        public R7BuildingArtLibrary buildingArt;
        public R7Art01World worldArt;
        public R7CollapseSequenceLibrary collapseSeq;
        int WorldLayer;
        public R55FountainVisual fountainVisual;
        public int ActiveResidentViews => activeResCount;
        public int ActiveFxCount => fxActive;
        public int Art01LoadedSprites => buildingArt != null ? buildingArt.LoadedSprites : 0;
        public int Art01LoadedTextures => buildingArt != null ? buildingArt.LoadedTextures : 0;
        public long Art01TextureBytes => buildingArt != null ? buildingArt.LoadedTextureBytes : 0;
        public int Art01MissingCount => buildingArt != null ? buildingArt.MissingCount : 0;
        public int FallbackRuinCount { get; private set; }
        public int MissingDamageCount { get; private set; }
        public int MissingRuinCount { get; private set; }
        public Dictionary<int, Vector2> decoPos = new Dictionary<int, Vector2>();
        public Dictionary<int, Vector2> shopPos = new Dictionary<int, Vector2>();
        public Dictionary<int, string> decoFamily = new Dictionary<int, string>();
        public Dictionary<int, string> shopFamily = new Dictionary<int, string>();
        public List<R7DebugLine> debugLines = new List<R7DebugLine>();

        R7BattleController ctrl;
        D10.Snapshot snap;
        D10.DestroySimulation sim;
        D10.Day10Config cfg;
        Vector3 p0, ex, ey;
        Transform rootRes, rootFx, rootMarks, rootKira, rootBuildings, rootHouses, rootResidual;
        readonly List<GameObject> residualRoots = new List<GameObject>();
        int residualSprites;
        int houseSeqA, houseSeqB, legacyCollapseCount;
        float lastViewDtTime = -1f;
        // R9 battle lighting state (blend from midnight opening look to preset)
        bool battleLightOn;
        int battleLightPreset;
        float battleLightK;
        float[] lightFromGrade, lightToGrade;
        Color lightFromTint, lightToTint, lightFromRim, lightToRim, lightFromSun, lightToSun;
        Color lightFromIsland, lightToIsland, lightFromOcean, lightToOcean, lightFromSky, lightToSky;
        float lightFromRimStr, lightToRimStr, lightFromSunStr, lightToSunStr, lightFromNight, lightToNight, lightFromWin, lightToWin;
        public bool BattleLightOn => battleLightOn;
        public int ResidualCount => residualSprites;
        readonly Dictionary<int, BuildingView> buildingViews = new Dictionary<int, BuildingView>();
        readonly Dictionary<int, HouseView> houseViews = new Dictionary<int, HouseView>();
        readonly Dictionary<int, string> decoNames = new Dictionary<int, string>();
        readonly Dictionary<int, float> decoFxAt = new Dictionary<int, float>();
        readonly List<FxView> decoFxList = new List<FxView>();
        bool droppedOriginalsInBuild;
        readonly Dictionary<int, ResView> resViews = new Dictionary<int, ResView>();
        readonly Stack<ResView> resPool = new Stack<ResView>();
        readonly List<ResView> allRes = new List<ResView>();
        readonly Dictionary<int, GameObject> marks = new Dictionary<int, GameObject>();
        readonly Dictionary<int, SpriteRenderer> markSr = new Dictionary<int, SpriteRenderer>();
        readonly List<FxView> fxList = new List<FxView>();
        readonly Stack<FxView> fxPool = new Stack<FxView>();
        int nextFxId = 1, fxActive, activeResCount;
        int nextMarkId = 1;
        GameObject kiraGo;
        SpriteRenderer kiraSr;
        string kiraState = "praying", kiraClip = "pray";
        double kiraStateT0;
        float kiraCastEnd = -1f;
        // procedural sprites
        Sprite dotSprite, ringSprite, whiteSprite, glintSprite;
        Texture2D dotTex, ringTex, whiteTex, glintTex;
        // fountain state
        float lastFlow = -1f; int lastTier = -1;
        float fountainFlow = 1f, fountainPearl = 1f, fountainFlowTgt = 1f, fountainPearlTgt = 1f;
        Dictionary<string, float> sfxAt = new Dictionary<string, float>();
        int decoAwakenCount, shopAwakenCount;
        float lastEnvUpdate = -1f;
        Color baseCamBg;
        bool baseCamBgSet;
        // R7.1 cold env (opening + battle)
        bool coldMode;
        float coldK;
        Camera camRef;
        Day1ColorGrade gradeRef;
        Color coldSky0, coldSky1 = new Color(0.12f, 0.17f, 0.27f, 1f), coldSky2 = new Color(0.07f, 0.10f, 0.17f, 1f);
        Color coldIsland0, coldIslandTgt, coldOcean0, coldOceanTgt;
        SpriteRenderer coldIslandSr, coldOceanSr;
        Color coldTint0, coldRim0, coldSunColor0;
        float coldRimStr0, coldSunStr0, coldNight0, coldWin0, coldOn0, coldElev0;
        Vector4 coldDir0, coldSunDir0;

        public void Initialize(R7BattleController c, D10.Snapshot s, D10.DestroySimulation m, D10.Day10Config k)
        {
            ctrl = c; snap = s; sim = m; cfg = k;
            WorldLayer = SortingLayer.NameToID("Building");
            art = new R7Art02Library();
            if (!art.Loaded) Debug.LogWarning("[R7] Art02 manifest not loaded: " + art.LoadError);
            buildingArt = new R7BuildingArtLibrary();
            if (!buildingArt.ManifestLoaded) Debug.LogWarning("[R7] Art01 manifest not loaded: " + buildingArt.Note);
            collapseSeq = new R7CollapseSequenceLibrary();
            if (collapseSeq != null) collapseSeq.suppressSyncLoad = !Application.isEditor && !R1212InspectMode.Requested;
            if (!collapseSeq.ManifestLoaded) Debug.LogWarning("[R7] Art03 collapse manifest not loaded: " + collapseSeq.Note);
            worldArt = new R7Art01World();
            if (!worldArt.Loaded) Debug.LogWarning("[R7] Art01 world manifest not loaded: " + worldArt.LoadError);
            InitGrid();
            BuildSprites();
            rootBuildings = new GameObject("R7_Buildings").transform; rootBuildings.SetParent(transform, false);
            rootHouses = new GameObject("R7_Houses").transform; rootHouses.SetParent(transform, false);
            rootRes = new GameObject("R7_Residents").transform; rootRes.SetParent(transform, false);
            rootFx = new GameObject("R7_Fx").transform; rootFx.SetParent(transform, false);
            rootMarks = new GameObject("R7_Marks").transform; rootMarks.SetParent(transform, false);
            rootKira = new GameObject("R7_Kira").transform; rootKira.SetParent(transform, false);
            rootResidual = new GameObject("R7_R9Residual").transform; rootResidual.SetParent(transform, false);
            bool cold = ctrl != null && ctrl.openingRequested;
            var cam = Camera.main;
            camRef = cam;
            if (cam != null)
            {
                baseCamBg = cam.backgroundColor; baseCamBgSet = true;
                gradeRef = cam.GetComponent<Day1ColorGrade>();
                if (cold) CaptureColdEnv();
                else if (gradeRef != null) gradeRef.SetProfile(2);
            }
            if (AudioManager.Instance != null)
            {
                if (cold) AudioManager.R72CutAllNow();
                else AudioManager.Instance.BeginFinale();
            }
            EnsureFountainVisual();
            if (fountainVisual != null) { fountainVisual.SetFlow(1f); fountainVisual.SetPearlLight(1f); }
            BuildBuildingViews();
            if (cold) { coldMode = true; SetCold(0f); }
            if (collapseSeq != null)
            {
                foreach (var kv in buildingViews) if (kv.Value != null && kv.Value.seq != null) collapseSeq.RequestFrame(kv.Value.seq, 0);
            }
            if (buildingArt != null)
            {
                foreach (var kv in buildingViews)
                {
                    BuildingView pv = kv.Value;
                    if (pv != null && pv.seq == null && !pv.heart && !string.IsNullOrEmpty(pv.rid)) buildingArt.Prefetch(pv.rid, "damaged", pv.dir);
                }
            }
            if (!cold && R7Day10Mode.HasArg("-r9light"))
            {
                if (cam != null) ApplyR9BattleLightingNow(R9BattleLighting.ResolvePreset());
            }
            var cov = buildingArt.Coverage(snap);
            Debug.Log("[R7] art01 manifest=" + buildingArt.ManifestLoaded + " assets=" + buildingArt.AssetsPresent + " targets=" + cov["targets"] + " bound=" + cov["bound"] + " unbound=" + cov["unbound"] + " views=" + buildingViews.Count
                + " houses=" + houseViews.Count + " worldArt=" + (worldArt != null && worldArt.Loaded));
        }

        void InitGrid()
        {
            BuildManager bm = BuildManager.Instance;
            GridSystem grid = bm != null ? bm.GetGrid() : null;
            if (grid != null)
            {
                p0 = grid.GetWorldPosition(0, 0);
                ex = grid.GetWorldPosition(1, 0) - p0;
                ey = grid.GetWorldPosition(0, 1) - p0;
            }
            else
            {
                snap.grid.GridToWorld(0, 0, out double ax, out double ay);
                snap.grid.GridToWorld(1, 0, out double bx, out double by);
                snap.grid.GridToWorld(0, 1, out double cx, out double cy);
                p0 = new Vector3((float)ax, (float)ay, 0f);
                ex = new Vector3((float)(bx - ax), (float)(by - ay), 0f);
                ey = new Vector3((float)(cx - ax), (float)(cy - ay), 0f);
            }
        }

        public Vector3 CellToWorld(double gx, double gy)
        {
            Vector3 v = p0 + ex * (float)gx + ey * (float)gy;
            v.z = 0f;
            return v;
        }

        public Vector3 C2W(Vector2 cell) { return CellToWorld(cell.x, cell.y); }

        Vector2 HouseCenterCell(int house)
        {
            if (house < 0 || house >= snap.buildings.Count) return new Vector2(snap.fx + snap.fw * 0.5f, snap.fy + snap.fh * 0.5f);
            D10.SnapshotBuilding b = snap.buildings[house];
            return new Vector2(b.x + b.w * 0.5f, b.y + b.h * 0.5f);
        }

        Vector2 FountainCenterCell() { return new Vector2(snap.fx + snap.fw * 0.5f, snap.fy + snap.fh * 0.5f); }

        public float CellRadiusWorld(double cells)
        {
            Vector3 c = CellToWorld(snap.fx + snap.fw * 0.5, snap.fy + snap.fh * 0.5);
            Vector3 p = CellToWorld(snap.fx + snap.fw * 0.5 + cells, snap.fy + snap.fh * 0.5);
            return (p - c).magnitude;
        }

        void BuildBuildingViews()
        {
            buildingViews.Clear();
            var placed = new List<PlacedObject>();
            BuildManager bm = BuildManager.Instance;
            GridSystem grid = bm != null ? bm.GetGrid() : null;
            if (grid != null)
            {
                foreach (PlacedObject po in grid.GetAllPlacedObjects()) if (po != null && po.GetInstance() != null) placed.Add(po);
            }
            if (sim.L == null) return;
            var used = new HashSet<BuildingInstance>();
            foreach (int bi in sim.L.attackable)
            {
                if (bi < 0 || bi >= snap.buildings.Count) continue;
                D10.SnapshotBuilding b = snap.buildings[bi];
                var v = new BuildingView { index = bi, b = b };
                v.heart = b.kind == D10.BuildingKind.OceanHeart;
                v.rid = buildingArt.ResolveRid(b.styleId, b.uid, b.baseId, b.rot);
                v.dir = R7BuildingArtLibrary.DirectionFor(b);
                v.seq = ResolveSeq(v, b);
                if (!string.IsNullOrEmpty(v.seqVariant)) v.rid = "r53_courtyard_house";
                BuildingInstance best = null;
                Vector3 anchor = CellToWorld(b.x, b.y);
                foreach (PlacedObject po in placed)
                {
                    BuildingInstance inst = po.GetInstance();
                    if (inst == null || used.Contains(inst)) continue;
                    if (b.uid > 0 && inst.Er3Uid == b.uid) { best = inst; break; }
                    if (best == null && po.GetOriginX() == b.x && po.GetOriginY() == b.y) best = inst;
                }
                if (best == null)
                {
                    float bestD = 0.04f;
                    foreach (PlacedObject po in placed)
                    {
                        BuildingInstance inst = po.GetInstance();
                        if (inst == null || used.Contains(inst)) continue;
                        float d = (inst.transform.position - anchor).sqrMagnitude;
                        if (d < bestD) { bestD = d; best = inst; }
                    }
                }
                if (best != null) used.Add(best);
                v.inst = best;
                if (best != null)
                {
                    SpriteRenderer[] all = best.GetComponentsInChildren<SpriteRenderer>(true);
                    v.renderers = all;
                    v.baseColors = new Color[all.Length];
                    v.baseEnabled = new bool[all.Length];
                    for (int i = 0; i < all.Length; i++) { v.baseColors[i] = all[i].color; v.baseEnabled[i] = all[i].enabled; }
                }
                var go = new GameObject("Art01_b" + bi);
                go.transform.SetParent(rootBuildings, false);
                go.transform.position = CellToWorld(b.x, b.y);
                go.transform.localRotation = Quaternion.identity;
                go.transform.localScale = Vector3.one;
                v.overlaySr = go.AddComponent<SpriteRenderer>();
                v.overlaySr.sortingLayerID = WorldLayer;
                v.overlaySr.sortingOrder = OverlayOrder(b);
                v.overlaySr.color = Color.white;
                v.overlayGo = go;
                go.SetActive(false);
                if (string.IsNullOrEmpty(v.rid)) buildingArt.ReportMissing(string.IsNullOrEmpty(b.styleId) ? b.defId : b.styleId, "bind", v.dir);
                buildingViews[bi] = v;
                BuildHouseView(v, anchor);
                if (b.kind == D10.BuildingKind.Residence || b.kind == D10.BuildingKind.Shop) CreateWindowGlow(v);
            }
        }

        // Deterministic per-building courtyard key: A/B hash bit, SE/SW original orientation bit (same view).
        public static string CourtyardSeqKey(long uid, int rot)
        {
            bool variantB = (D10.DestroySimulation.HashU((uint)(uid * 2654435761u + 97), 2) & 1u) == 1u;
            string seqDir = (rot & 1) == 0 ? "SE" : "SW";
            return variantB ? (seqDir == "SW" ? "SW_B" : "SE_B") : seqDir;
        }

        // Courtyard house uses its own 3D sequence by baseId; variant A/B picked deterministically per building.
        R7CollapseSequenceLibrary.Seq ResolveSeq(BuildingView v, D10.SnapshotBuilding b)
        {
            if (collapseSeq == null) return null;
            v.seqVariant = "";
            bool explicitSkin = R6SkinCatalog.SkinIdOf(b.defId) != null || R6SkinCatalog.SkinIdOf(b.styleId) != null;
            if (b.kind == D10.BuildingKind.Residence && b.baseId == "courtyard_house" && !explicitSkin)
            {
                string key = CourtyardSeqKey(b.uid, b.rot);
                var hs = collapseSeq.Find("r53_courtyard_house", key);
                if (hs != null) { v.seqVariant = key.EndsWith("_B") ? "B" : "A"; return hs; }
            }
            return collapseSeq.Find(v.rid, v.dir);
        }

        void CreateWindowGlow(BuildingView v)
        {
            D10.SnapshotBuilding b = v.b;
            if (rootResidual == null) return;
            Vector3 c = CellToWorld(b.x + b.w * 0.5f, b.y + b.h * 0.5f);
            Vector3 wx = CellToWorld(b.x + b.w, b.y) - CellToWorld(b.x, b.y);
            Vector3 hy = CellToWorld(b.x, b.y + b.h) - CellToWorld(b.x, b.y);
            float wlen = wx.magnitude, hlen = hy.magnitude;
            var go = new GameObject("Glow_b" + v.index);
            go.transform.SetParent(rootResidual, false);
            go.transform.position = c + new Vector3(0f, 0.20f * hlen, 0f);
            go.transform.localScale = new Vector3(Mathf.Max(0.12f, wlen * 0.52f), Mathf.Max(0.10f, hlen * 0.44f), 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = dotSprite;
            sr.sortingLayerID = WorldLayer;
            sr.sortingOrder = OverlayOrder(b) + 1;
            float h = (float)((uint)(b.uid * 374761393 + 11) % 100u) / 100f;
            v.glowBase = 0.34f + 0.18f * h;
            sr.color = new Color(1f, 0.80f + 0.08f * h, 0.48f + 0.06f * h, 0f);
            v.glowSr = sr;
        }

        void BuildHouseView(BuildingView v, Vector3 anchor)
        {
            if (!v.heart && v.b.kind != D10.BuildingKind.Residence) return;
            if (worldArt == null || !worldArt.Loaded) return;
            string key = R7Art01World.ResolveHouseKey(v.b);
            if (string.IsNullOrEmpty(key) || !worldArt.HasHouse(key)) return;
            string dir = R7Art01World.DirectionFor(v.b);
            Vector2[] doors;
            if (!worldArt.TryDoors(key, dir, out doors)) return;
            Vector2 door = doors[0];
            int baseOrder = -(int)((anchor.y - 0.1f) * 100f);
            BuildingInstance inst = v.inst;
            if (inst != null)
            {
                SpriteRenderer rootSr = inst.GetComponent<SpriteRenderer>();
                if (rootSr != null && rootSr.sortingOrder != 0) baseOrder = rootSr.sortingOrder;
            }
            var hv = new HouseView { index = v.index, b = v.b, key = key, dir = dir, hasVisual = true, door = door, anchor = anchor, baseOrder = baseOrder };
            // World overlays are pre-mirrored per direction; door x is already in image space.
            hv.doorWorlds = new Vector3[doors.Length];
            for (int di = 0; di < doors.Length; di++)
            {
                hv.doorWorlds[di] = anchor + R7Art01World.DoorLocalOffset(doors[di]);
            }
            hv.doorWorld = hv.doorWorlds[0];
            var go = new GameObject("House_h" + v.index);
            go.transform.SetParent(rootHouses, false);
            go.transform.position = anchor;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            var wgo = new GameObject("Warn");
            wgo.transform.SetParent(go.transform, false);
            wgo.transform.localPosition = Vector3.zero;
            hv.warnSr = wgo.AddComponent<SpriteRenderer>();
            hv.warnSr.sortingLayerID = WorldLayer;
            hv.warnSr.sortingOrder = baseOrder + 1;
            hv.warnSr.enabled = false;
            var ogo = new GameObject("Open");
            ogo.transform.SetParent(go.transform, false);
            ogo.transform.localPosition = Vector3.zero;
            hv.openSr = ogo.AddComponent<SpriteRenderer>();
            hv.openSr.sortingLayerID = WorldLayer;
            hv.openSr.sortingOrder = baseOrder + 2;
            hv.openSr.enabled = false;
            houseViews[v.index] = hv;
        }

        // ============================================================ R7.1 / R7.2 opening helpers

        public class HouseInfo
        {
            public int index;
            public string key = "", dir = "SE";
            public Vector3 anchor, doorWorld;
            public int baseOrder;
        }

        public class ResidentBrief
        {
            public int id, charIdx, house;
            public string variant = "";
            public string dir = "";
            public Vector3 pos;
            public float height = 0.384f;
        }

        public Action<int> OnHouseDestroyedR72;
        bool r72Opening, streetWatch;
        int watchExcludeId = -1, hiddenResId = -1;

        public bool CanPresentHouse(int house)
        {
            HouseView hv;
            return houseViews.TryGetValue(house, out hv) && hv.hasVisual;
        }

        public bool GetHouseDoorWorld(int house, out Vector3 doorWorld, out Vector3 anchorWorld)
        {
            doorWorld = anchorWorld = Vector3.zero;
            HouseView hv;
            if (!houseViews.TryGetValue(house, out hv)) return false;
            doorWorld = hv.doorWorld; anchorWorld = hv.anchor;
            return true;
        }

        public bool GetHouseDoorWorld(int house, int doorIdx, out Vector3 doorWorld, out Vector3 anchorWorld)
        {
            doorWorld = anchorWorld = Vector3.zero;
            HouseView hv;
            if (!houseViews.TryGetValue(house, out hv)) return false;
            anchorWorld = hv.anchor;
            if (hv.doorWorlds != null && hv.doorWorlds.Length > 0)
                doorWorld = hv.doorWorlds[((doorIdx % hv.doorWorlds.Length) + hv.doorWorlds.Length) % hv.doorWorlds.Length];
            else doorWorld = hv.doorWorld;
            return true;
        }

        public int HouseDoorCount(int house)
        {
            HouseView hv;
            if (!houseViews.TryGetValue(house, out hv)) return 0;
            return hv.doorWorlds != null ? hv.doorWorlds.Length : 0;
        }

        public bool TryGetHouseInfo(int house, out HouseInfo info)
        {
            info = null;
            HouseView hv;
            if (!houseViews.TryGetValue(house, out hv) || !hv.hasVisual) return false;
            info = new HouseInfo { index = house, key = hv.key, dir = hv.dir, anchor = hv.anchor, doorWorld = hv.doorWorld, baseOrder = hv.baseOrder };
            return true;
        }

        class FloodLift { public SpriteRenderer sr; public int layer; public int order; }
        readonly List<FloodLift> floodLifts = new List<FloodLift>();

        public int LiftRoadsForFlood(int order, out string report)
        {
            report = "";
            GridSystem grid = BuildManager.Instance != null ? BuildManager.Instance.GetGrid() : null;
            if (grid == null) return 0;
            var byUid = new Dictionary<int, D10.BuildingKind>();
            var byOrigin = new Dictionary<long, D10.BuildingKind>();
            foreach (D10.SnapshotBuilding b in snap.buildings)
            {
                if (b.uid > 0) byUid[b.uid] = b.kind;
                byOrigin[((long)b.x << 32) ^ (uint)b.y] = b.kind;
            }
            int moved = 0;
            var other = new System.Text.StringBuilder();
            foreach (PlacedObject po in grid.GetAllPlacedObjects())
            {
                BuildingInstance inst = po.GetInstance();
                if (inst == null) continue;
                Transform plazaT = inst.transform.Find("R55Plaza");
                if (plazaT != null)
                {
                    foreach (SpriteRenderer psr in plazaT.GetComponentsInChildren<SpriteRenderer>(true))
                    {
                        if (psr == null || psr.sortingLayerName == "Ground") continue;
                        floodLifts.Add(new FloodLift { sr = psr, layer = psr.sortingLayerID, order = psr.sortingOrder });
                        psr.sortingLayerName = "Ground";
                        moved++;
                    }
                }
                D10.BuildingKind kind;
                bool hasKind = inst.Er3Uid > 0 ? byUid.TryGetValue(inst.Er3Uid, out kind) : byOrigin.TryGetValue(((long)po.GetOriginX() << 32) ^ (uint)po.GetOriginY(), out kind);
                if (!hasKind) continue;
                if (kind == D10.BuildingKind.Road)
                {
                    foreach (SpriteRenderer sr in inst.GetComponentsInChildren<SpriteRenderer>(true))
                    {
                        if (sr == null || sr.sortingLayerName == "Ground") continue;
                        floodLifts.Add(new FloodLift { sr = sr, layer = sr.sortingLayerID, order = sr.sortingOrder });
                        sr.sortingLayerName = "Ground";
                        sr.sortingOrder = order;
                        moved++;
                    }
                }
                else
                {
                    SpriteRenderer root = inst.GetComponent<SpriteRenderer>();
                    if (root != null && root.sortingLayerName != "Ground" && root.sortingOrder >= 0 && root.sortingOrder < 600 && other.Length < 420)
                        other.Append(kind).Append(':').Append(root.name).Append('@').Append(root.sortingOrder).Append(' ');
                }
            }
            report = "moved=" + moved + " other=" + other;
            return moved;
        }

        public void RestoreRoadsFromFlood()
        {
            foreach (var f in floodLifts) if (f.sr != null) { f.sr.sortingLayerID = f.layer; f.sr.sortingOrder = f.order; }
            floodLifts.Clear();
        }

        public List<int> GetResidenceIndices()
        {
            var list = new List<int>();
            foreach (var kv in houseViews)
            {
                HouseView hv = kv.Value;
                if (hv == null || !hv.hasVisual) continue;
                if (hv.index < 0 || hv.index >= snap.buildings.Count) continue;
                if (snap.buildings[hv.index].kind != D10.BuildingKind.Residence) continue;
                list.Add(hv.index);
            }
            list.Sort();
            return list;
        }

        public void MarkHouseR72(int house)
        {
            HouseView hv;
            if (!houseViews.TryGetValue(house, out hv)) return;
            hv.r72Handled = true;
            if (hv.warnSr != null) hv.warnSr.enabled = false;
            if (hv.openSr != null) hv.openSr.enabled = false;
        }

        public void SetOpeningActive(bool on) { r72Opening = on; }

        public void SetStreetWatchMode(bool on, int excludeId)
        {
            streetWatch = on;
            watchExcludeId = excludeId;
        }

        bool r72HideResidents;
        public void SetGazeResidentsHidden(bool on) { r72HideResidents = on; }

        // R7.2 gaze staging: place spawned wave-1 residents on real town streets/plaza cells, no damage.
        public int StageOpeningResidents(int seed, out string report)
        {
            report = "";
            if (sim == null || snap == null || sim.L == null) return 0;
            int W = sim.L.W, H = sim.L.H;
            var monsters = new List<D10.Monster>();
            int bakerId = -1;
            foreach (var kv in resViews)
            {
                ResView rv = kv.Value;
                if (rv == null || !rv.active || rv.ghost) continue;
                int idx = rv.id - 1;
                if (idx < 0 || idx >= sim.monsters.Count) continue;
                D10.Monster m = sim.monsters[idx];
                if (!m.spawned || m.resolved || m.state == "stranded") continue;
                if (rv.variant == "面包师" && bakerId < 0) bakerId = m.id;
                monsters.Add(m);
            }
            monsters.Sort((a, b) => a.id.CompareTo(b.id));
            int bakerIdx = -1;
            for (int i = 0; i < monsters.Count; i++) if (monsters[i].id == bakerId) { bakerIdx = i; break; }
            if (monsters.Count == 0) { report = "no monsters"; return 0; }
            bool[] blocked = new bool[W * H];
            bool[] road = new bool[W * H];
            bool[] facade = new bool[W * H];
            int minbx = W, maxbx = 0, minby = H, maxby = 0;
            foreach (D10.SnapshotBuilding b in snap.buildings)
            {
                bool isRoad = b.kind == D10.BuildingKind.Road;
                if (b.kind != D10.BuildingKind.Decoration)
                {
                    minbx = Mathf.Min(minbx, b.x); maxbx = Mathf.Max(maxbx, b.x + b.w);
                    minby = Mathf.Min(minby, b.y); maxby = Mathf.Max(maxby, b.y + b.h);
                }
                for (int y = b.y; y < b.y + b.h; y++)
                    for (int x = b.x; x < b.x + b.w; x++)
                    {
                        if (x < 0 || y < 0 || x >= W || y >= H) continue;
                        int i = y * W + x;
                        if (isRoad) road[i] = true;
                        else
                        {
                            blocked[i] = true;
                            if (b.kind != D10.BuildingKind.Decoration) facade[i] = true;
                        }
                    }
            }
            bool[] land = new bool[W * H];
            string landNote = "none";
            EconomyR3.ER3Map rmap = EconomyR3Mode.RealMap;
            if (rmap != null && rmap.w == W && rmap.h == H && rmap.cells != null && rmap.cells.Length == W * H)
            {
                for (int i = 0; i < W * H; i++) { byte c = rmap.cells[i]; land[i] = c == EconomyR3.ER3Map.LAND || c == EconomyR3.ER3Map.ROCK; }
                landNote = "er3map";
            }
            else { for (int i = 0; i < W * H; i++) land[i] = true; landNote = "all"; }
            float fcx = snap.fx + snap.fw * 0.5f, fcy = snap.fy + snap.fh * 0.5f;
            Vector3 fcw = CellToWorld(fcx, fcy);
            float prx = snap.fw * 0.5f + 6f, pry = snap.fh * 0.5f + 5f;
            var primary = new List<int>();
            var secondary = new List<int>();
            int pad = 3;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x;
                    if (!land[i] || blocked[i]) continue;
                    if (sim.L.walkable != null && !sim.L.walkable[i]) continue;
                    Vector3 pw = CellToWorld(x + 0.5f, y + 0.5f);
                    float fdx = pw.x - fcw.x, fdy = pw.y - fcw.y;
                    if (fdx * fdx + fdy * fdy < 1.22f * 1.22f) continue;
                    float dx = (x + 0.5f - fcx) / prx, dy = (y + 0.5f - fcy) / pry;
                    bool plaza = dx * dx + dy * dy <= 1f;
                    bool inTown = x >= minbx - pad && x <= maxbx + pad && y >= minby - pad && y <= maxby + pad;
                    if ((road[i] || plaza) && inTown) primary.Add(i);
                    else if (inTown) secondary.Add(i);
                }
            var pool = new List<int>(primary);
            if (pool.Count < monsters.Count * 2) pool.AddRange(secondary);
            uint st = (uint)(seed * 2654435761u + 0x9e3779b9u);
            for (int i = pool.Count - 1; i > 0; i--)
            {
                st ^= st << 13; st ^= st >> 17; st ^= st << 5;
                int j = (int)(st % (uint)(i + 1));
                int t = pool[i]; pool[i] = pool[j]; pool[j] = t;
            }
            var chosen = new List<int>();
            float usedR = 0f;
            float[] radii = { 0.62f, 0.55f, 0.48f, 0.42f, 0.36f, 0.30f, 0.24f, 0.18f, 0.10f };
            foreach (float r in radii)
            {
                chosen.Clear();
                float r2 = r * r;
                for (int pi = 0; pi < pool.Count && chosen.Count < monsters.Count; pi++)
                {
                    int i = pool[pi];
                    Vector3 p = CellToWorld((i % W) + 0.5f, (i / W) + 0.5f);
                    bool ok = true;
                    for (int k = 0; k < chosen.Count; k++)
                    {
                        int c = chosen[k];
                        Vector3 q = CellToWorld((c % W) + 0.5f, (c / W) + 0.5f);
                        if ((q - p).sqrMagnitude < r2) { ok = false; break; }
                    }
                    if (ok) chosen.Add(i);
                }
                if (chosen.Count >= monsters.Count) { usedR = r; break; }
            }
            if (chosen.Count < monsters.Count)
            {
                foreach (int i in pool)
                {
                    if (chosen.Count >= monsters.Count) break;
                    if (!chosen.Contains(i)) chosen.Add(i);
                }
            }
            int bakerMove = -1;
            if (bakerIdx >= 0 && bakerIdx < chosen.Count)
            {
                int oldCell = chosen[bakerIdx];
                int best = -1; float bestScore = 1e9f;
                foreach (int i in pool)
                {
                    if (blocked[i] || chosen.Contains(i)) continue;
                    int cx = i % W, cy = i / W;
                    Vector3 p = CellToWorld(cx + 0.5f, cy + 0.5f);
                    bool hasFacade = false; float score = 1e9f;
                    for (int gy = cy - 6; gy <= cy + 6; gy++)
                        for (int gx = cx - 6; gx <= cx + 6; gx++)
                        {
                            if (gx < 0 || gy < 0 || gx >= W || gy >= H) continue;
                            if (!facade[gy * W + gx]) continue;
                            Vector3 fp = CellToWorld(gx + 0.5f, gy + 0.5f);
                            float wx = fp.x - p.x, wy = fp.y - p.y;
                            if (Mathf.Abs(wx) > 0.58f || wy < 0.10f || wy > 0.80f) continue;
                            float sc2 = Mathf.Abs(wx) + Mathf.Abs(wy - 0.30f);
                            if (sc2 < score) { score = sc2; hasFacade = true; }
                        }
                    if (!hasFacade) continue;
                    bool clear = true;
                    for (int k = 0; k < chosen.Count; k++)
                    {
                        if (k == bakerIdx) continue;
                        int c = chosen[k];
                        int ddx = (c % W) - cx, ddy = (c / W) - cy;
                        if (ddx * ddx + ddy * ddy < 4) { clear = false; break; }
                    }
                    if (!clear) continue;
                    float bias = score - (road[i] ? 10f : 0f);
                    if (bias < bestScore) { bestScore = bias; best = i; }
                }
                if (best >= 0) { chosen[bakerIdx] = best; bakerMove = best; }
                report = "bakerCell=" + oldCell + "->" + (best >= 0 ? best : oldCell);
            }
            else report = "";
            int staged = Mathf.Min(monsters.Count, chosen.Count);
            for (int k = 0; k < staged; k++)
            {
                int flat = chosen[k];
                sim.R72StageAtCell(monsters[k], flat, sim.now);
            }
            var sb = new System.Text.StringBuilder();
            sb.Append(report).Append(" staged=").Append(staged).Append(" primary=").Append(primary.Count).Append(" pool=").Append(pool.Count)
              .Append(" r=").Append(usedR.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)).Append(" land=").Append(landNote);
            for (int k = 0; k < staged; k++)
            {
                int flat = chosen[k];
                Vector3 w = CellToWorld((flat % W) + 0.5f, (flat / W) + 0.5f);
                sb.Append(" [").Append(monsters[k].id).Append(':').Append((flat % W)).Append(',').Append(flat / W)
                  .Append('@').Append(w.x.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)).Append(',').Append(w.y.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)).Append(']');
            }
            report = sb.ToString();
            return staged;
        }

        public void SetResidentHidden(int id, bool hidden)
        {
            hiddenResId = hidden ? id : -1;
            if (hidden)
            {
                ResView rv;
                if (resViews.TryGetValue(id, out rv) && rv.go != null) rv.go.SetActive(false);
            }
        }

        public void RefreshResidentsForOpening()
        {
            if (sim == null) return;
            TickResidents(sim.now, sim.now, false);
        }

        public List<ResidentBrief> GetSpawnedResidents()
        {
            var list = new List<ResidentBrief>();
            if (sim == null) return list;
            foreach (var kv in resViews)
            {
                ResView rv = kv.Value;
                if (rv == null || !rv.active || rv.ghost) continue;
                int idx = rv.id - 1;
                if (idx < 0 || idx >= sim.monsters.Count) continue;
                D10.Monster m = sim.monsters[idx];
                if (!m.spawned || m.resolved || m.state == "stranded") continue;
                double px, py;
                sim.PosOf(m, sim.now, out px, out py);
                Vector3 p = CellToWorld(px, py);
                float h = 0.384f;
                if (rv.sr != null && rv.sr.sprite != null && rv.sr.bounds.size.y > 0.05f) h = rv.sr.bounds.size.y;
                list.Add(new ResidentBrief { id = rv.id, charIdx = rv.charIdx, house = rv.house, variant = rv.variant ?? "", dir = rv.dir ?? "", pos = p, height = h });
            }
            list.Sort((a, b) => a.id.CompareTo(b.id));
            return list;
        }

        public string SortingSummary()
        {
            var sb = new System.Text.StringBuilder();
            var kinds = new Dictionary<string, Vector4>();
            foreach (var kv in buildingViews)
            {
                BuildingView v = kv.Value;
                if (v == null || v.inst == null || v.b == null) continue;
                SpriteRenderer sr = v.inst.GetComponent<SpriteRenderer>();
                if (sr == null) continue;
                string k = v.b.kind.ToString();
                Vector4 cur;
                kinds.TryGetValue(k, out cur);
                if (cur.z <= 0f) cur = new Vector4(sr.sortingOrder, sr.sortingOrder, 1f, 0f);
                else { cur.x = Mathf.Min(cur.x, sr.sortingOrder); cur.y = Mathf.Max(cur.y, sr.sortingOrder); cur.z += 1f; }
                kinds[k] = cur;
            }
            foreach (var kv in kinds)
                sb.Append(kv.Key).Append("[").Append((int)kv.Value.x).Append("..").Append((int)kv.Value.y).Append(" n=").Append((int)kv.Value.z).Append("] ");
            SpriteRenderer anySr = null;
            foreach (var kv in buildingViews) { var v = kv.Value; if (v != null && v.inst != null) { anySr = v.inst.GetComponent<SpriteRenderer>(); if (anySr != null) break; } }
            if (anySr != null) sb.Append("layer=").Append(SortingLayer.IDToName(anySr.sortingLayerID));
            return sb.ToString();
        }

        public Vector2 WorldToCell(Vector3 w)
        {
            Vector3 d = w - p0;
            float det = ex.x * ey.y - ex.y * ey.x;
            if (Mathf.Abs(det) < 1e-6f) return Vector2.zero;
            float u = (d.x * ey.y - d.y * ey.x) / det;
            float v = (ex.x * d.y - ex.y * d.x) / det;
            return new Vector2(u, v);
        }

        public void DeferHouseOpen(int house)
        {
            HouseView hv;
            if (houseViews.TryGetValue(house, out hv)) hv.deferred = true;
        }

        public void RequestHouseWarn(int house, float delay)
        {
            HouseView hv;
            if (!houseViews.TryGetValue(house, out hv)) return;
            float at = Time.unscaledTime + Mathf.Max(0f, delay);
            if (!hv.warnOn && (hv.showWarnAt < 0f || at < hv.showWarnAt)) hv.showWarnAt = at;
        }

        public void RequestHouseOpen(int house)
        {
            HouseView hv;
            if (houseViews.TryGetValue(house, out hv)) hv.forceOpenAt = Time.unscaledTime;
        }

        public void FlushHouseSchedules()
        {
            float now = Time.unscaledTime;
            foreach (var kv in houseViews)
            {
                HouseView hv = kv.Value;
                if (hv.showWarnAt > 0f) hv.showWarnAt = now;
                if (hv.showEmptyAt > 0f) hv.showEmptyAt = now;
                hv.deferred = false;
                if ((hv.warnOn || hv.infected) && !hv.openOn && !hv.emptyOn) hv.openPending = true;
                hv.ghostVisible = true;
            }
        }

        void SetHouseLayer(SpriteRenderer sr, HouseView hv, string state)
        {
            Sprite sp = worldArt != null ? worldArt.HouseSprite(hv.key, state, hv.dir) : null;
            if (sp == null) { sr.enabled = false; return; }
            sr.sprite = sp;
            sr.enabled = true;
        }

        void ApplyHouseWarn(HouseView hv)
        {
            hv.warnOn = true; hv.warnShownAt = Time.unscaledTime; hv.showWarnAt = -1f;
            SetHouseLayer(hv.warnSr, hv, "warn");
            if (hv.openPending && !hv.deferred && Time.unscaledTime - hv.warnShownAt >= 0.9f) ApplyHouseOpen(hv);
        }

        void ApplyHouseOpen(HouseView hv)
        {
            hv.openPending = false; hv.deferred = false; hv.forceOpenAt = -1f;
            hv.openOn = true; hv.openShownAt = Time.unscaledTime; hv.emptyOn = false;
            if (hv.warnSr != null) hv.warnSr.enabled = false;
            hv.warnOn = false;
            SetHouseLayer(hv.openSr, hv, "open");
            hv.ghostVisible = true;
        }

        void ApplyHouseEmpty(HouseView hv)
        {
            hv.emptyOn = true; hv.openOn = false; hv.openPending = false; hv.deferred = false; hv.showEmptyAt = -1f;
            if (hv.openSr != null) hv.openSr.enabled = false;
            SetHouseLayer(hv.warnSr, hv, "empty");
            hv.warnOn = true; hv.ghostVisible = true;
        }

        void TickHouseViews()
        {
            if (houseViews.Count == 0) return;
            float now = Time.unscaledTime;
            foreach (var kv in houseViews)
            {
                HouseView hv = kv.Value;
                if (!hv.hasVisual) continue;
                if (hv.r72Handled)
                {
                    if (hv.warnSr != null) hv.warnSr.enabled = false;
                    if (hv.openSr != null) hv.openSr.enabled = false;
                    continue;
                }
                if (hv.showWarnAt >= 0f && now >= hv.showWarnAt) ApplyHouseWarn(hv);
                if (hv.forceOpenAt >= 0f && now >= hv.forceOpenAt)
                {
                    hv.forceOpenAt = -1f;
                    if (!hv.warnOn) ApplyHouseWarn(hv);
                    ApplyHouseOpen(hv);
                }
                if (hv.openPending && hv.warnOn && !hv.deferred && now - hv.warnShownAt >= 0.9f) ApplyHouseOpen(hv);
                if (hv.showEmptyAt >= 0f && now >= hv.showEmptyAt) ApplyHouseEmpty(hv);
                if (hv.warnSr != null && hv.warnSr.enabled && hv.warnShownAt >= 0f)
                {
                    float age = now - hv.warnShownAt;
                    float a = hv.emptyOn ? 1f : Mathf.Clamp01(age / 0.35f);
                    float pulse = hv.emptyOn ? 1f : 1f + 0.07f * Mathf.Sin(age * 5.2f) * Mathf.Clamp01((age - 0.35f) / 0.5f);
                    hv.warnSr.color = new Color(pulse, pulse, pulse, a);
                }
                if (hv.openSr != null && hv.openSr.enabled && hv.openShownAt >= 0f)
                {
                    float a = Mathf.Clamp01((now - hv.openShownAt) / 0.3f);
                    hv.openSr.color = new Color(1f, 1f, 1f, a);
                }
            }
        }

        // ---- deco awaken glow on real defense events
        void TriggerDecoAwaken(int idx, bool shop = false)
        {
            if (idx < 0) return;
            float now = Time.unscaledTime;
            float last;
            int fkey = shop ? idx + 100000 : idx;
            if (decoFxAt.TryGetValue(fkey, out last) && now - last < 0.45f) return;
            decoFxAt[fkey] = now;
            Vector2 cell;
            Vector3 anchor;
            if (shop && shopPos.TryGetValue(idx, out cell)) anchor = C2W(cell);
            else if (!shop && decoPos.TryGetValue(idx, out cell)) anchor = C2W(cell);
            else if (idx < snap.buildings.Count) anchor = CellToWorld(snap.buildings[idx].x, snap.buildings[idx].y);
            else return;
            string name = null;
            if (!shop) decoNames.TryGetValue(idx, out name);
            double vt = sim != null ? sim.now : 0;
            if (worldArt != null && !string.IsNullOrEmpty(name) && worldArt.HasDeco(name) && worldArt.DecoSprite(name, "awaken") != null)
            {
                var fx = SpawnFx(11, anchor, anchor, vt, vt + 1.1);
                fx.clipA = name;
                fx.dbgKind = -(int)((anchor.y - 0.1f) * 100f) + 3;
            }
            else
            {
                Vector3 w = decoPos.ContainsKey(idx) ? C2W(decoPos[idx]) : anchor + new Vector3(0f, 0.25f, 0f);
                var ring = SpawnFx(6, w, w, vt, vt + 0.55);
                ring.color = new Color(0.55f, 0.92f, 1f, 0.75f); ring.radius = 0.42f;
                var flash = SpawnFx(6, w + new Vector3(0f, 0.12f, 0f), w + new Vector3(0f, 0.12f, 0f), vt, vt + 0.4);
                flash.color = new Color(0.82f, 0.97f, 1f, 0.8f); flash.radius = 0.2f;
            }
        }

        // ---- cold env (R7.1 opening -> battle)
        void CaptureColdEnv()
        {
            coldSky0 = camRef != null ? camRef.backgroundColor : new Color(0.5f, 0.6f, 0.7f, 1f);
            coldIslandSr = DayLighting.IslandSr;
            if (coldIslandSr == null) { GameObject g = GameObject.Find("island_draw_1"); if (g != null) coldIslandSr = g.GetComponent<SpriteRenderer>(); }
            coldOceanSr = DayLighting.OceanSr;
            if (coldOceanSr == null) { GameObject g = GameObject.Find("OceanBackdrop"); if (g != null) coldOceanSr = g.GetComponent<SpriteRenderer>(); }
            coldIsland0 = coldIslandSr != null ? coldIslandSr.color : Color.white;
            coldOcean0 = coldOceanSr != null ? coldOceanSr.color : Color.white;
            Color ib = DayLighting.IslandBaseColor;
            Color ob = DayLighting.OceanBaseColor;
            coldIslandTgt = new Color(ib.r * 0.54f, ib.g * 0.66f, ib.b * 0.90f, 1f);
            coldOceanTgt = new Color(ob.r * 0.46f, ob.g * 0.58f, ob.b * 0.82f, 1f);
            coldOn0 = Shader.GetGlobalFloat("_DayLightingOn");
            coldTint0 = Shader.GetGlobalColor("_DayLightTint");
            coldRim0 = Shader.GetGlobalColor("_DayRimColor");
            coldRimStr0 = Shader.GetGlobalFloat("_DayRimStrength");
            coldDir0 = Shader.GetGlobalVector("_DayLightDir");
            coldSunDir0 = Shader.GetGlobalVector("_R41SunDir");
            coldSunColor0 = Shader.GetGlobalColor("_R41SunColor");
            coldSunStr0 = Shader.GetGlobalFloat("_R41SunStrength");
            coldElev0 = Shader.GetGlobalFloat("_R41SunElev");
            coldNight0 = Shader.GetGlobalFloat("_R41Night");
            coldWin0 = WindowGlow.GlobalStrength;
        }

        public void SetCold(float k)
        {
            if (!coldMode) return;
            coldK = Mathf.Clamp01(k);
            if (gradeRef != null) gradeRef.SetCold(coldK);
            Shader.SetGlobalFloat("_DayLightingOn", 1f);
            Shader.SetGlobalColor("_DayLightTint", Color.Lerp(coldTint0, new Color(0.52f, 0.64f, 0.94f, 1f), coldK));
            Shader.SetGlobalColor("_DayRimColor", Color.Lerp(coldRim0, new Color(0.52f, 0.72f, 1.00f, 1f), coldK));
            Shader.SetGlobalFloat("_DayRimStrength", Mathf.Lerp(coldRimStr0, 0.18f, coldK));
            Shader.SetGlobalVector("_DayLightDir", coldDir0);
            Shader.SetGlobalFloat("_R41SunStrength", Mathf.Lerp(coldSunStr0, 0.18f, coldK));
            Shader.SetGlobalColor("_R41SunColor", Color.Lerp(coldSunColor0, new Color(0.56f, 0.70f, 0.96f, 1f), coldK));
            Shader.SetGlobalFloat("_R41Night", Mathf.Lerp(coldNight0, 0.70f, coldK));
            WindowGlow.GlobalStrength = Mathf.Lerp(coldWin0, 0.45f, coldK);
            if (coldIslandSr != null) coldIslandSr.color = Color.Lerp(coldIsland0, coldIslandTgt, coldK);
            if (coldOceanSr != null) coldOceanSr.color = Color.Lerp(coldOcean0, coldOceanTgt, coldK);
            if (camRef != null) camRef.backgroundColor = Color.Lerp(coldSky0, coldSky1, coldK);
        }

        public bool ColdMode => coldMode;

        // ---- R9 battle lighting (blends from midnight opening look to a preset)
        public void BeginBattleLighting(int presetIdx)
        {
            if (camRef == null) camRef = Camera.main;
            if (camRef != null && gradeRef == null) gradeRef = camRef.GetComponent<Day1ColorGrade>();
            battleLightPreset = Mathf.Clamp(presetIdx, 0, R9BattleLighting.Presets.Length - 1);
            var p = R9BattleLighting.Presets[battleLightPreset];
            lightFromGrade = gradeRef != null ? gradeRef.ReadParams() : new float[12];
            lightToGrade = Day1ColorGrade.ParamsFrom(p);
            lightFromTint = Shader.GetGlobalColor("_DayLightTint"); lightToTint = p.dayTint;
            lightFromRim = Shader.GetGlobalColor("_DayRimColor"); lightToRim = p.rimColor;
            lightFromRimStr = Shader.GetGlobalFloat("_DayRimStrength"); lightToRimStr = p.rimStrength;
            lightFromSun = Shader.GetGlobalColor("_R41SunColor"); lightToSun = p.sunColor;
            lightFromSunStr = Shader.GetGlobalFloat("_R41SunStrength"); lightToSunStr = p.sunStrength;
            lightFromNight = Shader.GetGlobalFloat("_R41Night"); lightToNight = p.night;
            lightFromWin = WindowGlow.GlobalStrength; lightToWin = p.windowGlow;
            SpriteRenderer isr = coldIslandSr != null ? coldIslandSr : DayLighting.IslandSr;
            SpriteRenderer osr = coldOceanSr != null ? coldOceanSr : DayLighting.OceanSr;
            lightFromIsland = isr != null ? isr.color : Color.white;
            Color ib = DayLighting.IslandBaseColor;
            lightToIsland = new Color(ib.r * p.islandMul.r, ib.g * p.islandMul.g, ib.b * p.islandMul.b, 1f);
            lightFromOcean = osr != null ? osr.color : Color.white;
            Color ob = DayLighting.OceanBaseColor;
            lightToOcean = new Color(ob.r * p.oceanMul.r, ob.g * p.oceanMul.g, ob.b * p.oceanMul.b, 1f);
            lightFromSky = camRef != null ? camRef.backgroundColor : new Color(0.12f, 0.17f, 0.27f, 1f);
            lightToSky = p.sky;
            battleLightOn = true;
            ApplyBattleLighting(0f);
        }

        public void ApplyBattleLighting(float k)
        {
            if (!battleLightOn) return;
            battleLightK = Mathf.Clamp01(k);
            if (gradeRef != null) gradeRef.BlendParams(lightFromGrade, lightToGrade, battleLightK);
            Shader.SetGlobalFloat("_DayLightingOn", 1f);
            Shader.SetGlobalColor("_DayLightTint", Color.Lerp(lightFromTint, lightToTint, battleLightK));
            Shader.SetGlobalColor("_DayRimColor", Color.Lerp(lightFromRim, lightToRim, battleLightK));
            Shader.SetGlobalFloat("_DayRimStrength", Mathf.Lerp(lightFromRimStr, lightToRimStr, battleLightK));
            Shader.SetGlobalColor("_R41SunColor", Color.Lerp(lightFromSun, lightToSun, battleLightK));
            Shader.SetGlobalFloat("_R41SunStrength", Mathf.Lerp(lightFromSunStr, lightToSunStr, battleLightK));
            Shader.SetGlobalFloat("_R41Night", Mathf.Lerp(lightFromNight, lightToNight, battleLightK));
            WindowGlow.GlobalStrength = Mathf.Lerp(lightFromWin, lightToWin, battleLightK);
            SpriteRenderer isr = coldIslandSr != null ? coldIslandSr : DayLighting.IslandSr;
            SpriteRenderer osr = coldOceanSr != null ? coldOceanSr : DayLighting.OceanSr;
            if (isr != null) isr.color = Color.Lerp(lightFromIsland, lightToIsland, battleLightK);
            if (osr != null) osr.color = Color.Lerp(lightFromOcean, lightToOcean, battleLightK);
            if (camRef != null) camRef.backgroundColor = Color.Lerp(lightFromSky, lightToSky, battleLightK);
        }

        public void ApplyR9BattleLightingNow(int presetIdx = -1)
        {
            if (presetIdx < 0) presetIdx = R9BattleLighting.ResolvePreset();
            BeginBattleLighting(presetIdx);
            ApplyBattleLighting(1f);
        }

        public Dictionary<string, object> BattleLightingReport()
        {
            var rep = R9BattleLighting.Describe(battleLightOn ? battleLightPreset : R9BattleLighting.ResolvePreset());
            rep["applied"] = battleLightOn;
            rep["blend"] = Math.Round(battleLightK, 3);
            return rep;
        }

        public bool inspectLiftOverlay;

        int OverlayOrder(D10.SnapshotBuilding b)
        {
            Vector3 anchor = CellToWorld(b.x, b.y);
            return (inspectLiftOverlay ? 30000 : 0) - (int)(anchor.y * 100f) + 4;
        }

        public Dictionary<string, object> Art01Report()
        {
            if (buildingArt == null) return null;
            var rep = buildingArt.Coverage(snap);
            rep["loadedSprites"] = buildingArt.LoadedSprites;
            rep["loadedTextures"] = buildingArt.LoadedTextures;
            rep["textureEstMb"] = Math.Round(buildingArt.LoadedTextureBytes / 1048576.0, 2);
            rep["runtimeMissingKeys"] = new List<object>(new List<string>(buildingArt.MissingKeys).ConvertAll(x => (object)x));
            rep["runtimeMissingCount"] = buildingArt.MissingCount;
            rep["fallbackRuinCount"] = FallbackRuinCount;
            rep["missingDamageCount"] = MissingDamageCount;
            rep["missingRuinCount"] = MissingRuinCount;
            rep["buildingViews"] = buildingViews.Count;
            rep["async"] = buildingArt.AsyncStats();
            return rep;
        }

        public string BuildingDebugInfo(int bi)
        {
            BuildingView v;
            if (!buildingViews.TryGetValue(bi, out v)) return "";
            string s = "rid=" + (string.IsNullOrEmpty(v.rid) ? "-" : v.rid) + " " + v.dir + " art=" + v.artState;
            if (v.destroyed) s += v.collapseDone ? " ruin" : " collapsing";
            if (v.seqCollapse && v.seq != null) s += " seq=" + (v.seqFrame + 1) + "/" + v.seq.frames.Length;
            if (v.missingArt) s += " missingArt";
            if (v.fallbackDot) s += " fallback";
            if (v.inst == null) s += " noSceneInst";
            return s;
        }

        void HideOriginals(BuildingView v)
        {
            if (v.originalsHidden) return;
            if (v.renderers != null)
            {
                for (int i = 0; i < v.renderers.Length; i++)
                {
                    if (v.renderers[i] == null) continue;
                    v.renderers[i].enabled = false;
                    v.renderers[i].color = v.baseColors[i];
                }
            }
            v.originalsHidden = true;
        }

        void ShowOriginals(BuildingView v)
        {
            if (!v.originalsHidden) return;
            if (v.renderers != null)
            {
                for (int i = 0; i < v.renderers.Length; i++)
                {
                    if (v.renderers[i] == null) continue;
                    v.renderers[i].enabled = v.baseEnabled[i];
                    v.renderers[i].color = v.baseColors[i];
                }
            }
            v.originalsHidden = false;
        }

        bool SetOverlaySprite(BuildingView v, string state, bool asyncOnly = false)
        {
            if (buildingArt == null || string.IsNullOrEmpty(v.rid)) return false;
            Sprite sp = asyncOnly ? buildingArt.TrySprite(v.rid, state, v.dir) : buildingArt.Sprite(v.rid, state, v.dir);
            if (sp == null)
            {
                if (!asyncOnly || !buildingArt.IsPending(v.rid, state, v.dir)) buildingArt.ReportMissing(v.rid, state, v.dir);
                return false;
            }
            v.overlaySr.sprite = sp;
            v.overlaySr.sortingLayerID = WorldLayer;
            v.overlaySr.sortingOrder = OverlayOrder(v.b);
            v.overlaySr.color = Color.white;
            v.overlayGo.transform.position = CellToWorld(v.b.x, v.b.y);
            v.overlayGo.transform.localRotation = Quaternion.identity;
            v.overlayGo.transform.localScale = Vector3.one;
            v.overlayGo.SetActive(true);
            v.fallbackDot = false;
            return true;
        }

        void SetFallbackRuin(BuildingView v, float alpha)
        {
            if (!v.fallbackDot)
            {
                FallbackRuinCount++;
                Debug.LogWarning("[R7Art01] fallback ruin building=" + v.index + " rid=" + (v.rid ?? "") + " id=" + v.b.id);
            }
            v.overlaySr.sprite = dotSprite;
            v.overlaySr.sortingLayerID = WorldLayer;
            v.overlaySr.sortingOrder = OverlayOrder(v.b) + 1;
            v.overlaySr.color = new Color(0.32f, 0.27f, 0.24f, alpha);
            Vector3 c = CellToWorld(v.b.x + v.b.w * 0.5f, v.b.y + v.b.h * 0.5f);
            v.overlayGo.transform.position = c;
            Vector3 px = CellToWorld(v.b.x + v.b.w, v.b.y + v.b.h * 0.5f) - c;
            Vector3 py = CellToWorld(v.b.x + v.b.w * 0.5f, v.b.y + v.b.h) - c;
            Vector3 ex = CellToWorld(v.b.x + v.b.w, v.b.y) - c;
            float rx = Mathf.Max(px.magnitude, ex.magnitude), ry = Mathf.Max(py.magnitude, ex.magnitude);
            v.overlayGo.transform.localRotation = Quaternion.identity;
            v.overlayGo.transform.localScale = new Vector3(rx * 1.8f, ry * 1.5f, 1f);
            v.overlayGo.SetActive(true);
            v.fallbackDot = true;
        }

        void BuildSprites()
        {
            dotTex = new Texture2D(32, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[32 * 32];
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                {
                    float dx = (x + 0.5f) / 32f * 2f - 1f, dy = (y + 0.5f) / 32f * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    byte a = (byte)(Mathf.Clamp01(1f - d) * 255f);
                    px[y * 32 + x] = new Color32(255, 255, 255, a);
                }
            dotTex.SetPixels32(px); dotTex.Apply(false, false);
            dotSprite = Sprite.Create(dotTex, new Rect(0, 0, 32, 32), new Vector2(0.5f, 0.5f), 32f, 0, SpriteMeshType.FullRect);
            ringTex = new Texture2D(128, 128, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var rp = new Color32[128 * 128];
            for (int y = 0; y < 128; y++)
                for (int x = 0; x < 128; x++)
                {
                    float dx = (x + 0.5f) / 128f * 2f - 1f, dy = (y + 0.5f) / 128f * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float band = Mathf.Clamp01(1f - Mathf.Abs(d - 0.9f) / 0.07f);
                    float inner = Mathf.Clamp01(1f - Mathf.Abs(d - 0.78f) / 0.03f) * 0.35f;
                    byte a = (byte)(Mathf.Clamp01(Mathf.Max(band, inner)) * 255f);
                    rp[y * 128 + x] = new Color32(255, 255, 255, a);
                }
            ringTex.SetPixels32(rp); ringTex.Apply(false, false);
            ringSprite = Sprite.Create(ringTex, new Rect(0, 0, 128, 128), new Vector2(0.5f, 0.5f), 128f, 0, SpriteMeshType.FullRect);
            whiteTex = new Texture2D(4, 4, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var wp = new Color32[16];
            for (int i = 0; i < 16; i++) wp[i] = new Color32(255, 255, 255, 255);
            whiteTex.SetPixels32(wp); whiteTex.Apply(false, false);
            whiteSprite = Sprite.Create(whiteTex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f, 0, SpriteMeshType.FullRect);
            glintTex = new Texture2D(64, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var gp = new Color32[64 * 64];
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                {
                    float dx = (x + 0.5f) / 64f * 2f - 1f, dy = (y + 0.5f) / 64f * 2f - 1f;
                    float ax = Mathf.Abs(dx), ay = Mathf.Abs(dy);
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float core = Mathf.Clamp01(1f - r * 3.4f);
                    float rayH = Mathf.Clamp01(1f - ay * 22f) * Mathf.Clamp01(1f - ax);
                    float rayV = Mathf.Clamp01(1f - ax * 22f) * Mathf.Clamp01(1f - ay);
                    float rd = Mathf.Clamp01(1f - Mathf.Abs(ax - ay) * 20f) * Mathf.Clamp01(1f - (ax + ay) * 1.3f) * 0.6f;
                    float a = Mathf.Clamp01(core + 0.9f * Mathf.Max(rayH, rayV) + rd);
                    gp[y * 64 + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a * Mathf.Clamp01(1.15f - r)) * 255f));
                }
            glintTex.SetPixels32(gp); glintTex.Apply(false, false);
            glintSprite = Sprite.Create(glintTex, new Rect(0, 0, 64, 64), new Vector2(0.5f, 0.5f), 64f, 0, SpriteMeshType.FullRect);
        }

        float nextFountainSearchAt = -1f;
        void EnsureFountainVisual()
        {
            if (fountainVisual != null) return;
            if (Time.unscaledTime < nextFountainSearchAt) return;
            nextFountainSearchAt = Time.unscaledTime + 0.5f;
            R55FountainVisual[] all = FindObjectsOfType<R55FountainVisual>();
            if (all != null && all.Length > 0)
            {
                Vector3 fc = CellToWorld(snap.fx + snap.fw * 0.5, snap.fy + snap.fh * 0.5);
                float best = float.MaxValue;
                foreach (R55FountainVisual v in all)
                {
                    if (v == null) continue;
                    float d = (v.transform.position - fc).sqrMagnitude;
                    if (d < best) { best = d; fountainVisual = v; }
                }
            }
        }

        void Sfx(string name, float minInterval, float vol = 1f, float pitch = 1f)
        {
            if (R7OpeningDirector.WorldSfxSuppressed) return;
            float last;
            float now = Time.unscaledTime;
            if (sfxAt.TryGetValue(name, out last) && now - last < minInterval) return;
            sfxAt[name] = now;
            AudioManager.PlaySfx(name, vol, pitch);
        }

        void AddDebugLine(Vector2 a, Vector2 b, Color c, double until)
        {
            debugLines.Add(new R7DebugLine { a = a, b = b, color = c, until = until });
            if (debugLines.Count > 160) debugLines.RemoveAt(0);
        }

        // ============================================================ events

        public void HandleEvent(Dictionary<string, object> e)
        {
            string type = D10.Json.Str(e, "type", "");
            double t = D10.Json.Num(e, "t", sim.now);
            switch (type)
            {
                case "start": OnStart(e, t); break;
                case "house": OnHouse(e, t); break;
                case "deco_init": OnInit(e, true); break;
                case "shop_init": OnInit(e, false); break;
                case "kira": OnKira(e, t); break;
                case "wave": Sfx("finale_start", 2f, 0.9f); break;
                case "onset": OnOnset(e, t); break;
                case "ash": OnAsh(e, t); break;
                case "spawn": OnSpawn(e, t); break;
                case "move": OnMove(e, t); break;
                case "windup": OnWindup(e, t); break;
                case "building_hit": OnBuildingHit(e, t); break;
                case "building_damage_stage": OnBuildingStage(e, t); break;
                case "building_destroyed": OnBuildingDestroyed(e, t); break;
                case "ocean_heart_destroyed": OnHeartDestroyed(e, t); break;
                case "stranded": OnStranded(e, t); break;
                case "cancel": OnCancel(e, t); break;
                case "impact": OnImpact(e, t); break;
                case "dissipate": OnDissipate(e, t); break;
                case "rescue": OnRescue(e, t); break;
                case "cleanse": OnCleanse(e, t); break;
                case "bolt": OnBolt(e, t); break;
                case "roots": OnRoots(e, t); break;
                case "lotus": OnLotus(e, t); break;
                case "shield": OnShield(e, t); break;
                case "shop": OnShop(e, t); break;
                case "tier": OnTier(e, t); break;
                case "mark": OnMark(e, t); break;
                case "mark_remove": OnMarkRemove(e); break;
                case "fountain_windup": OnFountainWindup(e, t); break;
                case "fountain_hit": OnFountainHit(e, t); break;
                case "fountain_stage": OnFountainStage(e, t); break;
                case "fountain_destroyed": OnFountainDestroyed(e, t); break;
                case "barrier": OnBarrier(e, t); break;
            }
        }

        void OnStart(Dictionary<string, object> e, double t)
        {
            var f = D10.Json.Obj(e.ContainsKey("fountain") ? e["fountain"] : null);
            if (f != null)
            {
                snap.fx = D10.Json.Int(f, "x", snap.fx); snap.fy = D10.Json.Int(f, "y", snap.fy);
                snap.fw = D10.Json.Int(f, "w", snap.fw); snap.fh = D10.Json.Int(f, "h", snap.fh);
            }
            EnsureFountainVisual();
        }

        void OnHouse(Dictionary<string, object> e, double t)
        {
            int house = D10.Json.Int(e, "house", -1);
            string state = D10.Json.Str(e, "state", "");
            if (house < 0 || house >= snap.buildings.Count) return;
            HouseView hv;
            bool hasHv = houseViews.TryGetValue(house, out hv) && hv.hasVisual;
            if (state == "infected")
            {
                if (hasHv)
                {
                    hv.infected = true;
                    if (!hv.r72Handled && !hv.warnOn && hv.showWarnAt < 0f)
                        hv.showWarnAt = Time.unscaledTime + 0.05f + 0.1f * (hv.index % 3);
                }
                Vector2 c = HouseCenterCell(house);
                if (!(ctrl != null && ctrl.openingRequested) && t > 0.01)
                {
                    int fid = nextFxId++;
                    FxView fx = AcquireFx(fid);
                    fx.kind = 3; fx.clipA = R7Art02Library.FxId("ash_drift"); fx.dbgKind = 9;
                    fx.t0 = t; fx.t1 = 99999; fx.scale = 1f;
                    fx.from = C2W(c); fx.to = fx.from;
                    SetFxSprite(fx, fx.clipA, 0, new Color(1f, 1f, 1f, 0.75f));
                }
            }
            else if (state == "empty" && hasHv && !hv.r72Handled)
            {
                hv.showEmptyAt = Time.unscaledTime + 0.08f;
            }
        }

        void OnInit(Dictionary<string, object> e, bool deco)
        {
            int idx = D10.Json.Int(e, deco ? "deco" : "shop", -1);
            string fam = D10.Json.Str(e, "family", "");
            Vector2 c = new Vector2((float)D10.Json.Num(e, "cx", 0), (float)D10.Json.Num(e, "cy", 0));
            if (deco)
            {
                decoPos[idx] = c; decoFamily[idx] = fam;
                string name = D10.Json.Str(e, "id", "");
                if (!string.IsNullOrEmpty(name)) decoNames[idx] = name;
                if (D10.Json.Bool(e, "active", false)) decoAwakenCount++;
            }
            else
            {
                shopPos[idx] = c; shopFamily[idx] = fam;
                if (D10.Json.Bool(e, "active", false)) shopAwakenCount++;
            }
        }

        void OnKira(Dictionary<string, object> e, double t)
        {
            if (!R7Day10Flow.KiraAllowed || r72Opening || streetWatch) return;
            kiraState = D10.Json.Str(e, "state", "praying");
            kiraStateT0 = t;
            if (kiraState == "kindling") { kiraClip = "kindle"; Sfx("kira", 1.5f, 0.35f, 0.8f); }
            else if (kiraState == "praying") kiraClip = "pray";
            else if (kiraState == "casting")
            {
                kiraClip = "cast";
                double t1 = D10.Json.Num(e, "t1", t + 1.2);
                SpawnCastFx(t, t1);
                Sfx("kira", 1f, 0.9f);
            }
            else if (kiraState == "exhausted") kiraClip = "exhausted";
        }

        void SpawnCastFx(double t, double t1)
        {
            Vector3 c = C2W(FountainCenterCell());
            var ring = SpawnFx(6, c, c, t, t1 + 0.4);
            ring.color = new Color(1f, 0.86f, 0.55f, 0.55f);
            ring.radius = CellRadiusWorld(cfg.kiraRadius > 0 ? cfg.kiraRadius : 9.5);
            var fire = SpawnFx(3, c, c, t, t1 + 0.6);
            fire.clipA = R7Art02Library.FxId("firering_loop"); fire.scale = 0.5f; fire.dbgKind = 9;
            SetFxSprite(fire, fire.clipA, 0, new Color(1f, 0.9f, 0.7f, 0.9f));
            if (worldArt != null && worldArt.KiraCast(0) != null)
            {
                var cast = SpawnFx(9, c, c, t, t1 + 0.15);
                cast.radius = ring.radius;
            }
        }

        ResView GetOrCreateRes(int id, int house)
        {
            ResView rv;
            if (resViews.TryGetValue(id, out rv)) return rv;
            if (resPool.Count > 0) rv = resPool.Pop();
            else
            {
                rv = new ResView();
                rv.go = new GameObject("Res"); rv.go.transform.SetParent(rootRes, false);
                rv.sr = rv.go.AddComponent<SpriteRenderer>();
                rv.sr.sortingLayerID = WorldLayer;
                allRes.Add(rv);
            }
            rv.id = id; rv.house = house; rv.active = true; rv.ghost = true; rv.frontOfHouse = true;
            rv.charIdx = 1 + (int)(D10.DestroySimulation.HashU((uint)(id * 2654435761u + 17), 7) % 8u);
            rv.frameSeed = (id * 0.137f) % 1f;
            rv.mode = "onset"; rv.dir = (id & 1) == 0 ? "SE" : "SW";
            rv.modeStart = -1; rv.modeEnd = -1;
            rv.go.SetActive(true);
            resViews[id] = rv;
            activeResCount++;
            return rv;
        }

        int CharFromVariant(string profession, int id)
        {
            switch (profession)
            {
                case "渔夫": return 3;
                case "面包师": return 2;
                case "花匠": return 4;
                case "钟表匠": return 7;
                case "裁缝": return 6;
                case "旅人": return 8;
                default: return 1 + (int)(D10.DestroySimulation.HashU((uint)(id * 7919 + 3), 11) % 8u);
            }
        }

        static string ScreenDir(Vector3 d)
        {
            if (Mathf.Abs(d.x) < 0.05f) return d.y >= 0f ? "NW" : "SE";
            if (d.x > 0f) return d.y >= 0f ? "NE" : "SE";
            return d.y >= 0f ? "NW" : "SW";
        }

        void OnOnset(Dictionary<string, object> e, double t)
        {
            int id = D10.Json.Int(e, "id", -1), house = D10.Json.Int(e, "house", -1);
            if (id < 0) return;
            ResView rv = GetOrCreateRes(id, house);
            rv.ghost = true; rv.mode = "onset"; rv.modeStart = t; rv.modeEnd = D10.Json.Num(e, "t1", t + 0.5);
            rv.frontOfHouse = true;
            HouseView hv;
            bool hasHv = houseViews.TryGetValue(house, out hv) && hv.hasVisual;
            Vector2 cell = HouseCenterCell(house);
            int seq = 0;
            D10.Monster m = (id - 1 >= 0 && id - 1 < sim.monsters.Count) ? sim.monsters[id - 1] : null;
            if (m != null) seq = m.seqInHouse;
            Vector3 doorW = C2W(HouseCenterCell(house));
            rv.doorIdx = 0;
            if (hasHv && hv.doorWorlds != null && hv.doorWorlds.Length > 0)
            {
                int di = ((seq % hv.doorWorlds.Length) + hv.doorWorlds.Length) % hv.doorWorlds.Length;
                rv.doorIdx = di;
                doorW = hv.doorWorlds[di];
            }
            else if (hasHv) doorW = hv.doorWorld;
            if (m != null)
            {
                if (sim.L != null && m.houseSlot >= 0 && m.houseSlot < sim.L.houses.Count)
                {
                    int flat = sim.L.houses[m.houseSlot].entranceFlat;
                    if (flat >= 0) cell = new Vector2((float)sim.L.X(flat) + 0.5f, (float)sim.L.Y(flat) + 0.5f);
                }
            }
            Vector3 toW = C2W(cell);
            // 同户多人共用入口格时做小幅错位，避免完全重叠
            float off = ((seq % 5) - 2) * 0.085f;
            toW += new Vector3(off * 0.9f, off * 0.35f, 0f);
            rv.fromW = doorW; rv.toW = toW;
            rv.dir = ScreenDir(toW - doorW);
            if (hasHv && !hv.r72Handled)
            {
                if (hv.deferred) hv.openPending = true;
                else if (hv.warnOn)
                {
                    if (Time.unscaledTime - hv.warnShownAt >= 0.9f) ApplyHouseOpen(hv);
                    else hv.openPending = true;
                }
                else hv.openPending = true;
            }
            PositionRes(rv, doorW);
            if (rv.go != null) rv.go.SetActive(hv == null || !hv.hasVisual || hv.ghostVisible || hv.r72Handled);
        }

        void SpawnResAshDrift(ResView rv)
        {
            int fid = nextFxId++;
            FxView fx = AcquireFx(fid);
            fx.kind = 3; fx.clipA = R7Art02Library.FxId("ash_drift"); fx.dbgKind = 9;
            fx.t0 = rv.modeStart; fx.t1 = rv.modeEnd + 0.2; fx.scale = 0.85f;
            fx.from = rv.toW + new Vector3(0f, 0.1f, 0f); fx.to = fx.from;
            SetFxSprite(fx, fx.clipA, 0, new Color(1f, 1f, 1f, 0.85f));
        }

        void OnAsh(Dictionary<string, object> e, double t)
        {
            int id = D10.Json.Int(e, "id", -1), house = D10.Json.Int(e, "house", -1);
            if (id < 0) return;
            ResView rv = GetOrCreateRes(id, house);
            bool wasAsh = rv.ghost && rv.mode == "ash";
            rv.ghost = true; rv.mode = "ash"; rv.modeStart = t;
            rv.modeEnd = D10.Json.Num(e, "t1", t + cfg.ashSeconds);
            if (!wasAsh && rv.toW != Vector3.zero) SpawnResAshDrift(rv);
        }

        void OnSpawn(Dictionary<string, object> e, double t)
        {
            int id = D10.Json.Int(e, "id", -1), house = D10.Json.Int(e, "house", -1);
            if (id < 0) return;
            ResView rv = GetOrCreateRes(id, house);
            var variant = D10.Json.Obj(e.ContainsKey("variant") ? e["variant"] : null);
            string prof = variant != null ? D10.Json.Str(variant, "profession", "") : "";
            rv.variant = prof;
            rv.charIdx = CharFromVariant(prof, id);
            rv.ghost = false; rv.mode = "walk"; rv.modeStart = t; rv.modeEnd = t + 1e6;
            rv.frontOfHouse = true;
            HouseView hv;
            if (houseViews.TryGetValue(house, out hv) && hv.hasVisual && !hv.ghostVisible)
            {
                hv.ghostVisible = true;
                if (!hv.openOn && !hv.r72Handled) ApplyHouseOpen(hv);
            }
            var pos = D10.Json.Arr(e.ContainsKey("pos") ? e["pos"] : null);
            Vector2 cell = pos != null && pos.Count >= 2
                ? new Vector2((float)Convert.ToDouble(pos[0]), (float)Convert.ToDouble(pos[1]))
                : HouseCenterCell(house);
            PositionRes(rv, C2W(cell));
            Sfx("monster_spawn", 0.08f, 0.45f, 0.9f + (id % 5) * 0.05f);
        }

        string DirFromCells(int fromCell, int toCell)
        {
            int dx = (int)Math.Round(sim.CellX(toCell) - sim.CellX(fromCell));
            int dy = (int)Math.Round(sim.CellY(toCell) - sim.CellY(fromCell));
            return DirFromDelta(dx, dy);
        }

        static string DirFromDelta(double dx, double dy)
        {
            if (dx > 0) return "NE";
            if (dx < 0) return "SW";
            if (dy > 0) return "NW";
            return "SE";
        }

        void OnMove(Dictionary<string, object> e, double t)
        {
            int id = D10.Json.Int(e, "id", -1);
            ResView rv;
            if (id < 0 || !resViews.TryGetValue(id, out rv)) return;
            var fc = D10.Json.Arr(e.ContainsKey("fromCell") ? e["fromCell"] : null);
            var tc = D10.Json.Arr(e.ContainsKey("toCell") ? e["toCell"] : null);
            if (fc != null && tc != null && fc.Count >= 2 && tc.Count >= 2)
                rv.dir = DirFromDelta(Convert.ToDouble(tc[0]) - Convert.ToDouble(fc[0]), Convert.ToDouble(tc[1]) - Convert.ToDouble(fc[1]));
            rv.frontOfHouse = false;
        }

        void OnWindup(Dictionary<string, object> e, double t)
        {
            int id = D10.Json.Int(e, "id", -1);
            ResView rv;
            if (id < 0 || !resViews.TryGetValue(id, out rv)) return;
            rv.windupStart = t;
            rv.windupEnd = D10.Json.Num(e, "end", t + cfg.windupSeconds);
            rv.frontOfHouse = true;
            var slot = D10.Json.Arr(e.ContainsKey("slot") ? e["slot"] : null);
            if (slot != null && slot.Count >= 2)
            {
                int bi = D10.Json.Int(e, "building", -1);
                if (bi >= 0 && bi < snap.buildings.Count)
                {
                    D10.SnapshotBuilding tb = snap.buildings[bi];
                    double sx = Convert.ToDouble(slot[0]) + 0.5, sy = Convert.ToDouble(slot[1]) + 0.5;
                    rv.dir = DirFromDelta(tb.x + tb.w * 0.5 - sx, tb.y + tb.h * 0.5 - sy);
                }
            }
            Sfx("monster_attack", 0.35f, 0.35f, 0.8f);
        }

        void OnBuildingHit(Dictionary<string, object> e, double t)
        {
            int bi = D10.Json.Int(e, "building", -1);
            if (bi < 0 || bi >= snap.buildings.Count) return;
            D10.SnapshotBuilding tb = snap.buildings[bi];
            int id = D10.Json.Int(e, "attackerUid", 0);
            var ac = D10.Json.Arr(e.ContainsKey("attackCell") ? e["attackCell"] : null);
            Vector2 sc = ac != null && ac.Count >= 2
                ? new Vector2((float)Convert.ToDouble(ac[0]) + 0.5f, (float)Convert.ToDouble(ac[1]) + 0.5f)
                : new Vector2(tb.x + tb.w * 0.5f, tb.y - 0.5f);
            Vector2 bc = new Vector2(tb.x + tb.w * 0.5f, tb.y + tb.h * 0.5f);
            Vector2 dir = bc - sc; float len = dir.magnitude; if (len > 0.01f) dir /= len;
            Vector2 hitCell = new Vector2(sc.x + dir.x * Mathf.Min(1.2f, len), sc.y + dir.y * Mathf.Min(1.2f, len));
            ResView rv;
            if (id > 0 && resViews.TryGetValue(id, out rv))
            {
                rv.mode = "strike"; rv.modeStart = t; rv.modeEnd = t + 0.22;
                rv.dir = DirFromDelta(bc.x - sc.x, bc.y - sc.y);
            }
            BuildingView v;
            if (buildingViews.TryGetValue(bi, out v))
            {
                if (sim == null || sim.d == null || !sim.d.IsMarch) v.flashUntil = (float)t + 0.14f;
                if (v.seq != null)
                {
                    v.seqWanted = true;
                    if (collapseSeq != null) collapseSeq.RequestWindow(v.seq, 0, 1);
                }
                else if (buildingArt != null && !v.heart && !string.IsNullOrEmpty(v.rid))
                {
                    buildingArt.Prefetch(v.rid, "critical", v.dir);
                    buildingArt.Prefetch(v.rid, "ruin", v.dir);
                }
            }
            var flash = SpawnFx(0, C2W(hitCell), C2W(hitCell), t, t + 0.3f);
            flash.clipA = R7Art02Library.FxId("hitflash"); flash.scale = 1.5f;
            var ring = SpawnFx(6, C2W(hitCell), C2W(hitCell), t, t + 0.45f);
            ring.color = new Color(1f, 0.42f, 0.25f, 0.65f); ring.radius = 0.2f;
            if (D10.Json.Num(e, "wardMult", 1.0) < 0.999)
            {
                Vector3 wc = C2W(bc);
                var wr = SpawnFx(6, wc, wc, t, t + 0.38f);
                wr.color = new Color(0.55f, 0.82f, 1f, 0.55f);
                wr.radius = Mathf.Clamp(Mathf.Max(tb.w, tb.h) * 0.28f, 0.35f, 1.3f);
            }
            Vector3 hitW = C2W(hitCell);
            var puff = SpawnFx(0, hitW + new Vector3(0f, 0.1f, 0f), hitW + new Vector3(0f, 0.1f, 0f), t + 0.02, t + 0.5f);
            puff.clipA = R7Art02Library.FxId("dust_dissolve"); puff.scale = 0.55f;
            puff.color = new Color(0.82f, 0.76f, 0.70f, 0.8f);
            System.Random rng = new System.Random(bi * 131 + (int)(t * 97.0) + id * 17 + 5);
            int debrisN = 7;
            for (int di = 0; di < debrisN; di++)
            {
                var db = SpawnFx(10, hitW + new Vector3(0f, 0.2f, 0f), hitW, t, t + 0.5 + rng.NextDouble() * 0.2);
                float ang = (float)(rng.NextDouble() * Mathf.PI) + 0.2f;
                float spd = 0.35f + (float)rng.NextDouble() * 0.55f;
                db.v0 = new Vector3(Mathf.Cos(ang) * spd, Mathf.Abs(Mathf.Sin(ang)) * spd + 0.35f, 0f);
                db.scale = 0.022f + (float)rng.NextDouble() * 0.02f;
                float shade = 0.55f + (float)rng.NextDouble() * 0.25f;
                db.color = di % 2 == 0 ? new Color(0.62f * shade + 0.25f, 0.42f * shade + 0.16f, 0.32f * shade + 0.12f, 1f)
                                       : new Color(0.86f, 0.80f, 0.72f, 1f);
            }
            AddDebugLine(sc, bc, new Color(1f, 0.3f, 0.2f, 0.8f), t + 1.2);
            Sfx("monster_attack", 0.12f, 0.75f, 0.9f + (id % 3) * 0.06f);
        }

        void OnFountainWindup(Dictionary<string, object> e, double t)
        {
            int id = D10.Json.Int(e, "id", -1);
            ResView rv;
            if (id < 0 || !resViews.TryGetValue(id, out rv)) return;
            rv.windupStart = t;
            rv.windupEnd = D10.Json.Num(e, "end", t + cfg.windupSeconds);
            rv.frontOfHouse = false;
            var slot = D10.Json.Arr(e.ContainsKey("slot") ? e["slot"] : null);
            if (slot != null && slot.Count >= 2)
            {
                Vector2 sc = new Vector2((float)Convert.ToDouble(slot[0]) + 0.5f, (float)Convert.ToDouble(slot[1]) + 0.5f);
                rv.dir = ScreenDir(C2W(FountainCenterCell()) - C2W(sc));
            }
        }

        void OnFountainHit(Dictionary<string, object> e, double t)
        {
            int id = D10.Json.Int(e, "id", -1);
            Vector3 center = C2W(FountainCenterCell());
            var slot = D10.Json.Arr(e.ContainsKey("slot") ? e["slot"] : null);
            Vector3 sp = center;
            if (slot != null && slot.Count >= 2) sp = C2W(new Vector2((float)Convert.ToDouble(slot[0]) + 0.5f, (float)Convert.ToDouble(slot[1]) + 0.5f));
            ResView rv;
            if (id > 0 && resViews.TryGetValue(id, out rv)) { rv.mode = "strike"; rv.modeStart = t; rv.modeEnd = t + 0.22; }
            Vector3 hitW = Vector3.Lerp(sp, center, 0.65f);
            var flash = SpawnFx(0, hitW, hitW, t, t + 0.28f);
            flash.clipA = R7Art02Library.FxId("hitflash"); flash.scale = 1.1f;
            flash.color = new Color(0.75f, 0.9f, 1f, 0.85f);
            var ring = SpawnFx(6, center, center, t, t + 0.42f);
            ring.color = new Color(0.62f, 0.86f, 1f, 0.6f); ring.radius = 0.32f;
            Sfx("monster_attack", 0.1f, 0.5f, 1.1f);
        }

        void OnFountainStage(Dictionary<string, object> e, double t)
        {
            string stage = D10.Json.Str(e, "stage", "");
            if (stage == "damaged") { fountainFlowTgt = 0.78f; fountainPearlTgt = 0.75f; }
            else if (stage == "critical") { fountainFlowTgt = 0.45f; fountainPearlTgt = 0.45f; }
            else if (stage == "ruined") { fountainFlowTgt = 0.06f; fountainPearlTgt = 0.08f; }
            else { fountainFlowTgt = 1f; fountainPearlTgt = 1f; }
            Vector3 c = C2W(FountainCenterCell());
            var puff = SpawnFx(0, c + new Vector3(0f, 0.15f, 0f), c + new Vector3(0f, 0.15f, 0f), t, t + 0.5f);
            puff.clipA = R7Art02Library.FxId("dust_dissolve"); puff.scale = 0.9f;
            puff.color = new Color(0.78f, 0.88f, 1f, 0.8f);
            var ring = SpawnFx(6, c, c, t, t + 0.6f);
            ring.color = new Color(0.55f, 0.8f, 1f, 0.55f); ring.radius = 0.55f;
            Sfx("hit", 0.25f, 0.45f, 0.85f);
        }

        void OnFountainDestroyed(Dictionary<string, object> e, double t)
        {
            fountainFlowTgt = 0.03f; fountainPearlTgt = 0.04f;
            Vector3 c = C2W(FountainCenterCell());
            var dust = SpawnFx(0, c, c, t, t + 1.5f);
            dust.clipA = R7Art02Library.FxId("dust_dissolve"); dust.scale = 2.0f;
            dust.color = new Color(0.82f, 0.86f, 0.94f, 0.85f);
            var ring = SpawnFx(6, c, c, t, t + 0.8f);
            ring.color = new Color(0.6f, 0.82f, 1f, 0.75f); ring.radius = 1.1f;
            Sfx("hit", 0.2f, 0.9f, 0.5f);
        }

        void OnBarrier(Dictionary<string, object> e, double t)
        {
            var from = D10.Json.Arr(e.ContainsKey("from") ? e["from"] : null);
            if (from == null || from.Count < 2) return;
            Vector3 c = C2W(new Vector2((float)Convert.ToDouble(from[0]), (float)Convert.ToDouble(from[1])));
            double t0 = D10.Json.Num(e, "t0", t), t1 = D10.Json.Num(e, "t1", t + 0.5);
            float range = (float)D10.Json.Num(e, "range", 3.0);
            var ring = SpawnFx(6, c, c, t0, Math.Max(t0 + 0.25, t1));
            ring.color = new Color(0.62f, 0.84f, 1f, 0.5f);
            ring.radius = CellRadiusWorld(range) * 0.92f;
            var list = D10.Json.Arr(e.ContainsKey("to") ? e["to"] : null);
            if (list != null)
            {
                for (int i = 0; i < list.Count && i < 12; i++)
                {
                    var p = D10.Json.Arr(list[i]);
                    if (p == null || p.Count < 2) continue;
                    Vector3 w = C2W(new Vector2((float)Convert.ToDouble(p[0]), (float)Convert.ToDouble(p[1])));
                    var r = SpawnFx(6, w, w, t0, t0 + 0.45f);
                    r.color = new Color(0.72f, 0.9f, 1f, 0.6f); r.radius = 0.2f;
                }
            }
            Sfx("shield", 0.25f, 0.35f, 1.25f);
        }

        void OnBuildingStage(Dictionary<string, object> e, double t)
        {
            int bi = D10.Json.Int(e, "building", -1);
            string stage = D10.Json.Str(e, "damageStage", "");
            string cause = D10.Json.Str(e, "cause", "");
            BuildingView v;
            if (bi < 0 || !buildingViews.TryGetValue(bi, out v) || v.destroyed) return;
            v.artState = stage;
            if (stage == "intact")
            {
                v.seqWanted = false;
                if (v.originalsHidden) ShowOriginals(v);
                v.overlayGo.SetActive(false);
                v.overlaySr.sprite = null;
                return;
            }
            if (v.seq != null)
            {
                v.seqWanted = true;
                if (collapseSeq != null) collapseSeq.RequestWindow(v.seq, 0, 1);
                // Collapse sequence owns the ruin frame; static ruin sprites do not exist for these buildings.
                if (stage == "ruin") return;
            }
            else if (buildingArt != null && !v.heart && !string.IsNullOrEmpty(v.rid))
            {
                buildingArt.Prefetch(v.rid, "critical", v.dir);
                buildingArt.Prefetch(v.rid, "ruin", v.dir);
            }
            string artState = v.heart ? (stage == "damaged" ? "cracked" : "critical") : stage;
            if (!v.heart && v.seq == null && buildingArt != null && !string.IsNullOrEmpty(v.rid))
                buildingArt.Prefetch(v.rid, artState, v.dir);
            if (SetOverlaySprite(v, artState, !v.heart && v.seq == null))
            {
                HideOriginals(v);
                v.missingArt = false;
            }
            else
            {
                v.missingArt = true;
                bool pending = buildingArt != null && buildingArt.IsPending(v.rid, artState, v.dir);
                if (!pending && !v.damageMissingLogged)
                {
                    v.damageMissingLogged = true;
                    MissingDamageCount++;
                    Debug.LogWarning("[R7Art01] missing damage building=" + v.index + " rid=" + (v.rid ?? "") + " state=" + artState + " dir=" + v.dir + " id=" + v.b.id);
                }
                if (v.originalsHidden && !pending) ShowOriginals(v);
            }
            if (sim == null || sim.d == null || !sim.d.IsMarch) v.flashUntil = (float)t + 0.1f;
            if (!string.IsNullOrEmpty(cause) && cause == "repair") Sfx("hit", 0.2f, 0.25f, 1.35f);
        }

        void OnBuildingDestroyed(Dictionary<string, object> e, double t)
        {
            int bi = D10.Json.Int(e, "building", -1);
            BuildingView v;
            if (bi < 0 || !buildingViews.TryGetValue(bi, out v) || v.destroyed) return;
            if (!v.inspectLegacy && v.seq != null && collapseSeq != null && collapseSeq.HasFrame(v.seq, 0))
            {
                OnBuildingDestroyedSeq(v, t);
                return;
            }
            double evDur = D10.Json.Num(e, "collapseSeconds", 0.6);
            float artDur = buildingArt != null && !string.IsNullOrEmpty(v.rid) ? buildingArt.CollapseDuration(v.rid) : 0f;
            float dur = Mathf.Clamp(artDur > 0.05f ? artDur : (float)evDur, 0.35f, 2.6f);
            HouseView hv;
            if (houseViews.TryGetValue(bi, out hv))
            {
                if (hv.warnSr != null) hv.warnSr.enabled = false;
                if (hv.openSr != null) hv.openSr.enabled = false;
                hv.ghostVisible = true;
            }
            if (OnHouseDestroyedR72 != null) OnHouseDestroyedR72(bi);
            v.destroyed = true;
            v.collapseStart = t;
            v.collapseEnd = t + dur;
            v.collapseDone = false;
            v.collapseTilt = (bi % 2 == 0 ? 1f : -1f) * (v.heart ? 4f : 11f);
            v.artState = "ruin";
            HideOriginals(v);
            if (v.overlaySr.sprite == null)
            {
                string pre = v.heart ? "critical" : "critical";
                if (!SetOverlaySprite(v, pre))
                {
                    SetFallbackRuin(v, 1f);
                    v.missingArt = true;
                }
            }
            legacyCollapseCount++;
            SpawnResiduals(v);
            Vector3 c = CellToWorld(v.b.x + v.b.w * 0.5f, v.b.y + v.b.h * 0.5f);
            var dust = SpawnFx(0, c, c, t + 0.1, t + 0.1 + Mathf.Min(1.5f, dur + 0.5f));
            dust.clipA = R7Art02Library.FxId("dust_dissolve"); dust.scale = v.heart ? 2.6f : Mathf.Clamp(v.b.w * 0.55f, 0.9f, 1.8f);
            dust.color = new Color(0.80f, 0.82f, 0.90f, 0.85f);
            var ring = SpawnFx(6, c, c, t, t + 0.7f);
            ring.color = v.heart ? new Color(0.55f, 0.8f, 1f, 0.75f) : new Color(1f, 0.55f, 0.3f, 0.55f);
            ring.radius = Mathf.Clamp(v.b.w * 0.22f, 0.35f, 1.6f);
            if (!v.heart)
            {
                var ember = SpawnFx(3, c, c, t + 0.2, t + dur + 1.4f);
                ember.clipA = R7Art02Library.FxId("ember_loop"); ember.scale = 0.7f; ember.dbgKind = 9;
                SetFxSprite(ember, ember.clipA, 0, new Color(1f, 0.65f, 0.35f, 0.8f));
            }
            Sfx("hit", 0.15f, 0.85f, v.heart ? 0.45f : 0.6f);
            Sfx("monster_die", 0.15f, 0.35f, 0.6f);
        }

        // Art03 sequence collapse: 33 keyframes over 2.9 s, no tilt / squash / fade; final frame stays as ruin.
        void OnBuildingDestroyedSeq(BuildingView v, double t)
        {
            HouseView hv;
            if (houseViews.TryGetValue(v.index, out hv))
            {
                if (hv.warnSr != null) hv.warnSr.enabled = false;
                if (hv.openSr != null) hv.openSr.enabled = false;
                hv.ghostVisible = true;
            }
            if (OnHouseDestroyedR72 != null) OnHouseDestroyedR72(v.index);
            v.destroyed = true;
            v.seqCollapse = true;
            v.seqWanted = false;
            v.seqFrame = -1;
            v.collapseStart = t;
            v.collapseEnd = t + v.seq.duration;
            v.collapseDone = false;
            v.artState = "ruin";
            HideOriginals(v);
            if (v.seqVariant == "A") houseSeqA++; else if (v.seqVariant == "B") houseSeqB++;
            collapseSeq.AddUser(v.seq);
            collapseSeq.Touch(v.seq, t);
            collapseSeq.RequestWindow(v.seq, 0, 0);
            SetSeqFrame(v, collapseSeq.IndexAt(v.seq, 0.0));
            SpawnCollapseFx(v, t);
            SpawnResiduals(v, true, t);
            Sfx("hit", 0.15f, 0.85f, 0.6f);
            Sfx("monster_die", 0.15f, 0.35f, 0.6f);
        }

        bool SetSeqFrame(BuildingView v, int idx)
        {
            Sprite sp = collapseSeq != null && v.seq != null ? collapseSeq.GetFrame(v.seq, idx) : null;
            if (sp == null) return false;
            v.overlaySr.sprite = sp;
            v.seqFrame = idx;
            v.overlaySr.sortingLayerID = WorldLayer;
            v.overlaySr.sortingOrder = OverlayOrder(v.b);
            v.overlaySr.color = Color.white;
            v.overlayGo.transform.position = CellToWorld(v.b.x, v.b.y);
            v.overlayGo.transform.localRotation = Quaternion.identity;
            v.overlayGo.transform.localScale = Vector3.one;
            v.overlayGo.SetActive(true);
            v.fallbackDot = false;
            return true;
        }

        // Watercolor dust, glass shatter and debris landing timed to the 3D sequence (glass 0.16 s, roof 0.5 s, settle 0.9 s).
        void SpawnCollapseFx(BuildingView v, double t)
        {
            D10.SnapshotBuilding b = v.b;
            Vector3[] cs =
            {
                CellToWorld(b.x, b.y), CellToWorld(b.x + b.w, b.y),
                CellToWorld(b.x, b.y + b.h), CellToWorld(b.x + b.w, b.y + b.h),
            };
            Vector3 front = cs[0];
            for (int i = 1; i < 4; i++) if (cs[i].y < front.y) front = cs[i];
            Vector3 left = front, right = front;
            float sx = float.MaxValue, smx = float.MinValue;
            for (int i = 0; i < 4; i++)
            {
                if ((cs[i] - front).sqrMagnitude < 0.001f) continue;
                if (cs[i].x < sx) { sx = cs[i].x; left = cs[i]; }
                if (cs[i].x > smx) { smx = cs[i].x; right = cs[i]; }
            }
            Vector3 up = new Vector3(0f, 1f, 0f);
            float w = (right - left).magnitude;
            int baseOrder = OverlayOrder(b);
            var rng = new System.Random(v.index * 977 + 131 + (int)(t * 13.0));
            Vector3 g1 = Vector3.Lerp(left, front, 0.58f) + up * 0.70f;
            Vector3 g2 = Vector3.Lerp(front, right, 0.52f) + up * 0.60f;
            Vector3 g3 = Vector3.Lerp(g1, g2, 0.5f) + up * 0.22f;

            // glass shatter: glints + slivers at the shop front (sequence frames 10-13 = 0.15-0.20 s)
            Vector3[] gp = { g1, g2, g3 };
            for (int i = 0; i < gp.Length; i++)
            {
                double t0 = t + 0.165 + i * 0.022;
                float glScale = 0.26f + (float)rng.NextDouble() * 0.12f;
                float glThick = (float)rng.NextDouble();
                Vector3 p = gp[i]; int ord = baseOrder + 8 + i;
                QueueSpawn(t0, () =>
                {
                    var gl = SpawnFx(12, p, p, t0, t0 + 0.24);
                    gl.scale = glScale;
                    gl.thickness = glThick;
                    gl.color = new Color(0.86f, 0.96f, 1f, 0.95f);
                    gl.order = ord;
                });
            }
            for (int i = 0; i < 10; i++)
            {
                Vector3 p0 = (i % 2 == 0 ? g2 : g1) + new Vector3(((float)rng.NextDouble() - 0.5f) * w * 0.5f, ((float)rng.NextDouble() - 0.5f) * 0.22f, 0f);
                double t0 = t + 0.165 + rng.NextDouble() * 0.04;
                double end = t0 + 0.50 + rng.NextDouble() * 0.22;
                float side = (float)(rng.NextDouble() * 2.0 - 1.0);
                float vx = side * (0.35f + (float)rng.NextDouble() * 0.55f);
                float vy = 0.45f + (float)rng.NextDouble() * 0.75f;
                float slScale = 0.018f + (float)rng.NextDouble() * 0.014f;
                Color col = i % 3 == 0 ? new Color(1f, 1f, 1f, 1f) : new Color(0.78f, 0.93f, 0.95f, 1f);
                QueueSpawn(t0, () =>
                {
                    var sl = SpawnFx(10, p0, p0, t0, end);
                    sl.v0 = new Vector3(vx, vy, 0f);
                    sl.scale = slScale;
                    sl.color = col;
                });
            }

            // watercolor dust along the base rim (kept low; does not cover the building)
            Vector3 pL = Vector3.Lerp(left, front, 0.26f);
            Vector3 pLL = Vector3.Lerp(left, front, 0.70f);
            Vector3 pRR = Vector3.Lerp(front, right, 0.72f);
            Vector3 pR = Vector3.Lerp(front, right, 0.26f);
            Vector3 outL = (left - front).normalized;
            Vector3 outR = (right - front).normalized;
            Color warm = new Color(0.86f, 0.85f, 0.91f, 1f);
            Color chalk = new Color(0.88f, 0.92f, 0.99f, 1f);
            Vector3 c0Mid = (left + right) * 0.5f;
            SeqPuff(t + 0.16, 0.55, Vector3.Lerp(front, right, 0.35f) + up * 0.10f, 0.85f, 0.32f, warm, baseOrder + 6);
            SeqPuff(t + 0.50, 0.82, pLL + up * 0.06f, 1.30f, 0.46f, warm, baseOrder + 6);
            SeqPuff(t + 0.54, 0.86, pRR + up * 0.06f, 1.40f, 0.48f, chalk, baseOrder + 7);
            SeqPuff(t + 0.59, 0.92, front + up * 0.05f, 1.50f, 0.50f, warm, baseOrder + 8);
            SeqPuff(t + 0.65, 0.86, pL + up * 0.06f, 1.20f, 0.44f, chalk, baseOrder + 6);
            SeqPuff(t + 0.71, 0.88, pR + up * 0.06f, 1.26f, 0.44f, warm, baseOrder + 7);
            SeqPuff(t + 0.92, 0.95, pLL + outL * 0.18f + up * 0.08f, 1.50f, 0.32f, chalk, baseOrder + 6);
            SeqPuff(t + 1.00, 0.95, pRR + outR * 0.18f + up * 0.08f, 1.55f, 0.32f, warm, baseOrder + 7);
            SeqPuff(t + 1.14, 1.00, front + up * 0.10f, 1.75f, 0.28f, warm, baseOrder + 8);
            SeqPuff(t + 0.34, 0.70, Vector3.Lerp(left, front, 0.5f) + outL * 0.12f + up * 0.04f, 1.05f, 0.30f, chalk, baseOrder + 6);
            SeqPuff(t + 0.72, 0.76, Vector3.Lerp(front, right, 0.5f) + outR * 0.12f + up * 0.04f, 1.10f, 0.30f, warm, baseOrder + 7);
            SeqPuff(t + 0.44, 0.78, Vector3.Lerp(left, front, 0.62f) + up * 0.42f, 0.95f, 0.26f, warm, baseOrder + 8);
            SeqPuff(t + 1.05, 2.2, c0Mid + up * 0.22f, 1.65f, 0.16f, chalk, baseOrder + 5);

            // fine falling motes (moonlit dust specks)
            for (int i = 0; i < 18; i++)
            {
                Vector3 p0 = Vector3.Lerp(i % 2 == 0 ? left : front, i % 2 == 0 ? front : right, (float)rng.NextDouble()) + up * (0.25f + (float)rng.NextDouble() * 0.55f);
                double t0 = t + 0.30 + rng.NextDouble() * 0.90;
                double end = t0 + 0.9 + rng.NextDouble() * 0.7;
                float vx = ((float)rng.NextDouble() - 0.5f) * 0.30f;
                float vy = 0.12f + (float)rng.NextDouble() * 0.22f;
                float moteScale = 0.012f + (float)rng.NextDouble() * 0.012f;
                float alpha = 0.5f + (float)rng.NextDouble() * 0.25f;
                QueueSpawn(t0, () =>
                {
                    var mote = SpawnFx(10, p0, p0, t0, end);
                    mote.v0 = new Vector3(vx, vy, 0f);
                    mote.scale = moteScale;
                    mote.color = new Color(0.80f, 0.85f, 0.96f, alpha);
                });
            }

            // debris landing: tile/plaster specks from the eaves hitting the ground around 0.6-0.9 s
            for (int i = 0; i < 8; i++)
            {
                Vector3 p0 = Vector3.Lerp(i % 2 == 0 ? left : front, i % 2 == 0 ? front : right, 0.25f + (float)rng.NextDouble() * 0.5f) + up * (1.05f + (float)rng.NextDouble() * 0.25f);
                double t0 = t + 0.55 + rng.NextDouble() * 0.14;
                double end = t0 + 0.42 + rng.NextDouble() * 0.22;
                float side = (float)(rng.NextDouble() * 2.0 - 1.0);
                float vx = side * (0.20f + (float)rng.NextDouble() * 0.45f);
                float vy = 0.15f + (float)rng.NextDouble() * 0.45f;
                float dbScale = 0.022f + (float)rng.NextDouble() * 0.018f;
                int kind = rng.Next(3);
                Color col = kind == 0 ? new Color(0.80f, 0.44f, 0.30f, 1f) : kind == 1 ? new Color(0.88f, 0.82f, 0.70f, 1f) : new Color(0.62f, 0.36f, 0.30f, 1f);
                QueueSpawn(t0, () =>
                {
                    var db = SpawnFx(10, p0, p0, t0, end);
                    db.v0 = new Vector3(vx, vy, 0f);
                    db.scale = dbScale;
                    db.color = col;
                });
            }
        }

        void SeqPuff(double t0, double dur, Vector3 pos, float scale, float alpha, Color tint, int order)
        {
            QueueSpawn(t0, () =>
            {
                var fx = SpawnFx(0, pos, pos, t0, t0 + dur);
                fx.clipA = R7Art02Library.FxId("dust_dissolve");
                fx.scale = scale;
                fx.color = new Color(tint.r, tint.g, tint.b, alpha);
                fx.order = order;
            });
        }

        void OnHeartDestroyed(Dictionary<string, object> e, double t)
        {
            int bi = D10.Json.Int(e, "building", -1);
            Vector3 c = bi >= 0 && bi < snap.buildings.Count
                ? CellToWorld(snap.buildings[bi].x + snap.buildings[bi].w * 0.5f, snap.buildings[bi].y + snap.buildings[bi].h * 0.5f)
                : C2W(FountainCenterCell());
            var ring = SpawnFx(6, c, c, t, t + 1.6f);
            ring.color = new Color(0.6f, 0.82f, 1f, 0.8f);
            ring.radius = 2.4f;
            var mist = SpawnFx(0, c, c, t, t + 2.0f);
            mist.clipA = R7Art02Library.FxId("dust_dissolve"); mist.scale = 3.0f;
            mist.color = new Color(0.72f, 0.84f, 0.95f, 0.85f);
            Sfx("finale_start", 1f, 0.7f, 0.7f);
        }

        void OnStranded(Dictionary<string, object> e, double t)
        {
            int id = D10.Json.Int(e, "id", -1);
            ResView rv;
            if (id < 0 || !resViews.TryGetValue(id, out rv)) return;
            rv.mode = "strand"; rv.modeStart = t; rv.modeEnd = t + 0.6;
        }

        void OnCancel(Dictionary<string, object> e, double t)
        {
            int id = D10.Json.Int(e, "id", -1);
            ResView rv;
            if (id >= 0 && resViews.TryGetValue(id, out rv) && (rv.mode == "strike" || rv.mode == "wind"))
            { rv.mode = "idle"; rv.modeStart = t; rv.modeEnd = t + 1e6; }
        }

        void OnImpact(Dictionary<string, object> e, double t)
        {
            int id = D10.Json.Int(e, "id", -1);
            double hp = D10.Json.Num(e, "hp", 1);
            ResView rv;
            if (id < 0 || !resViews.TryGetValue(id, out rv)) return;
            if (hp > 1e-9 && rv.mode != "death" && rv.mode != "purify")
            {
                rv.mode = "hit"; rv.modeStart = t; rv.modeEnd = t + 0.26;
            }
            Sfx("hit", 0.06f, 0.5f, 1f + (id % 4) * 0.04f);
        }

        void OnDissipate(Dictionary<string, object> e, double t)
        {
            int id = D10.Json.Int(e, "id", -1);
            double tEnd = D10.Json.Num(e, "tEnd", t + 0.5);
            var pos = new Vector2((float)D10.Json.Num(e, "x", 0), (float)D10.Json.Num(e, "y", 0));
            Vector3 w = C2W(pos);
            ResView rv;
            if (id >= 0 && resViews.TryGetValue(id, out rv))
            {
                rv.mode = "death"; rv.modeStart = t; rv.modeEnd = tEnd + 0.12;
                PositionRes(rv, w);
            }
            var dust = SpawnFx(0, w, w, t + 0.12, t + 0.12 + 0.72);
            dust.clipA = R7Art02Library.FxId("dust_dissolve"); dust.thickness = 1f;
            dust.color = new Color(0.82f, 0.8f, 0.78f, 0.9f);
            Sfx("monster_die", 0.07f, 0.55f, 0.9f + (id % 4) * 0.05f);
        }

        void OnRescue(Dictionary<string, object> e, double t)
        {
            int id = D10.Json.Int(e, "id", -1);
            var pos = new Vector2((float)D10.Json.Num(e, "x", 0), (float)D10.Json.Num(e, "y", 0));
            Vector3 w = C2W(pos);
            ResView rv;
            if (id >= 0 && resViews.TryGetValue(id, out rv))
            {
                rv.mode = "purify"; rv.modeStart = t; rv.modeEnd = t + 0.55;
                PositionRes(rv, w);
            }
            var fx = SpawnFx(0, w, w, t, t + 0.7);
            fx.clipA = R7Art02Library.FxId("petal_loop"); fx.scale = 0.8f;
            fx.color = new Color(1f, 0.92f, 0.86f, 0.9f);
            var ring = SpawnFx(6, w, w, t, t + 0.55);
            ring.color = new Color(1f, 0.88f, 0.7f, 0.5f); ring.radius = 0.3f;
        }

        void OnCleanse(Dictionary<string, object> e, double t)
        {
            double cx = D10.Json.Num(e, "cx", snap.fx + snap.fw * 0.5);
            double cy = D10.Json.Num(e, "cy", snap.fy + snap.fh * 0.5);
            double radius = D10.Json.Num(e, "radius", 9.5);
            Vector3 w = CellToWorld(cx, cy);
            var ring = SpawnFx(6, w, w, t, t + 2.2);
            ring.color = new Color(1f, 0.86f, 0.5f, 0.75f);
            ring.radius = CellRadiusWorld(radius);
            var fire = SpawnFx(3, C2W(FountainCenterCell()), C2W(FountainCenterCell()), t, t + 2.4);
            fire.clipA = R7Art02Library.FxId("firering_loop"); fire.scale = 0.5f; fire.dbgKind = 9;
            SetFxSprite(fire, fire.clipA, 0, new Color(1f, 0.9f, 0.65f, 1f));
            var petals = SpawnFx(0, w, w, t, t + 2.0);
            petals.clipA = R7Art02Library.FxId("petal_loop"); petals.scale = Mathf.Max(1.2f, ring.radius * 2.2f);
            petals.color = new Color(1f, 0.94f, 0.85f, 0.8f);
            Sfx("kira", 0.8f, 1f, 0.9f);
        }

        void OnBolt(Dictionary<string, object> e, double t)
        {
            double t1 = D10.Json.Num(e, "t1", t + 0.25);
            var from = D10.Json.Arr(e.ContainsKey("from") ? e["from"] : null);
            var tos = D10.Json.Arr(e.ContainsKey("to") ? e["to"] : null);
            int deco = D10.Json.Int(e, "deco", -1);
            Vector2 fp = from != null && from.Count >= 2
                ? new Vector2((float)Convert.ToDouble(from[0]), (float)Convert.ToDouble(from[1]))
                : (decoPos.ContainsKey(deco) ? decoPos[deco] : FountainCenterCell());
            Vector3 fw = C2W(fp);
            TriggerDecoAwaken(deco);
            Sfx("tower_shoot", 0.12f, 0.5f, 1.1f);
            if (tos == null) return;
            foreach (object o in tos)
            {
                var ta = D10.Json.Arr(o);
                if (ta == null || ta.Count < 2) continue;
                Vector2 tp = new Vector2((float)Convert.ToDouble(ta[0]), (float)Convert.ToDouble(ta[1]));
                Vector3 tw = C2W(tp);
                Vector3 d = tw - fw;
                string dir = Mathf.Abs(d.x) >= Mathf.Abs(d.y) ? (d.x >= 0 ? "SE" : "SW") : (d.y >= 0 ? "NE" : "NW");
                var fx = SpawnFx(1, fw, tw, t, t1);
                fx.clipA = "d10_fx_bolt_flight_" + dir; fx.thickness = 1f;
                SetFxSprite(fx, fx.clipA, 0, Color.white);
                AddDebugLine(fp, tp, new Color(1f, 0.9f, 0.4f, 0.6f), t1 + 0.6);
            }
        }

        void OnRoots(Dictionary<string, object> e, double t)
        {
            double t1 = D10.Json.Num(e, "t1", t + 3.0);
            TriggerDecoAwaken(D10.Json.Int(e, "deco", -1));
            var tos = D10.Json.Arr(e.ContainsKey("to") ? e["to"] : null);
            if (tos == null) return;
            foreach (object o in tos)
            {
                var ta = D10.Json.Arr(o);
                if (ta == null || ta.Count < 2) continue;
                Vector3 w = CellToWorld(Convert.ToDouble(ta[0]), Convert.ToDouble(ta[1]));
                var fx = SpawnFx(4, w, w, t, t1);
                fx.clipA = R7Art02Library.FxId("roots_grow");
                fx.clipB = R7Art02Library.FxId("roots_hold");
                fx.clipC = R7Art02Library.FxId("roots_fade");
                fx.scale = 1f;
            }
            Sfx("hit", 0.2f, 0.45f, 0.7f);
        }

        void OnLotus(Dictionary<string, object> e, double t)
        {
            TriggerDecoAwaken(D10.Json.Int(e, "deco", -1));
            var tos = D10.Json.Arr(e.ContainsKey("to") ? e["to"] : null);
            if (tos == null) return;
            foreach (object o in tos)
            {
                var ta = D10.Json.Arr(o);
                if (ta == null || ta.Count < 2) continue;
                Vector3 w = CellToWorld(Convert.ToDouble(ta[0]), Convert.ToDouble(ta[1]));
                var fx = SpawnFx(5, w, w, t, t + 1.1);
                fx.clipA = R7Art02Library.FxId("lotus_bloom");
                fx.clipB = R7Art02Library.FxId("lotus_fade");
                fx.scale = 1f;
            }
            Sfx("tower_shoot", 0.15f, 0.35f, 1.3f);
        }

        void OnShield(Dictionary<string, object> e, double t)
        {
            TriggerDecoAwaken(D10.Json.Int(e, "deco", -1));
            double t1 = D10.Json.Num(e, "t1", t + 5.0);
            double range = D10.Json.Num(e, "range", 7.5);
            double x = D10.Json.Num(e, "x", 0), y = D10.Json.Num(e, "y", 0);
            Vector3 w = CellToWorld(x, y);
            var fx = SpawnFx(7, w, w, t, t1);
            fx.clipA = R7Art02Library.FxId("shield_in");
            fx.clipB = R7Art02Library.FxId("shield_hold");
            fx.clipC = R7Art02Library.FxId("shield_out");
            fx.radius = CellRadiusWorld(range);
            fx.scale = fx.radius * 2f; // ring child uses radius
            var ring = SpawnFx(8, w, w, t, t1);
            ring.color = new Color(0.6f, 0.85f, 1f, 0.45f);
            ring.radius = CellRadiusWorld(range);
            AddDebugLine(new Vector2((float)x, (float)y), new Vector2((float)x + (float)range, (float)y), new Color(0.5f, 0.8f, 1f, 0.5f), t1);
        }

        void OnShop(Dictionary<string, object> e, double t)
        {
            TriggerDecoAwaken(D10.Json.Int(e, "shop", -1), true);
            string support = D10.Json.Str(e, "support", "");
            double t1 = D10.Json.Num(e, "t1", t + 0.8);
            var from = D10.Json.Arr(e.ContainsKey("from") ? e["from"] : null);
            Vector2 fp = from != null && from.Count >= 2
                ? new Vector2((float)Convert.ToDouble(from[0]), (float)Convert.ToDouble(from[1]))
                : FountainCenterCell();
            Vector3 fw = C2W(fp);
            if (support == "supply")
            {
                int tbi = D10.Json.Int(e, "target", -1);
                Vector2 tc = tbi >= 0 && tbi < snap.buildings.Count
                    ? new Vector2(snap.buildings[tbi].x + snap.buildings[tbi].w * 0.5f, snap.buildings[tbi].y + snap.buildings[tbi].h * 0.5f)
                    : FountainCenterCell();
                Vector3 target = C2W(tc);
                var beam = SpawnFx(2, fw, target, t, t1);
                beam.color = new Color(1f, 0.9f, 0.55f, 0.55f); beam.thickness = 0.07f;
                var ring = SpawnFx(6, target, target, t, t1 + 0.3);
                ring.color = new Color(1f, 0.9f, 0.5f, 0.7f); ring.radius = 0.55f;
                var petal = SpawnFx(0, target, target, t, t + 0.7);
                petal.clipA = R7Art02Library.FxId("petal_loop"); petal.scale = 0.9f;
                petal.color = new Color(1f, 0.94f, 0.8f, 0.85f);
                AddDebugLine(fp, tc, new Color(1f, 0.85f, 0.4f, 0.5f), t1);
                Sfx("hit", 0.25f, 0.3f, 1.3f);
            }
            else if (support == "purify" || support == "haste" || support == "slow")
            {
                var cells = new List<Vector2>();
                if (support == "haste")
                {
                    var tids = D10.Json.Arr(e.ContainsKey("targets") ? e["targets"] : null);
                    if (tids != null)
                        foreach (object o in tids)
                        {
                            int di = Convert.ToInt32(o);
                            if (di >= 0 && di < snap.buildings.Count)
                                cells.Add(new Vector2(snap.buildings[di].x + snap.buildings[di].w * 0.5f, snap.buildings[di].y + snap.buildings[di].h * 0.5f));
                        }
                }
                if (cells.Count == 0)
                {
                    var tos = D10.Json.Arr(e.ContainsKey("to") ? e["to"] : null);
                    if (tos != null)
                        foreach (object o in tos)
                        {
                            var ta = D10.Json.Arr(o);
                            if (ta != null && ta.Count >= 2) cells.Add(new Vector2((float)Convert.ToDouble(ta[0]), (float)Convert.ToDouble(ta[1])));
                        }
                }
                if (cells.Count == 0) return;
                foreach (Vector2 tp in cells)
                {
                    Vector3 tw = C2W(tp);
                    if (support == "purify")
                    {
                        var fx = SpawnFx(0, tw, tw, t, t + 0.8);
                        fx.clipA = R7Art02Library.FxId("daisy_loop"); fx.scale = 0.8f;
                        fx.color = new Color(1f, 0.95f, 0.9f, 0.9f);
                        var ring = SpawnFx(6, tw, tw, t, t + 0.7);
                        ring.color = new Color(1f, 0.85f, 0.75f, 0.6f); ring.radius = 0.32f;
                    }
                    else if (support == "haste")
                    {
                        var fx = SpawnFx(0, tw, tw, t, t1 + 0.2);
                        fx.clipA = R7Art02Library.FxId("ember_loop"); fx.scale = 0.75f;
                        fx.color = new Color(1f, 0.72f, 0.35f, 0.9f);
                    }
                    else
                    {
                        var fx = SpawnFx(0, tw, tw, t, t1);
                        fx.clipA = R7Art02Library.FxId("slow_loop"); fx.scale = 0.55f;
                        fx.color = new Color(0.65f, 0.8f, 1f, 0.85f);
                    }
                    AddDebugLine(fp, tp, support == "slow" ? new Color(0.6f, 0.75f, 1f, 0.45f) : new Color(1f, 0.8f, 0.5f, 0.45f), t1);
                }
                Sfx("tower_shoot", 0.25f, 0.3f, 0.85f);
            }
        }

        void OnTier(Dictionary<string, object> e, double t)
        {
            int tier = D10.Json.Int(e, "tier", 0);
            Vector3 fc = C2W(FountainCenterCell());
            var ring = SpawnFx(6, fc, fc, t, t + 1.1);
            ring.color = new Color(1f, 0.35f, 0.25f, 0.75f); ring.radius = 1.35f;
            Sfx("hit", 0.4f, 0.9f, 0.7f);
        }

        void OnMark(Dictionary<string, object> e, double t)
        {
            int id = D10.Json.Int(e, "id", -1);
            if (id < 0) return;
            string kind = D10.Json.Str(e, "kind", "");
            var cell = D10.Json.Arr(e.ContainsKey("cell") ? e["cell"] : null);
            if (cell == null || cell.Count < 2) return;
            float lx = (float)D10.Json.Num(e, "x", 0.5), ly = (float)D10.Json.Num(e, "y", 0.5);
            Vector2 c = new Vector2((float)Convert.ToDouble(cell[0]) + lx, (float)Convert.ToDouble(cell[1]) + ly);
            Vector3 w = C2W(c);
            GameObject go = null; SpriteRenderer sr;
            if (kind == "relic")
            {
                string variant = D10.Json.Str(e, "variant", "hat");
                string clip;
                if (variant == "handkerchief") clip = R7Art02Library.RelicId("handkerchief01");
                else clip = R7Art02Library.RelicId("hat0" + (1 + (int)(D10.DestroySimulation.HashU((uint)(id * 97 + 5), 3) % 4)));
                Sprite sp = art.Sprite(clip, 0);
                if (sp == null) return;
                go = new GameObject("Mark_relic"); go.transform.SetParent(rootMarks, false);
                sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sp;
                sr.sortingLayerID = WorldLayer;
                sr.sortingOrder = -(int)(w.y * 100f) + 8;
            }
            else
            {
                go = new GameObject("Mark_" + kind); go.transform.SetParent(rootMarks, false);
                sr = go.AddComponent<SpriteRenderer>(); sr.sprite = dotSprite;
                sr.sortingLayerID = WorldLayer;
                if (kind == "foot") { sr.color = new Color(0.25f, 0.24f, 0.24f, 0.32f); go.transform.localScale = new Vector3(0.07f, 0.11f, 1f); }
                else if (kind == "blood") { sr.color = new Color(0.45f, 0.12f, 0.1f, 0.45f); go.transform.localScale = new Vector3(0.2f, 0.14f, 1f); }
                else { sr.color = new Color(0.55f, 0.54f, 0.53f, 0.35f); go.transform.localScale = new Vector3(0.18f, 0.14f, 1f); }
                sr.sortingOrder = -(int)(w.y * 100f) + 8;
            }
            go.transform.position = w + new Vector3(0f, 0f, 0f);
            marks[id] = go; markSr[id] = sr;
        }

        void OnMarkRemove(Dictionary<string, object> e)
        {
            int id = D10.Json.Int(e, "id", -1);
            GameObject go;
            if (marks.TryGetValue(id, out go))
            {
                marks.Remove(id); markSr.Remove(id);
                if (go != null) Destroy(go);
            }
        }

        // ============================================================ tick

        public int PrewarmPending => buildingArt != null ? buildingArt.PendingCount : 0;

        // R11.7: 黑幕期间预热首帧纹理与居民贴图，不推进模拟。
        public int PrewarmStep()
        {
            int n = buildingArt != null ? buildingArt.PumpAsync(1) : 0;
            if (!r72Opening && !streetWatch && allRes.Count > 0)
                TickResidents(0, sim != null ? sim.now : 0, false);
            return n;
        }

        public void Tick(double viewTime, double simNow, bool running, float speed, int events)
        {
            EnsureFountainVisual();
            TickHouseViews();
            TickBuildingViews(viewTime);
            TickResidents(viewTime, simNow, running);
            TickKira(viewTime);
            TickFx(viewTime);
            UpdateFountain(viewTime);
            UpdateEnv(viewTime, running);
            if (debugLines.Count > 0 && running)
            {
                for (int i = debugLines.Count - 1; i >= 0; i--)
                    if (viewTime > debugLines[i].until) debugLines.RemoveAt(i);
            }
        }

        void PositionRes(ResView rv, Vector3 w)
        {
            rv.go.transform.position = w;
        }

        void ApplyResSprite(ResView rv, string state, string dir, int frame)
        {
            string id = R7Art02Library.ResId(rv.charIdx, state, dir);
            Sprite sp = art.Sprite(id, frame);
            if (sp == null)
            {
                string alt = R7Art02Library.ResId(rv.charIdx, state, dir == "SE" || dir == "NE" ? "SE" : "SW");
                sp = art.Sprite(alt, frame);
            }
            if (sp == null) sp = art.Sprite(R7Art02Library.ResId(1, state, "SE"), frame);
            if (sp == null) return;
            rv.sr.sprite = sp;
            rv.sr.color = Color.white;
            int ord = -(int)(rv.sr.bounds.min.y * 100f) + 6;
            if (rv.frontOfHouse && rv.house >= 0)
            {
                HouseView hv;
                if (houseViews.TryGetValue(rv.house, out hv) && hv.hasVisual) ord = Mathf.Max(ord, hv.baseOrder + 3);
            }
            rv.sr.sortingOrder = ord;
        }

        void SetResTint(ResView rv, Color c) { rv.sr.color = c; }

        void TickResidents(double viewTime, double simNow, bool running)
        {
            for (int vi = 0; vi < allRes.Count; vi++)
            {
                ResView rv = allRes[vi];
                if (!rv.active) continue;
                if (rv.ghost)
                {
                    if (r72Opening || streetWatch)
                    {
                        if (rv.go.activeSelf) rv.go.SetActive(false);
                        continue;
                    }
                    HouseView hvg;
                    bool hasHvg = houseViews.TryGetValue(rv.house, out hvg) && hvg.hasVisual;
                    if (hasHvg && !hvg.ghostVisible)
                    {
                        if (rv.go.activeSelf) rv.go.SetActive(false);
                        continue;
                    }
                    if (!rv.go.activeSelf) rv.go.SetActive(true);
                    if (rv.mode == "onset")
                    {
                        double dur = Math.Max(0.05, rv.modeEnd - rv.modeStart);
                        float u = Mathf.Clamp01((float)((viewTime - rv.modeStart) / dur));
                        float e = u * u * (3f - 2f * u);
                        PositionRes(rv, Vector3.Lerp(rv.fromW, rv.toW, e));
                        int n = Mathf.Max(1, art.FrameCount(R7Art02Library.ResId(rv.charIdx, "walk", rv.dir)));
                        int f = Mathf.Min(n - 1, Mathf.Max(0, (int)((viewTime - rv.modeStart) * 9.0)));
                        ApplyResSprite(rv, "walk", rv.dir, f);
                        SetResTint(rv, Color.white);
                        if (viewTime >= rv.modeEnd)
                        {
                            rv.mode = "ash"; rv.modeStart = rv.modeEnd;
                            rv.modeEnd = rv.modeStart + Math.Max(0.1, cfg.ashSeconds);
                            SpawnResAshDrift(rv);
                        }
                    }
                    else
                    {
                        PositionRes(rv, rv.toW);
                        string gs = rv.dir == "SE" || rv.dir == "NE" ? "SE" : "SW";
                        int nOn = Mathf.Max(1, art.FrameCount(R7Art02Library.ResId(rv.charIdx, "onset", gs)));
                        double clipDur = nOn / 12.0;
                        double el = viewTime - rv.modeStart;
                        if (el < clipDur)
                        {
                            int f = Mathf.Min(nOn - 1, Mathf.Max(0, (int)(el * 12.0)));
                            ApplyResSprite(rv, "onset", gs, f);
                        }
                        else
                        {
                            int na = Mathf.Max(1, art.FrameCount(R7Art02Library.ResId(rv.charIdx, "ash", gs)));
                            int f = (int)((viewTime + rv.frameSeed) * 12.0) % na;
                            if (f < 0) f += na;
                            ApplyResSprite(rv, "ash", gs, f);
                        }
                        SetResTint(rv, Color.white);
                        if (viewTime >= rv.modeEnd)
                        {
                            rv.modeEnd = viewTime + 1e6;
                        }
                    }
                    continue;
                }
                if (r72HideResidents)
                {
                    if (rv.go.activeSelf) rv.go.SetActive(false);
                    continue;
                }
                int idx = rv.id - 1;
                if (idx < 0 || idx >= sim.monsters.Count) { HideRes(rv); continue; }
                D10.Monster r = sim.monsters[idx];
                if (rv.id == hiddenResId)
                {
                    if (rv.go.activeSelf) rv.go.SetActive(false);
                    continue;
                }
                if (!rv.go.activeSelf) rv.go.SetActive(true);
                if (streetWatch)
                {
                    double spx, spy;
                    sim.PosOf(r, simNow, out spx, out spy);
                    PositionRes(rv, CellToWorld(spx, spy));
                    rv.sr.enabled = true;
                    ApplyResSprite(rv, "ash", "SE", 0);
                    SetResTint(rv, Color.white);
                    rv.sr.sortingOrder = 15000 + rv.id;
                    continue;
                }
                string side = (rv.dir == "SE" || rv.dir == "NE") ? "SE" : "SW";
                if (r.state == "stranded")
                {
                    if (rv.mode != "strand") { HideRes(rv); continue; }
                    if (viewTime >= rv.modeEnd) { HideRes(rv); continue; }
                    int ns = Mathf.Max(1, art.FrameCount(R7Art02Library.ResId(rv.charIdx, "ash", side)));
                    int fs = (int)((viewTime + rv.frameSeed) * 12.0) % ns;
                    ApplyResSprite(rv, "ash", side, fs);
                    float fade = Mathf.Clamp01(1f - (float)((viewTime - rv.modeStart) / Math.Max(0.05, rv.modeEnd - rv.modeStart)));
                    SetResTint(rv, new Color(1f, 1f, 1f, fade * 0.9f));
                    continue;
                }
                double px, py;
                sim.PosOf(r, simNow, out px, out py);
                Vector3 w = CellToWorld(px, py);
                PositionRes(rv, w);
                if (rv.mode == "death" || rv.mode == "purify" || rv.mode == "hit" || rv.mode == "strike")
                {
                    string st = rv.mode == "death" ? "death" : rv.mode == "purify" ? "purify" : rv.mode == "hit" ? "hit" : "attack";
                    int n = Mathf.Max(1, art.FrameCount(R7Art02Library.ResId(rv.charIdx, st, side)));
                    if (st == "hit") n = Mathf.Min(n, 3);
                    double dur = rv.mode == "hit" ? 0.25 : rv.mode == "strike" ? 0.22 : st == "death" ? 0.62 : 0.5;
                    float u = Mathf.Clamp01((float)((viewTime - rv.modeStart) / dur));
                    if (rv.mode == "strike")
                    {
                        int f = Mathf.Min(5, 3 + (int)(u * 3f));
                        ApplyResSprite(rv, "attack", side, f);
                    }
                    else
                    {
                        int f = rv.mode == "hit" ? Mathf.Min(n - 1, (int)((viewTime - rv.modeStart) * 12.0)) : Mathf.Min(n - 1, (int)(u * n));
                        ApplyResSprite(rv, st, side, f);
                    }
                    if (rv.mode == "purify") SetResTint(rv, new Color(1f, 0.95f, 0.82f, Mathf.Clamp01(1.3f - u)));
                    if (viewTime >= rv.modeEnd)
                    {
                        if (rv.mode == "death" || rv.mode == "purify") { HideRes(rv); continue; }
                        rv.mode = "idle"; rv.modeStart = viewTime; rv.modeEnd = viewTime + 1e6;
                    }
                    continue;
                }
                if (r.resolved)
                {
                    if (r.finalState == "dissipated" && viewTime < r.tResolved + 0.75)
                    {
                        rv.mode = "death"; rv.modeStart = r.tResolved; rv.modeEnd = r.tResolved + 0.62;
                    }
                    else { HideRes(rv); }
                    continue;
                }
                if (r.moving)
                {
                    if (r.fromCell >= 0 && r.toCell >= 0) rv.dir = DirFromCells(r.fromCell, r.toCell);
                    string d = rv.dir;
                    int n = Mathf.Max(1, art.FrameCount(R7Art02Library.ResId(rv.charIdx, "walk_ash", d)));
                    int f = (int)((viewTime - r.tMoveStart) * 12.0 + rv.id) % n;
                    if (f < 0) f += n;
                    ApplyResSprite(rv, "walk_ash", d, f);
                    float a = r.SpeedMultAt(simNow) < 0.9 ? 0.82f : 1f;
                    SetResTint(rv, new Color(0.86f * a, 0.9f * a, 1f, 1f));
                }
                else if (r.windingUp && rv.windupEnd > rv.windupStart)
                {
                    float p = Mathf.Clamp01((float)((simNow - rv.windupStart) / (rv.windupEnd - rv.windupStart)));
                    if (p < 1f)
                    {
                        int f = Mathf.Min(2, (int)(p * 3f));
                        ApplyResSprite(rv, "attack", side, f);
                    }
                    else
                    {
                        double after = simNow - rv.windupEnd;
                        int f = Mathf.Min(5, 3 + (int)(after / 0.07));
                        ApplyResSprite(rv, "attack", side, f);
                    }
                    SetResTint(rv, Color.white);
                }
                else
                {
                    int n = Mathf.Max(1, art.FrameCount(R7Art02Library.ResId(rv.charIdx, "ash", side)));
                    int f = (int)((viewTime + rv.frameSeed) * 12.0) % n;
                    ApplyResSprite(rv, "ash", side, f);
                    SetResTint(rv, Color.white);
                }
            }
        }

        void HideRes(ResView rv)
        {
            if (!rv.active) return;
            rv.active = false;
            if (rv.go != null) rv.go.SetActive(false);
            resViews.Remove(rv.id);
            resPool.Push(rv);
            activeResCount = Mathf.Max(0, activeResCount - 1);
        }

        void TickKira(double viewTime)
        {
            if (!R7Day10Flow.KiraAllowed || r72Opening || streetWatch)
            {
                if (kiraGo != null && kiraGo.activeSelf) kiraGo.SetActive(false);
                return;
            }
            if (kiraGo != null && !kiraGo.activeSelf) kiraGo.SetActive(true);
            if (kiraSr == null)
            {
                kiraGo = new GameObject("Kira"); kiraGo.transform.SetParent(rootKira, false);
                kiraSr = kiraGo.AddComponent<SpriteRenderer>();
                kiraSr.sortingLayerID = WorldLayer;
                kiraGo.transform.position = C2W(FountainCenterCell()) + new Vector3(0f, 0.12f, 0f);
            }
            string clip = R7Art02Library.KiraId(kiraClip);
            int n = Mathf.Max(1, art.FrameCount(clip));
            int f = (int)((viewTime - kiraStateT0) * 12.0) % n;
            if (f < 0) f += n;
            Sprite sp = art.Sprite(clip, f);
            if (sp != null) kiraSr.sprite = sp;
            kiraSr.sortingOrder = -(int)(kiraSr.bounds.min.y * 100f) + 30;
            kiraSr.color = kiraState == "exhausted" ? new Color(0.8f, 0.82f, 0.9f, 1f) : Color.white;
        }

        // ============================================================ fx

        FxView AcquireFx(int id)
        {
            FxView fx;
            if (fxPool.Count > 0) fx = fxPool.Pop();
            else
            {
                fx = new FxView();
                fx.go = new GameObject("Fx"); fx.go.transform.SetParent(rootFx, false);
                fx.sr = fx.go.AddComponent<SpriteRenderer>();
                fx.sr.sortingLayerID = WorldLayer;
                fxList.Add(fx);
            }
            fx.go.SetActive(true);
            fx.kind = 0; fx.clipA = null; fx.clipB = null; fx.clipC = null;
            fx.fps = 12f; fx.scale = 1f; fx.thickness = 0.05f; fx.radius = 0.5f;
            fx.t0 = 0; fx.t1 = 1e9; fx.t2 = 0; fx.arrived = false; fx.dead = false; fx.active = true; fx.dbgKind = 0;
            fx.color = Color.white; fx.from = Vector3.zero; fx.to = Vector3.zero;
            fx.order = int.MinValue;
            fx.sr.color = Color.white; fx.sr.transform.localScale = Vector3.one;
            fx.sr.transform.localRotation = Quaternion.identity;
            fxActive++;
            return fx;
        }

        FxView SpawnFx(int kind, Vector3 from, Vector3 to, double t0, double t1)
        {
            int id = nextFxId++;
            FxView fx = AcquireFx(id);
            fx.kind = kind; fx.from = from; fx.to = to; fx.t0 = t0; fx.t1 = t1;
            fx.go.transform.position = kind == 1 ? from : to;
            return fx;
        }

        void ReleaseFx(FxView fx)
        {
            if (!fx.active) return;
            fx.active = false; fx.dead = false;
            fxActive = Mathf.Max(0, fxActive - 1);
            if (fx.go != null) fx.go.SetActive(false);
            fxPool.Push(fx);
        }

        void SetFxSprite(FxView fx, string clipId, int frame, Color color)
        {
            Sprite sp = art.Sprite(clipId, frame);
            if (sp != null) fx.sr.sprite = sp;
            fx.sr.color = color;
        }

        void TickFx(double viewTime)
        {
            if (fxActive == 0) return;
            for (int fi = 0; fi < fxList.Count; fi++)
            {
                FxView fx = fxList[fi];
                if (!fx.active) continue;
                bool remove = false;
                float u = fx.t1 > fx.t0 ? Mathf.Clamp01((float)((viewTime - fx.t0) / (fx.t1 - fx.t0))) : 1f;
                switch (fx.kind)
                {
                    case 0: // one-shot clip (or finite looping clip with _loop_ in id)
                    {
                        string clip = fx.clipA;
                        int n = Mathf.Max(1, art.FrameCount(clip));
                        bool loopClip = clip != null && clip.Contains("_loop_");
                        bool loop = fx.t1 > 9000 || loopClip;
                        double elapsed = viewTime - fx.t0;
                        if (elapsed < 0) { fx.go.SetActive(false); break; }
                        fx.go.SetActive(true);
                        int f = loop ? (int)(elapsed * fx.fps) % n : Mathf.Min(n - 1, (int)(elapsed * fx.fps));
                        float alpha = 1f;
                        if (fx.t1 <= 9000) alpha = u < 0.75f ? 1f : Mathf.Clamp01(1f - (u - 0.75f) / 0.25f);
                        SetFxSprite(fx, clip, f, new Color(fx.color.r, fx.color.g, fx.color.b, fx.color.a * alpha));
                        fx.go.transform.localScale = Vector3.one * fx.scale;
                        fx.sr.sortingOrder = fx.order != int.MinValue ? fx.order : -(int)(fx.sr.bounds.min.y * 100f) + 25;
                        if (fx.t1 <= 9000 && viewTime >= fx.t1) remove = true;
                        break;
                    }
                    case 1: // travel projectile
                    {
                        fx.go.SetActive(true);
                        fx.go.transform.position = Vector3.Lerp(fx.from, fx.to, u);
                        int n = Mathf.Max(1, art.FrameCount(fx.clipA));
                        int f = (int)((viewTime - fx.t0) * fx.fps) % n;
                        SetFxSprite(fx, fx.clipA, f % n, Color.white);
                        fx.sr.sortingOrder = -(int)(fx.sr.bounds.min.y * 100f) + 35;
                        if (u >= 1f && !fx.arrived)
                        {
                            fx.arrived = true;
                            var hit = SpawnFx(0, fx.to, fx.to, viewTime, viewTime + 0.3);
                            hit.clipA = "d10_fx_bolthit_hit_NA"; hit.scale = 1f;
                            var flash = SpawnFx(0, fx.to, fx.to, viewTime, viewTime + 0.22);
                            flash.clipA = "d10_fx_hitflash_flash_NA"; flash.scale = 1f;
                            Sfx("projectile_hit", 0.08f, 0.55f, 1f);
                        }
                        if (viewTime >= fx.t1 + 0.05) remove = true;
                        break;
                    }
                    case 2: // beam
                    {
                        fx.go.SetActive(true);
                        Vector3 mid = (fx.from + fx.to) * 0.5f;
                        fx.go.transform.position = mid;
                        Vector3 d = fx.to - fx.from;
                        float len = d.magnitude;
                        float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
                        fx.sr.sprite = whiteSprite;
                        fx.go.transform.localScale = new Vector3(Mathf.Max(0.01f, len), fx.thickness, 1f);
                        fx.go.transform.localRotation = Quaternion.Euler(0f, 0f, ang);
                        float alpha = fx.color.a * Mathf.Sin(u * Mathf.PI);
                        fx.sr.color = new Color(fx.color.r, fx.color.g, fx.color.b, alpha);
                        fx.sr.sortingOrder = -(int)(fx.sr.bounds.min.y * 100f) + 20;
                        if (viewTime >= fx.t1) remove = true;
                        break;
                    }
                    case 3: // looping hold clip (ash drift, firering)
                    {
                        fx.go.SetActive(true);
                        if (viewTime < fx.t0) { fx.go.SetActive(false); break; }
                        int n = Mathf.Max(1, art.FrameCount(fx.clipA));
                        int f = (int)((viewTime - fx.t0) * fx.fps) % n;
                        SetFxSprite(fx, fx.clipA, f, fx.color);
                        fx.go.transform.localScale = Vector3.one * fx.scale;
                        fx.sr.sortingOrder = fx.dbgKind == 9 ? -(int)(fx.sr.bounds.min.y * 100f) + 28 : -(int)(fx.sr.bounds.min.y * 100f) - 10;
                        if (viewTime >= fx.t1) remove = true;
                        break;
                    }
                    case 4: // roots: grow -> hold -> fade
                    {
                        fx.go.SetActive(true);
                        if (viewTime < fx.t0 + 0.5)
                        {
                            int n = Mathf.Max(1, art.FrameCount(fx.clipA));
                            int f = Mathf.Min(n - 1, (int)((viewTime - fx.t0) * fx.fps));
                            SetFxSprite(fx, fx.clipA, f, Color.white);
                        }
                        else if (viewTime < fx.t1)
                        {
                            int n = Mathf.Max(1, art.FrameCount(fx.clipB));
                            int f = (int)((viewTime - fx.t0) * fx.fps) % n;
                            SetFxSprite(fx, fx.clipB, f, Color.white);
                        }
                        else if (viewTime < fx.t1 + 0.4)
                        {
                            int n = Mathf.Max(1, art.FrameCount(fx.clipC));
                            int f = Mathf.Min(n - 1, (int)((viewTime - fx.t1) * fx.fps));
                            SetFxSprite(fx, fx.clipC, f, new Color(1f, 1f, 1f, Mathf.Clamp01(1f - (float)((viewTime - fx.t1) / 0.4))));
                        }
                        else remove = true;
                        fx.sr.sortingOrder = -(int)(fx.sr.bounds.min.y * 100f) + 18;
                        break;
                    }
                    case 5: // lotus bloom -> fade
                    {
                        fx.go.SetActive(true);
                        if (viewTime < fx.t0 + 0.67f)
                        {
                            int n = Mathf.Max(1, art.FrameCount(fx.clipA));
                            int f = Mathf.Min(n - 1, (int)((viewTime - fx.t0) * fx.fps));
                            SetFxSprite(fx, fx.clipA, f, Color.white);
                        }
                        else if (viewTime < fx.t1)
                        {
                            int n = Mathf.Max(1, art.FrameCount(fx.clipB));
                            int f = Mathf.Min(n - 1, (int)((viewTime - fx.t0 - 0.67f) * fx.fps));
                            SetFxSprite(fx, fx.clipB, f, Color.white);
                        }
                        else remove = true;
                        fx.sr.sortingOrder = -(int)(fx.sr.bounds.min.y * 100f) + 22;
                        break;
                    }
                    case 6: // expanding ring at point
                    {
                        fx.go.SetActive(true);
                        fx.sr.sprite = ringSprite;
                        float p = Mathf.Clamp01((float)((viewTime - fx.t0) / Math.Max(0.05, fx.t1 - fx.t0)));
                        float r = fx.radius * Mathf.Lerp(0.25f, 1.15f, p);
                        fx.go.transform.position = fx.to;
                        fx.go.transform.localScale = new Vector3(r * 2f, r * 2f, 1f);
                        fx.sr.color = new Color(fx.color.r, fx.color.g, fx.color.b, fx.color.a * (1f - p));
                        fx.sr.sortingOrder = -(int)(fx.sr.bounds.min.y * 100f) + 15;
                        if (viewTime >= fx.t1) remove = true;
                        break;
                    }
                    case 7: // shield in -> hold -> out
                    {
                        fx.go.SetActive(true);
                        if (viewTime < fx.t0 + 0.5)
                        {
                            int n = Mathf.Max(1, art.FrameCount(fx.clipA));
                            int f = Mathf.Min(n - 1, (int)((viewTime - fx.t0) * fx.fps));
                            SetFxSprite(fx, fx.clipA, f, Color.white);
                            fx.go.transform.localScale = Vector3.one * 1.6f;
                        }
                        else if (viewTime < fx.t1)
                        {
                            int n = Mathf.Max(1, art.FrameCount(fx.clipB));
                            int f = (int)((viewTime - fx.t0) * fx.fps) % n;
                            SetFxSprite(fx, fx.clipB, f, Color.white);
                            fx.go.transform.localScale = Vector3.one * 1.6f;
                        }
                        else if (viewTime < fx.t1 + 0.35)
                        {
                            int n = Mathf.Max(1, art.FrameCount(fx.clipC));
                            int f = Mathf.Min(n - 1, (int)((viewTime - fx.t1) * fx.fps));
                            SetFxSprite(fx, fx.clipC, f, Color.white);
                            fx.go.transform.localScale = Vector3.one * 1.6f;
                        }
                        else remove = true;
                        fx.sr.sortingOrder = -(int)(fx.sr.bounds.min.y * 100f) + 24;
                        break;
                    }
                    case 8: // held ring aura (shield range)
                    {
                        fx.go.SetActive(true);
                        fx.sr.sprite = ringSprite;
                        fx.go.transform.position = fx.to;
                        fx.go.transform.localScale = new Vector3(fx.radius * 2f, fx.radius * 2f, 1f);
                        float fade = Mathf.Clamp01((float)((viewTime - fx.t0) / 0.4)) * Mathf.Clamp01((float)((fx.t1 - viewTime) / 0.4));
                        fx.sr.color = new Color(fx.color.r, fx.color.g, fx.color.b, fx.color.a * fade);
                        fx.sr.sortingOrder = -(int)(fx.sr.bounds.min.y * 100f) - 5;
                        if (viewTime >= fx.t1) remove = true;
                        break;
                    }
                    case 9: // Kira cast ring (Art01 4 frames)
                    {
                        if (viewTime < fx.t0) { fx.go.SetActive(false); break; }
                        fx.go.SetActive(true);
                        fx.go.transform.position = fx.to;
                        float p = Mathf.Clamp01((float)((viewTime - fx.t0) / Math.Max(0.05, fx.t1 - fx.t0)));
                        Sprite sp = worldArt != null ? worldArt.KiraCast(Mathf.Min(3, (int)(p * 4f))) : null;
                        if (sp != null) fx.sr.sprite = sp;
                        float sc = fx.radius > 0f ? fx.radius * 2f / 1.024f : 1f;
                        fx.go.transform.localScale = new Vector3(sc, sc, 1f);
                        float alpha = Mathf.Clamp01(p * 8f) * Mathf.Clamp01((1f - p) * 4f);
                        fx.sr.color = new Color(1f, 1f, 1f, alpha * 0.9f);
                        fx.sr.sortingOrder = -(int)(fx.sr.bounds.min.y * 100f) + 12;
                        if (viewTime >= fx.t1) remove = true;
                        break;
                    }
                    case 10: // ballistic debris dot
                    {
                        float dt = (float)(viewTime - fx.t0);
                        if (dt < 0f) { fx.go.SetActive(false); break; }
                        fx.go.SetActive(true);
                        float life = Mathf.Max(0.05f, (float)(fx.t1 - fx.t0));
                        float px = dt / life;
                        fx.go.transform.position = fx.from + fx.v0 * dt + new Vector3(0f, -4.6f * dt * dt, 0f);
                        fx.go.transform.localScale = new Vector3(fx.scale, fx.scale, 1f);
                        fx.go.transform.localRotation = Quaternion.Euler(0f, 0f, dt * 540f);
                        fx.sr.sprite = dotSprite;
                        fx.sr.color = new Color(fx.color.r, fx.color.g, fx.color.b, Mathf.Clamp01(1f - px * px));
                        fx.sr.sortingOrder = -(int)((fx.from.y - 0.6f) * 100f) + 32;
                        if (viewTime >= fx.t1) remove = true;
                        break;
                    }
                    case 11: // Art01 deco awaken -> glow -> trigger
                    {
                        if (viewTime < fx.t0) { fx.go.SetActive(false); break; }
                        fx.go.SetActive(true);
                        double el = viewTime - fx.t0, dur = Math.Max(0.05, fx.t1 - fx.t0);
                        string state; float alpha;
                        if (el < dur * 0.3) { state = "awaken"; alpha = (float)(el / (dur * 0.3)); }
                        else if (el < dur * 0.72) { state = "awaken_glow"; alpha = 1f; }
                        else { state = "trigger"; alpha = Mathf.Clamp01((float)((dur - el) / (dur * 0.28))); }
                        Sprite sp = worldArt != null ? worldArt.DecoSprite(fx.clipA, state) : null;
                        if (sp == null && worldArt != null) sp = worldArt.DecoSprite(fx.clipA, "awaken");
                        if (sp != null) fx.sr.sprite = sp;
                        fx.go.transform.position = fx.to;
                        fx.go.transform.localScale = Vector3.one;
                        fx.sr.color = new Color(1f, 1f, 1f, alpha);
                        fx.sr.sortingOrder = fx.dbgKind;
                        if (viewTime >= fx.t1) remove = true;
                        break;
                    }
                    case 12: // glass glint (procedural 4-ray star)
                    {
                        if (viewTime < fx.t0) { fx.go.SetActive(false); break; }
                        fx.go.SetActive(true);
                        float p = Mathf.Clamp01((float)(viewTime - fx.t0) / Mathf.Max(0.05f, (float)(fx.t1 - fx.t0)));
                        fx.sr.sprite = glintSprite;
                        fx.go.transform.position = fx.to;
                        float sc = fx.scale * (0.45f + 0.75f * Mathf.Sin(Mathf.Clamp01(p * 1.15f) * Mathf.PI));
                        fx.go.transform.localScale = new Vector3(sc, sc, 1f);
                        fx.go.transform.localRotation = Quaternion.Euler(0f, 0f, fx.thickness * 90f);
                        fx.sr.color = new Color(fx.color.r, fx.color.g, fx.color.b, fx.color.a * Mathf.Sin(p * Mathf.PI));
                        fx.sr.sortingOrder = fx.order != int.MinValue ? fx.order : -(int)(fx.sr.bounds.min.y * 100f) + 26;
                        if (viewTime >= fx.t1) remove = true;
                        break;
                    }
                }
                if (remove) fx.dead = true;
            }
            for (int fi = 0; fi < fxList.Count; fi++)
                if (fxList[fi].dead) ReleaseFx(fxList[fi]);
        }

        // ============================================================ buildings + fountain + env

        void TickBuildingViews(double viewTime)
        {
            foreach (var kv in buildingViews)
            {
                BuildingView v = kv.Value;
                bool flash = viewTime < v.flashUntil;
                if (v.destroyed)
                {
                    if (v.seqCollapse)
                    {
                        if (!v.collapseDone)
                        {
                            double el = viewTime - v.collapseStart;
                            if (el < 0) el = 0;
                            int idx = collapseSeq.IndexAt(v.seq, el);
                            bool atEnd = el >= v.seq.duration;
                            bool shown = atEnd ? SetSeqFrame(v, v.seq.LastIndex) : (idx == v.seqFrame || SetSeqFrame(v, idx));
                            if (v.seqFrame >= 0 && v.seqFirstFrameWaitMs < 0) v.seqFirstFrameWaitMs = Math.Max(0, (viewTime - v.collapseStart) * 1000.0);
                            double tickDt = lastSeqTickView >= 0 ? Math.Min(0.25, Math.Max(0, viewTime - lastSeqTickView)) : 0;
                            int want = atEnd ? v.seq.LastIndex : idx;
                            if (v.seqFrame != want)
                            {
                                if (tickDt > 0)
                                {
                                    SeqStallFrames++; SeqStallMs += tickDt * 1000.0;
                                    v.seqStallFrames++; v.seqStallMs += tickDt * 1000.0;
                                }
                                if (v.seqStallSince < 0) v.seqStallSince = viewTime;
                                double curStall = (viewTime - v.seqStallSince) * 1000.0;
                                if (curStall > SeqStallMaxMs) SeqStallMaxMs = curStall;
                                if (atEnd) collapseSeq.RequestFrame(v.seq, v.seq.LastIndex);
                            }
                            else v.seqStallSince = -1;
                            collapseSeq.Touch(v.seq, viewTime);
                            if (atEnd && shown && v.seqFrame == v.seq.LastIndex)
                            {
                                v.collapseDone = true;
                                v.artState = "ruin";
                                collapseSeq.ReleaseUser(v.seq);
                            }
                        }
                        continue;
                    }
                    if (!v.collapseDone)
                    {
                        float dur = Mathf.Max(0.05f, (float)(v.collapseEnd - v.collapseStart));
                        float p = Mathf.Clamp01((float)((viewTime - v.collapseStart) / dur));
                        if (!v.overlayGo.activeSelf) v.overlayGo.SetActive(true);
                        if (v.overlaySr.sprite == null && !v.fallbackDot) SetFallbackRuin(v, 0.9f);
                        if (v.fallbackDot)
                        {
                            v.overlaySr.color = new Color(0.32f, 0.27f, 0.24f, Mathf.Lerp(1f, 0.55f, p));
                        }
                        else
                        {
                            float e = p * p;
                            v.overlayGo.transform.position = CellToWorld(v.b.x, v.b.y);
                            v.overlayGo.transform.localRotation = Quaternion.Euler(0f, 0f, v.collapseTilt * e);
                            v.overlayGo.transform.localScale = new Vector3(1f + 0.04f * e, Mathf.Max(0.12f, 1f - 0.82f * e), 1f);
                            v.overlaySr.color = new Color(1f, 0.85f, 0.78f, 1f - 0.55f * p);
                        }
                        if (p >= 1f)
                        {
                            v.collapseDone = true;
                            string finalState = v.heart ? "wreckage" : "ruin";
                            v.artState = finalState;
                            if (!SetOverlaySprite(v, finalState))
                            {
                                if (!v.ruinMissingLogged)
                                {
                                    v.ruinMissingLogged = true;
                                    MissingRuinCount++;
                                    Debug.LogWarning("[R7Art01] missing ruin building=" + v.index + " rid=" + (v.rid ?? "") + " dir=" + v.dir + " id=" + v.b.id);
                                }
                                SetFallbackRuin(v, 0.95f);
                            }
                        }
                    }
                    else if (flash && v.overlaySr.sprite != null)
                    {
                        v.overlaySr.color = new Color(1f, 0.72f, 0.62f, v.overlaySr.color.a);
                    }
                    continue;
                }
                if (v.seq != null && v.seqWanted && collapseSeq != null)
                {
                    collapseSeq.Touch(v.seq, viewTime);
                    collapseSeq.RequestStep(v.seq, 2, 10);
                }
                if (v.seq == null && !v.heart && buildingArt != null && !string.IsNullOrEmpty(v.artState)
                    && v.artState != "intact" && v.artState != "wreckage"
                    && ((v.artState != "ruin" && v.artState != "ruin_smolder") || v.missingArt))
                {
                    bool activeNow = v.overlayGo.activeSelf && v.overlaySr.sprite != null && !v.fallbackDot;
                    if (!activeNow || v.missingArt || buildingArt.IsPending(v.rid, v.artState, v.dir))
                    {
                        if (SetOverlaySprite(v, v.artState, true)) { HideOriginals(v); v.missingArt = false; }
                    }
                }
                bool overlayVisible = v.overlayGo.activeSelf && v.overlaySr.sprite != null && !v.fallbackDot;
                if (overlayVisible)
                {
                    v.overlaySr.color = flash ? new Color(1f, 0.72f, 0.62f, 1f) : Color.white;
                }
                else if (!v.originalsHidden && v.renderers != null)
                {
                    for (int i = 0; i < v.renderers.Length; i++)
                    {
                        if (v.renderers[i] == null) continue;
                        v.renderers[i].color = flash ? new Color(1f, 0.72f, 0.62f, v.baseColors[i].a) : v.baseColors[i];
                    }
                }
            }
            if (buildingArt != null) buildingArt.PumpAsync(1);
            UpdateSeqPins();
            if (collapseSeq != null)
            {
                PreloadCollapseStep();
                bool burst = ActiveCollapseCount >= 8;
                collapseSeq.PumpAll(burst ? 6 : 4, 13.0);
                TrimSeqWindows(viewTime);
                collapseSeq.ExpireIdle(viewTime);
            }
            DrainPendingSpawns(lastSeqTickView >= 0 && viewTime <= lastSeqTickView + 1e-9);
            lastSeqTickView = viewTime;
            TickR9Visuals(viewTime);
        }

        void TickR9Visuals(double viewTime)
        {
            float dt = lastViewDtTime < 0f ? 0.016f : Mathf.Clamp((float)(viewTime - lastViewDtTime), 0f, 0.25f);
            lastViewDtTime = (float)viewTime;
            foreach (var kv in buildingViews)
            {
                BuildingView v = kv.Value;
                if (v == null || v.glowSr == null) continue;
                if (v.destroyed) v.glowFade = Mathf.Max(0f, v.glowFade - dt / 0.7f);
                float flick = 0.92f + 0.08f * Mathf.Sin((float)viewTime * 3.1f + v.index * 1.7f);
                float a = v.glowBase * v.glowFade * flick;
                Color c = v.glowSr.color;
                v.glowSr.color = new Color(c.r, c.g, c.b, a);
            }
        }

        // Persistent ground residuals for destroyed buildings (visual only; never touches layout or sim).
        void SpawnResiduals(BuildingView v, bool defer = false, double t = 0)
        {
            if (v.residualSpawned || rootResidual == null || dotSprite == null) return;
            v.residualSpawned = true;
            D10.SnapshotBuilding b = v.b;
            Vector3 c = CellToWorld(b.x + b.w * 0.5f, b.y + b.h * 0.5f);
            Vector3 wx = CellToWorld(b.x + b.w, b.y) - CellToWorld(b.x, b.y);
            Vector3 hy = CellToWorld(b.x, b.y + b.h) - CellToWorld(b.x, b.y);
            float wl = Mathf.Max(0.12f, wx.magnitude), hl = Mathf.Max(0.12f, hy.magnitude);
            float radius = Mathf.Max(wl, hl);
            var go = new GameObject("Residual_b" + v.index);
            go.transform.SetParent(rootResidual, false);
            go.transform.position = Vector3.zero;
            residualRoots.Add(go);
            var rng = new System.Random(v.index * 733 + 19);
            Vector3 fc = CellToWorld(snap.fx + snap.fw * 0.5f, snap.fy + snap.fh * 0.5f);
            Vector3 spill = fc - c; spill.z = 0f;
            if (spill.sqrMagnitude < 0.0001f) spill = new Vector3(0f, -1f, 0f);
            spill.Normalize();
            int baseOrder = OverlayOrder(b);
            int dotOrd = 0;
            Action<Transform, Vector3, float, float, float, Color, int> emit = (parent, pos, sx, sy, rot, col, order) =>
            {
                if (!defer) { AddResidualDot(parent, pos, sx, sy, rot, col, order); return; }
                double due = t + (dotOrd++) * 0.002;
                QueueSpawn(due, () => AddResidualDot(parent, pos, sx, sy, rot, col, order));
            };
            emit(go.transform, c + new Vector3(0f, -0.035f, 0f), wl * 1.12f, hl * 0.90f, 0f, new Color(0.09f, 0.10f, 0.14f, 0.30f), baseOrder - 3);
            emit(go.transform, c + new Vector3(0f, 0.01f, 0f), wl * 0.90f, hl * 0.68f, (float)(rng.NextDouble() - 0.5) * 16f, new Color(0.30f, 0.29f, 0.31f, 0.30f), baseOrder - 2);
            emit(go.transform, c + spill * radius * 0.10f + new Vector3(0f, 0.03f, 0f), wl * 0.62f, hl * 0.52f, (float)(rng.NextDouble() - 0.5) * 30f, new Color(0.62f, 0.59f, 0.57f, 0.22f), baseOrder - 2);
            float spillAng = Mathf.Atan2(spill.y, spill.x) * Mathf.Rad2Deg;
            for (int i = 0; i < 3; i++)
            {
                Vector3 p = c + spill * radius * (0.34f + 0.12f * i) + new Vector3((float)(rng.NextDouble() - 0.5) * 0.3f, (float)(rng.NextDouble() - 0.5) * 0.18f, 0f);
                emit(go.transform, p, wl * (0.46f + 0.08f * i), hl * 0.16f, spillAng + (float)(rng.NextDouble() - 0.5) * 18f, new Color(0.58f, 0.55f, 0.53f, 0.18f), baseOrder - 3);
            }
            Color[] cols =
            {
                new Color(0.72f, 0.40f, 0.28f, 0.88f), new Color(0.86f, 0.80f, 0.68f, 0.88f),
                new Color(0.45f, 0.31f, 0.22f, 0.88f), new Color(0.28f, 0.26f, 0.27f, 0.82f),
                new Color(0.62f, 0.36f, 0.30f, 0.85f),
            };
            float ang = Mathf.Atan2(hy.y, hy.x) * Mathf.Rad2Deg;
            for (int i = 0; i < 20; i++)
            {
                bool big = i < 5;
                float a = (float)(rng.NextDouble() * Mathf.PI * 2.0);
                float d = (float)Mathf.Sqrt((float)rng.NextDouble());
                Vector3 p = c + spill * radius * (0.10f + 0.16f * (float)rng.NextDouble()) + new Vector3(Mathf.Cos(a) * wl * 0.56f * d, Mathf.Sin(a) * hl * 0.46f * d, 0f);
                float sz = big ? 0.075f + (float)rng.NextDouble() * 0.06f : 0.022f + (float)rng.NextDouble() * 0.045f;
                Color col = cols[rng.Next(cols.Length)];
                col.a *= 0.75f + 0.25f * (float)rng.NextDouble();
                float rot = ang + (float)(rng.NextDouble() - 0.5) * 160f;
                int order = -(int)(p.y * 100f) + 5;
                emit(go.transform, p + new Vector3(0f, 0.015f, 0f), sz * (1f + (float)rng.NextDouble() * 0.8f), sz, rot, col, order);
            }
        }

        void AddResidualDot(Transform parent, Vector3 pos, float sx, float sy, float rotDeg, Color col, int order)
        {
            var go = new GameObject("d");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localRotation = Quaternion.Euler(0f, 0f, rotDeg);
            go.transform.localScale = new Vector3(Mathf.Max(0.01f, sx), Mathf.Max(0.01f, sy), 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = dotSprite;
            sr.sortingLayerID = WorldLayer;
            sr.sortingOrder = order;
            sr.color = col;
            residualSprites++;
        }

        readonly List<BuildingView> seqPreloadActive = new List<BuildingView>();
        int seqPreloadTurn;
        class PendingSpawn { public double due; public long seq; public Action spawn; }
        readonly List<PendingSpawn> pendingSpawns = new List<PendingSpawn>();
        int pendingSpawnHead; long pendingSpawnSeq; bool pendingSpawnDirty;
        double lastSeqTickView = -1;

        void QueueSpawn(double due, Action spawn)
        {
            pendingSpawns.Add(new PendingSpawn { due = due, seq = pendingSpawnSeq++, spawn = spawn });
            pendingSpawnDirty = true;
        }

        void ClearPendingSpawns()
        {
            pendingSpawns.Clear();
            pendingSpawnHead = 0;
            pendingSpawnDirty = false;
        }

        // Create fx/residual objects on a per-frame budget; they stay invisible until their own t0.
        void DrainPendingSpawns(bool injectTick = false)
        {
            if (pendingSpawnHead >= pendingSpawns.Count)
            {
                if (pendingSpawns.Count > 0) ClearPendingSpawns();
                return;
            }
            if (pendingSpawnDirty)
            {
                if (pendingSpawnHead > 0) { pendingSpawns.RemoveRange(0, pendingSpawnHead); pendingSpawnHead = 0; }
                pendingSpawns.Sort((a, b) => a.due != b.due ? a.due.CompareTo(b.due) : a.seq.CompareTo(b.seq));
                pendingSpawnDirty = false;
            }
            int budget = injectTick ? 20 : (ActiveCollapseCount >= 8 ? 72 : 36);
            while (pendingSpawnHead < pendingSpawns.Count && budget-- > 0)
            {
                PendingSpawn ps = pendingSpawns[pendingSpawnHead];
                pendingSpawns[pendingSpawnHead++] = null;
                if (ps != null && ps.spawn != null) ps.spawn();
            }
            if (pendingSpawnHead >= pendingSpawns.Count) ClearPendingSpawns();
            else if (pendingSpawnHead > 256)
            {
                pendingSpawns.RemoveRange(0, pendingSpawnHead);
                pendingSpawnHead = 0;
            }
        }
        public int SeqStallFrames { get; private set; }
        public double SeqStallMs { get; private set; }
        public double SeqStallMaxMs { get; private set; }

        public void ResetSeqPerfCounters()
        {
            SeqStallFrames = 0; SeqStallMs = 0; SeqStallMaxMs = 0;
        }

        public double CollapseFirstFrameWaitMs(int bi)
        {
            BuildingView v;
            return buildingViews.TryGetValue(bi, out v) ? v.seqFirstFrameWaitMs : -1;
        }

        public double CollapseStallMs(int bi)
        {
            BuildingView v;
            return buildingViews.TryGetValue(bi, out v) ? v.seqStallMs : -1;
        }

        // Round-robin one prefetch request per active collapse; lookahead windows drain decoders without bursts.
        void PreloadCollapseStep()
        {
            seqPreloadActive.Clear();
            foreach (var kv in buildingViews)
            {
                BuildingView v = kv.Value;
                if (v != null && v.seqCollapse && !v.collapseDone && v.seq != null) seqPreloadActive.Add(v);
            }
            int n = seqPreloadActive.Count;
            if (n == 0) return;
            int budget = 5, served = 0;
            for (int k = 0; k < n && budget > 0; k++)
            {
                BuildingView v = seqPreloadActive[(seqPreloadTurn + k) % n];
                int from = Math.Max(0, v.seqFrame + 1);
                if (collapseSeq.RequestOne(v.seq, from, from + 2) > 0) { budget--; served++; }
            }
            seqPreloadTurn = (seqPreloadTurn + Math.Max(1, served)) % n;
        }

        readonly HashSet<R7CollapseSequenceLibrary.Seq> seqPinSet = new HashSet<R7CollapseSequenceLibrary.Seq>();
        readonly HashSet<R7CollapseSequenceLibrary.Seq> seqAllSet = new HashSet<R7CollapseSequenceLibrary.Seq>();

        // Keep prefetched frames resident while any building of that sequence is still under attack.
        void UpdateSeqPins()
        {
            if (collapseSeq == null) return;
            seqPinSet.Clear(); seqAllSet.Clear();
            foreach (var kv in buildingViews)
            {
                BuildingView v = kv.Value;
                if (v == null || v.seq == null) continue;
                seqAllSet.Add(v.seq);
                if (v.seqCollapse && !v.collapseDone) seqPinSet.Add(v.seq);
                else if (!v.destroyed && v.seqWanted) seqPinSet.Add(v.seq);
            }
            foreach (var s in seqAllSet) collapseSeq.SetPinned(s, seqPinSet.Contains(s));
        }

        readonly Dictionary<R7CollapseSequenceLibrary.Seq, double> seqMinElapsed = new Dictionary<R7CollapseSequenceLibrary.Seq, double>();

        // Drop sequence frames behind the slowest active collapse of each sequence so only a small window stays resident.
        void TrimSeqWindows(double viewTime)
        {
            seqMinElapsed.Clear();
            foreach (var kv in buildingViews)
            {
                BuildingView v = kv.Value;
                if (v == null || !v.seqCollapse || v.collapseDone || v.seq == null) continue;
                double el = v.seqFrame >= 0 && v.seqFrame < v.seq.frames.Length ? v.seq.frames[v.seqFrame].t : 0.0;
                double cur;
                if (!seqMinElapsed.TryGetValue(v.seq, out cur) || el < cur) seqMinElapsed[v.seq] = el;
            }
            foreach (var kv in seqMinElapsed) collapseSeq.TrimBehind(kv.Key, kv.Value, 0.1);
        }

        public int ActiveCollapseCount
        {
            get
            {
                int n = 0;
                foreach (var kv in buildingViews) if (kv.Value.destroyed && !kv.Value.collapseDone) n++;
                return n;
            }
        }

        public int SequenceCollapseCount
        {
            get
            {
                int n = 0;
                foreach (var kv in buildingViews) if (kv.Value.seqCollapse) n++;
                return n;
            }
        }

        public float RemainingCollapseSeconds(double viewTime)
        {
            float rem = 0f;
            foreach (var kv in buildingViews)
            {
                BuildingView v = kv.Value;
                if (!v.destroyed || v.collapseDone) continue;
                float r = (float)(v.collapseEnd - viewTime);
                if (r > rem) rem = r;
            }
            return rem;
        }

        // 0 none, 1 sequence collapse active, 2 sequence collapse done, 3 old-effect collapse active, 4 old collapse done.
        public int CollapseFrameOf(int bi)
        {
            BuildingView v;
            return buildingViews.TryGetValue(bi, out v) ? v.seqFrame : -1;
        }

        public bool HasSequenceArt(int bi)
        {
            BuildingView v;
            return buildingViews.TryGetValue(bi, out v) && v.seq != null;
        }

        public string SeqDirOf(int bi)
        {
            BuildingView v;
            return buildingViews.TryGetValue(bi, out v) && v.seq != null ? v.seq.rid + "#" + v.seq.dir : "";
        }

        public string SeqVariantOf(int bi)
        {
            BuildingView v;
            return buildingViews.TryGetValue(bi, out v) ? v.seqVariant : "";
        }

        public float GlowAlphaOf(int bi)
        {
            BuildingView v;
            return buildingViews.TryGetValue(bi, out v) && v.glowSr != null ? v.glowSr.color.a : -1f;
        }

        public int ResidualCountOf(int bi)
        {
            BuildingView v;
            if (!buildingViews.TryGetValue(bi, out v) || !v.residualSpawned) return 0;
            foreach (GameObject g in residualRoots)
                if (g != null && g.name == "Residual_b" + bi) return g.transform.childCount;
            return 0;
        }

        // Preview-only daytime look for R9 evidence screenshots (not used in normal Day-10 flow).
        public void ApplyDayPreviewLook()
        {
            if (camRef == null) camRef = Camera.main;
            if (camRef != null && gradeRef == null) gradeRef = camRef.GetComponent<Day1ColorGrade>();
            if (gradeRef != null) gradeRef.SetProfile(0);
            Shader.SetGlobalFloat("_DayLightingOn", 0f);
            if (DayLighting.IslandSr != null) DayLighting.IslandSr.color = DayLighting.IslandBaseColor;
            if (DayLighting.OceanSr != null) DayLighting.OceanSr.color = DayLighting.OceanBaseColor;
            if (camRef != null && baseCamBgSet) camRef.backgroundColor = baseCamBg;
        }

        public bool CollapseOverlayIsIdentity(int bi)
        {
            BuildingView v;
            if (!buildingViews.TryGetValue(bi, out v) || v.overlayGo == null || !v.overlayGo.activeSelf) return false;
            Transform t = v.overlayGo.transform;
            return (t.localScale - Vector3.one).sqrMagnitude < 1e-6f && Quaternion.Angle(t.localRotation, Quaternion.identity) < 0.01f;
        }

        public int CollapseState(int bi)
        {
            BuildingView v;
            if (!buildingViews.TryGetValue(bi, out v) || !v.destroyed) return 0;
            if (v.seqCollapse) return v.collapseDone ? 2 : 1;
            return v.collapseDone ? 4 : 3;
        }

        public string CollapseDebug(int bi)
        {
            BuildingView v;
            if (!buildingViews.TryGetValue(bi, out v)) return "";
            string s = "rid=" + v.rid + " dir=" + v.dir + " seq=" + (v.seq != null ? "yes" : "no");
            if (v.destroyed)
            {
                s += " destroyed seqCollapse=" + v.seqCollapse + " done=" + v.collapseDone
                    + " start=" + v.collapseStart.ToString("0.###") + " end=" + v.collapseEnd.ToString("0.###")
                    + " frame=" + v.seqFrame + (v.seq != null ? "/" + v.seq.LastIndex : "")
                    + " scale=" + v.overlayGo.transform.localScale.ToString("0.###") + " rotZ=" + v.overlayGo.transform.localEulerAngles.z.ToString("0.##");
            }
            return s;
        }

        public Dictionary<string, object> CollapseReport()
        {
            var rep = new Dictionary<string, object>();
            if (collapseSeq != null)
            {
                foreach (var kv in collapseSeq.Report()) rep[kv.Key] = kv.Value;
            }
            int seqViews = 0, active = 0, done = 0, oldDone = 0;
            foreach (var kv in buildingViews)
            {
                BuildingView v = kv.Value;
                if (v.seq != null) seqViews++;
                if (v.seqCollapse && !v.collapseDone) active++;
                else if (v.seqCollapse && v.collapseDone) done++;
                else if (v.destroyed && v.collapseDone) oldDone++;
            }
            rep["sequenceBuildings"] = seqViews;
            rep["sequenceCollapsing"] = active;
            rep["sequenceCompleted"] = done;
            rep["oldCompleted"] = oldDone;
            rep["houseSeqA"] = houseSeqA;
            rep["houseSeqB"] = houseSeqB;
            rep["legacyCollapsed"] = legacyCollapseCount;
            rep["residualSprites"] = residualSprites;
            return rep;
        }

        void UpdateFountain(double viewTime)
        {
            if (fountainVisual == null) return;
            if (lastFlow < 0f)
            {
                lastFlow = 1f;
                fountainFlow = fountainPearl = fountainFlowTgt = fountainPearlTgt = 1f;
                fountainVisual.SetFlow(1f);
                fountainVisual.SetPearlLight(1f);
                lastTier = 0;
            }
            if (Mathf.Abs(fountainFlow - fountainFlowTgt) > 0.001f || Mathf.Abs(fountainPearl - fountainPearlTgt) > 0.001f)
            {
                float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 2.5f);
                fountainFlow = Mathf.Lerp(fountainFlow, fountainFlowTgt, k);
                fountainPearl = Mathf.Lerp(fountainPearl, fountainPearlTgt, k);
                fountainVisual.SetFlow(fountainFlow);
                fountainVisual.SetPearlLight(fountainPearl);
            }
        }

        void UpdateEnv(double viewTime, bool running)
        {
            if (lastEnvUpdate >= 0f && viewTime - lastEnvUpdate < 0.2) return;
            lastEnvUpdate = (float)viewTime;
            Camera cam = Camera.main;
            if (cam == null) return;
            if (battleLightOn) return;
            if (coldMode)
            {
                float kc = Mathf.Clamp01((float)viewTime / 100f);
                cam.backgroundColor = Color.Lerp(coldSky1, coldSky2, kc);
                return;
            }
            float k = Mathf.Clamp01((float)viewTime / 20f);
            Color skyAmber = new Color(0.32f, 0.26f, 0.30f, 1f);
            Color skyEmber = new Color(0.20f, 0.14f, 0.16f, 1f);
            cam.backgroundColor = Color.Lerp(skyAmber, skyEmber, k);
        }

        public List<Dictionary<string, object>> CameraVisibilityReport(float[] seconds, bool[] inCamDestroyed)
        {
            var list = new List<Dictionary<string, object>>();
            foreach (var kv in buildingViews)
            {
                BuildingView v = kv.Value;
                if (v == null || v.b == null) continue;
                int i = kv.Key;
                list.Add(new Dictionary<string, object>
                {
                    ["index"] = i, ["uid"] = v.b.uid, ["rid"] = v.rid ?? "", ["dir"] = v.dir ?? "",
                    ["styleId"] = v.b.styleId ?? "", ["baseId"] = v.b.baseId ?? "", ["kind"] = v.b.kind.ToString(),
                    ["rot"] = v.b.rot, ["isTrue"] = v.b.isTrue,
                    ["seqKey"] = v.seq != null ? v.seq.key : "", ["seqVariant"] = v.seqVariant ?? "",
                    ["destroyed"] = v.destroyed, ["destroyedAt"] = v.destroyed && v.collapseStart >= 0 ? Math.Round(v.collapseStart, 3) : -1.0,
                    ["visibleSeconds"] = seconds != null && i >= 0 && i < seconds.Length ? Math.Round(seconds[i], 3) : 0.0,
                    ["inCameraDestroyed"] = inCamDestroyed != null && i >= 0 && i < inCamDestroyed.Length && inCamDestroyed[i],
                });
            }
            list.Sort((a, b) => ((int)a["index"]).CompareTo((int)b["index"]));
            return list;
        }

        // Inspection entry hooks: reuse the real views, loaders and sequence player.
        void InspectResetView(BuildingView v)
        {
            if (v == null) return;
            if (v.seqCollapse && !v.collapseDone && v.seq != null && collapseSeq != null) collapseSeq.ReleaseUser(v.seq);
            v.destroyed = false; v.seqCollapse = false; v.collapseDone = false;
            v.seqWanted = false; v.seqFrame = -1; v.collapseStart = -1; v.collapseEnd = -1;
            v.artState = "intact"; v.missingArt = false; v.inspectLegacy = false;
            v.seqFirstFrameWaitMs = -1; v.seqStallFrames = 0; v.seqStallMs = 0; v.seqStallSince = -1;
            if (v.overlayGo != null) v.overlayGo.SetActive(false);
            if (v.overlaySr != null) v.overlaySr.sprite = null;
            if (v.originalsHidden) ShowOriginals(v);
            HouseView hv;
            if (houseViews.TryGetValue(v.index, out hv))
            {
                hv.warnOn = hv.openOn = hv.emptyOn = hv.openPending = hv.infected = hv.deferred = hv.r72Handled = false;
                hv.showWarnAt = hv.showOpenAt = hv.showEmptyAt = hv.forceOpenAt = -1f;
                hv.ghostVisible = true;
                if (hv.warnSr != null) hv.warnSr.enabled = false;
                if (hv.openSr != null) hv.openSr.enabled = false;
            }
        }

        public void InspectIsolate(int keep)
        {
            foreach (var kv in buildingViews)
            {
                BuildingView v = kv.Value;
                bool on = kv.Key == keep;
                if (v.inst != null) v.inst.gameObject.SetActive(on);
                if (!on && v.overlayGo != null) v.overlayGo.SetActive(false);
            }
        }

        public void InspectResetAll()
        {
            ClearPendingSpawns();
            foreach (var kv in buildingViews) InspectResetView(kv.Value);
        }

        public bool InspectApplyState(int bi, string state)
        {
            BuildingView v;
            if (!buildingViews.TryGetValue(bi, out v)) return false;
            InspectResetView(v);
            if (state == "normal") return true;
            HouseView hv;
            bool hasHouse = houseViews.TryGetValue(bi, out hv) && hv.hasVisual;
            if (state == "warn") { if (!hasHouse) return false; hv.showWarnAt = Time.unscaledTime - 0.01f; return true; }
            if (state == "open") { if (!hasHouse) return false; hv.forceOpenAt = Time.unscaledTime - 0.01f; return true; }
            if (state == "empty") { if (!hasHouse) return false; hv.showEmptyAt = Time.unscaledTime - 0.01f; return true; }
            double t = sim != null ? sim.now : Time.unscaledTime;
            if (state == "damaged" || state == "critical" || state == "ruin_smolder")
            {
                HandleEvent(new Dictionary<string, object> { { "type", "building_damage_stage" }, { "building", bi }, { "damageStage", state }, { "t", t } });
                return true;
            }
            if (state == "ruin")
            {
                if (v.seq != null && collapseSeq != null && collapseSeq.HasFrame(v.seq, v.seq.LastIndex))
                {
                    Sprite sp = collapseSeq.GetFrame(v.seq, v.seq.LastIndex, true);
                    if (sp != null)
                    {
                        HideOriginals(v);
                        v.overlaySr.sprite = sp; v.seqFrame = v.seq.LastIndex; v.collapseDone = true;
                        v.overlaySr.sortingLayerID = WorldLayer; v.overlaySr.sortingOrder = OverlayOrder(v.b);
                        v.overlaySr.color = Color.white;
                        v.overlayGo.transform.position = CellToWorld(v.b.x, v.b.y);
                        v.overlayGo.SetActive(true);
                        v.artState = "ruin";
                        return true;
                    }
                }
                HandleEvent(new Dictionary<string, object> { { "type", "building_damage_stage" }, { "building", bi }, { "damageStage", "ruin" }, { "t", t } });
                return true;
            }
            return false;
        }

        public bool InspectSetDir(int bi, string dir)
        {
            BuildingView v;
            if (!buildingViews.TryGetValue(bi, out v) || v.b == null) return false;
            InspectResetView(v);
            int bit = dir == "SW" ? 1 : 0;
            v.b.rot = (v.b.rot & ~1) | bit;
            if (v.inst != null)
            {
                R56Storefront st = v.inst.GetComponent<R56Storefront>();
                if (st != null) st.SetState(v.b.rot);
                else
                {
                    R55Orientable o = v.inst.GetComponent<R55Orientable>();
                    if (o != null) o.SetState(bit);
                }
            }
            if (v.inst != null)
            {
                SpriteRenderer[] all = v.inst.GetComponentsInChildren<SpriteRenderer>(true);
                v.renderers = all; v.baseColors = new Color[all.Length]; v.baseEnabled = new bool[all.Length];
                for (int i = 0; i < all.Length; i++) { v.baseColors[i] = all[i].color; v.baseEnabled[i] = all[i].enabled; }
            }
            v.dir = R7BuildingArtLibrary.DirectionFor(v.b);
            v.seq = ResolveSeq(v, v.b);
            HouseView hv;
            if (houseViews.TryGetValue(bi, out hv) && hv.hasVisual)
            {
                hv.dir = v.dir;
                Vector2[] doors;
                if (worldArt != null && worldArt.TryDoors(hv.key, v.dir, out doors))
                {
                    hv.doorWorlds = new Vector3[doors.Length];
                    for (int di = 0; di < doors.Length; di++) hv.doorWorlds[di] = hv.anchor + R7Art01World.DoorLocalOffset(doors[di]);
                    hv.door = doors[0];
                    hv.doorWorld = hv.doorWorlds[0];
                }
            }
            return true;
        }

        public bool InspectCollapse(int bi, bool legacy, double viewTime)
        {
            BuildingView v;
            if (!buildingViews.TryGetValue(bi, out v)) return false;
            InspectResetView(v);
            v.inspectLegacy = legacy;
            HandleEvent(new Dictionary<string, object> { { "type", "building_destroyed" }, { "building", bi }, { "t", viewTime }, { "collapseSeconds", 0.6 } });
            return v.destroyed;
        }

        public Vector3 InspectOverlayWorld(int bi)
        {
            BuildingView v;
            return buildingViews.TryGetValue(bi, out v) && v.overlayGo != null ? v.overlayGo.transform.position : Vector3.zero;
        }

        public int InspectColliderCount(int bi)
        {
            BuildingView v;
            if (!buildingViews.TryGetValue(bi, out v) || v.inst == null) return 0;
            int n = 0;
            foreach (var c in v.inst.GetComponentsInChildren<Collider2D>(true)) if (c != null && c.enabled && c.gameObject.activeInHierarchy) n++;
            return n;
        }

        public double InspectFrameTime(int bi, int idx)
        {
            BuildingView v;
            if (!buildingViews.TryGetValue(bi, out v) || v.seq == null || idx < 0 || idx >= v.seq.frames.Length) return -1;
            return v.seq.frames[idx].t;
        }

        public List<Dictionary<string, object>> InspectHouses()
        {
            var list = new List<Dictionary<string, object>>();
            foreach (var kv in houseViews)
            {
                HouseView hv = kv.Value;
                if (hv == null || !hv.hasVisual) continue;
                var doors = new List<object>();
                if (hv.doorWorlds != null)
                    foreach (Vector3 d in hv.doorWorlds) doors.Add(new List<object> { Math.Round(d.x, 4), Math.Round(d.y, 4) });
                list.Add(new Dictionary<string, object>
                {
                    ["index"] = hv.index, ["key"] = hv.key, ["dir"] = hv.dir,
                    ["anchor"] = new List<object> { Math.Round(hv.anchor.x, 4), Math.Round(hv.anchor.y, 4) },
                    ["doors"] = doors, ["doorWorld"] = new List<object> { Math.Round(hv.doorWorld.x, 4), Math.Round(hv.doorWorld.y, 4) },
                    ["warn"] = hv.warnOn, ["open"] = hv.openOn, ["empty"] = hv.emptyOn,
                    ["infected"] = hv.infected, ["ghostVisible"] = hv.ghostVisible, ["warnEnabled"] = hv.warnSr != null && hv.warnSr.enabled,
                    ["openEnabled"] = hv.openSr != null && hv.openSr.enabled, ["baseOrder"] = hv.baseOrder,
                });
            }
            list.Sort((a, b) => ((int)a["index"]).CompareTo((int)b["index"]));
            return list;
        }

        public List<Dictionary<string, object>> InspectResidentViews()
        {
            var list = new List<Dictionary<string, object>>();
            foreach (var kv in resViews)
            {
                ResView rv = kv.Value;
                if (rv == null || !rv.active) continue;
                D10.Monster m = sim != null && rv.id - 1 >= 0 && rv.id - 1 < sim.monsters.Count ? sim.monsters[rv.id - 1] : null;
                Vector3 pos = rv.go != null ? rv.go.transform.position : Vector3.zero;
                bool onRoad = false;
                int cell = m != null ? m.cell : -1;
                if (m != null && sim != null && sim.L != null && cell >= 0 && cell < sim.L.walkable.Length)
                    onRoad = sim.L.isRoad[cell];
                HouseView hv;
                bool hasHv = houseViews.TryGetValue(rv.house, out hv) && hv.hasVisual;
                Vector2 pc = WorldToCell(pos);
                int pflat = Mathf.FloorToInt(pc.x) + Mathf.FloorToInt(pc.y) * (sim != null && sim.L != null ? sim.L.W : 0);
                bool posOnRoad = false;
                if (m != null && sim != null && sim.L != null && pflat >= 0 && pflat < sim.L.isRoad.Length) posOnRoad = sim.L.isRoad[pflat];
                list.Add(new Dictionary<string, object>
                {
                    ["id"] = rv.id, ["house"] = rv.house, ["houseKey"] = hasHv ? hv.key : "", ["houseDir"] = hasHv ? hv.dir : "",
                    ["doorIdx"] = rv.doorIdx, ["seqInHouse"] = m != null ? m.seqInHouse : -1,
                    ["mode"] = rv.mode, ["ghost"] = rv.ghost, ["pos"] = new List<object> { Math.Round(pos.x, 4), Math.Round(pos.y, 4) },
                    ["posCell"] = new List<object> { Math.Round(pc.x, 3), Math.Round(pc.y, 3) },
                    ["from"] = new List<object> { Math.Round(rv.fromW.x, 4), Math.Round(rv.fromW.y, 4) },
                    ["to"] = new List<object> { Math.Round(rv.toW.x, 4), Math.Round(rv.toW.y, 4) },
                    ["monsterState"] = m != null ? m.state : "", ["cell"] = cell, ["onRoad"] = onRoad, ["posOnRoad"] = posOnRoad,
                    ["sprite"] = rv.sr != null && rv.sr.sprite != null ? rv.sr.sprite.name : "",
                    ["houseOpen"] = hasHv && hv.openOn, ["houseEmpty"] = hasHv && hv.emptyOn,
                    ["resolved"] = m != null && m.resolved, ["finalState"] = m != null ? m.finalState : "",
                    ["doorDistance"] = hasHv && hv.doorWorlds != null && hv.doorWorlds.Length > 0 && rv.doorIdx >= 0 && rv.doorIdx < hv.doorWorlds.Length
                        ? Math.Round(Vector3.Distance(pos, hv.doorWorlds[rv.doorIdx]), 4) : -1.0,
                });
            }
            list.Sort((a, b) => ((int)a["id"]).CompareTo((int)b["id"]));
            return list;
        }

        public Dictionary<string, object> InspectArtCounters()
        {
            var rep = new Dictionary<string, object>
            {
                ["fallbackRuinCount"] = FallbackRuinCount, ["missingDamageCount"] = MissingDamageCount, ["missingRuinCount"] = MissingRuinCount,
                ["art01MissingCount"] = buildingArt != null ? buildingArt.MissingCount : -1,
                ["art01LoadedSprites"] = buildingArt != null ? buildingArt.LoadedSprites : -1,
                ["art01LoadedTextures"] = buildingArt != null ? buildingArt.LoadedTextures : -1,
                ["art01TextureBytes"] = buildingArt != null ? buildingArt.LoadedTextureBytes : -1,
                ["sequenceCollapseCount"] = SequenceCollapseCount, ["activeCollapseCount"] = ActiveCollapseCount,
                ["collapseSeqLoadedTextures"] = collapseSeq != null ? collapseSeq.LoadedTextures : -1,
                ["collapseSeqLoadedBytes"] = collapseSeq != null ? collapseSeq.LoadedTextureBytes : -1,
                ["collapseSeqEvictions"] = collapseSeq != null ? collapseSeq.Evictions : -1,
                ["collapseSeqSyncFallbacks"] = collapseSeq != null ? collapseSeq.SyncFallbacks : -1,
            };
            return rep;
        }

        public Dictionary<string, object> InspectInfo(int bi, double viewTime)
        {
            BuildingView v;
            if (!buildingViews.TryGetValue(bi, out v)) return null;
            string rid = v.rid ?? "";
            string res = "";
            R7BuildingArtLibrary.BuildingArt ba;
            if (buildingArt != null && buildingArt.Buildings.TryGetValue(rid, out ba))
            {
                Dictionary<string, object> ds;
                if (ba.states.TryGetValue(v.dir, out ds) && ds != null)
                {
                    object sv;
                    if (ds.TryGetValue(v.artState, out sv) && sv is string) res = (string)sv;
                    else if (ds.TryGetValue("intact", out sv))
                    {
                        var io = sv as Dictionary<string, object>;
                        if (io != null && io.ContainsKey("source")) res = io["source"] as string ?? "";
                    }
                }
            }
            if (string.IsNullOrEmpty(res) && v.inst != null)
            {
                foreach (SpriteRenderer sr in v.inst.GetComponentsInChildren<SpriteRenderer>(true))
                    if (sr != null && sr.enabled && sr.sprite != null) { res = "原版资源:" + sr.sprite.name; break; }
            }
            int frame = v.seqFrame;
            double t = v.collapseStart >= 0 ? viewTime - v.collapseStart : 0;
            double dur = v.seq != null ? v.seq.duration : (v.collapseStart >= 0 ? v.collapseEnd - v.collapseStart : 0);
            if (v.seq != null && frame >= 0 && frame < v.seq.frames.Length) res = v.seq.frames[frame].path;
            float ppu = v.seq != null ? v.seq.ppu : 500f;
            float pvx = v.seq != null ? v.seq.pivotX : 0.5f;
            float pvy = v.seq != null ? v.seq.pivotY : 0.041667f;
            bool fallback = v.fallbackDot || v.missingArt;
            int seqLoaded = -1, seqBytes = 0;
            if (v.seq != null)
            {
                seqLoaded = v.seq.textures.Count;
                foreach (var tx in v.seq.textures.Values) if (tx != null) seqBytes += tx.width * tx.height * 4;
            }
            var cache = collapseSeq != null ? collapseSeq.Report() : new Dictionary<string, object>();
            HouseView hv;
            bool hasHouse = houseViews.TryGetValue(bi, out hv) && hv.hasVisual;
            return new Dictionary<string, object>
            {
                ["bi"] = bi, ["name"] = v.b != null ? v.b.name : "", ["cn"] = buildingArt != null ? buildingArt.CnName(rid) : rid,
                ["rid"] = rid, ["dir"] = v.dir, ["styleId"] = v.b != null ? v.b.styleId : "", ["baseId"] = v.b != null ? v.b.baseId : "",
                ["isTrue"] = v.b != null && v.b.isTrue, ["rot"] = v.b != null ? v.b.rot : 0,
                ["state"] = v.artState, ["resource"] = res, ["animation"] = v.seq != null ? v.seq.key : (v.seqVariant != "" ? v.seqVariant : ""),
                ["frame"] = frame, ["lastFrame"] = v.seq != null ? v.seq.LastIndex : -1,
                ["timestamp"] = Math.Round(t, 3), ["duration"] = Math.Round(dur, 3),
                ["ppu"] = ppu, ["pivotX"] = pvx, ["pivotY"] = pvy,
                ["fallback"] = fallback, ["fallbackCount"] = FallbackRuinCount, ["missingDamage"] = MissingDamageCount, ["missingRuin"] = MissingRuinCount,
                ["cacheTextures"] = cache.ContainsKey("loadedTextures") ? cache["loadedTextures"] : 0,
                ["cacheBytes"] = cache.ContainsKey("loadedTextureBytes") ? cache["loadedTextureBytes"] : 0L,
                ["cachePeakBytes"] = cache.ContainsKey("peakTextureBytes") ? cache["peakTextureBytes"] : 0L,
                ["totalLoads"] = cache.ContainsKey("totalLoads") ? cache["totalLoads"] : 0,
                ["evictions"] = cache.ContainsKey("evictions") ? cache["evictions"] : 0,
                ["seqLoaded"] = seqLoaded, ["seqBytes"] = seqBytes,
                ["hasHouse"] = hasHouse, ["houseKey"] = hasHouse ? hv.key : "",
                ["houseState"] = hasHouse ? (hv.emptyOn ? "empty" : hv.openOn ? "open" : hv.warnOn ? "warn" : "normal") : "",
                ["collapseState"] = CollapseState(bi), ["seqVariant"] = SeqVariantOf(bi),
                ["overlayActive"] = v.overlayGo != null && v.overlayGo.activeSelf,
                ["originalsHidden"] = v.originalsHidden,
                ["overlaySorting"] = v.overlaySr != null ? v.overlaySr.sortingOrder : 0,
                ["x"] = v.b != null ? v.b.x : 0, ["y"] = v.b != null ? v.b.y : 0, ["w"] = v.b != null ? v.b.w : 0, ["h"] = v.b != null ? v.b.h : 0,
            };
        }

        public void OnSimulationEnded()
        {
            if (fountainVisual != null) { fountainVisual.ClearOverrides(); }
        }

        public void CleanupForEnding()
        {
            ClearPendingSpawns();
            for (int i = 0; i < allRes.Count; i++) if (allRes[i].go != null) allRes[i].go.SetActive(false);
            for (int i = 0; i < fxList.Count; i++)
            {
                fxList[i].active = false; fxList[i].dead = false;
                if (fxList[i].go != null) fxList[i].go.SetActive(false);
            }
            fxPool.Clear(); fxActive = 0;
            foreach (var kv in marks) if (kv.Value != null) Destroy(kv.Value);
            marks.Clear(); markSr.Clear();
            if (kiraGo != null) kiraGo.SetActive(false);
            if (fountainVisual != null) { fountainVisual.ClearOverrides(); }
            for (int i = 0; i < residualRoots.Count; i++) if (residualRoots[i] != null) Destroy(residualRoots[i]);
            residualRoots.Clear();
            residualSprites = 0;
            foreach (var kv in buildingViews) if (kv.Value != null && kv.Value.glowSr != null) kv.Value.glowSr.color = new Color(1f, 0.8f, 0.5f, 0f);
            if (coldMode || battleLightOn)
            {
                battleLightOn = false;
                Shader.SetGlobalFloat("_DayLightingOn", coldOn0);
                Shader.SetGlobalColor("_DayLightTint", coldTint0);
                Shader.SetGlobalColor("_DayRimColor", coldRim0);
                Shader.SetGlobalFloat("_DayRimStrength", coldRimStr0);
                Shader.SetGlobalVector("_DayLightDir", coldDir0);
                Shader.SetGlobalVector("_R41SunDir", coldSunDir0);
                Shader.SetGlobalColor("_R41SunColor", coldSunColor0);
                Shader.SetGlobalFloat("_R41SunStrength", coldSunStr0);
                Shader.SetGlobalFloat("_R41SunElev", coldElev0);
                Shader.SetGlobalFloat("_R41Night", coldNight0);
                WindowGlow.GlobalStrength = coldWin0;
                if (coldIslandSr != null) coldIslandSr.color = coldIsland0;
                if (coldOceanSr != null) coldOceanSr.color = coldOcean0;
                coldMode = false;
            }
            Camera cam = Camera.main;
            if (cam != null)
            {
                var grade = cam.GetComponent<Day1ColorGrade>();
                if (grade != null) grade.SetProfile(0);
                if (baseCamBgSet) cam.backgroundColor = baseCamBg;
            }
        }

        void OnDestroy()
        {
            ClearPendingSpawns();
            if (art != null) art.Dispose();
            if (buildingArt != null) buildingArt.Dispose();
            if (collapseSeq != null) collapseSeq.Dispose();
            if (worldArt != null) worldArt.Dispose();
            for (int i = 0; i < decoFxList.Count; i++)
                if (decoFxList[i] != null && decoFxList[i].go != null) Destroy(decoFxList[i].go);
            if (rootHouses != null) Destroy(rootHouses.gameObject);
            if (rootResidual != null) Destroy(rootResidual.gameObject);
            if (dotTex != null) Destroy(dotTex);
            if (ringTex != null) Destroy(ringTex);
            if (whiteTex != null) Destroy(whiteTex);
            if (glintTex != null) Destroy(glintTex);
        }
    }
}
