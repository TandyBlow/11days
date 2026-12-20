using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using D10 = Day10;

namespace Day10R7
{
    // Art03 3D pre-rendered collapse sequences for R60 shops (non-uniform keyframe timing, lazy shared textures).
    public class R7CollapseSequenceLibrary
    {
        public const string ManifestResource = "Day10R7/collapse_manifest";
        public const string DefaultAssetSubdir = "Day10R7/Art03";

        public class Frame { public int index; public double t, duration; public string path; }

        public class Seq
        {
            public string rid, dir, key;
            public float ppu = 500f, pivotX = 0.5f, pivotY = 0.041667f;
            public double duration = 2.9;
            public Frame[] frames;
            public bool[] loaded;
            public readonly Dictionary<int, Texture2D> textures = new Dictionary<int, Texture2D>();
            public readonly Dictionary<int, Sprite> sprites = new Dictionary<int, Sprite>();
            public int users;
            public double lastTouch;
            public bool firstFramePresent;
            public int LastIndex { get { return frames.Length - 1; } }
        }

        public bool ManifestLoaded { get; private set; }
        public string Note { get; private set; }
        public string AssetRoot { get; private set; }
        readonly Dictionary<string, Seq> seqs = new Dictionary<string, Seq>();
        public int SequenceCount { get { return seqs.Count; } }
        public int LoadedTextures { get { int n = 0; foreach (var s in seqs.Values) n += s.textures.Count; return n; } }
        public long LoadedTextureBytes
        {
            get
            {
                long n = 0;
                foreach (var s in seqs.Values)
                    foreach (var t in s.textures.Values) if (t != null) n += (long)t.width * t.height * 4L;
                return n;
            }
        }
        public int PeakTextures { get; private set; }
        public long PeakTextureBytes { get; private set; }
        public int TotalLoads { get; private set; }
        public double TotalLoadMs { get; private set; }
        public double LastLoadMs { get; private set; }
        public double MaxLoadMs { get; private set; }
        public int Evictions { get; private set; }
        // Per-phase counters for the perf scenario (BeginPhase resets only these).
        public int PhaseLoads { get; private set; }
        public double PhaseLoadMs { get; private set; }
        public double PhaseMaxLoadMs { get; private set; }
        public int PhaseEvictions { get; private set; }
        public int PhasePeakTextures { get; private set; }
        public long PhasePeakBytes { get; private set; }

        public void BeginPhase()
        {
            PhaseLoads = 0; PhaseLoadMs = 0; PhaseMaxLoadMs = 0; PhaseEvictions = 0;
            PhasePeakTextures = LoadedTextures; PhasePeakBytes = LoadedTextureBytes;
        }

        public R7CollapseSequenceLibrary(string manifestResource = ManifestResource, string assetSubdir = DefaultAssetSubdir)
        {
            AssetRoot = Path.Combine(Application.streamingAssetsPath, assetSubdir);
            TextAsset ta = Resources.Load<TextAsset>(manifestResource);
            if (ta == null) { Note = "collapse manifest missing: " + manifestResource; return; }
            Dictionary<string, object> root;
            try { root = D10.Json.Parse(ta.text) as Dictionary<string, object>; }
            catch (Exception e) { Note = "collapse manifest parse failed: " + e.Message; return; }
            if (root == null) { Note = "collapse manifest empty"; return; }
            var all = root.ContainsKey("sequences") ? root["sequences"] as Dictionary<string, object> : null;
            if (all == null) { Note = "collapse manifest has no sequences"; return; }
            foreach (var kv in all)
            {
                var dirs = kv.Value as Dictionary<string, object>;
                if (dirs == null) continue;
                foreach (var dk in dirs)
                {
                    var sd = dk.Value as Dictionary<string, object>;
                    if (sd == null) continue;
                    var seq = new Seq { rid = kv.Key, dir = dk.Key, key = kv.Key + "#" + dk.Key };
                    seq.ppu = (float)D10.Json.Num(sd, "ppu", 500.0);
                    seq.duration = D10.Json.Num(sd, "durationSeconds", 2.9);
                    var piv = sd.ContainsKey("pivot") ? D10.Json.Arr(sd["pivot"]) : null;
                    if (piv != null && piv.Count >= 2)
                    {
                        seq.pivotX = (float)Convert.ToDouble(piv[0]);
                        seq.pivotY = (float)Convert.ToDouble(piv[1]);
                    }
                    var fr = sd.ContainsKey("frames") ? D10.Json.Arr(sd["frames"]) : null;
                    var list = new List<Frame>();
                    if (fr != null)
                    {
                        foreach (object fo in fr)
                        {
                            var fd = fo as Dictionary<string, object>;
                            if (fd == null) continue;
                            string rel = D10.Json.Str(fd, "file", "");
                            if (string.IsNullOrEmpty(rel)) continue;
                            list.Add(new Frame
                            {
                                index = list.Count,
                                t = D10.Json.Num(fd, "t", 0.0),
                                duration = D10.Json.Num(fd, "duration", 0.0),
                                path = Path.Combine(AssetRoot, rel.Replace('/', Path.DirectorySeparatorChar)),
                            });
                        }
                    }
                    if (list.Count == 0) continue;
                    seq.frames = list.ToArray();
                    seq.loaded = new bool[list.Count];
                    seq.firstFramePresent = File.Exists(seq.frames[0].path);
                    seqs[seq.key] = seq;
                }
            }
            ManifestLoaded = seqs.Count > 0;
            Note = ManifestLoaded ? "art03 collapse sequences: " + seqs.Count : "collapse manifest has no usable sequences";
        }

        public Seq Find(string rid, string dir)
        {
            if (string.IsNullOrEmpty(rid) || string.IsNullOrEmpty(dir)) return null;
            Seq s;
            if (!seqs.TryGetValue(rid + "#" + dir, out s)) return null;
            return s.firstFramePresent ? s : null;
        }

        public bool HasFrame(Seq s, int idx)
        {
            return s != null && idx >= 0 && idx < s.frames.Length && File.Exists(s.frames[idx].path);
        }

        // Non-uniform hold: the displayed keyframe is the last one whose time <= elapsed.
        public int IndexAt(Seq s, double elapsed)
        {
            int n = s.frames.Length;
            for (int i = n - 1; i > 0; i--)
                if (elapsed + 1e-9 >= s.frames[i].t) return i;
            return 0;
        }

        public Sprite GetFrame(Seq s, int idx)
        {
            if (s == null) return null;
            if (idx < 0) idx = 0;
            if (idx > s.LastIndex) idx = s.LastIndex;
            Sprite sp;
            if (s.sprites.TryGetValue(idx, out sp)) return sp;
            if (s.loaded[idx]) return null;
            Load(s, idx);
            return s.sprites.TryGetValue(idx, out sp) ? sp : null;
        }

        bool Load(Seq s, int idx)
        {
            s.loaded[idx] = true;
            string path = s.frames[idx].path;
            if (!File.Exists(path)) { Note = "frame missing: " + path; return false; }
            try
            {
                var sw = Stopwatch.StartNew();
                Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!tex.LoadImage(File.ReadAllBytes(path), false))
                {
                    Kill(tex);
                    return false;
                }
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.filterMode = FilterMode.Bilinear;
                tex.name = "art03_" + s.key + "_" + idx;
                Sprite sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(s.pivotX, s.pivotY), s.ppu, 0, SpriteMeshType.FullRect);
                sp.name = tex.name;
                s.textures[idx] = tex;
                s.sprites[idx] = sp;
                sw.Stop();
                LastLoadMs = sw.Elapsed.TotalMilliseconds;
                TotalLoadMs += LastLoadMs;
                TotalLoads++;
                if (LastLoadMs > MaxLoadMs) MaxLoadMs = LastLoadMs;
                PhaseLoads++;
                PhaseLoadMs += LastLoadMs;
                if (LastLoadMs > PhaseMaxLoadMs) PhaseMaxLoadMs = LastLoadMs;
                long bytes = LoadedTextureBytes;
                if (bytes > PeakTextureBytes) PeakTextureBytes = bytes;
                if (bytes > PhasePeakBytes) PhasePeakBytes = bytes;
                int count = LoadedTextures;
                if (count > PeakTextures) PeakTextures = count;
                if (count > PhasePeakTextures) PhasePeakTextures = count;
                return true;
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogWarning("[R7Art03] load failed " + path + ": " + e.Message);
                return false;
            }
        }

        // Ensure the playing frame and the next `ahead` frames are loaded (synchronous, at most `ahead`+1 loads).
        public int EnsureWindow(Seq s, int from, int ahead)
        {
            if (s == null) return 0;
            int loadedNow = 0;
            int to = Math.Min(s.LastIndex, from + Math.Max(0, ahead));
            for (int i = Math.Max(0, from); i <= to; i++)
                if (!s.loaded[i] && Load(s, i)) loadedNow++;
            return loadedNow;
        }

        // Load at most one missing frame in [from..to]; caller spreads loads across frames.
        public int PreloadOne(Seq s, int from, int to)
        {
            if (s == null) return 0;
            int b = Math.Min(s.LastIndex, to);
            for (int i = Math.Max(0, from); i <= b; i++)
            {
                if (s.loaded[i]) continue;
                Load(s, i);
                return 1;
            }
            return 0;
        }

        // Drip preload from frame 0, capped so repeated hits never pull the whole sequence into memory.
        public int PreloadStep(Seq s, int maxLoads, int cap = int.MaxValue)
        {
            if (s == null || maxLoads <= 0) return 0;
            int loadedNow = 0;
            int n = Math.Min(s.frames.Length, cap);
            for (int i = 0; i < n && loadedNow < maxLoads; i++)
            {
                if (s.loaded[i]) continue;
                Load(s, i);
                loadedNow++;
            }
            return loadedNow;
        }

        public void Touch(Seq s, double viewTime) { if (s != null) s.lastTouch = viewTime; }

        public void AddUser(Seq s) { if (s != null) s.users++; }

        public void ReleaseUser(Seq s)
        {
            if (s == null) return;
            s.users = Math.Max(0, s.users - 1);
            if (s.users == 0) EvictNonFinal(s);
        }

        public void EvictNonFinal(Seq s)
        {
            if (s == null) return;
            int last = s.LastIndex;
            for (int i = 0; i < last; i++) Release(s, i);
        }

        // Evict frames that finished before the slowest active user of this sequence caught up.
        public int TrimBehind(Seq s, double minElapsed, double behind = 0.1)
        {
            if (s == null || minElapsed <= 0.0) return 0;
            double cut = minElapsed - behind;
            int last = s.LastIndex, n = 0;
            for (int i = 0; i < last; i++)
            {
                if (!s.textures.ContainsKey(i)) continue;
                if (s.frames[i].t + s.frames[i].duration >= cut) continue;
                if (Release(s, i)) n++;
            }
            return n;
        }

        bool Release(Seq s, int idx)
        {
            Texture2D tex;
            bool had = s.textures.TryGetValue(idx, out tex);
            Sprite sp;
            if (s.sprites.TryGetValue(idx, out sp)) { if (sp != null) Kill(sp); s.sprites.Remove(idx); }
            if (!had) return false;
            if (tex != null) Kill(tex);
            s.textures.Remove(idx);
            s.loaded[idx] = false;
            Evictions++;
            PhaseEvictions++;
            return true;
        }

        public void ExpireIdle(double viewTime, double idle = 8.0)
        {
            foreach (var s in seqs.Values)
            {
                if (s.users > 0 || s.textures.Count == 0) continue;
                if (viewTime - s.lastTouch < idle) continue;
                if (s.textures.Count == 1 && s.textures.ContainsKey(s.LastIndex)) continue;
                EvictNonFinal(s);
            }
        }

        static void Kill(UnityEngine.Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(o);
            else UnityEngine.Object.DestroyImmediate(o);
        }

        public void Dispose()
        {
            foreach (var s in seqs.Values)
            {
                foreach (var kv in s.sprites) if (kv.Value != null) Kill(kv.Value);
                foreach (var kv in s.textures) if (kv.Value != null) Kill(kv.Value);
                s.sprites.Clear();
                s.textures.Clear();
                if (s.loaded != null) for (int i = 0; i < s.loaded.Length; i++) s.loaded[i] = false;
            }
        }

        public Dictionary<string, object> Report()
        {
            var list = new List<object>();
            foreach (var s in seqs.Values)
            {
                list.Add(new Dictionary<string, object>
                {
                    ["key"] = s.key, ["frames"] = s.frames.Length, ["duration"] = Math.Round(s.duration, 4),
                    ["ppu"] = Math.Round(s.ppu, 2), ["users"] = s.users, ["loaded"] = s.textures.Count,
                    ["loadedBytes"] = (long)s.textures.Count * 648L * 648L * 4L,
                });
            }
            return new Dictionary<string, object>
            {
                ["manifestLoaded"] = ManifestLoaded, ["assetRoot"] = AssetRoot,
                ["sequences"] = list, ["loadedTextures"] = LoadedTextures,
                ["loadedMb"] = Math.Round(LoadedTextureBytes / 1048576.0, 2),
                ["peakTextures"] = PeakTextures, ["peakMb"] = Math.Round(PeakTextureBytes / 1048576.0, 2),
                ["totalLoads"] = TotalLoads, ["totalLoadMs"] = Math.Round(TotalLoadMs, 1),
                ["lastLoadMs"] = Math.Round(LastLoadMs, 2), ["maxLoadMs"] = Math.Round(MaxLoadMs, 2),
                ["evictions"] = Evictions,
            };
        }
    }
}
