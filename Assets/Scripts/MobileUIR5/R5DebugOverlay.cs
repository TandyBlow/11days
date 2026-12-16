using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MobileUIR5
{
    // Draws layout rect bounds in safe-root coordinates for visual acceptance screenshots.
    public class R5BoundsOverlay
    {
        private R5MobileUI ui;
        private RectTransform root;
        private R5MeshGraphic mesh;
        public bool Visible { get; private set; }

        public R5BoundsOverlay(R5MobileUI owner)
        {
            ui = owner;
            root = R5UiKit.Stretch(owner.dayLayer, "R5Bounds");
            root.pivot = new Vector2(0f, 0f);
            mesh = root.gameObject.AddComponent<R5MeshGraphic>();
            mesh.raycastTarget = false;
            mesh.color = Color.white;
            root.gameObject.SetActive(false);
        }

        public void Build()
        {
            if (root != null) root.SetAsLastSibling();
        }

        public void SetVisible(bool v)
        {
            Visible = v;
            if (root != null) root.gameObject.SetActive(v);
            if (v) Refresh(ui.CollectLayoutBounds());
        }

        public void Refresh(List<KeyValuePair<string, Rect>> list)
        {
            if (mesh == null) return;
            mesh.Clear();
            if (!Visible || list == null) return;
            float t = 2.5f;
            Color c = new Color(1f, 0.15f, 0.75f, 0.95f);
            foreach (var kv in list)
            {
                Rect r = kv.Value;
                AddLine(new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin), t, c);
                AddLine(new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMax), t, c);
                AddLine(new Vector2(r.xMax, r.yMax), new Vector2(r.xMin, r.yMax), t, c);
                AddLine(new Vector2(r.xMin, r.yMax), new Vector2(r.xMin, r.yMin), t, c);
            }
        }

        private void AddLine(Vector2 a, Vector2 b, float t, Color c)
        {
            Vector2 d = b - a;
            if (d.sqrMagnitude < 0.0001f) return;
            d.Normalize();
            Vector2 n = new Vector2(-d.y, d.x) * (t * 0.5f);
            mesh.AddQuad(a - n, a + n, b + n, b - n, c);
        }
    }

    // Dev-only panel: enabled in editor / development builds via -r5debug.
    public class R5DebugOverlay
    {
        private R5MobileUI ui;
        private RectTransform root;
        private RectTransform panel;
        private TextMeshProUGUI info;
        private float fpsAccum, fpsTimer;
        private int fpsFrames;
        private float fps;
        private float refreshTimer;
        private float textTimer;
        private float lastU = -1f;
        private readonly List<GameObject> built = new List<GameObject>();
        public bool Enabled { get; private set; }

        public R5DebugOverlay(R5MobileUI owner)
        {
            ui = owner;
        }

        private static bool DevAllowed
        {
            get
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                return true;
#else
                return false;
#endif
            }
        }

        public bool TryEnableFromArgs(string[] args)
        {
            if (args == null || !DevAllowed) return false;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-r5debug") { Enable(); return true; }
            }
            return false;
        }

        public void Enable()
        {
            if (!DevAllowed || Enabled) return;
            Enabled = true;
            if (root == null) Build();
            if (root != null) root.gameObject.SetActive(true);
        }

        public void Disable()
        {
            Enabled = false;
            if (root != null) root.gameObject.SetActive(false);
        }

        private void Build()
        {
            if (ui == null || ui.safeRoot == null) return;
            root = R5UiKit.Rect(ui.safeRoot, "R5Debug");
            root.anchorMin = root.anchorMax = R5UiKit.TopLeft;
            root.pivot = R5UiKit.TopLeft;
            root.anchoredPosition = new Vector2(10f, -236f);
            root.sizeDelta = new Vector2(460f, 330f);
            Image bg = root.gameObject.AddComponent<Image>();
            bg.sprite = R5UiKit.SolidRounded;
            bg.type = Image.Type.Sliced;
            bg.color = new Color(0.05f, 0.1f, 0.2f, 0.78f);
            bg.raycastTarget = true;
            info = R5UiKit.Text(root, "Info", "", 20f, R5Colors.Paper, TextAlignmentOptions.TopLeft, false, false, true);
            info.rectTransform.anchorMin = new Vector2(0f, 0f);
            info.rectTransform.anchorMax = new Vector2(1f, 1f);
            info.rectTransform.offsetMin = new Vector2(14f, 100f);
            info.rectTransform.offsetMax = new Vector2(-10f, -10f);
            info.lineSpacing = 3f;

            string[] labels = { "布局框", "跳天", "目录", "设置", "详情", "关闭" };
            System.Action[] acts =
            {
                () => { if (ui.boundsOverlay != null) ui.boundsOverlay.SetVisible(!ui.boundsOverlay.Visible); },
                () => { if (GameManager.Instance != null) GameManager.Instance.SkipCurrentDay(); },
                () => { ui.DebugOpenCatalog(); },
                () => { ui.OpenSettings(); },
                () => { ui.DebugOpenFirstDetail(); },
                () => Disable(),
            };
            float bw = 68f, bh = 40f, gap = 4f;
            for (int i = 0; i < labels.Length; i++)
            {
                RectTransform b = R5UiKit.Rect(root, "Btn" + i);
                R5UiKit.Place(b, R5UiKit.BottomLeft, R5UiKit.BottomLeft, 12f + i * (bw + gap), 12f, bw, bh);
                Image bi = b.gameObject.AddComponent<Image>();
                bi.sprite = R5Glyphs.SoftRect(1f);
                bi.type = Image.Type.Sliced;
                bi.pixelsPerUnitMultiplier = 1f / 0.7f;
                bi.color = R5Colors.Teal;
                int idx = i;
                R5UiKit.MakeButton(b, acts[idx], null);
                TextMeshProUGUI t = R5UiKit.Text(b, "T", labels[i], 19f, Color.white, TextAlignmentOptions.Center, false, true);
                t.rectTransform.anchorMin = Vector2.zero; t.rectTransform.anchorMax = Vector2.one;
                t.rectTransform.offsetMin = Vector2.zero; t.rectTransform.offsetMax = Vector2.zero;
            }
            lastU = -1f;
        }

        public void Layout(R5Metrics m)
        {
            if (!Enabled || root == null) return;
            lastU = m.u;
            float u = m.u;
            float topY = Mathf.Max(0.014f * m.H, 12f * u);
            root.anchoredPosition = new Vector2(10f * u, -(topY + 204f * u));
            root.sizeDelta = new Vector2(460f * u, 330f * u);
            info.fontSize = 20f * u;
            int idx = 0;
            foreach (Transform c in root)
            {
                if (!c.name.StartsWith("Btn")) continue;
                R5UiKit.Place((RectTransform)c, R5UiKit.BottomLeft, R5UiKit.BottomLeft, (12f + idx * 72f) * u, 12f * u, 68f * u, 40f * u);
                idx++;
            }
        }

        private string Arg(string key)
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++) if (args[i] == key) return args[i + 1];
            return null;
        }

        public void Tick(float dt)
        {
            if (!Enabled || root == null) return;
            if (Mathf.Abs(lastU - ui.Meta.u) > 0.0001f) Layout(ui.Meta);
            fpsAccum += dt;
            fpsFrames++;
            fpsTimer -= dt;
            refreshTimer -= dt;
            if (fpsTimer <= 0f)
            {
                fps = fpsFrames / Mathf.Max(0.001f, fpsAccum);
                fpsAccum = 0f;
                fpsFrames = 0;
                fpsTimer = 0.25f;
            }
            if (ui.boundsOverlay != null && ui.boundsOverlay.Visible && refreshTimer <= 0f)
            {
                refreshTimer = 0.35f;
                ui.boundsOverlay.Refresh(ui.CollectLayoutBounds());
            }
            textTimer -= dt;
            if (textTimer > 0f && !string.IsNullOrEmpty(info.text)) return;
            textTimer = 0.25f;
            GameManager gm = GameManager.Instance;
            R5Metrics m = ui.Meta;
            Rect sn = m.safeNorm;
            var sb = new System.Text.StringBuilder();
            sb.Append("FPS ").Append(fps.ToString("0")).Append("  ms ").Append((dt * 1000f).ToString("0.0")).Append('\n');
            sb.Append("状态 ").Append(gm != null ? gm.CurrentState.ToString() : "-").Append("  day ").Append(gm != null ? gm.day : 0).Append("  Active ").Append(ui.Active).Append("  Hud ").Append(ui.HudVisible).Append('\n');
            sb.Append("速度 ").Append((ui.SpeedIndex + 1)).Append("x  Paused ").Append(ui.PausedNow).Append("  ts ").Append(Time.timeScale.ToString("0.##")).Append('\n');
            float ortho = ui.CameraCtrl != null ? ui.CameraCtrl.ExternalOrthoSize : 0f;
            sb.Append("相机 ").Append(ortho.ToString("0.00")).Append("  触摸 ptr ").Append(ui.touch != null ? ui.touch.PointerCount : 0).Append('\n');
            sb.Append("画布 ").Append(m.FullW.ToString("0")).Append("x").Append(m.FullH.ToString("0")).Append(" safe ").Append(m.W.ToString("0")).Append("x").Append(m.H.ToString("0")).Append(" u ").Append(m.u.ToString("0.###")).Append('\n');
            sb.Append("安全区 ").Append(sn.xMin.ToString("0.###")).Append(",").Append(sn.yMin.ToString("0.###")).Append(",").Append((1f - sn.xMax).ToString("0.###")).Append(",").Append((1f - sn.yMax).ToString("0.###")).Append('\n');
            sb.Append("目录 ").Append(ui.catalog.IsOpen).Append(" 详情 ").Append(ui.detail.IsOpen).Append(" 放置 ").Append(ui.placement.CurrentMode).Append('\n');
            sb.Append("Toast ").Append(ui.LastToast).Append('\n');
            sb.Append("GC ").Append((System.GC.GetTotalMemory(false) / 1024)).Append("KB  collect ").Append(System.GC.CollectionCount(0));
            info.text = sb.ToString();
        }
    }
}
