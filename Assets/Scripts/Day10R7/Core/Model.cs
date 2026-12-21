using System;
using System.Collections.Generic;

namespace Day10
{
    public enum BuildingKind { Residence, Shop, Decoration, Road, Other, OceanHeart }

    public class GridInfo
    {
        public double cellSize = 0.2;
        public double originX = -4.1;
        public double originY = -12.422;
        public double rotationDeg = 45.0;
        public double scaleY = 0.5;
        public double plateX0 = -10.77, plateX1 = 16.61, plateY0 = -11.16, plateY1 = 12.54;

        public static GridInfo Default()
        {
            var g = new GridInfo();
            g.cellSize = 0.2; g.originX = -4.1; g.originY = -12.422;
            g.rotationDeg = 45.0; g.scaleY = 0.5;
            return g;
        }

        public void GridToWorld(double gx, double gy, out double wx, out double wy)
        {
            double lx = originX + gx * cellSize;
            double ly = originY + gy * cellSize;
            double rad = rotationDeg * Math.PI / 180.0;
            double c = Math.Cos(rad), s = Math.Sin(rad);
            double rx = lx * c - ly * s;
            double ry = lx * s + ly * c;
            wx = rx;
            wy = ry * scaleY;
        }

        public Dictionary<string, object> ToJson()
        {
            return new Dictionary<string, object>
            {
                ["cellSize"] = cellSize, ["originX"] = originX, ["originY"] = originY,
                ["rotationDeg"] = rotationDeg, ["scaleY"] = scaleY,
                ["plate"] = new Dictionary<string, object> { ["x0"] = plateX0, ["x1"] = plateX1, ["y0"] = plateY0, ["y1"] = plateY1 }
            };
        }
    }

    public class SnapshotBuilding
    {
        public string id;
        public int uid;
        public string defId;
        public string baseId;
        public string styleId;
        public BuildingKind kind;
        public string kindRaw;
        public string name;
        public int x, y, w, h;
        public int rot;
        public bool isTrue;
        public int? pop;          // explicit actual residents
        public double capacity;   // capacity used for fallback allocation
        public int[] entranceCell; // [x,y] or null
        public string entranceSource;
        public string profession;
        public string family;     // optional override (decoration family or shop family)
        public string sprite;     // optional visual hint
        public double popAllocated; // filled by allocation
        public string popBasis;
        public bool hasPopRecord;
    }

    public class Snapshot
    {
        public string schema = "day10-snapshot-1";
        public string id = "unnamed";
        public string title = "未命名";
        public string note = "";
        public string source = "synthetic";
        public int seed = 1;
        public int width = 100;
        public int height = 130;
        public GridInfo grid = GridInfo.Default();
        public byte[] terrain; // 0 land, 1 shallow, 2 sea, 3 rock
        public int fx, fy, fw = 8, fh = 8;
        public string fountainId = "fountain";
        public List<int> plazaCellsFlat;      // flat indices, null => derive fallback
        public string plazaSource = "fallback_r55_ellipse";
        public List<int> keepOutCellsFlat = new List<int>();
        public List<SnapshotBuilding> buildings = new List<SnapshotBuilding>();
        public int? populationTotal;
        public bool hasHeartOfSea;
        public Dictionary<string, object> raw = new Dictionary<string, object>();

        public int Index(int x, int y) { return y * width + x; }
        public bool InBounds(int x, int y) { return x >= 0 && y >= 0 && x < width && y < height; }
        public byte TerrainAt(int x, int y)
        {
            if (!InBounds(x, y) || terrain == null) return 2;
            return terrain[y * width + x];
        }

        public static Snapshot Load(string json)
        {
            var root = Json.Obj(Json.Parse(json));
            if (root == null) throw new FormatException("snapshot root must be object");
            return FromJson(root);
        }

        public static Snapshot FromJson(Dictionary<string, object> root)
        {
            var s = new Snapshot();
            s.raw = root;
            s.schema = Json.Str(root, "schema", s.schema);
            s.id = Json.Str(root, "id", Json.Str(root, "mapId", "unnamed"));
            s.title = Json.Str(root, "title", s.id);
            s.note = Json.Str(root, "note", "");
            s.source = Json.Str(root, "source", "synthetic");
            s.seed = Json.Int(root, "seed", 1);
            s.width = Json.Int(root, "width", 100);
            s.height = Json.Int(root, "height", 130);
            var gd = Json.Obj(root.ContainsKey("grid") ? root["grid"] : null);
            if (gd != null)
            {
                s.grid = new GridInfo();
                s.grid.cellSize = Json.Num(gd, "cellSize", s.grid.cellSize);
                s.grid.originX = Json.Num(gd, "originX", s.grid.originX);
                s.grid.originY = Json.Num(gd, "originY", s.grid.originY);
                s.grid.rotationDeg = Json.Num(gd, "rotationDeg", s.grid.rotationDeg);
                s.grid.scaleY = Json.Num(gd, "scaleY", s.grid.scaleY);
                var pd = Json.Obj(gd.ContainsKey("plate") ? gd["plate"] : null);
                if (pd != null)
                {
                    s.grid.plateX0 = Json.Num(pd, "x0", s.grid.plateX0);
                    s.grid.plateX1 = Json.Num(pd, "x1", s.grid.plateX1);
                    s.grid.plateY0 = Json.Num(pd, "y0", s.grid.plateY0);
                    s.grid.plateY1 = Json.Num(pd, "y1", s.grid.plateY1);
                }
            }
            s.terrain = new byte[s.width * s.height];
            var td = Json.Obj(root.ContainsKey("terrain") ? root["terrain"] : null);
            if (td != null)
            {
                var cellsArr = Json.Arr(td.ContainsKey("cells") ? td["cells"] : null);
                if (cellsArr != null)
                {
                    int n = Math.Min(cellsArr.Count, s.terrain.Length);
                    for (int i = 0; i < n; i++) s.terrain[i] = (byte)Convert.ToInt32(cellsArr[i]);
                }
                else
                {
                    var rle = Json.Arr(td.ContainsKey("rle") ? td["rle"] : null);
                    if (rle != null)
                    {
                        int p = 0;
                        foreach (var item in rle)
                        {
                            var pair = Json.Arr(item);
                            if (pair == null || pair.Count < 2) continue;
                            byte code = (byte)Convert.ToInt32(pair[0]);
                            int n = Convert.ToInt32(pair[1]);
                            for (int k = 0; k < n && p < s.terrain.Length; k++) s.terrain[p++] = code;
                        }
                    }
                }
            }
            var fd = Json.Obj(root.ContainsKey("fountain") ? root["fountain"] : null);
            if (fd != null)
            {
                s.fountainId = Json.Str(fd, "id", "fountain");
                s.fx = Json.Int(fd, "x", 0);
                s.fy = Json.Int(fd, "y", 0);
                s.fw = Json.Int(fd, "w", 8);
                s.fh = Json.Int(fd, "h", 8);
            }
            var plaza = Json.Obj(root.ContainsKey("plaza") ? root["plaza"] : null);
            if (plaza != null)
            {
                s.plazaSource = Json.Str(plaza, "source", "explicit");
                var cs = Json.Arr(plaza.ContainsKey("cells") ? plaza["cells"] : null);
                if (cs != null)
                {
                    s.plazaCellsFlat = new List<int>();
                    foreach (var item in cs)
                    {
                        var p = Json.Arr(item);
                        if (p != null && p.Count >= 2)
                        {
                            int x = Convert.ToInt32(p[0]), y = Convert.ToInt32(p[1]);
                            if (s.InBounds(x, y)) s.plazaCellsFlat.Add(s.Index(x, y));
                        }
                    }
                }
            }
            var ko = Json.Obj(root.ContainsKey("plazaKeepOut") ? root["plazaKeepOut"] : null);
            if (ko != null)
            {
                var cs = Json.Arr(ko.ContainsKey("cells") ? ko["cells"] : null);
                if (cs != null)
                {
                    foreach (var item in cs)
                    {
                        var p = Json.Arr(item);
                        if (p != null && p.Count >= 2)
                        {
                            int x = Convert.ToInt32(p[0]), y = Convert.ToInt32(p[1]);
                            if (s.InBounds(x, y)) s.keepOutCellsFlat.Add(s.Index(x, y));
                        }
                    }
                }
            }
            if (Json.Has(root, "populationTotal")) s.populationTotal = Json.Int(root, "populationTotal", 0);
            s.hasHeartOfSea = Json.Bool(root, "hasHeartOfSea", false);
            var bArr = Json.Arr(root.ContainsKey("buildings") ? root["buildings"] : null);
            if (bArr != null)
            {
                int autoUid = 1;
                foreach (var o in bArr)
                {
                    var bd = Json.Obj(o);
                    if (bd == null) continue;
                    var b = new SnapshotBuilding();
                    b.id = Json.Str(bd, "id", "b" + autoUid);
                    b.uid = Json.Int(bd, "uid", autoUid);
                    if (b.uid <= 0) b.uid = autoUid;
                    autoUid = Math.Max(autoUid, b.uid) + 1;
                    b.defId = Json.Str(bd, "defId", Json.Str(bd, "buildingName", ""));
                    b.baseId = Json.Str(bd, "baseId", b.defId);
                    b.styleId = Json.Str(bd, "styleId", b.defId);
                    b.kindRaw = Json.Str(bd, "kind", "");
                    b.kind = ParseKind(b.kindRaw, b.defId, b.baseId);
                    b.name = Json.Str(bd, "name", b.defId);
                    b.x = Json.Int(bd, "x", 0);
                    b.y = Json.Int(bd, "y", 0);
                    b.w = Json.Int(bd, "w", 1);
                    b.h = Json.Int(bd, "h", 1);
                    b.rot = Json.Int(bd, "rot", Json.Int(bd, "rotation", 0));
                    b.isTrue = Json.Bool(bd, "isTrue", false);
                    if (Json.Has(bd, "pop"))
                    {
                        b.pop = Json.Int(bd, "pop", 0);
                        b.hasPopRecord = true;
                    }
                    b.capacity = Json.Num(bd, "capacity", b.pop ?? DefCatalog.BasePop(b.baseId, b.defId));
                    b.profession = Json.Str(bd, "profession", "");
                    b.family = Json.Str(bd, "family", "");
                    b.sprite = Json.Str(bd, "sprite", "");
                    var ec = Json.Arr(bd.ContainsKey("entranceCell") ? bd["entranceCell"] : null);
                    if (ec != null && ec.Count >= 2)
                    {
                        b.entranceCell = new[] { Convert.ToInt32(ec[0]), Convert.ToInt32(ec[1]) };
                        b.entranceSource = Json.Str(bd, "entranceSource", "explicit");
                    }
                    var en = Json.Obj(bd.ContainsKey("entrance") ? bd["entrance"] : null);
                    if (b.entranceCell == null && en != null && Json.Has(en, "cell"))
                    {
                        var c = Json.Arr(en["cell"]);
                        if (c != null && c.Count >= 2)
                        {
                            b.entranceCell = new[] { Convert.ToInt32(c[0]), Convert.ToInt32(c[1]) };
                            b.entranceSource = Json.Str(en, "source", "explicit");
                        }
                    }
                    s.buildings.Add(b);
                }
            }
            return s;
        }

        public Snapshot Clone()
        {
            var s = new Snapshot
            {
                schema = schema, id = id, title = title, note = note, source = source, seed = seed,
                width = width, height = height, grid = grid, fx = fx, fy = fy, fw = fw, fh = fh,
                fountainId = fountainId, plazaSource = plazaSource,
                plazaCellsFlat = plazaCellsFlat == null ? null : new List<int>(plazaCellsFlat),
                keepOutCellsFlat = new List<int>(keepOutCellsFlat),
                populationTotal = populationTotal, hasHeartOfSea = hasHeartOfSea, raw = raw,
                terrain = terrain == null ? null : (byte[])terrain.Clone()
            };
            foreach (var b in buildings)
            {
                s.buildings.Add(new SnapshotBuilding
                {
                    id = b.id, uid = b.uid, defId = b.defId, baseId = b.baseId, styleId = b.styleId,
                    kind = b.kind, kindRaw = b.kindRaw, name = b.name, x = b.x, y = b.y, w = b.w, h = b.h,
                    rot = b.rot, isTrue = b.isTrue, pop = b.pop, capacity = b.capacity,
                    entranceCell = b.entranceCell == null ? null : new[] { b.entranceCell[0], b.entranceCell[1] },
                    entranceSource = b.entranceSource, profession = b.profession, family = b.family,
                    sprite = b.sprite, popAllocated = b.popAllocated, popBasis = b.popBasis, hasPopRecord = b.hasPopRecord
                });
            }
            return s;
        }

        static BuildingKind ParseKind(string raw, string defId, string baseId)
        {
            string k = (raw ?? "").ToLowerInvariant();
            string d = (defId ?? "").ToLowerInvariant();
            string b = (baseId ?? "").ToLowerInvariant();
            if (d == "heart_of_sea" || b == "heart_of_sea" || k == "ocean_heart" || k == "oceanheart" || k == "heart" || k == "heart_of_sea" || k == "海洋之心") return BuildingKind.OceanHeart;
            if (k == "residence" || k == "house" || k == "住宅") return BuildingKind.Residence;
            if (k == "shop" || k == "commerce" || k == "商店" || k == "商业") return BuildingKind.Shop;
            if (k == "decoration" || k == "decor" || k == "装饰") return BuildingKind.Decoration;
            if (k == "road" || k == "道路") return BuildingKind.Road;
            if (k == "other" || k == "farm" || k == "public" || k == "production" || k == "scenery") return BuildingKind.Other;
            if (d == "road" || b == "road" || d.StartsWith("road")) return BuildingKind.Road;
            if (DefCatalog.ResidenceBaseIds.Contains(b) || DefCatalog.ResidenceBaseIds.Contains(d)) return BuildingKind.Residence;
            if (DefCatalog.ShopBaseIds.Contains(b) || DefCatalog.ShopBaseIds.Contains(d)) return BuildingKind.Shop;
            if (DefCatalog.IsDecorationId(d) || DefCatalog.IsDecorationId(b)) return BuildingKind.Decoration;
            return BuildingKind.Other;
        }
    }

    public static class DefCatalog
    {
        public static readonly HashSet<string> ResidenceBaseIds = new HashSet<string>
        {
            "harbor_hut", "garden_cabin", "stone_house", "stilt_house", "courtyard_house", "row_house", "villa", "apartment"
        };

        public static readonly HashSet<string> ShopBaseIds = new HashSet<string>
        {
            "stall", "bakery", "grocery", "fish_shop", "flower_shop", "cafe", "pottery_shop", "coastal_restaurant"
        };

        static readonly Dictionary<string, int> Pops = new Dictionary<string, int>
        {
            { "harbor_hut", 6 }, { "garden_cabin", 10 }, { "stone_house", 16 }, { "stilt_house", 12 },
            { "courtyard_house", 24 }, { "row_house", 36 }, { "villa", 12 }, { "apartment", 60 }
        };

        public static int BasePop(string baseId, string defId)
        {
            int v;
            if (!string.IsNullOrEmpty(baseId) && Pops.TryGetValue(baseId, out v)) return v;
            if (!string.IsNullOrEmpty(defId) && Pops.TryGetValue(defId, out v)) return v;
            return 0;
        }

        public static bool IsDecorationId(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            if (id.StartsWith("r54_tree") || id.StartsWith("r55_") || id.StartsWith("r57_") || id.StartsWith("r58_tree") || id.StartsWith("r61_")) return true;
            if (id == "Decoration_01" || id == "Decoration_02" || id == "Decoration_03" || id == "Decoration_04") return true;
            switch (id)
            {
                case "big_tree": case "flowerbed": case "bench": case "lamp": case "fountain":
                case "human_statue": case "statue": case "angel_statue": case "well": case "clinic":
                case "market": case "clock_tower": case "lookout":
                    return true;
            }
            return false;
        }

        // Proposed R61 family mapping (pending integration confirmation with agent 1 runtime IDs).
        // R10: all 32 R61 decorations (and legacy ids) mapped to a defense family.
        static readonly Dictionary<string, string> R61Families = new Dictionary<string, string>
        {
            { "r61_rose_arch", "tree" }, { "r61_wisteria_trellis", "tree" }, { "r61_hydrangea_bush", "flowerbed" },
            { "r61_sunflower_bed", "flowerbed" }, { "r61_lavender_field", "barrier" }, { "r61_pot_plants", "flowerbed" },
            { "r61_fence_white", "barrier" }, { "r61_lemon_pot", "flowerbed" }, { "r61_red_mailbox", "barrier" },
            { "r61_wood_signpost", "barrier" }, { "r61_notice_board", "barrier" }, { "r61_drinking_fountain", "shelter" },
            { "r61_bike_rack", "barrier" }, { "r61_street_lamp", "lamp" }, { "r61_news_kiosk", "shelter" },
            { "r61_stone_wall", "barrier" }, { "r61_cafe_table", "shelter" }, { "r61_clothesline", "barrier" },
            { "r61_picnic_mat", "shelter" }, { "r61_wooden_swing", "shelter" }, { "r61_kids_slide", "shelter" },
            { "r61_seesaw", "shelter" }, { "r61_outdoor_easel", "barrier" }, { "r61_garden_rocker", "shelter" },
            { "r61_octagon_gazebo", "shelter" }, { "r61_waterlily_pond", "flowerbed" }, { "r61_stone_well", "shelter" },
            { "r61_angel_statue", "angel" }, { "r61_sundial", "angel" }, { "r61_windmill", "shelter" },
            { "r61_birdbath", "flowerbed" }, { "r61_koi_pool", "flowerbed" },
            { "r61_01", "tree" }, { "r61_02", "tree" }, { "r61_03", "flowerbed" }, { "r61_04", "flowerbed" },
            { "r61_05", "barrier" }, { "r61_06", "flowerbed" }, { "r61_07", "barrier" }, { "r61_08", "flowerbed" },
            { "r61_09", "barrier" }, { "r61_10", "barrier" }, { "r61_11", "barrier" }, { "r61_12", "shelter" },
            { "r61_13", "barrier" }, { "r61_14", "lamp" }, { "r61_15", "shelter" }, { "r61_16", "barrier" },
            { "r61_17", "shelter" }, { "r61_18", "barrier" }, { "r61_19", "shelter" }, { "r61_20", "shelter" },
            { "r61_21", "shelter" }, { "r61_22", "shelter" }, { "r61_23", "barrier" }, { "r61_24", "shelter" },
            { "r61_25", "shelter" }, { "r61_26", "flowerbed" }, { "r61_27", "shelter" }, { "r61_28", "angel" },
            { "r61_29", "angel" }, { "r61_30", "shelter" }, { "r61_31", "flowerbed" }, { "r61_32", "flowerbed" }
        };

        public static readonly string[] R61Names =
        {
            "", "玫瑰拱门", "紫藤花架", "绣球花丛", "向日葵花圃", "薰衣草花田", "陶盆植物组", "攀藤白栅栏", "柠檬盆栽",
            "红色邮筒", "木制路牌", "小镇公告栏", "公共饮水台", "自行车停放架", "双头街灯", "街角报刊亭", "石砌矮墙",
            "户外咖啡桌", "晾衣绳", "野餐垫", "木制秋千", "儿童滑梯", "跷跷板", "露天画架", "花园摇椅",
            "八角凉亭", "睡莲池塘", "石砌水井", "天使雕像", "日晷", "小型风车", "花园鸟浴池", "锦鲤庭院水景"
        };

        public static string DecorationFamily(string id, string familyOverride = null)
        {
            if (!string.IsNullOrEmpty(familyOverride)) return familyOverride;
            string d = (id ?? "").ToLowerInvariant();
            if (R61Families.TryGetValue(d, out var f)) return f;
            if (d.Length > 4 && d.StartsWith("r61_") && R61Families.TryGetValue(d.Substring(0, 5), out f)) return f;
            if (d.Contains("lamp") || d.Contains("街灯")) return "lamp";
            if (d.Contains("flowerbed") || d.Contains("花坛") || d.Contains("花圃") || d.Contains("花田") || d.Contains("花丛") || d.Contains("睡莲") || d.Contains("锦鲤") || d.Contains("盆栽")) return "flowerbed";
            if (d.Contains("tree") || d.Contains("树")) return "tree";
            if (d.Contains("statue") || d.Contains("angel") || d.Contains("天使")) return "angel";
            if (d == "bench" || d.Contains("gazebo") || d.Contains("well")) return "shelter";
            if (d.Contains("fence") || d.Contains("wall") || d.Contains("sign")) return "barrier";
            return "passive";
        }

        public static string ShopFamily(string styleId, string baseId, string defId, Day10Config cfg, string familyOverride = null)
        {
            if (!string.IsNullOrEmpty(familyOverride)) return familyOverride;
            string[] keys = { styleId, defId, baseId };
            foreach (string k in keys)
            {
                if (string.IsNullOrEmpty(k)) continue;
                string f;
                if (cfg.shopStyleFamilies.TryGetValue(k, out f)) return f;
                if (cfg.shopBaseFamilies.TryGetValue(k, out f)) return f;
            }
            return "passive";
        }

        public static bool IsKnownShopStyle(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            return id.StartsWith("r60_") || id.StartsWith("r56_") || id.StartsWith("r54_bakery");
        }
    }
}
