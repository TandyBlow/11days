using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using D10 = Day10;

namespace Day10R7
{
    // Stable entry for Art01 building damage/collapse sprites (fixed Art01.1 manifest; Art01.2 reuses the same root).
    // Phase A3 core emits no building damage events, so this validates bindings and reports coverage only.
    public class R7BuildingArtLibrary
    {
        public const string ManifestResource = "Day10R7/art01_manifest";
        public const string DefaultAssetSubdir = "Day10R7/Art01";
        public const string SourceCommit = "82ab7d6776b1853a1640f9cd968bfdbdb8078e7a";
        public static readonly string[] ContractEventTypes =
        {
            "building_hit", "building_damage_stage", "building_destroyed",
            "building_collapse_end", "ocean_heart_destroyed", "battle_end",
        };

        public class BuildingArt
        {
            public string rid, kind, cn;
            public float pivotX = 0.5f, pivotY = 0.041667f;
            public float collapseDuration;
            public int sizeW, sizeH;
            public readonly Dictionary<string, Dictionary<string, object>> states = new Dictionary<string, Dictionary<string, object>>();
        }

        public bool ManifestLoaded { get; private set; }
        public bool AssetsPresent { get; private set; }
        public string Note { get; private set; }
        public string AssetRoot { get; private set; }
        public readonly Dictionary<string, BuildingArt> Buildings = new Dictionary<string, BuildingArt>();
        public readonly Dictionary<string, object> StateMap = new Dictionary<string, object>();
        public readonly HashSet<string> MissingKeys = new HashSet<string>();
        public int MissingCount { get; private set; }
        readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
        readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
        class AsyncArt { public byte[] pixels; public int w, h; public bool ok; public double ms; }
        readonly Dictionary<string, Task<AsyncArt>> asyncJobs = new Dictionary<string, Task<AsyncArt>>();
        static readonly SemaphoreSlim AsyncGate = new SemaphoreSlim(2);
        public int PendingCount => asyncJobs.Count;
        public int AsyncUploads { get; private set; }
        public int SyncLoads { get; private set; }
        public double AsyncUploadMsTotal { get; private set; }
        public double AsyncUploadMsMax { get; private set; }

        // Off-main-thread prefetch of an Art01 PNG; Sprite()/TrySprite() consumes it.
        public void Prefetch(string rid, string state, string dir)
        {
            string rel = SpritePath(rid, state, dir);
            if (string.IsNullOrEmpty(rel)) return;
            string key = rid + "#" + state + "#" + dir;
            if (sprites.ContainsKey(key) || string.IsNullOrEmpty(rid) || string.IsNullOrEmpty(state)) return;
            string path = FullPath(rid, state, dir);
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
            if (textures.ContainsKey(path) || asyncJobs.ContainsKey(path)) return;
            asyncJobs[path] = Task.Run(() =>
            {
                var j = new AsyncArt();
                var sw = System.Diagnostics.Stopwatch.StartNew();
                AsyncGate.Wait();
                try
                {
                    byte[] bytes = File.ReadAllBytes(path);
                    int w, h;
                    byte[] px = R7CollapseSequenceLibrary.DecodePng(bytes, out w, out h);
                    if (px != null) { j.pixels = px; j.w = w; j.h = h; j.ok = true; }
                }
                catch { }
                finally { AsyncGate.Release(); }
                j.ms = sw.Elapsed.TotalMilliseconds;
                return j;
            });
        }

        public bool IsPending(string rid, string state, string dir)
        {
            string path = FullPath(rid, state, dir);
            return !string.IsNullOrEmpty(path) && asyncJobs.ContainsKey(path);
        }

        bool PumpOne(string path)
        {
            Task<AsyncArt> job;
            if (!asyncJobs.TryGetValue(path, out job) || !job.IsCompleted) return false;
            asyncJobs.Remove(path);
            AsyncArt a = null;
            try { a = job.Result; } catch { }
            if (a == null || !a.ok) return false;
            try
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                Texture2D tex = new Texture2D(a.w, a.h, TextureFormat.RGBA32, false);
                tex.LoadRawTextureData(a.pixels);
                tex.Apply(false, false);
                sw.Stop();
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.filterMode = FilterMode.Bilinear;
                tex.name = Path.GetFileNameWithoutExtension(path);
                textures[path] = tex;
                AsyncUploads++;
                AsyncUploadMsTotal += sw.Elapsed.TotalMilliseconds;
                if (sw.Elapsed.TotalMilliseconds > AsyncUploadMsMax) AsyncUploadMsMax = sw.Elapsed.TotalMilliseconds;
                return true;
            }
            catch { return false; }
        }

        // Upload at most maxUploads finished decodes (main thread, bounded per call).
        public int PumpAsync(int maxUploads = 1)
        {
            if (maxUploads <= 0 || asyncJobs.Count == 0) return 0;
            int done = 0;
            var keys = new List<string>(asyncJobs.Keys);
            for (int i = 0; i < keys.Count && done < maxUploads; i++)
            {
                Task<AsyncArt> job = asyncJobs[keys[i]];
                if (!job.IsCompleted) continue;
                PumpOne(keys[i]);
                done++;
            }
            return done;
        }
        public int LoadedSprites => sprites.Count;
        public int LoadedTextures => textures.Count;
        public long LoadedTextureBytes
        {
            get
            {
                long n = 0;
                foreach (var kv in textures) if (kv.Value != null) n += (long)kv.Value.width * kv.Value.height * 4L;
                return n;
            }
        }

        public R7BuildingArtLibrary(string manifestResource = ManifestResource, string assetSubdir = DefaultAssetSubdir)
        {
            AssetRoot = Path.Combine(Application.streamingAssetsPath, assetSubdir);
            TextAsset ta = Resources.Load<TextAsset>(manifestResource);
            if (ta == null)
            {
                Note = "art01 manifest resource missing: " + manifestResource;
                return;
            }
            Dictionary<string, object> root;
            try { root = D10.Json.Parse(ta.text) as Dictionary<string, object>; }
            catch (Exception e) { Note = "art01 manifest parse failed: " + e.Message; return; }
            if (root == null) { Note = "art01 manifest empty"; return; }
            var sm = root.ContainsKey("stateMap") ? root["stateMap"] as Dictionary<string, object> : null;
            if (sm != null) foreach (var kv in sm) StateMap[kv.Key] = kv.Value;
            var bs = root.ContainsKey("buildings") ? root["buildings"] as Dictionary<string, object> : null;
            if (bs != null)
            {
                foreach (var kv in bs)
                {
                    var bd = kv.Value as Dictionary<string, object>;
                    if (bd == null) continue;
                    var art = new BuildingArt
                    {
                        rid = kv.Key, kind = D10.Json.Str(bd, "kind", ""), cn = D10.Json.Str(bd, "cn", ""),
                    };
                    var anchors = bd.ContainsKey("anchors") ? bd["anchors"] as Dictionary<string, object> : null;
                    if (anchors != null)
                    {
                        var gp = anchors.ContainsKey("ground") ? anchors["ground"] as List<object> : null;
                        if (gp != null && gp.Count >= 2)
                        {
                            art.pivotX = Convert.ToSingle(gp[0]); art.pivotY = Convert.ToSingle(gp[1]);
                        }
                        var fc = anchors.ContainsKey("footprintCells") ? anchors["footprintCells"] as List<object> : null;
                        if (fc != null && fc.Count >= 2)
                        {
                            art.sizeW = Convert.ToInt32(fc[0]); art.sizeH = Convert.ToInt32(fc[1]);
                        }
                    }
                    var col = bd.ContainsKey("collapse") ? bd["collapse"] as Dictionary<string, object> : null;
                    if (col != null) art.collapseDuration = (float)D10.Json.Num(col, "duration", 0);
                    var states = bd.ContainsKey("states") ? bd["states"] as Dictionary<string, object> : null;
                    if (states != null)
                    {
                        foreach (var dkv in states)
                        {
                            var dirStates = dkv.Value as Dictionary<string, object>;
                            if (dirStates != null) art.states[dkv.Key] = dirStates;
                        }
                    }
                    Buildings[kv.Key] = art;
                }
            }
            ManifestLoaded = Buildings.Count > 0;
            string eval = Path.Combine(AssetRoot, "assets_destruction");
            AssetsPresent = Directory.Exists(eval);
            Note = AssetsPresent
                ? "art01 sprites present (fixed Art01.1 package)"
                : "art01 manifest bound; sprites not bundled";
        }

        public static bool IsContractEvent(string type)
        {
            return Array.IndexOf(ContractEventTypes, type) >= 0;
        }

        public static string StableSkinForBase(string baseId, long uid)
        {
            if (string.IsNullOrEmpty(baseId)) return null;
            int count = 0;
            foreach (R6SkinCatalog.Def d in R6SkinCatalog.Defs)
                if (d.baseId == baseId) count++;
            if (count == 0) return null;
            long idx = uid % count;
            if (idx < 0) idx += count;
            int seen = 0;
            foreach (R6SkinCatalog.Def d in R6SkinCatalog.Defs)
            {
                if (d.baseId != baseId) continue;
                if (seen == idx) return d.id;
                seen++;
            }
            return null;
        }

        public string ResolveRid(string styleId, long uid = 0, string baseId = null)
        {
            string rid = ResolveSkin(styleId, uid);
            if (!string.IsNullOrEmpty(rid)) return rid;
            string skin = StableSkinForBase(baseId, uid);
            if (!string.IsNullOrEmpty(skin)) return ResolveSkin(skin, uid);
            return null;
        }

        // Base ids whose R56 visual skin list lives under a different manifest key.
        static readonly Dictionary<string, string> StateMapAlias = new Dictionary<string, string>
        {
            { "fish_shop", "r56_fish_shop" },
            { "flower_shop", "r56_flower_shop" },
            // 旧住宅基础 ID 借同占地/同类 Art01 受损图，行型差异留待美术重制
            { "stilt_house", "r59_shell_cottage" },
            { "row_house", "r59_color_terrace" },
        };

        string ResolveSkin(string styleId, long uid)
        {
            if (string.IsNullOrEmpty(styleId)) return null;
            object v;
            if (!StateMap.TryGetValue(styleId, out v))
            {
                string alias;
                if (StateMapAlias.TryGetValue(styleId, out alias)) StateMap.TryGetValue(alias, out v);
            }
            if (v == null) return null;
            string s = v as string;
            if (s != null) return s;
            var list = v as List<object>;
            if (list != null && list.Count > 0)
            {
                long idx = uid % list.Count;
                if (idx < 0) idx += list.Count;
                return list[(int)idx] as string;
            }
            return null;
        }

        public static string DirectionFor(D10.SnapshotBuilding b)
        {
            if (b == null) return "SE";
            string id = !string.IsNullOrEmpty(b.baseId) ? b.baseId : b.defId;
            if (b.defId == "heart_of_sea" || id == "heart_of_sea") return "NA";
            return (b.rot & 1) == 0 ? "SE" : "SW";
        }

        // Returns the manifest-relative file for a state, or null for intact (existing building sprite) / unknown.
        public string SpritePath(string rid, string state, string dir)
        {
            BuildingArt art;
            if (string.IsNullOrEmpty(rid) || !Buildings.TryGetValue(rid, out art)) return null;
            if (string.IsNullOrEmpty(state) || state == "intact") return null;
            Dictionary<string, object> dirStates;
            if (!art.states.TryGetValue(dir ?? "SE", out dirStates)) return null;
            object refObj;
            if (!dirStates.TryGetValue(state, out refObj)) return null;
            string rel = refObj as string;
            if (string.IsNullOrEmpty(rel)) return null;
            return rel;
        }

        public string FullPath(string rid, string state, string dir)
        {
            string rel = SpritePath(rid, state, dir);
            if (string.IsNullOrEmpty(rel)) return null;
            string sub = rel.StartsWith("assets_destruction/", StringComparison.Ordinal)
                ? rel.Substring("assets_destruction/".Length) : rel;
            return Path.Combine(AssetRoot, "assets_destruction", sub.Replace('/', Path.DirectorySeparatorChar));
        }

        public bool HasSprite(string rid, string state, string dir)
        {
            string p = FullPath(rid, state, dir);
            return !string.IsNullOrEmpty(p) && File.Exists(p);
        }

        public float CollapseDuration(string rid)
        {
            BuildingArt art;
            if (!string.IsNullOrEmpty(rid) && Buildings.TryGetValue(rid, out art) && art.collapseDuration > 0f) return art.collapseDuration;
            return 0.6f;
        }

        public string CnName(string rid)
        {
            BuildingArt art;
            return !string.IsNullOrEmpty(rid) && Buildings.TryGetValue(rid, out art) ? art.cn : (rid ?? "");
        }

        public Sprite Sprite(string rid, string state, string dir)
        {
            string rel = SpritePath(rid, state, dir);
            if (string.IsNullOrEmpty(rel)) return null;
            string key = rid + "#" + state + "#" + dir;
            Sprite sp;
            if (sprites.TryGetValue(key, out sp)) return sp;
            string path = FullPath(rid, state, dir);
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
            Texture2D tex;
            if (!textures.TryGetValue(path, out tex))
            {
                if (asyncJobs.ContainsKey(path))
                {
                    // 预取仍在解码时不要丢弃任务转同步读取，交给逐帧重试
                    if (!PumpOne(path)) return null;
                    textures.TryGetValue(path, out tex);
                }
            }
            if (tex == null)
            {
                try
                {
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    tex.LoadImage(File.ReadAllBytes(path), false);
                    sw.Stop();
                    if (sw.ElapsedMilliseconds > 25) Debug.Log("[R7Art01] load ms=" + sw.ElapsedMilliseconds + " " + Path.GetFileName(path));
                    tex.wrapMode = TextureWrapMode.Clamp;
                    tex.filterMode = FilterMode.Bilinear;
                    tex.name = Path.GetFileNameWithoutExtension(path);
                    textures[path] = tex;
                    SyncLoads++;
                }
                catch (Exception e) { Debug.LogWarning("[R7Art01] load failed " + path + ": " + e.Message); return null; }
            }
            return MakeSprite(rid, key, tex, dir);
        }

        // Non-blocking variant for per-frame retry: only returns a sprite if the prefetched job finished.
        public Sprite TrySprite(string rid, string state, string dir)
        {
            string rel = SpritePath(rid, state, dir);
            if (string.IsNullOrEmpty(rel)) return null;
            string key = rid + "#" + state + "#" + dir;
            Sprite sp;
            if (sprites.TryGetValue(key, out sp)) return sp;
            string path = FullPath(rid, state, dir);
            if (string.IsNullOrEmpty(path)) return null;
            Texture2D tex;
            if (!textures.TryGetValue(path, out tex))
            {
                if (!asyncJobs.ContainsKey(path) || !PumpOne(path)) return null;
                if (!textures.TryGetValue(path, out tex)) return null;
            }
            return MakeSprite(rid, key, tex, dir);
        }

        Sprite MakeSprite(string rid, string key, Texture2D tex, string dir)
        {
            Sprite raw;
            BuildingArt art;
            float px = 0.5f, py = 0.041667f;
            if (Buildings.TryGetValue(rid, out art)) { px = art.pivotX; py = art.pivotY; }
            raw = UnityEngine.Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(px, py), 500f, 0, SpriteMeshType.FullRect);
            Sprite sp = R114VisualFit.FitSprite(raw, rid, dir == "SW" ? 1 : 0, 1f);
            sp.name = key;
            if (sp != raw) { if (Application.isPlaying) UnityEngine.Object.Destroy(raw); else UnityEngine.Object.DestroyImmediate(raw); }
            sprites[key] = sp;
            return sp;
        }

        public Dictionary<string, object> AsyncStats()
        {
            return new Dictionary<string, object>
            {
                ["asyncUploads"] = AsyncUploads, ["syncLoads"] = SyncLoads, ["pending"] = asyncJobs.Count,
                ["uploadTotalMs"] = Math.Round(AsyncUploadMsTotal, 1), ["uploadMaxMs"] = Math.Round(AsyncUploadMsMax, 2),
            };
        }

        public void Dispose()
        {
            asyncJobs.Clear();
            bool play = Application.isPlaying;
            foreach (var kv in sprites) if (kv.Value != null) { if (play) UnityEngine.Object.Destroy(kv.Value); else UnityEngine.Object.DestroyImmediate(kv.Value); }
            foreach (var kv in textures) if (kv.Value != null) { if (play) UnityEngine.Object.Destroy(kv.Value); else UnityEngine.Object.DestroyImmediate(kv.Value); }
            sprites.Clear();
            textures.Clear();
        }

        // Coverage of snapshot attackable-looking buildings against the Art01 manifest (no events needed).
        public Dictionary<string, object> Coverage(D10.Snapshot snap)
        {
            int targets = 0, bound = 0, unbound = 0, sprites = 0, missing = 0;
            var unboundIds = new List<object>();
            if (snap != null && snap.buildings != null)
            {
                foreach (D10.SnapshotBuilding b in snap.buildings)
                {
                    bool isTarget = b.kind == D10.BuildingKind.Residence || b.kind == D10.BuildingKind.Shop
                        || b.baseId == "heart_of_sea" || b.defId == "heart_of_sea";
                    if (!isTarget) continue;
                    targets++;
                    string rid = ResolveRid(b.styleId, b.uid, b.baseId);
                    if (string.IsNullOrEmpty(rid))
                    {
                        unbound++;
                        string key = string.IsNullOrEmpty(b.styleId) ? b.defId : b.styleId;
                        if (!unboundIds.Contains(key)) unboundIds.Add(key);
                        continue;
                    }
                    bound++;
                    string dir = DirectionFor(b);
                    string[] states = b.baseId == "heart_of_sea" || b.defId == "heart_of_sea"
                        ? new[] { "cracked", "critical", "wreckage" } : new[] { "damaged", "critical", "ruin", "ruin_smolder" };
                    foreach (string st in states)
                    {
                        string rel = SpritePath(rid, st, dir);
                        if (string.IsNullOrEmpty(rel)) { missing++; continue; }
                        string p = FullPath(rid, st, dir);
                        if (!string.IsNullOrEmpty(p) && File.Exists(p)) sprites++;
                        else if (!AssetsPresent) missing++;
                    }
                }
            }
            var d = new Dictionary<string, object>
            {
                ["manifestLoaded"] = ManifestLoaded, ["assetsPresent"] = AssetsPresent,
                ["manifestBuildings"] = Buildings.Count, ["targets"] = targets,
                ["bound"] = bound, ["unbound"] = unbound, ["unboundIds"] = unboundIds,
                ["spritesFound"] = sprites, ["missingSpriteRefs"] = missing,
                ["sourceCommit"] = SourceCommit, ["note"] = Note,
            };
            return d;
        }

        public void ReportMissing(string rid, string state, string dir)
        {
            string key = (rid ?? "?") + ":" + (state ?? "?") + ":" + (dir ?? "?");
            if (MissingKeys.Add(key)) MissingCount++;
        }
    }
}
