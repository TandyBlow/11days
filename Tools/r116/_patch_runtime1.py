# -*- coding: utf-8 -*-
import io
ROOT = 'D:/others/TapTapGameJam/11days_U6_R11/'

p = ROOT + 'Assets/Scripts/MobileUIR5/R5ScenarioRunner.R116.cs'
s = io.open(p, encoding='utf-8').read()
old = '            for (int y = 0; y <= 20; y += 2) { if (y == 10) continue; R116PutRoad(road, 12, y); }\n            put("row_house", null, false, 0, 2, 0);'
new = '            for (int y = 0; y <= 20; y += 2) R116PutRoad(road, 12, y);\n            put("row_house", null, false, 0, 2, 0);'
assert old in s
s = s.replace(old, new)
a = s.find('        private void R116BuildShowcase(')
b = s.find('        // -r5scenario r116_build')
assert a > 0 and b > a
newshow = '''        private void R116BuildShowcase(Action<string, string, bool, int, int, int> put, Action<int, int, int> road)
        {
            for (int x = 0; x <= 38; x += 2) { if (x == 20) continue; R116PutRoad(road, x, 8); }
            for (int y = 0; y <= 26; y += 2) R116PutRoad(road, 20, y);
            // 南排（路南，朝北）
            put("coastal_restaurant", null, false, 0, 0, 0);
            put("cafe", null, false, 8, 0, 1);
            put("bakery", "r60_ice_cream", false, 14, 0, 1);
            put("coastal_restaurant", "r60_seafood_restaurant", false, 22, 0, 0);
            put("bakery", "r60_dessert_house", false, 30, 0, 1);
            put("stone_house", null, false, 36, 0, 0);
            put("stall", "r60_flower_cart", false, 0, 6, 0);
            put("stall", "r60_vegetable_stall", false, 2, 6, 0);
            put("bench", null, false, 4, 6, 0);
            put("lamp", null, false, 6, 6, 0);
            put("big_tree", null, false, 8, 6, 0);
            put("flowerbed", null, false, 10, 6, 0);
            put("lamp", null, false, 12, 6, 0);
            put("bench", null, false, 14, 6, 0);
            put("big_tree", null, false, 24, 6, 0);
            put("lamp", null, false, 26, 6, 0);
            // 北排（路北）：生产区 + 住宅
            put("orchard", null, false, 0, 10, 0);
            put("ranch", null, false, 6, 10, 0);
            put("fishery", null, false, 14, 10, 0);
            put("well", null, false, 16, 14, 0);
            put("lamp", null, false, 18, 14, 0);
            put("garden_cabin", "r59_color_terrace", false, 22, 10, 0);
            put("stone_house", "r59_white_stone_cottage", false, 28, 10, 0);
            put("garden_cabin", "r59_flower_vine_cabin", false, 32, 10, 0);
            put("lamp", null, false, 38, 10, 0);
            // 第三排（路南）：公共设施 + 商业
            put("market", null, false, 0, 16, 0);
            put("cafe", "r60_wine_bar", false, 8, 16, 0);
            put("apartment", null, false, 14, 16, 0);
            put("clinic", null, false, 22, 16, 0);
            put("fish_shop", null, false, 28, 16, 0);
            put("pottery_shop", "r60_instrument_shop", false, 32, 16, 0);
            put("pottery_shop", "r60_clock_shop", false, 32, 20, 0);
            // 第四排与绿化
            put("row_house", null, false, 0, 24, 0);
            put("clock_tower", null, false, 8, 24, 0);
            put("big_tree", null, false, 12, 24, 0);
            put("bench", null, false, 14, 24, 0);
            put("lamp", null, false, 16, 24, 0);
            put("big_tree", null, false, 18, 24, 0);
            put("fishery", null, false, 22, 24, 0);
            put("flower_shop", null, false, 28, 22, 0);
            put("bench", null, false, 32, 24, 0);
            put("big_tree", null, false, 28, 26, 0);
            put("lamp", null, false, 32, 26, 0);
            put("pottery_shop", null, false, 34, 24, 0);
        }

'''
s = s[:a] + newshow + s[b:]
io.open(p, 'w', encoding='utf-8', newline='\n').write(s)
print('r116.cs ok')

p2 = ROOT + 'Assets/Scripts/MobileUIR5/R5ScenarioRunner.R114.cs'
t = io.open(p2, encoding='utf-8').read()
a = t.find('            if (lay == "A")')
b = t.find('            liveEnsure(e, r3);', a)
assert a > 0 and b > a
chain = '''            if (lay == "A") R116LayoutA(put, road);
            else if (lay == "B") R116LayoutB(put, road);
            else if (lay == "C") R116LayoutC(put, road);
            else if (lay == "D") R116LayoutD(put, road);
            else if (lay == "E") R116LayoutE(put, road);
            else if (lay == "F") R116LayoutF(put, road);
            else if (lay == "G") R116LayoutG(put, road);
            else if (lay == "H") R116LayoutH(put, road);
            else if (lay == "I") R116LayoutI(put, road);
            else if (lay == "J") R116LayoutJ(put, road);
            else if (lay == "K") R116LayoutK(put, road);
            else if (lay == "L") R116BuildDense(put, road);
'''
t = t[:a] + chain + t[b:]
old1 = '''            if (lay == "G" && e.fountain != null)
            {
                placed.Add(new Vector2Int(e.fountain.x, e.fountain.y));
                placed.Add(new Vector2Int(e.fountain.x + e.fountain.w - 1, e.fountain.y + e.fountain.h - 1));
            }
'''
assert old1 in t
t = t.replace(old1, '')
old2 = '''                if (lay == "G" && e.fountain != null && b != e.fountain)
                {
                    bool inRing = false;
                    foreach (var r in placedRows)
                    {
                        var rd = r as Dictionary<string, object>;
                        if (rd != null && rd.ContainsKey("x") && Convert.ToInt32(rd["x"]) == b.x && Convert.ToInt32(rd["y"]) == b.y) { inRing = true; break; }
                    }
                    if (!inRing) continue;
                }
                else if (lay != "G" && placedRows.Count >= 0 && b == e.fountain) continue;
'''
assert old2 in t
t = t.replace(old2, '                if (b == e.fountain) continue;\n')
old3 = '            Check("r114 catalog 96+48", normalN == 96 && trueN == 48, "normal=" + normalN + " true=" + trueN + " all=" + items.Count);'
new3 = '            Check("r114 catalog dynamic", normalN == R114VisualFit.AllEntries().Count && normalN > 0 && trueN > 0 && items.Count == normalN + trueN, "normal=" + normalN + " true=" + trueN + " all=" + items.Count + " entries=" + R114VisualFit.AllEntries().Count);'
assert old3 in t
t = t.replace(old3, new3)
old4 = '''            if (go != null && rot != 0)
            {
                R56Storefront st = go.GetComponent<R56Storefront>();
                if (st != null) st.SetState(rot);
                R114VisualFit fit = go.GetComponent<R114VisualFit>();
                if (fit != null) fit.ApplyNow();
            }
            return go;'''
new4 = '''            if (go != null && rot != 0)
            {
                R56Storefront st = go.GetComponent<R56Storefront>();
                if (st != null) st.SetState(rot);
                R55Orientable ori = go.GetComponent<R55Orientable>();
                if (ori != null) ori.SetState(rot & 1);
                R114VisualFit fit = go.GetComponent<R114VisualFit>();
                if (fit != null) fit.ApplyNow();
            }
            return go;'''
assert old4 in t
t = t.replace(old4, new4)
old5 = '''            if (b.d != null && b.d.swap_footprint)
            {
                R56Storefront st = inst.GetComponent<R56Storefront>();
                if (st != null) st.SetState(b.rot);
            }
            FountainZone.RegisterOnGrid'''
new5 = '''            if (b.d != null && b.d.swap_footprint)
            {
                R56Storefront st = inst.GetComponent<R56Storefront>();
                if (st != null) st.SetState(b.rot);
                R55Orientable ori = inst.GetComponent<R55Orientable>();
                if (ori != null) ori.SetState(b.rot & 1);
            }
            FountainZone.RegisterOnGrid'''
assert old5 in t
t = t.replace(old5, new5)
io.open(p2, 'w', encoding='utf-8', newline='\n').write(t)
print('r114.cs ok')

p3 = ROOT + 'Assets/Scripts/MobileUIR5/R5ScenarioRunner.cs'
u = io.open(p3, encoding='utf-8').read()
old = '                case "r114_reload": body = RunR114Reload(); break;'
new = '                case "r114_reload": body = RunR114Reload(); break;\n                case "r116_build": body = RunR116Build(); break;'
assert old in u
u = u.replace(old, new)
io.open(p3, 'w', encoding='utf-8', newline='\n').write(u)
print('dispatch ok')
