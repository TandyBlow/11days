using System;

namespace EconomyR3
{
    // Accumulates real frame time and yields whole 1-second simulation ticks.
    // Tick counts depend only on accumulated time, so 30/60/120 FPS and speed multipliers give identical results.
    public class ER3FixedTime
    {
        public double totalTime;
        public double speed = 1.0;
        public int ticksDone;
        const double TickLen = 1.0;
        const double Guard = 1e-6;

        public void Reset(double startTotalTime = 0.0, int startTicksDone = 0)
        {
            totalTime = startTotalTime;
            ticksDone = startTicksDone;
        }

        public int Advance(double frameDelta, Action beforeTick, Action tick)
        {
            if (frameDelta > 0) totalTime += frameDelta * speed;
            int target = (int)Math.Floor(totalTime / TickLen + Guard);
            int n = target - ticksDone;
            if (n <= 0) return 0;
            ticksDone = target;
            for (int i = 0; i < n; i++)
            {
                beforeTick?.Invoke();
                tick?.Invoke();
            }
            return n;
        }
    }
}
