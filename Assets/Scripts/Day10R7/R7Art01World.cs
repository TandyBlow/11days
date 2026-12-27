using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using D10 = Day10;

namespace Day10R7
{
    // R7.1 Art01 world layers: house warn/open/empty overlays, deco awaken sprites, Kira cast ring.
    public class R7Art01World
    {
        public class HouseDef
        {
            public readonly Dictionary<string, List<Vector2>> doorsByDir = new Dictionary<string, List<Vector2>>();
            public readonly Dictionary<string, string> warn = new Dictionary<string, string>();
            public readonly Dictionary<string, string> open = new Dictionary<string, string>();
            public readonly Dictionary<string, string> empty = new Dictionary<string, string>();
        }

        public class DecoDef
        {
            public readonly Dictionary<string, string> states = new Dictionary<string, string>();
        }

        readonly Dictionary<string, HouseDef> houses = new Dictionary<string, HouseDef>();
        readonly Dictionary<string, DecoDef> decos = new Dictionary<string, DecoDef>();
        readonly List<string> kiraCast = new List<string>();
        readonly List<Sprite> kiraFrames = new List<Sprite>();
        readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
        readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
        string baseDir = "";
        public bool Loaded { get; private set; }
        public string LoadError = "";
        public int MissingCount { get; private set; }
        public int LoadedSprites => sprites.Count;
        public long LoadedTextureBytes
        {
            get
            {
                long n = 0;
                foreach (var kv in textures) if (kv.Value != null) n += (long)kv.Value.width * kv.Value.height * 4L;
                return n;
            }
        }

        public R7Art01World()
        {
            TextAsset ta = Resources.Load<TextAsset>("Day10R7/art01_world_manifest");
            if (ta == null) { LoadError = "manifest missing"; return; }
            try
            {
                var root = D10.Json.Obj(D10.Json.Parse(ta.text));
                baseDir = D10.Json.Str(root, "baseDir", "Day10R7/Art01/assets_world");
                var hobj = D10.Json.Obj(root.ContainsKey("houses") ? root["houses"] : null);
                if (hobj != null)
                {
                    foreach (var kv in hobj)
                    {
                        var hd = D10.Json.Obj(kv.Value);
                        if (hd == null) continue;
                        var def = new HouseDef();
                        var socks = D10.Json.Obj(hd.ContainsKey("sockets") ? hd["sockets"] : null);
                        if (socks != null)
                        {
                            foreach (var sk in socks)
                            {
                                var sd = D10.Json.Obj(sk.Value);
                                if (sd == null) continue;
                                var list = new List<Vector2>();
                                var dvs = D10.Json.Arr(sd.ContainsKey("doors") ? sd["doors"] : null);
                                if (dvs != null)
                                {
                                    foreach (object dvo in dvs)
                                    {
                                        var one = D10.Json.Arr(dvo);
                                        if (one != null && one.Count >= 2)
                                            list.Add(new Vector2((float)Convert.ToDouble(one[0]), (float)Convert.ToDouble(one[1])));
                                    }
                                }
                                if (list.Count == 0)
                                {
                                    var dv = D10.Json.Arr(sd.ContainsKey("door") ? sd["door"] : null);
                                    if (dv != null && dv.Count >= 2)
                                        list.Add(new Vector2((float)Convert.ToDouble(dv[0]), (float)Convert.ToDouble(dv[1])));
                                }
                                if (list.Count > 0) def.doorsByDir[sk.Key] = list;
                            }
                        }
                        var st = D10.Json.Obj(hd.ContainsKey("states") ? hd["states"] : null);
                        if (st != null) { Fill(st, "warn", def.warn); Fill(st, "open", def.open); Fill(st, "empty", def.empty); }
                        houses[kv.Key] = def;
                    }
                }
                var dobj = D10.Json.Obj(root.ContainsKey("decos") ? root["decos"] : null);
                if (dobj != null)
                {
                    foreach (var kv in dobj)
                    {
                        var dd = D10.Json.Obj(kv.Value);
                        if (dd == null) continue;
                        var def = new DecoDef();
                        var st = D10.Json.Obj(dd.ContainsKey("states") ? dd["states"] : null);
                        if (st != null)
                        {
                            foreach (var sk in st)
                            {
                                var dirs = D10.Json.Obj(sk.Value);
                                if (dirs == null || dirs.Count == 0) continue;
                                foreach (var dk in dirs)
                                {
                                    if (dk.Value is string && !string.IsNullOrEmpty((string)dk.Value))
                                    {
                                        def.states[sk.Key] = (string)dk.Value;
                                        break;
                                    }
                                }
                            }
                        }
                        decos[kv.Key] = def;
                    }
                }
                var kc = D10.Json.Arr(root.ContainsKey("kira_cast") ? root["kira_cast"] : null);
                if (kc != null) foreach (object o in kc) if (o is string) kiraCast.Add((string)o);
                Loaded = houses.Count > 0 || decos.Count > 0;
            }
            catch (Exception e) { LoadError = e.Message; }
        }

        static void Fill(Dictionary<string, object> states, string state, Dictionary<string, string> into)
        {
            var so = D10.Json.Obj(states.ContainsKey(state) ? states[state] : null);
            if (so == null) return;
            foreach (var kv in so) if (kv.Value is string) into[kv.Key] = (string)kv.Value;
        }

        public static string ResolveHouseKey(D10.SnapshotBuilding b)
        {
            string sid = b.styleId ?? "";
            if (sid.StartsWith("r59_", StringComparison.Ordinal)) return sid;
            string baseId = string.IsNullOrEmpty(b.baseId) ? sid : b.baseId;
            WatercolorMapEntry e = WatercolorBuildingMap.EntryFor(baseId);
            if (e != null && !string.IsNullOrEmpty(e.prefab))
            {
                int slash = e.prefab.LastIndexOf('/');
                string pn = slash >= 0 ? e.prefab.Substring(slash + 1) : e.prefab;
                int cut = pn.LastIndexOf('_');
                if (cut > 0) pn = pn.Substring(0, cut);
                return "base_" + pn;
            }
            switch (baseId)
            {
                case "stilt_house": return "base_ta_resident_02";
                case "stone_house": return "base_ta_resident_03";
                case "row_house": return "base_ta_resident_04";
            }
            return null;
        }

        public static string DirectionFor(D10.SnapshotBuilding b)
        {
            if (b.styleId != null && b.styleId.StartsWith("r59_", StringComparison.Ordinal))
                return (b.rot & 1) == 0 ? "SE" : "SW";
            return "SE";
        }

        public bool HasHouse(string key) { return !string.IsNullOrEmpty(key) && houses.ContainsKey(key); }

        // World overlay sprites are pre-mirrored per direction, so door x maps directly.
        public static Vector3 DoorLocalOffset(Vector2 door)
        {
            return new Vector3((door.x - 0.5f) * 2.4f, (door.y - 0.041666668f) * 2.4f, 0f);
        }

        public bool TryDoors(string key, string dir, out Vector2[] doors)
        {
            doors = null;
            HouseDef def;
            if (string.IsNullOrEmpty(key) || !houses.TryGetValue(key, out def)) return false;
            List<Vector2> list;
            if (!def.doorsByDir.TryGetValue(dir, out list))
            {
                list = null;
                foreach (var kv in def.doorsByDir) if (kv.Value.Count > 0) { list = kv.Value; break; }
            }
            if (list == null || list.Count == 0) return false;
            doors = list.ToArray();
            return true;
        }

        public bool TryDoor(string key, string dir, out Vector2 door)
        {
            door = Vector2.zero;
            Vector2[] doors;
            if (!TryDoors(key, dir, out doors)) return false;
            door = doors[0];
            return true;
        }

        public int DoorCount(string key, string dir)
        {
            Vector2[] doors;
            return TryDoors(key, dir, out doors) ? doors.Length : 0;
        }

        string Pick(HouseDef def, Dictionary<string, string> map, string dir)
        {
            string rel;
            if (map.TryGetValue(dir, out rel)) return rel;
            foreach (var kv in map) return kv.Value;
            return null;
        }

        public Sprite HouseSprite(string key, string state, string dir)
        {
            HouseDef def;
            if (string.IsNullOrEmpty(key) || !houses.TryGetValue(key, out def)) return null;
            string rel = null;
            if (state == "warn") rel = Pick(def, def.warn, dir);
            else if (state == "open") rel = Pick(def, def.open, dir);
            else if (state == "empty") rel = Pick(def, def.empty, dir);
            if (string.IsNullOrEmpty(rel)) return null;
            return Load(rel, new Vector2(0.5f, 0.041666668f));
        }

        public bool HasDeco(string id) { return !string.IsNullOrEmpty(id) && decos.ContainsKey(id); }

        public Sprite DecoSprite(string id, string state)
        {
            DecoDef def;
            if (string.IsNullOrEmpty(id) || !decos.TryGetValue(id, out def)) return null;
            string rel;
            if (!def.states.TryGetValue(state, out rel)) return null;
            return Load(rel, new Vector2(0.5f, 0.041666668f));
        }

        public Sprite KiraCast(int frame)
        {
            if (kiraCast.Count == 0) return null;
            if (kiraFrames.Count == 0)
                for (int i = 0; i < kiraCast.Count; i++) kiraFrames.Add(Load(kiraCast[i], new Vector2(0.5f, 0.5f)));
            return kiraFrames[Mathf.Clamp(frame, 0, kiraFrames.Count - 1)];
        }

        Sprite Load(string rel, Vector2 pivot)
        {
            Sprite sp;
            if (sprites.TryGetValue(rel, out sp)) return sp;
            string path = Path.Combine(Path.Combine(Application.streamingAssetsPath, baseDir), rel);
            Texture2D tex;
            if (!textures.TryGetValue(path, out tex))
            {
                tex = null;
                try
                {
                    if (File.Exists(path))
                    {
                        tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                        tex.LoadImage(File.ReadAllBytes(path), false);
                        tex.wrapMode = TextureWrapMode.Clamp;
                        tex.filterMode = FilterMode.Bilinear;
                        tex.name = Path.GetFileNameWithoutExtension(rel);
                        textures[path] = tex;
                    }
                }
                catch (Exception e) { LoadError = e.Message; }
            }
            if (tex == null) { MissingCount++; sprites[rel] = null; return null; }
            sp = UnityEngine.Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), pivot, 500f, 0, SpriteMeshType.FullRect);
            sp.name = rel;
            sprites[rel] = sp;
            return sp;
        }

        public void Dispose()
        {
            bool play = Application.isPlaying;
            foreach (var kv in sprites) if (kv.Value != null) { if (play) UnityEngine.Object.Destroy(kv.Value); else UnityEngine.Object.DestroyImmediate(kv.Value); }
            foreach (var kv in textures) if (kv.Value != null) { if (play) UnityEngine.Object.Destroy(kv.Value); else UnityEngine.Object.DestroyImmediate(kv.Value); }
            sprites.Clear(); textures.Clear(); kiraFrames.Clear();
        }
    }
}
