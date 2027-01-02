using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace MobileUIR5
{
    // Unified pointer state: map pan / pinch / tap / placement drag / edge cases.
    public class R5Touch
    {
        private class Ptr
        {
            public int id;
            public Vector2 pos, downPos, lastPos;
            public float downTime;
            public bool overUi;
            public bool isMap;
            public bool dragging;
            public bool inert;
            public bool raw;
            public bool longFired;
        }

        private R5MobileUI ui;
        private readonly Dictionary<int, Ptr> ptrs = new Dictionary<int, Ptr>();
        private bool multiUsed;
        private bool swallowUntilRelease;
        private bool pinchActive;
        private float lastPinchDist;
        private Vector2 lastPinchMid;
        private readonly List<RaycastResult> rayHits = new List<RaycastResult>();

        public bool InjectMode;
        public int TapCount;
        public int DragCount;
        public int PinchCount;
        public int PointerCount { get { return ptrs.Count; } }
        public bool PointerTracking { get { return ptrs.Count > 0; } }

        public R5Touch(R5MobileUI owner)
        {
            ui = owner;
        }

        public bool IsOverUi(Vector2 screenPos)
        {
            if (EventSystem.current == null) return false;
            var ped = new PointerEventData(EventSystem.current) { position = screenPos };
            rayHits.Clear();
            EventSystem.current.RaycastAll(ped, rayHits);
            return rayHits.Count > 0;
        }

        public void ResetAll()
        {
            foreach (var kv in ptrs)
            {
                Ptr p = kv.Value;
                if (p.isMap && !p.inert && (p.dragging || p.raw)) ui.OnMapPointerUp(p.pos, true);
            }
            ptrs.Clear();
            multiUsed = false;
            pinchActive = false;
        }

        private void CancelSingleForMulti()
        {
            foreach (var kv in ptrs)
            {
                Ptr p = kv.Value;
                if (!p.isMap || p.inert) continue;
                if (p.dragging || p.raw) ui.OnMapPointerUp(p.pos, true);
                p.dragging = false;
                p.inert = true;
            }
        }

        private bool AnyMapDragging()
        {
            foreach (var kv in ptrs) if (kv.Value.isMap && kv.Value.dragging) return true;
            return false;
        }

        private int MapCount()
        {
            int n = 0;
            foreach (var kv in ptrs) if (kv.Value.isMap) n++;
            return n;
        }

        // ===== event entry points (real input and injection share these)

        public void ArmSwallow()
        {
            // 菜单里那次按下/松开不算地图输入：还有指针按着时吞到全部松开
            if (ptrs.Count > 0) swallowUntilRelease = true;
        }

        public void Down(int id, Vector2 pos)
        {
            bool overUi = IsOverUi(pos);
            ui.PointerIsTouch = id != -1;
            var p = new Ptr { id = id, pos = pos, downPos = pos, lastPos = pos, downTime = Time.unscaledTime, overUi = overUi };
            ptrs[id] = p;
            if (!ui.Active || overUi || swallowUntilRelease) { p.isMap = false; return; }
            int others = 0;
            foreach (var kv in ptrs) if (kv.Key != id && kv.Value.isMap) others++;
            if (others > 0 || multiUsed)
            {
                p.isMap = true;
                p.inert = true;
                if (!multiUsed)
                {
                    multiUsed = true;
                    CancelSingleForMulti();
                }
                return;
            }
            p.isMap = true;
            if (!ui.OnMapPointerDown(pos))
            {
                p.isMap = false;
            }
            else if (ui.PointerCapturesRaw)
            {
                // 锁定后的道路拖拽跳过位移阈值，按下即开始
                p.raw = true;
            }
        }

        public void Move(int id, Vector2 pos)
        {
            Ptr p;
            if (!ptrs.TryGetValue(id, out p)) return;
            ui.PointerIsTouch = id != -1;
            p.pos = pos;
            if (!ui.Active || p.inert || !p.isMap || multiUsed)
            {
                p.lastPos = pos;
                return;
            }
            if (!p.dragging)
            {
                if (!p.raw)
                {
                    float dz = MoveSlop();
                    if ((pos - p.downPos).sqrMagnitude < dz * dz)
                    {
                        p.lastPos = pos;
                        return;
                    }
                }
                p.dragging = true;
                DragCount++;
            }
            Vector2 delta = pos - p.lastPos;
            p.lastPos = pos;
            ui.OnMapPointerDrag(pos, delta);
        }

        public void Up(int id, Vector2 pos, bool canceled)
        {
            Ptr p;
            if (!ptrs.TryGetValue(id, out p)) return;
            ui.PointerIsTouch = id != -1;
            ptrs.Remove(id);
            if (ui.Active && p.isMap)
            {
                if (p.inert)
                {
                    ui.OnMapPointerUp(pos, true);
                }
                else if (p.raw)
                {
                    ui.OnMapPointerUp(pos, canceled);
                }
                else if (p.dragging || canceled)
                {
                    ui.OnMapPointerUp(pos, true);
                }
                else if (p.longFired)
                {
                    // 长按已触发，松手不再算轻点
                }
                else
                {
                    float dur = Time.unscaledTime - p.downTime;
                    Vector2 d = pos - p.downPos;
                    // 拖动判定与轻点阈值统一：阈值内松手一律算轻点
                    float tapDist = MoveSlop();
                    if (dur < 0.6f && d.sqrMagnitude <= tapDist * tapDist && !IsOverUi(pos))
                    {
                        TapCount++;
                        ui.OnMapTap(pos);
                    }
                    else
                    {
                        ui.OnMapPointerUp(pos, true);
                    }
                }
            }
            if (MapCount() == 0)
            {
                multiUsed = false;
                pinchActive = false;
            }
            if (ptrs.Count == 0) swallowUntilRelease = false;
        }

        public void InjectDown(int id, Vector2 pos) { Down(id, pos); }
        public void InjectMove(int id, Vector2 pos) { Move(id, pos); }
        public void InjectUp(int id, Vector2 pos) { Up(id, pos, false); }
        public void InjectCancel(int id, Vector2 pos) { Up(id, pos, true); }

        // 轻点/拖动的统一位移阈值（屏幕像素）
        public static float MoveSlop()
        {
            return 22f * Mathf.Max(0.6f, Screen.height / 1080f);
        }

        // ===== per-frame

        public void Tick()
        {
            if (InjectMode)
            {
                UpdatePinch();
                return;
            }
            if (!ui.Active)
            {
                if (ptrs.Count > 0) ResetAll();
                return;
            }
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                ui.HandleBack();
            }
            if (Input.touchCount > 0)
            {
                for (int i = 0; i < Input.touchCount; i++)
                {
                    Touch t = Input.GetTouch(i);
                    switch (t.phase)
                    {
                        case TouchPhase.Began: Down(t.fingerId, t.position); break;
                        case TouchPhase.Moved:
                        case TouchPhase.Stationary: Move(t.fingerId, t.position); break;
                        case TouchPhase.Ended: Up(t.fingerId, t.position, false); break;
                        case TouchPhase.Canceled: Up(t.fingerId, t.position, true); break;
                    }
                }
            }
            else
            {
                Vector2 mp = Input.mousePosition;
                if (Input.GetMouseButtonDown(0)) Down(-1, mp);
                else if (Input.GetMouseButton(0)) Move(-1, mp);
                else if (Input.GetMouseButtonUp(0)) Up(-1, mp, false);
                if (Input.GetMouseButtonDown(1)) ui.HandleRightClick();
                float wheel = Input.mouseScrollDelta.y;
                if (Mathf.Abs(wheel) > 0.01f && WindowPointerGuard.WheelAllowed() && !IsOverUi(mp) && !AnyMapDragging() && !ui.PointerCapturesRaw)
                {
                    CameraController cc = ui.CameraCtrl;
                    if (cc != null) cc.ExternalZoom(cc.ExternalOrthoSize * (1f - wheel * 0.15f), mp);
                }
            }
            if (!InjectMode) TickLongPress();
            UpdatePinch();
        }

        private const float LongPressSeconds = 0.45f;

        private void TickLongPress()
        {
            if (!ui.CanMapLongPress) return;
            foreach (var kv in ptrs)
            {
                Ptr p = kv.Value;
                if (!p.isMap || p.inert || p.overUi || p.dragging || p.longFired) continue;
                if (Time.unscaledTime - p.downTime < LongPressSeconds) continue;
                p.longFired = true;
                ui.OnMapLongPress(p.pos);
            }
        }

        private void UpdatePinch()
        {
            if (!ui.Active || ui.PointerCapturesRaw)
            {
                pinchActive = false;
                return;
            }
            Ptr a = null, b = null;
            foreach (var kv in ptrs)
            {
                Ptr p = kv.Value;
                if (!p.isMap || p.overUi) continue;
                if (a == null) a = p;
                else if (b == null) { b = p; break; }
            }
            if (a == null || b == null)
            {
                pinchActive = false;
                return;
            }
            if (!multiUsed)
            {
                multiUsed = true;
                CancelSingleForMulti();
            }
            float dist = Vector2.Distance(a.pos, b.pos);
            Vector2 mid = (a.pos + b.pos) * 0.5f;
            if (!pinchActive)
            {
                pinchActive = true;
                PinchCount++;
                lastPinchDist = dist;
                lastPinchMid = mid;
                return;
            }
            if (dist > 10f && lastPinchDist > 10f)
            {
                float ratio = dist / lastPinchDist;
                CameraController cc = ui.CameraCtrl;
                if (cc != null)
                {
                    cc.ExternalZoom(cc.ExternalOrthoSize / ratio, mid);
                    Vector2 midDelta = mid - lastPinchMid;
                    if (midDelta.sqrMagnitude > 0.01f) cc.ExternalPan(midDelta);
                }
            }
            lastPinchDist = dist;
            lastPinchMid = mid;
        }
    }
}
