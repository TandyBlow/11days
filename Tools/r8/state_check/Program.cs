using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using EconomyR3;

// Mirrors Assets/Scripts/FountainZone.cs engine helpers (Unity-independent subset).
public static class FountainZone
{
    public const int OriginX = 27, OriginY = 52;
    static readonly int[] Off = { 4, 0, 2, 1, 3, 1, 4, 1, 5, 1, 1, 2, 2, 2, 3, 2, 4, 2, 5, 2,
                                  0, 3, 1, 3, 2, 3, 3, 3, 4, 3, 0, 4, 1, 4, 2, 4, 3, 4, 1, 5, 2, 5 };

    public static bool IsInteriorCell(int x, int y)
    {
        for (int i = 0; i < Off.Length; i += 2) if (OriginX + Off[i] == x && OriginY + Off[i + 1] == y) return true;
        return false;
    }

    public static bool HitsInterior(int x, int y, int w, int h)
    {
        for (int dx = 0; dx < w; dx++) for (int dy = 0; dy < h; dy++) if (IsInteriorCell(x + dx, y + dy)) return true;
        return false;
    }

    public static void SetEngineOcc(int[] occ, int w, int bx, int by, int bw, int bh, int uid)
    {
        for (int i = 0; i < Off.Length; i += 2)
        {
            int dx = Off[i], dy = Off[i + 1];
            if (dx >= bw || dy >= bh) continue;
            int idx = (by + dy) * w + bx + dx;
            if (occ[idx] < 0) occ[idx] = uid;
        }
    }

    public static void ClearEngineOcc(int[] occ, int w, int bx, int by, int bw, int bh, int uid)
    {
        for (int i = 0; i < Off.Length; i += 2)
        {
            int dx = Off[i], dy = Off[i + 1];
            if (dx >= bw || dy >= bh) continue;
            int idx = (by + dy) * w + bx + dx;
            if (occ[idx] == uid) occ[idx] = -1;
        }
    }
}

namespace R8StateCheck
{
    // Offline check: feed an R8 savegame.json economyR3State through the game's ER3Engine.FromState.
    public static class Program
    {
        static string Arg(string[] a, string k, string def = null)
        {
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == k) return a[i + 1];
            return def;
        }

        static string Sha(string s)
        {
            using (var sha = SHA256.Create())
            {
                var sb = new StringBuilder();
                foreach (byte b in sha.ComputeHash(Encoding.UTF8.GetBytes(s))) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        public static int Main(string[] args)
        {
            string root = Arg(args, "--root", Directory.GetCurrentDirectory());
            string cfgPath = Arg(args, "--config", Path.Combine(root, "Assets/Resources/EconomyR3/r2_rec_config.json"));
            string r61Path = Arg(args, "--r61", Path.Combine(root, "Assets/Resources/R61/r61_decoration_economy.json"));
            string mapPath = Arg(args, "--map", Path.Combine(root, "Assets/Resources/EconomyR3/real_map_r55.json"));
            string savePath = Arg(args, "--save", null);
            string outPath = Arg(args, "--out", null);
            if (savePath == null) { Console.WriteLine("usage: --save <savegame.json> [--out <report.json>]"); return 2; }

            var config = ER3Config.FromJson(File.ReadAllText(cfgPath));
            // Mirror R61DecorationEconomy.ApplyToConfig (Unity Resources loader replaced by File read).
            var r61 = J.Obj(ER3Json.Parse(File.ReadAllText(r61Path)));
            foreach (var o in J.Arr(r61, "entries"))
            {
                var e = J.Obj(o);
                string id = J.Str(e, "id");
                if (string.IsNullOrEmpty(id) || config.byId.ContainsKey(id)) continue;
                var d = new ER3BuildingDef
                {
                    id = id, name = J.Str(e, "name", id), cat = "scenery",
                    day = Math.Max(1, J.Int(e, "unlock_day", 1)), w = J.Int(e, "w", 1), h = J.Int(e, "h", 1),
                    cost = J.Int(e, "price", 0), cost_ng = J.Int(e, "price", 0),
                    true_eligible = false, swap_footprint = J.Bool(e, "swap_footprint"),
                    no_tower = true, radius = 0, scenery_value = 0,
                };
                config.decorations.Add(d);
                config.byId[d.id] = d;
            }
            var errs = config.Validate();
            var map = ER3Map.FromJson(J.Obj(ER3Json.Parse(File.ReadAllText(mapPath))));

            var save = J.Obj(ER3Json.Parse(File.ReadAllText(savePath)));
            var rootObj = J.Obj(ER3Json.Parse(J.Str(save, "economyR3State")));
            var engState = J.Obj(rootObj, "engine");
            int ver = J.Int(rootObj, "r3_version", 0);
            string mapHash = J.Str(rootObj, "map_hash");
            var sim = ER3Engine.FromState(engState, config, map);
            string exp1 = ER3Json.Write(sim.ExportState(), false);
            int day0 = sim.day, t0 = sim.t, n0 = sim.buildings.Count;
            double f0 = sim.funds, s0 = sim.stock;
            int pop0 = sim.TotalPop();
            sim.Tick();
            string exp2 = ER3Json.Write(sim.ExportState(), false);
            var placed = J.Arr(save, "placedBuildings");
            var rep = new Dictionary<string, object>
            {
                ["save"] = savePath, ["r3_version"] = ver, ["map_hash"] = mapHash, ["map_hash_ok"] = mapHash == map.terrainHash,
                ["config_errors"] = new List<object>(errs), ["decorations"] = config.decorations.Count,
                ["day"] = day0, ["t"] = t0, ["funds"] = Math.Round(f0, 3), ["stock"] = Math.Round(s0, 3),
                ["pop"] = pop0, ["buildings"] = n0, ["placed"] = placed != null ? placed.Count : -1,
                ["save_day"] = J.Int(save, "day"), ["save_money"] = J.Int(save, "money"),
                ["save_goods"] = J.Int(save, "goods"), ["save_population"] = J.Int(save, "population"),
                ["day_timer"] = J.Num(rootObj, "day_timer"), ["day_duration"] = J.Num(rootObj, "day_duration"),
                ["export_sha256"] = Sha(exp1), ["tick_ok"] = sim.t == t0 + 1, ["tick_export_sha256"] = Sha(exp2),
                ["pass"] = errs.Count == 0 && ver == 1 && mapHash == map.terrainHash && n0 == (placed != null ? placed.Count : -1) && sim.t == t0 + 1,
            };
            string text = ER3Json.Write(rep, true);
            if (outPath != null) File.WriteAllText(outPath, text);
            Console.WriteLine(text);
            return J.Bool(rep, "pass") ? 0 : 1;
        }
    }
}
