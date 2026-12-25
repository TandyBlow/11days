using System.Globalization;

// Player-facing Chinese text derived from the r2_rec config (cards, detail panel, warnings).
public static class EconomyR3Text
{
    public static string CatName(string cat)
    {
        switch (cat)
        {
            case "residence": return "住宅";
            case "commerce": return "商铺";
            case "production": return "生产";
            case "public": return "公共";
            case "scenery": return "景观";
            case "road": return "道路";
            default: return cat;
        }
    }

    static string N(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
    static string Pct(double v) => "+" + (v * 100.0).ToString("0.#", CultureInfo.InvariantCulture) + "%";

    public static string ListEffect(EconomyR3.ER3BuildingDef d)
    {
        if (d == null) return "";
        if (R61DecorationEconomy.IsR61(d.id)) return R61DecorationEconomy.EffectText(d.id);
        switch (d.cat)
        {
            case "residence":
            {
                string s = "人口 " + d.pop + " · 收入 " + N(d.income) + "/分";
                if (d.coast_income > 0) s += " · 靠海" + Pct(d.coast_income);
                if (d.no_life) s += " · 不耗货";
                if (d.shallow_ok) s += " · 可建浅滩";
                if (d.shortage_penalty > 0) s += " · 缺粮减收";
                return s;
            }
            case "commerce":
            {
                string s = "售价 " + N(d.price) + " · 销量 " + N(d.sales) + "/分 · 服务 " + N(d.dist) + " 格";
                if (d.move_no_downtime) s += " · 快建1秒/移不停业";
                return s;
            }
            case "production":
                if (d.id == "farm") return "可种小麦/胡萝卜/番茄/南瓜";
                if (d.first_cycle > 0) return "每 " + N(d.cycle) + " 秒产 " + N(d.out_) + " 货（首次 " + N(d.first_cycle) + " 秒）";
                return "每 " + N(d.cycle) + " 秒产 " + N(d.out_) + " 货";
            case "public":
                return PublicEffect(d);
            case "scenery":
            {
                string s = "景观 +" + N(d.scenery_value) + " · 半径 " + N(d.radius) + " 格";
                switch (d.id)
                {
                    case "big_tree": s += " · 相邻住宅收入" + Pct(d.adj_res_income); break;
                    case "flowerbed": s += " · 相邻咖啡/花店售价" + Pct(d.adj_shop_price); break;
                    case "bench": s += " · 购物需求" + Pct(d.bench_demand_bonus); break;
                    case "lamp": s += " · 夜间销量" + Pct(d.lamp_night_sales); break;
                    case "fountain": s += " · 库存上限 +" + N(d.cap_bonus); break;
                    case "heart_of_sea": s += " · 全岛收入" + Pct(d.island_income_bonus); break;
                }
                if (d.ng_only) s += " · 二周目";
                return s;
            }
            default:
                return "连通喷泉的 2×2 道路";
        }
    }

    public static string PublicEffect(EconomyR3.ER3BuildingDef d)
    {
        switch (d.id)
        {
            case "well": return "半径 " + d.radius + " · 附近农田产量" + Pct(d.well_bonus);
            case "clinic": return "半径 " + d.radius + " · 生活消耗 -" + (d.clinic_life_discount * 100).ToString("0.#", CultureInfo.InvariantCulture) + "%";
            case "market":
            {
                double cap = d.cap_bonus > 0.0001 ? d.cap_bonus
                    : (EconomyR3Mode.Config != null ? EconomyR3Mode.Config.rules.market_cap : 0);
                string m = "半径 " + d.radius + " · 购物需求" + Pct(d.market_demand_bonus);
                if (cap > 0.0001) m += " · 库存上限+" + N(cap);
                return m;
            }
            case "clock_tower": return "半径 " + d.radius + " · 住宅/农田" + Pct(d.clock_bonus);
            case "lookout": return "半径 " + d.radius + " · 商铺服务距离 +" + N(d.lookout_dist_bonus);
            default: return "半径 " + d.radius;
        }
    }

    // Day-10 defense compatibility label for the handoff snapshot.
    public static string DefenseIntegration(EconomyR3.ER3BuildingDef d)
    {
        if (R61DecorationEconomy.IsR61(d.id)) return "decorative_not_combat";
        if (d.cat == "road") return "not_combat";
        if (d.id == "fountain") return "legacy_fountain_slow_aura";
        if (d.id == "heart_of_sea") return "legacy_heart_landmark";
        if (d.id == "big_tree") return "legacy_tree_single_tower";
        if (d.id == "lookout") return "legacy_lookout_aoe_tower";
        if (d.id == "well" || d.id == "clinic") return "compat_" + d.id + "_protect_heal";
        if (d.id == "bench") return "compat_bench_protect_ward";
        if (d.id == "market") return "compat_market_support";
        if (d.id == "flowerbed") return "compat_flowerbed_support";
        if (d.id == "lamp") return "compat_lamp_support";
        if (d.id == "clock_tower") return "compat_clock_slow";
        if (d.cat == "residence" || d.cat == "commerce") return "legacy_residence_commerce_body; true_version_=legacy_protect_support";
        return "pending_r3_skill";
    }

    public static string WarningText(EconomyR3.ER3Engine e, out int count)
    {
        count = 0;
        if (e == null) return "";
        var sb = new System.Text.StringBuilder();
        int shortN = 0, outN = 0, discN = 0;
        foreach (var b in e.buildings)
        {
            if (b.state != 1) continue;
            if (b.d.cat == "residence" && b.shortage_active) shortN++;
            if (b.d.cat == "commerce" && b.stocked_out) outN++;
            if ((b.d.cat == "residence" || b.d.cat == "commerce") && !b.accessible) discN++;
        }
        if (shortN > 0) { sb.Append("缺粮警告："); sb.Append(shortN); sb.Append(" 栋住宅正在减收 · "); count++; }
        if (outN > 0) { sb.Append("缺货："); sb.Append(outN); sb.Append(" 家商铺等待补货 · "); count++; }
        if (e.stock >= e.cap - 1e-6) { sb.Append("库存已满：多余货物会溢出 · "); count++; }
        if (discN > 0) { sb.Append("未通道路："); sb.Append(discN); sb.Append(" 栋住宅/商铺未连通喷泉路网 · "); count++; }
        string s = sb.ToString();
        return s.TrimEnd(' ', '·');
    }
}
