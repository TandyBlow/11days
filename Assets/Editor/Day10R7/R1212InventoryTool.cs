using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using D10 = Day10;
using Day10R7;

// R12.1.2 runtime inventory: catalog, snapshots, aliases and missing Art01/Art03/world resources.
public static class R1212InventoryTool
{
    const string ManifestRes = "Day10R7/art01_manifest";
    static readonly StringBuilder Sb = new StringBuilder();

    static string Csv(string s)
    {
        if (s == null) return "";
        if (s.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0) return "\"" + s.Replace("\"", "\"\"") + "\"";
        return s;
    }

    static string WriteRow(IEnumerable<string> cols, params string[] vals)
    {
        return string.Join(",", vals.Select(Csv));
    }

    static List<string> SplitLine(string line)
    {
        var r = new List<string>(); var cur = new StringBuilder(); bool q = false;
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (q) { if (c == '"') { if (i + 1 < line.Length && line[i + 1] == '"') { cur.Append('"'); i++; } else q = false; } else cur.Append(c); }
            else if (c == '"') q = true;
            else if (c == ',') { r.Add(cur.ToString()); cur.Clear(); }
            else cur.Append(c);
        }
        r.Add(cur.ToString()); return r;
    }

    static string SpritePathOf(GameObject prefab, int state, out string spriteName)
    {
        spriteName = "";
        if (prefab == null) return "";
        GameObject go = null;
        try
        {
            go = UnityEngine.Object.Instantiate(prefab);
            var store = go.GetComponent<R56Storefront>();
            if (store != null) store.SetState(state);
            else { var ori = go.GetComponent<R55Orientable>(); if (ori != null) ori.SetState(state); }
            var sr = go.GetComponent<SpriteRenderer>();
            if (sr != null && sr.sprite != null)
            {
                spriteName = sr.sprite.name;
                return AssetDatabase.GetAssetPath(sr.sprite);
            }
            var srs = go.GetComponentsInChildren<SpriteRenderer>(true);
            foreach (var s2 in srs) if (s2 != null && s2.sprite != null) { spriteName = s2.sprite.name; return AssetDatabase.GetAssetPath(s2.sprite); }
        }
        catch (Exception e) { Debug.LogWarning("[R1212Inv] sprite path " + e.Message); }
        finally { if (go != null) UnityEngine.Object.DestroyImmediate(go); }
        return "";
    }

    static string BaseName(string p) => string.IsNullOrEmpty(p) ? "" : Path.GetFileNameWithoutExtension(p);

    static string NormSprite(string n)
    {
        n = (n ?? "").ToLowerInvariant();
        foreach (string suf in new[] { "_np", "_o0", "_o1" })
            if (n.EndsWith(suf, StringComparison.Ordinal)) n = n.Substring(0, n.Length - suf.Length);
        return n;
    }

    static bool IsNormalMatch(string managementSprite, string artSource)
    {
        if (string.IsNullOrEmpty(artSource)) return false;
        string m = NormSprite(managementSprite);
        string s = NormSprite(BaseName(artSource));
        if (m == s) return true;
        if (s == "0001" && m.StartsWith("r53_warp04")) return true;
        if (s == "sprite_oceanheart_01" && m.StartsWith("heart_of_sea")) return true;
        return false;
    }

    public static void Run()
    {
        string outDir = "Tools/r1212/out/inventory_before";
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-r1212inv") outDir = args[i + 1];
        Directory.CreateDirectory(outDir);
        var err = new StringBuilder();
        try { Build(outDir, err); }
        catch (Exception e) { err.AppendLine(e.ToString()); Debug.LogError("[R1212Inv] " + e); }
        File.WriteAllText(Path.Combine(outDir, "inventory_run.log"), err.ToString(), new UTF8Encoding(false));
        if (Application.isBatchMode) EditorApplication.Exit(err.Length > 0 ? 1 : 0);
    }

    static void Build(string outDir, StringBuilder err)
    {
        string root = Path.GetDirectoryName(Application.dataPath);
        var art = new R7BuildingArtLibrary();
        if (!art.ManifestLoaded) err.AppendLine("art manifest not loaded: " + art.Note);
        // manifest normal sources
        var sources = new Dictionary<string, string>();
        var sizes = new Dictionary<string, string>();
        var ta = Resources.Load<TextAsset>(ManifestRes);
        if (ta != null)
        {
            var mroot = D10.Json.Parse(ta.text) as Dictionary<string, object>;
            var bs = mroot != null && mroot.ContainsKey("buildings") ? mroot["buildings"] as Dictionary<string, object> : null;
            if (bs != null)
                foreach (var kv in bs)
                {
                    var bd = kv.Value as Dictionary<string, object>;
                    sources[kv.Key] = D10.Json.Str(bd, "source", "");
                    var sz = D10.Json.Arr(bd != null && bd.ContainsKey("size") ? bd["size"] : null);
                    sizes[kv.Key] = sz != null && sz.Count >= 2 ? Convert.ToDouble(sz[0]).ToString("0") + "x" + Convert.ToDouble(sz[1]).ToString("0") : "";
                }
        }
        // collapse manifest
        var seqSet = new HashSet<string>();
        var seqDirs = new Dictionary<string, string>();
        string cp = Path.Combine(Application.dataPath, "Resources/Day10R7/collapse_manifest.json");
        if (File.Exists(cp))
        {
            var croot = D10.Json.Parse(File.ReadAllText(cp)) as Dictionary<string, object>;
            var seqs = croot != null && croot.ContainsKey("sequences") ? D10.Json.Obj(croot["sequences"]) : null;
            if (seqs != null)
                foreach (var kv in seqs)
                {
                    var d = D10.Json.Obj(kv.Value);
                    if (d == null) continue;
                    foreach (var dk in d.Keys) { seqSet.Add(kv.Key + ":" + dk); seqDirs[kv.Key] = (seqDirs.ContainsKey(kv.Key) ? seqDirs[kv.Key] + "|" : "") + dk; }
                }
        }
        // world manifest houses
        var worldHouses = new HashSet<string>();
        string wp = Path.Combine(Application.dataPath, "Resources/Day10R7/art01_world_manifest.json");
        if (File.Exists(wp))
        {
            var wroot = D10.Json.Parse(File.ReadAllText(wp)) as Dictionary<string, object>;
            var hs = wroot != null && wroot.ContainsKey("houses") ? D10.Json.Obj(wroot["houses"]) : null;
            if (hs != null) foreach (var k in hs.Keys) worldHouses.Add(k);
        }
        // R73 houses
        var r73Keys = new HashSet<string>();
        string rp = Path.Combine(Application.dataPath, "StreamingAssets/Day10R7/R73/houses.json");
        if (File.Exists(rp))
        {
            var rroot = D10.Json.Parse(File.ReadAllText(rp)) as Dictionary<string, object>;
            var hs = rroot != null && rroot.ContainsKey("houses") ? D10.Json.Obj(rroot["houses"]) : null;
            if (hs != null) foreach (var k in hs.Keys) r73Keys.Add(k);
        }
        EconomyR3Mode.EditorForceOn = true;
        var db = EconomyR3Mode.LoadDatabaseOrDefault();
        if (db == null) err.AppendLine("BuildingDatabase missing");
        var baseByName = new Dictionary<string, BuildingData>();
        if (db != null && db.allBuildings != null) foreach (var d in db.allBuildings) if (d != null && !string.IsNullOrEmpty(d.name)) baseByName[d.name] = d;

        // catalog rows: base + skins + true + R56 variants
        var catalog = new StringBuilder();
        catalog.AppendLine("category,base_id,style_id,is_true,rot,management_sprite,management_guid,prefab,data_width,data_height,type,resolved_uids,resolved_rid,dir,seq,seq_variant,art_source,normal_match,has_damaged,has_critical,has_ruin,has_ruin_smolder,world_key,world_warn,world_open,world_empty,r73_key,notes");
        var missing = new StringBuilder();
        missing.AppendLine("scope,identity,base_id,style_id,dir,state,resolved_rid,reason,management_sprite,art_source");
        var aliases = new StringBuilder();
        aliases.AppendLine("scope,base_id,style_id,uid,management_sprite,art_source,resolved_rid,dir,kind,note");

        Action<string, string, string, bool, int, BuildingData, string> emit = (category, baseId, styleId, isTrue, state, data, note) =>
        {
            string spriteName = ""; string spritePath = data != null ? SpritePathOf(data.prefab, state, out spriteName) : "";
            string prefabPath = data != null && data.prefab != null ? AssetDatabase.GetAssetPath(data.prefab) : "";
            string resolved = art.ResolveRid(styleId, 0, baseId, state);
            string resolvedMany = string.Join("|", new[] { 0, 1, 2, 3, 4, 5 }.Select(u => art.ResolveRid(styleId, u, baseId, state) ?? "-").Distinct());
            var sb = new D10.SnapshotBuilding { uid = 0, kind = (data != null && data.buildingType == BuildingType.Residential) ? D10.BuildingKind.Residence : D10.BuildingKind.Shop, defId = styleId, baseId = baseId, styleId = styleId, rot = state };
            string dir = R7BuildingArtLibrary.DirectionFor(sb);
            string seq = ""; string seqVar = "";
            bool explicitSkin = R6SkinCatalog.SkinIdOf(styleId) != null || R6SkinCatalog.SkinIdOf(baseId) != null;
            if (sb.kind == D10.BuildingKind.Residence && baseId == "courtyard_house" && !explicitSkin)
            {
                bool variantB = (D10.DestroySimulation.HashU((uint)(sb.uid * 2654435761u + 97), 2) & 1u) == 1u;
                string key = variantB ? (dir == "SW" ? "SW_B" : "SE_B") : (dir == "SW" ? "SW" : "SE");
                if (seqSet.Contains("r53_courtyard_house:" + key)) { seq = "r53_courtyard_house:" + key; seqVar = variantB ? "B" : "A"; resolved = "r53_courtyard_house"; }
            }
            else if (!string.IsNullOrEmpty(resolved) && seqSet.Contains(resolved + ":" + dir)) seq = resolved + ":" + dir;
            string[] sts = new[] { "damaged", "critical", "ruin", "ruin_smolder" };
            var has = new List<string>();
            foreach (string st in sts)
            {
                bool ok = !string.IsNullOrEmpty(resolved) && art.HasSprite(resolved, st, dir);
                has.Add(ok ? "1" : "0");
                if (!ok && !string.IsNullOrEmpty(resolved))
                    missing.AppendLine(WriteRow(null, "catalog", baseId + "|" + styleId, baseId, styleId, dir, st, resolved, art.Buildings.ContainsKey(resolved) ? "missing_state" : "missing_building", spriteName, sources.ContainsKey(resolved) ? sources[resolved] : ""));
                else if (string.IsNullOrEmpty(resolved))
                    missing.AppendLine(WriteRow(null, "catalog", baseId + "|" + styleId, baseId, styleId, dir, st, "", "unbound", spriteName, ""));
            }
            string artSource = !string.IsNullOrEmpty(resolved) && sources.ContainsKey(resolved) ? sources[resolved] : "";
            bool match = IsNormalMatch(spriteName, artSource) || (baseId == "courtyard_house" && resolved == "r53_courtyard_house");
            string worldKey = R7Art01World.ResolveHouseKey(sb);
            bool wWarn = worldHouses.Contains(worldKey) && File.Exists(Path.Combine(Application.dataPath, "StreamingAssets/Day10R7/Art01/assets_world/house", $"d10_house_{worldKey}_warn_{dir}_000.png"));
            bool wOpen = worldHouses.Contains(worldKey) && File.Exists(Path.Combine(Application.dataPath, "StreamingAssets/Day10R7/Art01/assets_world/house", $"d10_house_{worldKey}_open_{dir}_000.png"));
            bool wEmpty = worldHouses.Contains(worldKey) && File.Exists(Path.Combine(Application.dataPath, "StreamingAssets/Day10R7/Art01/assets_world/house", $"d10_house_{worldKey}_empty_{dir}_000.png"));
            string row = WriteRow(null, category, baseId, styleId, isTrue ? "1" : "0", state.ToString(), spriteName, spritePath, prefabPath,
                data != null ? data.width.ToString() : "", data != null ? data.height.ToString() : "", data != null ? data.buildingType.ToString() : "",
                resolvedMany, resolved ?? "", dir, seq, seqVar, artSource, match ? "1" : "0",
                has[0], has[1], has[2], has[3], worldKey, wWarn ? "1" : "0", wOpen ? "1" : "0", wEmpty ? "1" : "0",
                r73Keys.Contains(worldKey) ? "1" : "0", note);
            catalog.AppendLine(row);
            if (!match)
                aliases.AppendLine(WriteRow(null, "catalog", baseId, styleId, "0", spriteName, artSource, resolved ?? "", dir,
                    string.IsNullOrEmpty(resolved) ? "unbound" : "normal_mismatch", note));
        };

        foreach (var kv in baseByName)
        {
            string bid = kv.Key; var data = kv.Value;
            if (data == null) continue;
            if (data.buildingType == BuildingType.Road || data.buildingType == BuildingType.Farmland || data.buildingType == BuildingType.Decoration) continue;
            var store = data.prefab != null ? data.prefab.GetComponent<R56Storefront>() : null;
            bool r56 = store != null && !store.r60Mode && !store.r59Mode && !store.r61Mode && store.variantCount > 1;
            int nStates = r56 ? store.variantCount * 2 : 2;
            for (int st = 0; st < nStates; st++)
            {
                emit("base", bid, bid, false, st, data, r56 ? "r56_variant=" + (st >> 1) : "");
                emit("base_true", bid, bid, true, st, data, "true_flag");
            }
        }
        foreach (var def in R6SkinCatalog.Defs)
        {
            var skin = R6SkinCatalog.DataFor(def.id, false, db);
            var trueSkin = R6SkinCatalog.DataFor(def.id, true, db);
            if (skin == null) { err.AppendLine("skin missing " + def.id); continue; }
            emit("skin", def.baseId, def.id, false, 0, skin, "");
            emit("skin_true", def.baseId, def.id, true, 0, trueSkin ?? skin, "true_flag");
        }

        // snapshot rows
        var snapOut = new StringBuilder();
        snapOut.AppendLine("snapshot,building_index,uid,kind,base_id,style_id,rot,is_true,x,y,w,h,resolved_rid,dir,seq,seq_variant,art_source,normal_match,fallback,has_damaged,has_critical,has_ruin,has_ruin_smolder,world_key,world_warn,world_open,world_empty,r73_key");
        int totalTargets = 0, fallbackCount = 0, mismatchCount = 0, missingStates = 0;
        foreach (string dirp in new[] { "Resources/Day10R7/snapshots", "Resources/Day10R7/testsnaps" })
        {
            string full = Path.Combine(Application.dataPath, dirp);
            if (!Directory.Exists(full)) continue;
            foreach (string jf in Directory.GetFiles(full, "*.json"))
            {
                var snap = D10.Snapshot.Load(File.ReadAllText(jf));
                if (snap == null || snap.buildings == null) continue;
                string sname = Path.GetFileNameWithoutExtension(jf);
                for (int i = 0; i < snap.buildings.Count; i++)
                {
                    var b = snap.buildings[i];
                    if (b.kind != D10.BuildingKind.Residence && b.kind != D10.BuildingKind.Shop && b.kind != D10.BuildingKind.OceanHeart) continue;
                    totalTargets++;
                    string rid = art.ResolveRid(b.styleId, b.uid, b.baseId, b.rot);
                    string dir = R7BuildingArtLibrary.DirectionFor(b);
                    string seq = ""; string seqVar = "";
                    bool explicitSkin = R6SkinCatalog.SkinIdOf(b.defId) != null || R6SkinCatalog.SkinIdOf(b.styleId) != null;
                    if (b.kind == D10.BuildingKind.Residence && b.baseId == "courtyard_house" && !explicitSkin)
                    {
                        bool variantB = (D10.DestroySimulation.HashU((uint)(b.uid * 2654435761u + 97), 2) & 1u) == 1u;
                        string key = variantB ? (dir == "SW" ? "SW_B" : "SE_B") : (dir == "SW" ? "SW" : "SE");
                        if (seqSet.Contains("r53_courtyard_house:" + key)) { seq = "r53_courtyard_house:" + key; seqVar = variantB ? "B" : "A"; rid = "r53_courtyard_house"; }
                    }
                    else if (!string.IsNullOrEmpty(rid) && seqSet.Contains(rid + ":" + dir)) seq = rid + ":" + dir;
                    string artSource = !string.IsNullOrEmpty(rid) && sources.ContainsKey(rid) ? sources[rid] : "";
                    // management sprite unavailable from snapshot alone; use prefab by style/base
                    BuildingData mdata = null;
                    if (!string.IsNullOrEmpty(b.styleId) && b.styleId != "heart_of_sea")
                    {
                        BuildingData skinData = R6SkinCatalog.DataFor(b.styleId, false, db);
                        if (skinData != null) mdata = skinData;
                        else if (baseByName.ContainsKey(b.styleId)) mdata = baseByName[b.styleId];
                    }
                    if (mdata == null && !string.IsNullOrEmpty(b.baseId)) mdata = baseByName.ContainsKey(b.baseId) ? baseByName[b.baseId] : null;
                    string ms = ""; if (mdata != null) SpritePathOf(mdata.prefab, b.rot, out ms);
                    bool match = IsNormalMatch(ms, artSource) || (b.baseId == "courtyard_house" && rid == "r53_courtyard_house");
                    bool fb = string.IsNullOrEmpty(rid);
                    if (fb) fallbackCount++;
                    if (!fb && !match) mismatchCount++;
                    string[] sts = b.kind == D10.BuildingKind.OceanHeart ? new[] { "cracked", "critical", "wreckage" } : new[] { "damaged", "critical", "ruin", "ruin_smolder" };
                    var has = new List<string>();
                    foreach (string st in sts)
                    {
                        bool ok = !string.IsNullOrEmpty(rid) && art.HasSprite(rid, st, dir);
                        if (b.kind != D10.BuildingKind.OceanHeart) has.Add(ok ? "1" : "0");
                        if (!ok) missingStates++;
                    }
                    while (has.Count < 4) has.Add("");
                    string wk = R7Art01World.ResolveHouseKey(b);
                    bool wWarn = worldHouses.Contains(wk) && File.Exists(Path.Combine(Application.dataPath, "StreamingAssets/Day10R7/Art01/assets_world/house", $"d10_house_{wk}_warn_{dir}_000.png"));
                    bool wOpen = worldHouses.Contains(wk) && File.Exists(Path.Combine(Application.dataPath, "StreamingAssets/Day10R7/Art01/assets_world/house", $"d10_house_{wk}_open_{dir}_000.png"));
                    bool wEmpty = worldHouses.Contains(wk) && File.Exists(Path.Combine(Application.dataPath, "StreamingAssets/Day10R7/Art01/assets_world/house", $"d10_house_{wk}_empty_{dir}_000.png"));
                    snapOut.AppendLine(WriteRow(null, sname, i.ToString(), b.uid.ToString(), b.kind.ToString(), b.baseId ?? "", b.styleId ?? "", b.rot.ToString(), b.isTrue ? "1" : "0",
                        b.x.ToString(), b.y.ToString(), b.w.ToString(), b.h.ToString(), rid ?? "", dir, seq, seqVar, artSource,
                        match ? "1" : "0", fb ? "1" : "0", has[0], has[1], has[2], has[3], wk, wWarn ? "1" : "0", wOpen ? "1" : "0", wEmpty ? "1" : "0", r73Keys.Contains(wk) ? "1" : "0"));
                    if (!match && !fb)
                        aliases.AppendLine(WriteRow(null, "snapshot:" + sname, b.baseId ?? "", b.styleId ?? "", b.uid.ToString(), ms, artSource, rid ?? "", dir, "normal_mismatch", "rot=" + b.rot));
                }
            }
        }

        File.WriteAllText(Path.Combine(outDir, "R1212_catalog_inventory.csv"), catalog.ToString(), new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(outDir, "R1212_snapshot_inventory.csv"), snapOut.ToString(), new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(outDir, "R1212_missing_before.csv"), missing.ToString(), new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(outDir, "R1212_original_aliases.csv"), aliases.ToString(), new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(outDir, "R1212_counts.txt"),
            $"artManifestLoaded={art.ManifestLoaded} buildings={art.Buildings.Count} stateMap={art.StateMap.Count}\n" +
            $"catalogRows={catalog.ToString().Split('\n').Length - 2}\n" +
            $"snapshotTargets={totalTargets} fallback={fallbackCount} mismatch={mismatchCount} missingStates={missingStates}\n" +
            $"collapseKeys={seqDirs.Count}\n", new UTF8Encoding(false));
    }
}
