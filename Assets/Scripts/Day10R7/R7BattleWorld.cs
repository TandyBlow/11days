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
            public bool ghost, active;
            public string mode = "walk", dir = "SE";
            public double modeStart, modeEnd;
            public double windupStart, windupEnd;
            public float frameSeed;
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
            public Vector3 from, to;
            public Color color = Color.white;
            public int dbgKind;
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
            public string artState = "intact";
            public float flashUntil = -1f;
            public double collapseStart = -1, collapseEnd = -1;
            public bool collapseDone, destroyed;
            public float collapseTilt;
        }

        public R7Art02Library art;
        public R7BuildingArtLibrary buildingArt;
        int WorldLayer;
        public R55FountainVisual fountainVisual;
        public int ActiveResidentViews => activeResCount;
        public int ActiveFxCount => fxActive;
        public int Art01LoadedSprites => buildingArt != null ? buildingArt.LoadedSprites : 0;
        public int Art01LoadedTextures => buildingArt != null ? buildingArt.LoadedTextures : 0;
        public long Art01TextureBytes => buildingArt != null ? buildingArt.LoadedTextureBytes : 0;
        public int Art01MissingCount => buildingArt != null ? buildingArt.MissingCount : 0;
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
        Transform rootRes, rootFx, rootMarks, rootKira, rootBuildings;
        readonly Dictionary<int, BuildingView> buildingViews = new Dictionary<int, BuildingView>();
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
        Sprite dotSprite, ringSprite, whiteSprite;
        Texture2D dotTex, ringTex, whiteTex;
        // fountain state
        float lastFlow = -1f; int lastTier = -1;
        Dictionary<string, float> sfxAt = new Dictionary<string, float>();
        int decoAwakenCount, shopAwakenCount;
        float lastEnvUpdate = -1f;
        Color baseCamBg;
        bool baseCamBgSet;

        public void Initialize(R7BattleController c, D10.Snapshot s, D10.DestroySimulation m, D10.Day10Config k)
        {
            ctrl = c; snap = s; sim = m; cfg = k;
            WorldLayer = SortingLayer.NameToID("Building");
            art = new R7Art02Library();
            if (!art.Loaded) Debug.LogWarning("[R7] Art02 manifest not loaded: " + art.LoadError);
            buildingArt = new R7BuildingArtLibrary();
            if (!buildingArt.ManifestLoaded) Debug.LogWarning("[R7] Art01 manifest not loaded: " + buildingArt.Note);
            InitGrid();
            BuildSprites();
            rootBuildings = new GameObject("R7_Buildings").transform; rootBuildings.SetParent(transform, false);
            rootRes = new GameObject("R7_Residents").transform; rootRes.SetParent(transform, false);
            rootFx = new GameObject("R7_Fx").transform; rootFx.SetParent(transform, false);
            rootMarks = new GameObject("R7_Marks").transform; rootMarks.SetParent(transform, false);
            rootKira = new GameObject("R7_Kira").transform; rootKira.SetParent(transform, false);
            var cam = Camera.main;
            if (cam != null)
            {
                baseCamBg = cam.backgroundColor; baseCamBgSet = true;
                var grade = cam.GetComponent<Day1ColorGrade>();
                if (grade != null) grade.SetProfile(2);
            }
            if (AudioManager.Instance != null) AudioManager.Instance.BeginFinale();
            EnsureFountainVisual();
            if (fountainVisual != null) { fountainVisual.SetFlow(1f); fountainVisual.SetPearlLight(1f); }
            BuildBuildingViews();
            var cov = buildingArt.Coverage(snap);
            Debug.Log("[R7] art01 manifest=" + buildingArt.ManifestLoaded + " assets=" + buildingArt.AssetsPresent + " targets=" + cov["targets"] + " bound=" + cov["bound"] + " unbound=" + cov["unbound"] + " views=" + buildingViews.Count);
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
                v.rid = buildingArt.ResolveRid(b.styleId, b.uid, b.baseId);
                v.dir = R7BuildingArtLibrary.DirectionFor(b);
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
            }
        }

        int OverlayOrder(D10.SnapshotBuilding b)
        {
            Vector3 anchor = CellToWorld(b.x, b.y);
            return -(int)(anchor.y * 100f) + 4;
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
            rep["buildingViews"] = buildingViews.Count;
            return rep;
        }

        public string BuildingDebugInfo(int bi)
        {
            BuildingView v;
            if (!buildingViews.TryGetValue(bi, out v)) return "";
            string s = "rid=" + (string.IsNullOrEmpty(v.rid) ? "-" : v.rid) + " " + v.dir + " art=" + v.artState;
            if (v.destroyed) s += v.collapseDone ? " ruin" : " collapsing";
            if (v.missingArt) s += " missingArt";
            if (v.fallbackDot) s += " fallback";
            if (v.inst == null) s += " noSceneInst";
            return s;
        }

        void HideOriginals(BuildingView v)
        {
            if (v.renderers == null || v.originalsHidden) return;
            for (int i = 0; i < v.renderers.Length; i++)
            {
                if (v.renderers[i] == null) continue;
                v.renderers[i].enabled = false;
                v.renderers[i].color = v.baseColors[i];
            }
            v.originalsHidden = true;
        }

        void ShowOriginals(BuildingView v)
        {
            if (v.renderers == null || !v.originalsHidden) return;
            for (int i = 0; i < v.renderers.Length; i++)
            {
                if (v.renderers[i] == null) continue;
                v.renderers[i].enabled = v.baseEnabled[i];
                v.renderers[i].color = v.baseColors[i];
            }
            v.originalsHidden = false;
        }

        bool SetOverlaySprite(BuildingView v, string state)
        {
            if (buildingArt == null || string.IsNullOrEmpty(v.rid)) return false;
            Sprite sp = buildingArt.Sprite(v.rid, state, v.dir);
            if (sp == null)
            {
                buildingArt.ReportMissing(v.rid, state, v.dir);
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
            Vector2 c = HouseCenterCell(house);
            if (state == "infected")
            {
                int fid = nextFxId++;
                FxView fx = AcquireFx(fid);
                fx.kind = 3; fx.clipA = R7Art02Library.FxId("ash_drift"); fx.dbgKind = 9;
                fx.t0 = t; fx.t1 = 99999; fx.scale = 1f;
                fx.from = C2W(c); fx.to = fx.from;
                SetFxSprite(fx, fx.clipA, 0, new Color(1f, 1f, 1f, 0.75f));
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
            rv.id = id; rv.house = house; rv.active = true; rv.ghost = true;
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

        void OnOnset(Dictionary<string, object> e, double t)
        {
            int id = D10.Json.Int(e, "id", -1), house = D10.Json.Int(e, "house", -1);
            if (id < 0) return;
            ResView rv = GetOrCreateRes(id, house);
            rv.ghost = true; rv.mode = "onset"; rv.modeStart = t;
            rv.modeEnd = D10.Json.Num(e, "t1", t + 0.5);
            rv.dir = (id & 1) == 0 ? "SE" : "SW";
            PositionRes(rv, C2W(HouseCenterCell(house)));
        }

        void OnAsh(Dictionary<string, object> e, double t)
        {
            int id = D10.Json.Int(e, "id", -1), house = D10.Json.Int(e, "house", -1);
            if (id < 0) return;
            ResView rv = GetOrCreateRes(id, house);
            rv.ghost = true; rv.mode = "ash"; rv.modeStart = t; rv.modeEnd = t + 1e6;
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
        }

        void OnWindup(Dictionary<string, object> e, double t)
        {
            int id = D10.Json.Int(e, "id", -1);
            ResView rv;
            if (id < 0 || !resViews.TryGetValue(id, out rv)) return;
            rv.windupStart = t;
            rv.windupEnd = D10.Json.Num(e, "end", t + cfg.windupSeconds);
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
            if (buildingViews.TryGetValue(bi, out v)) v.flashUntil = (float)t + 0.14f;
            var flash = SpawnFx(0, C2W(hitCell), C2W(hitCell), t, t + 0.3f);
            flash.clipA = R7Art02Library.FxId("hitflash"); flash.scale = 1.5f;
            var ring = SpawnFx(6, C2W(hitCell), C2W(hitCell), t, t + 0.45f);
            ring.color = new Color(1f, 0.42f, 0.25f, 0.65f); ring.radius = 0.2f;
            AddDebugLine(sc, bc, new Color(1f, 0.3f, 0.2f, 0.8f), t + 1.2);
            Sfx("monster_attack", 0.12f, 0.75f, 0.9f + (id % 3) * 0.06f);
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
                if (v.originalsHidden) ShowOriginals(v);
                v.overlayGo.SetActive(false);
                v.overlaySr.sprite = null;
                return;
            }
            string artState = v.heart ? (stage == "damaged" ? "cracked" : "critical") : stage;
            if (SetOverlaySprite(v, artState))
            {
                HideOriginals(v);
                v.missingArt = false;
            }
            else
            {
                v.missingArt = true;
                if (v.originalsHidden) ShowOriginals(v);
            }
            v.flashUntil = (float)t + 0.1f;
            if (!string.IsNullOrEmpty(cause) && cause == "repair") Sfx("hit", 0.2f, 0.25f, 1.35f);
        }

        void OnBuildingDestroyed(Dictionary<string, object> e, double t)
        {
            int bi = D10.Json.Int(e, "building", -1);
            BuildingView v;
            if (bi < 0 || !buildingViews.TryGetValue(bi, out v) || v.destroyed) return;
            double evDur = D10.Json.Num(e, "collapseSeconds", 0.6);
            float artDur = buildingArt != null && !string.IsNullOrEmpty(v.rid) ? buildingArt.CollapseDuration(v.rid) : 0f;
            float dur = Mathf.Clamp(artDur > 0.05f ? artDur : (float)evDur, 0.35f, 2.6f);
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
            Vector3 c = CellToWorld(v.b.x + v.b.w * 0.5f, v.b.y + v.b.h * 0.5f);
            var dust = SpawnFx(0, c, c, t + 0.1, t + 0.1 + Mathf.Min(1.5f, dur + 0.5f));
            dust.clipA = R7Art02Library.FxId("dust_dissolve"); dust.scale = v.heart ? 2.6f : Mathf.Clamp(v.b.w * 0.55f, 0.9f, 1.8f);
            dust.color = new Color(0.78f, 0.74f, 0.68f, 0.9f);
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

        public void Tick(double viewTime, double simNow, bool running, float speed, int events)
        {
            EnsureFountainVisual();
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
            rv.sr.sortingOrder = -(int)(rv.sr.bounds.min.y * 100f) + 6;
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
                    Vector3 gw = C2W(HouseCenterCell(rv.house));
                    PositionRes(rv, gw);
                    if (rv.mode == "onset")
                    {
                        int n = Mathf.Max(1, art.FrameCount(R7Art02Library.ResId(rv.charIdx, "onset", rv.dir)));
                        double dur = Math.Max(0.05, rv.modeEnd - rv.modeStart);
                        float u = Mathf.Clamp01((float)((viewTime - rv.modeStart) / dur));
                        ApplyResSprite(rv, "onset", rv.dir, Mathf.Min(n - 1, (int)(u * n)));
                        SetResTint(rv, new Color(1f, 1f, 1f, 0.85f));
                        if (viewTime >= rv.modeEnd)
                        {
                            rv.mode = "ash"; rv.modeStart = rv.modeEnd;
                            rv.modeEnd = rv.modeStart + 1e6;
                        }
                    }
                    else
                    {
                        int n = Mathf.Max(1, art.FrameCount(R7Art02Library.ResId(rv.charIdx, "ash", rv.dir == "SE" || rv.dir == "NE" ? "SE" : "SW")));
                        int f = (int)((viewTime + rv.frameSeed) * 12.0) % n;
                        ApplyResSprite(rv, "ash", rv.dir == "SE" || rv.dir == "NE" ? "SE" : "SW", f);
                        SetResTint(rv, new Color(1f, 1f, 1f, 0.9f));
                    }
                    continue;
                }
                int idx = rv.id - 1;
                if (idx < 0 || idx >= sim.monsters.Count) { HideRes(rv); continue; }
                D10.Monster r = sim.monsters[idx];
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
                        fx.sr.sortingOrder = -(int)(fx.sr.bounds.min.y * 100f) + 25;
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
                            if (!SetOverlaySprite(v, finalState)) SetFallbackRuin(v, 0.95f);
                        }
                    }
                    else if (flash && v.overlaySr.sprite != null)
                    {
                        v.overlaySr.color = new Color(1f, 0.72f, 0.62f, v.overlaySr.color.a);
                    }
                    continue;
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
        }

        void UpdateFountain(double viewTime)
        {
            if (fountainVisual == null) return;
            if (lastFlow < 0f)
            {
                lastFlow = 1f;
                fountainVisual.SetFlow(1f);
                fountainVisual.SetPearlLight(1f);
                lastTier = 0;
            }
        }

        void UpdateEnv(double viewTime, bool running)
        {
            if (lastEnvUpdate >= 0f && viewTime - lastEnvUpdate < 0.2) return;
            lastEnvUpdate = (float)viewTime;
            Camera cam = Camera.main;
            if (cam == null) return;
            float k = Mathf.Clamp01((float)viewTime / 20f);
            Color skyAmber = new Color(0.32f, 0.26f, 0.30f, 1f);
            Color skyEmber = new Color(0.20f, 0.14f, 0.16f, 1f);
            cam.backgroundColor = Color.Lerp(skyAmber, skyEmber, k);
        }

        public void OnSimulationEnded()
        {
            if (fountainVisual != null) { fountainVisual.ClearOverrides(); }
        }

        public void CleanupForEnding()
        {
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
            if (art != null) art.Dispose();
            if (buildingArt != null) buildingArt.Dispose();
            if (dotTex != null) Destroy(dotTex);
            if (ringTex != null) Destroy(ringTex);
            if (whiteTex != null) Destroy(whiteTex);
        }
    }
}
