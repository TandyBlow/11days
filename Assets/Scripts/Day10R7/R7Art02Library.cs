using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using D10 = Day10;

namespace Day10R7
{
    // Lazy loader for the fixed Art02.1 clip package under StreamingAssets/Day10R7/Art02.
    public class R7Art02Library
    {
        public class Clip
        {
            public string id, kind, sourceId, state, dir, file;
            public int frame, fps;
            public bool loop;
            public float pivotX, pivotY;
        }

        readonly Dictionary<string, List<Clip>> byId = new Dictionary<string, List<Clip>>();
        readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
        readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
        readonly string root;
        public string LoadError = "";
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
        public bool Loaded { get; private set; }

        public R7Art02Library()
        {
            root = Path.Combine(Application.streamingAssetsPath, "Day10R7/Art02");
            Load();
        }

        void Load()
        {
            string path = Path.Combine(root, "manifest.json");
            try
            {
                if (!File.Exists(path)) { LoadError = "manifest missing: " + path; return; }
                var rt = D10.Json.Obj(D10.Json.Parse(File.ReadAllText(path)));
                var arr = D10.Json.Arr(rt != null && rt.ContainsKey("clips") ? rt["clips"] : null);
                if (arr == null) { LoadError = "manifest clips missing"; return; }
                foreach (object o in arr)
                {
                    var d = D10.Json.Obj(o);
                    if (d == null) continue;
                    var c = new Clip
                    {
                        id = D10.Json.Str(d, "id", ""), kind = D10.Json.Str(d, "kind", ""),
                        sourceId = D10.Json.Str(d, "sourceId", ""), state = D10.Json.Str(d, "state", ""),
                        dir = D10.Json.Str(d, "direction", ""), file = D10.Json.Str(d, "file", ""),
                        frame = D10.Json.Int(d, "frame", 0), fps = D10.Json.Int(d, "fps", 12),
                        loop = D10.Json.Bool(d, "loop", false)
                    };
                    var pv = D10.Json.Arr(d.ContainsKey("pivot") ? d["pivot"] : null);
                    if (pv != null && pv.Count >= 2)
                    {
                        c.pivotX = (float)Convert.ToDouble(pv[0]);
                        c.pivotY = (float)Convert.ToDouble(pv[1]);
                    }
                    List<Clip> list;
                    if (!byId.TryGetValue(c.id, out list)) { list = new List<Clip>(); byId[c.id] = list; }
                    list.Add(c);
                }
                foreach (var kv in byId) kv.Value.Sort((a, b) => a.frame.CompareTo(b.frame));
                Loaded = byId.Count > 0;
            }
            catch (Exception e) { LoadError = e.Message; }
        }

        public static string ResId(int charIdx, string state, string dir)
        {
            return "d10_res_" + charIdx.ToString("00") + "_" + state + "_" + dir;
        }

        public static string KiraId(string state) { return "d10_kira_01_" + state; }
        public static string FxId(string name) { return "d10_fx_" + name + "_NA"; }
        public static string RelicId(string variant) { return "d10_relic_" + variant + "_idle_NA"; }

        public int FrameCount(string id)
        {
            List<Clip> list;
            return byId.TryGetValue(id, out list) ? list.Count : 0;
        }

        public bool Has(string id) { return byId.ContainsKey(id); }

        public Sprite Sprite(string id, int frame)
        {
            List<Clip> list;
            if (!byId.TryGetValue(id, out list) || list.Count == 0) return null;
            if (frame < 0) frame = 0;
            Clip c = list[frame % list.Count];
            string key = id + "#" + c.frame;
            Sprite sp;
            if (sprites.TryGetValue(key, out sp)) return sp;
            string path = Path.Combine(root, c.file);
            Texture2D tex;
            if (!textures.TryGetValue(path, out tex))
            {
                try
                {
                    if (!File.Exists(path)) return null;
                    var swLoad = System.Diagnostics.Stopwatch.StartNew();
                    tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    tex.LoadImage(File.ReadAllBytes(path), false);
                    swLoad.Stop();
                    if (swLoad.ElapsedMilliseconds > 25) Debug.Log("[R7Art] load ms=" + swLoad.ElapsedMilliseconds + " " + Path.GetFileName(c.file));
                    tex.wrapMode = TextureWrapMode.Clamp;
                    tex.filterMode = FilterMode.Bilinear;
                    tex.name = Path.GetFileNameWithoutExtension(c.file);
                    textures[path] = tex;
                }
                catch (Exception e) { LoadError = e.Message; return null; }
            }
            sp = UnityEngine.Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(c.pivotX, c.pivotY), 500f, 0, SpriteMeshType.FullRect);
            sp.name = key;
            sprites[key] = sp;
            return sp;
        }

        public void Dispose()
        {
            bool play = Application.isPlaying;
            foreach (var kv in sprites) if (kv.Value != null) { if (play) UnityEngine.Object.Destroy(kv.Value); else UnityEngine.Object.DestroyImmediate(kv.Value); }
            foreach (var kv in textures) if (kv.Value != null) { if (play) UnityEngine.Object.Destroy(kv.Value); else UnityEngine.Object.DestroyImmediate(kv.Value); }
            sprites.Clear();
            textures.Clear();
        }
    }
}
