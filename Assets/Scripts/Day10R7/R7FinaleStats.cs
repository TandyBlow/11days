using UnityEngine;
using D10 = Day10;

namespace Day10R7
{
    // Supplies the existing ending card with real R7 battle numbers instead of legacy FinaleManager counters.
    public static class R7FinaleStats
    {
        public static R7BattleController Current { get; private set; }
        public static bool Live { get; private set; }

        public static void Set(R7BattleController c, bool live)
        {
            Current = c; Live = live;
        }

        public static void Clear()
        {
            Current = null;
        }

        public static bool TryFill(int day, int population, int money, int buildingCount, int roads, int farms,
            out string left, out string right)
        {
            left = null; right = null;
            if (Current == null || Current.summary == null) return false;
            D10.SimSummary s = Current.summary;
            int alive = buildingCount;
            int battleBuildings = buildingCount;
            int spawned = s.reachableResidents;
            int killed = s.dissipated;
            EconomyR3.EconomyR3Runtime rt = EconomyR3.EconomyR3Runtime.Instance;
            bool hasR3 = Live && EconomyR3Mode.Enabled && rt != null && rt.engine != null;
            if (hasR3)
            {
                MobileUIR5.R5EndingStats.Fill(day, population, money, buildingCount, roads, farms,
                    alive, spawned, killed, battleBuildings, out left, out right);
                return left != null;
            }
            float maxDur = Current.cfg != null && Current.cfg.fountainMaxDurability > 0 ? (float)Current.cfg.fountainMaxDurability : 100f;
            left = "第 " + day + " 日\n剩余建筑 " + alive + "/" + battleBuildings + "\n居民 " + s.populationTotal
                + "\n道路 " + roads + " · 农田 " + farms
                + "\n获救 " + s.rescued + "\n消散 " + s.dissipated
                + "\n喷泉 " + Mathf.CeilToInt((float)s.fountainDurability) + "/" + Mathf.RoundToInt(maxDur);
            right = "战斗时长 " + s.durationSeconds.ToString("0.0") + " 秒\n波次 " + s.waveCount
                + "\n琪拉施放 " + s.kiraCasts + "\n抵达居民 " + s.reachableResidents
                + "\n无法到达 " + s.strandedResidents + "\n金币 " + money + " · 影子 " + killed + "/" + spawned;
            return true;
        }
    }
}
