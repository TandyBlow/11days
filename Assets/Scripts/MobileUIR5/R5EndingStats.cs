using System.Collections.Generic;
using EconomyR3;
using UnityEngine;

namespace MobileUIR5
{
    // Ending summary from real R3 nine-day flow; legacy mode keeps old counters.
    public static class R5EndingStats
    {
        public static void Fill(int day, int population, int money, int buildingCount, int roads, int farms,
            int alive, int spawned, int killed, int battleBuildings, out string left, out string right)
        {
            EconomyR3Runtime rt = EconomyR3Runtime.Instance;
            ER3Engine e = rt != null ? rt.engine : null;
            if (EconomyR3Mode.Enabled && e != null)
            {
                Dictionary<string, object> sum = null;
                if (rt.day10Snapshot != null)
                {
                    object s;
                    if (rt.day10Snapshot.TryGetValue("summary", out s)) sum = s as Dictionary<string, object>;
                }
                if (sum == null) sum = e.summary_data;
                if (sum == null) sum = e.FinalizeGame();

                int totalIncome = Mathf.RoundToInt((float)J.Num(sum, "total_income"));
                int resIncome = Mathf.RoundToInt((float)J.Num(sum, "income_res"));
                int shopIncome = Mathf.RoundToInt((float)J.Num(sum, "income_shop"));
                int spend = Mathf.RoundToInt((float)J.Num(sum, "total_spend"));
                int refund = Mathf.RoundToInt((float)J.Num(sum, "total_refund"));
                double prod = J.Num(sum, "total_prod");
                double sold = J.Num(sum, "total_sold");
                double life = e.flow != null && e.flow.ContainsKey("goods_life") ? e.flow["goods_life"] : 0;
                int shortage = J.Int(sum, "shortage_events");
                int pop = J.Int(sum, "final_pop", population);
                int funds = Mathf.RoundToInt((float)J.Num(sum, "final_funds", money));
                var counts = J.Obj(sum, "final_counts");
                if (counts == null) counts = J.Obj(sum, "final_counts") ?? new Dictionary<string, object>();
                int r3Roads = roads;
                int r3Farms = farms;
                if (sum.ContainsKey("final_counts"))
                {
                    object fc;
                    if (sum.TryGetValue("final_counts", out fc) && fc != null)
                    {
                        var fd = fc as Dictionary<string, object>;
                        var fi = fc as Dictionary<string, int>;
                        var fdd = fc as Dictionary<string, double>;
                        if (fd != null)
                        {
                            r3Roads = (int)J.Num(fd, "road");
                            r3Farms = (int)J.Num(fd, "farm");
                        }
                        else if (fi != null)
                        {
                            int v;
                            fi.TryGetValue("road", out v); r3Roads = v;
                            fi.TryGetValue("farm", out v); r3Farms = v;
                        }
                        else if (fdd != null)
                        {
                            double v;
                            fdd.TryGetValue("road", out v); r3Roads = (int)System.Math.Round(v);
                            fdd.TryGetValue("farm", out v); r3Farms = (int)System.Math.Round(v);
                        }
                    }
                }
                int finalBuildings = J.Int(sum, "final_buildings", battleBuildings);
                left = "第 " + day + " 日\n" +
                       "剩余建筑 " + alive + "/" + Mathf.Max(battleBuildings, finalBuildings) + "\n" +
                       "居民 " + pop + "\n" +
                       "道路 " + r3Roads + " · 农田 " + r3Farms + "\n" +
                       "商品生产 " + R5Fmt.Num(prod) + "\n" +
                       "商品销售 " + R5Fmt.Num(sold) + "\n" +
                       "生活消耗 " + R5Fmt.Num(life);
                right = "累计经营收入 " + totalIncome + "\n" +
                        "住宅收入 " + resIncome + "\n" +
                        "商业收入 " + shopIncome + "\n" +
                        "建造支出 " + spend + "\n" +
                        "拆除退款 " + refund + "\n" +
                        "缺粮 " + shortage + " 次\n" +
                        "金币 " + funds + " · 影子 " + killed + "/" + spawned;
                return;
            }

            GameManager gm = GameManager.Existing;
            int collected = gm != null ? gm.totalMoneyCollected : 0;
            int shop = gm != null ? gm.totalShopIncome : 0;
            int trade = gm != null ? gm.totalTradeIncome : 0;
            int buildSpend = gm != null ? gm.totalBuildSpend : 0;
            int shortageLegacy = gm != null ? gm.foodShortageCount : 0;
            left = "第 " + day + " 日\n建筑 " + alive + "/" + battleBuildings + "\n居民 " + population + "\n道路 " + roads + "\n农田 " + farms + "\n金币 " + money;
            right = "累计收入 " + collected + "\n商铺收入 " + shop + "\n外销收入 " + trade + "\n建设支出 " + buildSpend + "\n缺粮 " + shortageLegacy + " 次\n影子 " + killed + "/" + spawned;
        }
    }
}
