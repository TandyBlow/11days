using System;
using System.Collections.Generic;

namespace Day10
{
    // R12.0.1 experiment hooks: memory-driven battle effects, configured per run by Runner.
    public static class ExpHooks
    {
        public class Aura
        {
            public double cx, cy, radius;
            public double pauseSec, pauseEvery, dissipateDps, slowMult = 1.0;
            public double nextAt;
        }

        public static double bldDmgMult = 1.0;
        public static double fountainDmgMult = 1.0;
        public static double fountainBudget = -1.0;
        public static Dictionary<int, double> bldDmgMultByIdx = new Dictionary<int, double>();
        public static List<Aura> auras = new List<Aura>();

        public static void Reset()
        {
            bldDmgMult = 1.0;
            fountainDmgMult = 1.0;
            fountainBudget = -1.0;
            bldDmgMultByIdx.Clear();
            auras.Clear();
        }

        public static double BuildingDamageMult(int bi)
        {
            double m = bldDmgMult;
            double extra;
            if (bldDmgMultByIdx.TryGetValue(bi, out extra)) m *= extra;
            return m;
        }

        public static double FountainDamageMult() { return fountainDmgMult; }

        public static double AbsorbFountainDamage(double dmg)
        {
            if (fountainBudget < 0) return dmg;
            if (fountainBudget <= 0) return dmg;
            double used = Math.Min(fountainBudget, dmg);
            fountainBudget -= used;
            return dmg - used;
        }

        public static void Tick(DestroySimulation sim, double t)
        {
            if (auras.Count == 0 || sim.monsters == null) return;
            int W = sim.L.W, H = sim.L.H;
            foreach (var m in sim.monsters)
            {
                if (m == null || m.resolved || m.state == "stranded" || m.state == "dissipated") continue;
                if (m.cell < 0 || m.cell >= W * H) continue;
                double mx = (m.cell % W) + 0.5, my = (m.cell / W) + 0.5;
                for (int ai = 0; ai < auras.Count; ai++)
                {
                    var a = auras[ai];
                    double dx = mx - a.cx, dy = my - a.cy;
                    if (dx * dx + dy * dy > a.radius * a.radius) continue;
                    if (a.dissipateDps > 0 && m.hp > 0)
                    {
                        m.hp -= Math.Min(a.dissipateDps * sim.dt, m.hp);
                        if (m.hp <= 0.0001)
                        {
                            m.hp = 0;
                            sim.Dissipate(m, "memory_aura", t);
                            break;
                        }
                    }
                    if (a.pauseSec > 0 && a.pauseEvery > 0)
                    {
                        if (t >= a.nextAt)
                        {
                            a.nextAt = t + a.pauseEvery;
                            if (m.attackPausedUntil < t + a.pauseSec) m.attackPausedUntil = t + a.pauseSec;
                        }
                    }
                    if (a.slowMult < 1.0)
                    {
                        if (t >= m.slowUntil) { m.slowMult = a.slowMult; m.slowUntil = t + 0.25; }
                    }
                    else if (t < m.slowUntil && m.slowMult < 1.0)
                    {
                        // aura slow always refreshed while inside (0.25s windows overlap)
                    }
                }
            }
            // keep aura slow refreshed: need periodic re-application each tick
            foreach (var m in sim.monsters)
            {
                if (m == null || m.resolved || m.state == "stranded" || m.state == "dissipated") continue;
                if (m.cell < 0 || m.cell >= W * H) continue;
                double mx = (m.cell % W) + 0.5, my = (m.cell / W) + 0.5;
                for (int ai = 0; ai < auras.Count; ai++)
                {
                    var a = auras[ai];
                    if (a.slowMult >= 1.0) continue;
                    double dx = mx - a.cx, dy = my - a.cy;
                    if (dx * dx + dy * dy <= a.radius * a.radius)
                    {
                        m.slowMult = a.slowMult;
                        m.slowUntil = t + 0.25;
                    }
                }
            }
        }
    }
}
