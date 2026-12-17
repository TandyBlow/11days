using System;
using UnityEngine;

namespace FlashbackR6
{
    public enum FlashbackFinishReason { None, Completed, Skipped, Fallback, Aborted }

    public class FlashbackR6Session
    {
        public FlashbackR6DayPlan plan;
        public FlashbackR6Options options;

        public float elapsed;
        public int shotIndex;
        public float shotLocal;
        public bool finished;
        public FlashbackFinishReason finishReason;
        public int finishCount;
        public bool paused;
        public bool pausedByBackground;
        public float skipProgress;
        public bool skipHolding;
        public bool skipCanceled;
        public int loops;
        public int tapToggles;
        public int backgroundEvents;
        public int activePointer = int.MinValue;
        public Rect skipRect;
        public float tapMaxDistance = 26f;

        public event Action<int, int> OnShotChanged;
        public event Action<int> OnCue;
        public event Action<FlashbackFinishReason> OnFinish;
        public event Action OnLoop;
        public event Action<bool> OnPauseChanged;

        private bool[] fired;
        private int startShotIndex;
        private float clock;
        private Vector2 downPos;
        private float downAt;
        private bool pointerOnSkip;

        public FlashbackR6Shot Shot
        {
            get { return plan != null && shotIndex >= 0 && shotIndex < plan.shots.Length ? plan.shots[shotIndex] : null; }
        }

        public void Begin(FlashbackR6DayPlan dayPlan, FlashbackR6Options opts)
        {
            plan = dayPlan;
            options = opts ?? new FlashbackR6Options();
            startShotIndex = Mathf.Clamp(options.startShot, 0, plan.shots.Length - 1);
            shotIndex = startShotIndex;
            elapsed = plan.shots[startShotIndex].start;
            shotLocal = 0f;
            fired = new bool[plan.shots.Length];
            for (int i = 0; i < startShotIndex; i++) fired[i] = true;
            clock = 0f;
            finished = false;
            finishReason = FlashbackFinishReason.None;
            finishCount = 0;
            paused = false;
            pausedByBackground = false;
            skipProgress = 0f;
            skipHolding = false;
            skipCanceled = false;
            loops = 0;
            tapToggles = 0;
            backgroundEvents = 0;
            activePointer = int.MinValue;
        }

        public void Tick(float dt)
        {
            dt = Mathf.Max(0f, dt);
            clock += dt;
            if (finished) return;

            if (skipHolding && !skipCanceled)
            {
                skipProgress = Mathf.Clamp01(skipProgress + dt / FlashbackR6Data.SkipHoldSeconds);
                if (skipProgress >= 1f)
                {
                    Finish(FlashbackFinishReason.Skipped);
                    return;
                }
            }

            if (!paused)
            {
                elapsed += dt;
                if (options != null && options.loop)
                {
                    while (elapsed >= plan.total)
                    {
                        elapsed -= plan.total;
                        loops++;
                        ClearFired();
                        OnLoop?.Invoke();
                    }
                }
                else if (elapsed >= plan.total)
                {
                    elapsed = plan.total;
                    UpdateShot();
                    FireCues();
                    Finish(FlashbackFinishReason.Completed);
                    return;
                }
            }

            UpdateShot();
            FireCues();
        }

        private void ClearFired()
        {
            if (fired != null) for (int i = 0; i < fired.Length; i++) fired[i] = false;
        }

        private void UpdateShot()
        {
            if (plan == null || plan.shots.Length == 0) return;
            int idx = plan.ShotIndexAt(elapsed);
            if (elapsed >= plan.total) idx = plan.shots.Length - 1;
            shotLocal = Mathf.Max(0f, elapsed - plan.shots[idx].start);
            if (idx != shotIndex)
            {
                int prev = shotIndex;
                shotIndex = idx;
                OnShotChanged?.Invoke(prev, idx);
            }
        }

        private void FireCues()
        {
            if (plan == null || fired == null) return;
            for (int i = 0; i < plan.shots.Length; i++)
            {
                if (fired[i]) continue;
                if (elapsed >= plan.CueTime(i))
                {
                    fired[i] = true;
                    OnCue?.Invoke(i);
                }
            }
        }

        public bool ContainsSkip(Vector2 pos)
        {
            return skipRect.width > 0f && skipRect.height > 0f && skipRect.Contains(pos);
        }

        public void PointerDown(int id, Vector2 pos)
        {
            if (finished || activePointer != int.MinValue) return;
            activePointer = id;
            downPos = pos;
            downAt = clock;
            pointerOnSkip = ContainsSkip(pos);
            if (pointerOnSkip)
            {
                skipHolding = true;
                skipCanceled = false;
                skipProgress = 0f;
            }
        }

        public void PointerMove(int id, Vector2 pos)
        {
            if (finished || id != activePointer) return;
            if (pointerOnSkip && skipHolding && !skipCanceled)
            {
                if (!ContainsSkip(pos))
                {
                    skipCanceled = true;
                    skipHolding = false;
                    skipProgress = 0f;
                }
            }
        }

        public void PointerUp(int id, Vector2 pos, bool canceled)
        {
            if (id != activePointer) return;
            activePointer = int.MinValue;
            if (finished) return;
            if (pointerOnSkip)
            {
                skipHolding = false;
                skipCanceled = false;
                skipProgress = 0f;
                return;
            }
            float dur = clock - downAt;
            if (!canceled && dur <= FlashbackR6Data.TapMaxSeconds && (pos - downPos).sqrMagnitude <= tapMaxDistance * tapMaxDistance)
            {
                tapToggles++;
                paused = !paused;
                if (!paused) pausedByBackground = false;
                OnPauseChanged?.Invoke(paused);
            }
        }

        public void CancelPointer()
        {
            activePointer = int.MinValue;
            skipHolding = false;
            skipCanceled = false;
            skipProgress = 0f;
        }

        public void OnBackground(bool background)
        {
            if (finished) return;
            backgroundEvents++;
            if (background)
            {
                CancelPointer();
                if (!paused)
                {
                    paused = true;
                    pausedByBackground = true;
                    OnPauseChanged?.Invoke(true);
                }
                else
                {
                    pausedByBackground = true;
                }
            }
        }

        public void OnForeground()
        {
            if (finished) return;
            backgroundEvents++;
        }

        public void DebugTogglePause(bool value)
        {
            if (finished || paused == value) return;
            paused = value;
            if (!paused) pausedByBackground = false;
            OnPauseChanged?.Invoke(paused);
        }

        public void RequestSkip()
        {
            if (!finished) Finish(FlashbackFinishReason.Skipped);
        }

        public void RequestFinish(FlashbackFinishReason reason)
        {
            if (!finished) Finish(reason);
        }

        private void Finish(FlashbackFinishReason reason)
        {
            if (finished) return;
            finished = true;
            finishReason = reason;
            finishCount++;
            skipHolding = false;
            skipProgress = 0f;
            activePointer = int.MinValue;
            OnFinish?.Invoke(reason);
        }

        public FlashbackR6Line ActiveLine()
        {
            if (plan == null) return null;
            return plan.LineAt(shotIndex, shotLocal);
        }
    }
}
