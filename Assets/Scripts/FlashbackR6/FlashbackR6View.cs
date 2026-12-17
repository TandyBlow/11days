using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FlashbackR6
{
    public class FlashbackR6View
    {
        public const int Layer = 31;

        public Camera Cam { get; private set; }
        public Canvas Canvas { get; private set; }
        public RectTransform RootRect { get; private set; }

        public float W { get; private set; }
        public float H { get; private set; }
        public float U { get; private set; }
        public Rect SafePx { get; private set; }
        public Rect ViewportPx { get; private set; }
        public Rect SubtitlePaperTopLeft { get; private set; }
        public Rect SubtitleVisualTopLeft { get; private set; }
        public Rect SkipVisualTopLeft { get; private set; }
        public Rect SkipHitTopLeft { get; private set; }
        public FlashbackSubtitleSlot Slot { get; private set; } = FlashbackSubtitleSlot.Center;
        public float ImageAspect { get; private set; } = 1846f / 852f;

        private GameObject camGo;
        private CanvasGroup rootGroup;
        private RawImage backdrop;
        private RectTransform viewportRt;
        private RawImage shotUnder;
        private RawImage shotCurrent;
        private RawImage tint;
        private RawImage vignette;
        private RawImage grain;
        private RawImage glow;
        private RawImage pauseDim;
        private CanvasGroup pauseGroup;
        private TextMeshProUGUI pauseTitle;
        private TextMeshProUGUI pauseSub;
        private RectTransform subRoot;
        private CanvasGroup subGroup;
        private RawImage subPaper, subWave, subNameBrush, subCrest;
        private TextMeshProUGUI subName, subBody;
        private RectTransform skipRoot;
        private RawImage skipBg, skipChev, skipBar;
        private TextMeshProUGUI skipLabel;
        private readonly List<RawImage> motes = new List<RawImage>();
        private readonly List<Vector4> moteState = new List<Vector4>();
        private readonly float[] moteSize = new float[24];
        private readonly float[] motePhase = new float[24];
        private Texture2D vignetteTex;
        private Texture2D grainTex;
        private Texture2D dotTex;
        private string subtitleText = "";
        private FlashbackSubtitleSlot subtitleSlot = (FlashbackSubtitleSlot)(-1);
        private FlashbackGlowConfig glowCfg;
        private int particleDay = -1;
        private int particleShot = -1;
        private Color particleColorA = Color.white, particleColorB = Color.white;
        private int particlePrimary = 0, particleEmber = 0;
        private float grainScrollX, grainScrollY;
        private float skipScale = 1f;
        private bool built;

        public void Build(Transform parent)
        {
            if (built) return;
            built = true;
            camGo = new GameObject("[FlashbackR6Camera]");
            camGo.transform.SetParent(parent, false);
            camGo.transform.position = new Vector3(0f, 0f, -10f);
            Cam = camGo.AddComponent<Camera>();
            Cam.orthographic = true;
            Cam.orthographicSize = 5f;
            Cam.nearClipPlane = 0.1f;
            Cam.farClipPlane = 100f;
            Cam.clearFlags = CameraClearFlags.SolidColor;
            Cam.backgroundColor = Color.black;
            Cam.cullingMask = 1 << Layer;
            Cam.depth = 100;
            Cam.allowHDR = false;
            Cam.allowMSAA = false;
            Cam.enabled = false;

            var canvasGo = new GameObject("[FlashbackR6Canvas]", typeof(RectTransform));
            canvasGo.layer = Layer;
            canvasGo.transform.SetParent(parent, false);
            Canvas = canvasGo.AddComponent<Canvas>();
            Canvas.renderMode = RenderMode.ScreenSpaceCamera;
            Canvas.worldCamera = Cam;
            Canvas.planeDistance = 1f;
            Canvas.sortingOrder = 0;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.scaleFactor = 1f;
            scaler.referencePixelsPerUnit = 100f;
            RootRect = (RectTransform)canvasGo.transform;
            RootRect.anchorMin = Vector2.zero;
            RootRect.anchorMax = Vector2.one;
            RootRect.offsetMin = Vector2.zero;
            RootRect.offsetMax = Vector2.zero;
            rootGroup = canvasGo.AddComponent<CanvasGroup>();
            rootGroup.alpha = 0f;
            rootGroup.interactable = false;
            rootGroup.blocksRaycasts = false;

            backdrop = NewRaw(RootRect, "Backdrop", null);
            Stretch(backdrop.rectTransform);
            backdrop.color = new Color(0.1f, 0.1f, 0.1f, 1f);

            var vp = NewRaw(RootRect, "Viewport", null);
            viewportRt = vp.rectTransform;
            viewportRt.anchorMin = viewportRt.anchorMax = new Vector2(0.5f, 0.5f);
            viewportRt.pivot = new Vector2(0.5f, 0.5f);
            viewportRt.anchoredPosition = Vector2.zero;
            vp.color = new Color(0f, 0f, 0f, 0f);
            vp.raycastTarget = false;
            viewportRt.gameObject.AddComponent<RectMask2D>();

            shotUnder = NewRaw(viewportRt, "ShotUnder", null);
            Stretch(shotUnder.rectTransform);
            shotUnder.color = new Color(1f, 1f, 1f, 1f);

            shotCurrent = NewRaw(viewportRt, "ShotCurrent", null);
            Stretch(shotCurrent.rectTransform);
            shotCurrent.color = new Color(1f, 1f, 1f, 1f);

            glow = NewRaw(viewportRt, "Glow", null);
            glow.texture = DotTex;
            glow.rectTransform.anchorMin = glow.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            glow.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            glow.color = new Color(1f, 0.6f, 0.2f, 0f);

            tint = NewRaw(RootRect, "Tint", null);
            Stretch(tint.rectTransform);
            tint.color = new Color(1f, 1f, 1f, 0f);

            vignette = NewRaw(RootRect, "Vignette", null);
            Stretch(vignette.rectTransform);
            vignette.texture = VignetteTex;
            vignette.color = new Color(0f, 0f, 0f, 0f);

            grain = NewRaw(RootRect, "Grain", null);
            Stretch(grain.rectTransform);
            grain.texture = GrainTex;
            grain.color = new Color(1f, 1f, 1f, 0f);

            BuildParticles();
            BuildSubtitle();
            BuildPause();
            BuildSkip();
        }

        private void BuildParticles()
        {
            for (int i = 0; i < 24; i++)
            {
                var r = NewRaw(RootRect, "Mote" + i, null);
                r.texture = DotTex;
                r.rectTransform.anchorMin = r.rectTransform.anchorMax = new Vector2(0f, 1f);
                r.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                r.color = new Color(1f, 1f, 1f, 0f);
                r.gameObject.SetActive(false);
                motes.Add(r);
                moteState.Add(new Vector4(0f, 0f, 0f, 0f));
            }
        }

        private void BuildSubtitle()
        {
            subRoot = NewRect(RootRect, "Subtitle");
            subRoot.anchorMin = subRoot.anchorMax = new Vector2(0f, 1f);
            subRoot.pivot = new Vector2(0f, 1f);
            subGroup = subRoot.gameObject.AddComponent<CanvasGroup>();
            subGroup.alpha = 0f;
            subGroup.interactable = false;
            subGroup.blocksRaycasts = false;

            subPaper = NewRaw(subRoot, "Paper", LoadTex("Prologue/UI/Paper"));
            subWave = NewRaw(subRoot, "Wave", LoadTex("Prologue/UI/Wave"));
            subNameBrush = NewRaw(subRoot, "NameBrush", LoadTex("Prologue/UI/Name"));
            subCrest = NewRaw(subRoot, "Crest", LoadTex("Prologue/UI/Crest"));
            subName = NewText(subRoot, "Name", "琪拉", 36f, new Color(1f, 1f, 1f, 1f), TextAlignmentOptions.Left);
            subName.fontStyle = FontStyles.Bold;
            subName.characterSpacing = 6f;
            subBody = NewText(subRoot, "Body", "", 36f, new Color(25f / 255f, 46f / 255f, 86f / 255f, 1f), TextAlignmentOptions.TopLeft);
            subBody.enableWordWrapping = false;
            subBody.richText = false;
            subBody.paragraphSpacing = 0f;
            subBody.overflowMode = TextOverflowModes.Overflow;
        }

        private void BuildPause()
        {
            pauseDim = NewRaw(RootRect, "PauseOverlay", null);
            Stretch(pauseDim.rectTransform);
            pauseDim.color = new Color(0f, 0f, 0f, 0.48f);
            pauseGroup = pauseDim.gameObject.AddComponent<CanvasGroup>();
            pauseGroup.alpha = 0f;
            pauseGroup.interactable = false;
            pauseGroup.blocksRaycasts = false;

            pauseTitle = NewText(pauseDim.rectTransform, "PauseTitle", "已暂停", 54f, new Color(0.97f, 0.93f, 0.84f, 1f), TextAlignmentOptions.Center);
            pauseTitle.rectTransform.anchorMin = pauseTitle.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            pauseTitle.rectTransform.anchoredPosition = new Vector2(0f, 22f);
            pauseTitle.rectTransform.sizeDelta = new Vector2(700f, 80f);
            pauseSub = NewText(pauseDim.rectTransform, "PauseSub", "轻触画面继续 · 按住右上角跳过", 26f, new Color(0.93f, 0.89f, 0.80f, 0.92f), TextAlignmentOptions.Center);
            pauseSub.rectTransform.anchorMin = pauseSub.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            pauseSub.rectTransform.anchoredPosition = new Vector2(0f, -40f);
            pauseSub.rectTransform.sizeDelta = new Vector2(900f, 50f);
        }

        private void BuildSkip()
        {
            skipRoot = NewRect(RootRect, "SkipButton");
            skipRoot.anchorMin = skipRoot.anchorMax = new Vector2(0f, 1f);
            skipRoot.pivot = new Vector2(0f, 1f);
            skipBg = NewRaw(skipRoot, "Paper", LoadTex("Prologue/UI/White"));
            Stretch(skipBg.rectTransform);
            skipBg.color = new Color(1f, 1f, 1f, 0.94f);
            skipLabel = NewText(skipRoot, "Label", "跳过", 30f, new Color(0.10f, 0.17f, 0.33f, 1f), TextAlignmentOptions.Center);
            skipLabel.characterSpacing = 3f;
            skipLabel.rectTransform.anchorMin = skipLabel.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            skipLabel.rectTransform.anchoredPosition = new Vector2(-18f, 0f);
            skipLabel.rectTransform.sizeDelta = new Vector2(106f, 46f);
            skipChev = NewRaw(skipRoot, "Chevron", LoadTex("Prologue/UI/Skip"));
            skipChev.rectTransform.anchorMin = skipChev.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            skipChev.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            skipChev.rectTransform.anchoredPosition = new Vector2(44f, 1f);
            skipChev.rectTransform.sizeDelta = new Vector2(32f, 22f);
            skipBar = NewRaw(skipRoot, "Progress", null);
            skipBar.rectTransform.anchorMin = new Vector2(0f, 0f);
            skipBar.rectTransform.anchorMax = new Vector2(0f, 0f);
            skipBar.rectTransform.pivot = new Vector2(0f, 0f);
            skipBar.rectTransform.anchoredPosition = new Vector2(12f, 6f);
            skipBar.rectTransform.sizeDelta = new Vector2(0f, 5f);
            skipBar.color = new Color(0.98f, 0.70f, 0.34f, 0.96f);
            skipBar.gameObject.SetActive(false);
        }

        private static Texture2D LoadTex(string resource)
        {
            return Resources.Load<Texture2D>(resource);
        }

        private Texture2D VignetteTex
        {
            get
            {
                if (vignetteTex != null) return vignetteTex;
                const int size = 192;
                vignetteTex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float dx = (x + 0.5f) / size * 2f - 1f;
                        float dy = (y + 0.5f) / size * 2f - 1f;
                        float d = Mathf.Sqrt(dx * dx * 0.82f + dy * dy) / 1.22f;
                        float a = Mathf.SmoothStep(0.30f, 1.0f, d);
                        px[y * size + x] = new Color32(0, 0, 0, (byte)Mathf.RoundToInt(a * 255f));
                    }
                vignetteTex.SetPixels32(px);
                vignetteTex.Apply(false, false);
                return vignetteTex;
            }
        }

        private Texture2D GrainTex
        {
            get
            {
                if (grainTex != null) return grainTex;
                const int size = 192;
                grainTex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat };
                var rng = new System.Random(20261217);
                var px = new Color32[size * size];
                for (int i = 0; i < px.Length; i++)
                {
                    byte v = (byte)rng.Next(70, 200);
                    px[i] = new Color32(v, v, v, 255);
                }
                grainTex.SetPixels32(px);
                grainTex.Apply(false, false);
                return grainTex;
            }
        }

        private Texture2D DotTex
        {
            get
            {
                if (dotTex != null) return dotTex;
                const int size = 64;
                dotTex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float dx = (x + 0.5f) / size * 2f - 1f;
                        float dy = (y + 0.5f) / size * 2f - 1f;
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        float a = Mathf.Clamp01(1f - d);
                        a = a * a;
                        px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                    }
                dotTex.SetPixels32(px);
                dotTex.Apply(false, false);
                return dotTex;
            }
        }

        private static RectTransform NewRect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = Layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        private static RawImage NewRaw(Transform parent, string name, Texture tex)
        {
            var rt = NewRect(parent, name);
            var raw = rt.gameObject.AddComponent<RawImage>();
            raw.texture = tex;
            raw.raycastTarget = false;
            raw.uvRect = new Rect(0f, 0f, 1f, 1f);
            return raw;
        }

        private static TextMeshProUGUI NewText(Transform parent, string name, string text, float size, Color color, TextAlignmentOptions align)
        {
            var rt = NewRect(parent, name);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = TownSkin.HeadingFont;
            t.fontSize = size;
            t.color = color;
            t.text = text;
            t.alignment = align;
            t.raycastTarget = false;
            t.enableWordWrapping = false;
            t.overflowMode = TextOverflowModes.Overflow;
            return t;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void PlaceTopLeft(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }

        public void SetActive(bool on)
        {
            if (Cam != null) Cam.enabled = on;
            if (camGo != null) camGo.SetActive(on);
            if (Canvas != null) Canvas.gameObject.SetActive(on);
        }

        public bool RefreshLayout(float imageAspect, FlashbackSubtitleSlot slot, bool force)
        {
            Rect pr = Cam != null ? Cam.pixelRect : new Rect(0f, 0f, Screen.width, Screen.height);
            float w = pr.width, h = pr.height;
            if (w < 8f || h < 8f) return false;
            if (!force && Mathf.Abs(w - W) < 0.5f && Mathf.Abs(h - H) < 0.5f
                && Mathf.Abs(imageAspect - ImageAspect) < 0.0005f && slot == Slot)
                return false;

            W = w;
            H = h;
            ImageAspect = Mathf.Max(0.2f, imageAspect);
            Slot = slot;
            U = Mathf.Min(H / 1080f, W / 1920f);
            if (U <= 0.001f) U = 1f;
            Rect norm = MobileUIR5.R5SafeArea.GetNormalized();
            SafePx = Rect.MinMaxRect(norm.xMin * W, norm.yMin * H, norm.xMax * W, norm.yMax * H);

            float fitW, fitH;
            if (W / H > ImageAspect) { fitH = H; fitW = H * ImageAspect; }
            else { fitW = W; fitH = W / ImageAspect; }
            ViewportPx = Rect.MinMaxRect((W - fitW) * 0.5f, (H - fitH) * 0.5f, (W + fitW) * 0.5f, (H + fitH) * 0.5f);
            viewportRt.sizeDelta = new Vector2(fitW, fitH);
            viewportRt.anchoredPosition = Vector2.zero;

            LayoutSubtitle();
            LayoutSkip();
            particleDay = -1;
            particleShot = -1;
            return true;
        }

        private void LayoutSubtitle()
        {
            float s;
            float x, yTop;
            if (Slot == FlashbackSubtitleSlot.Left)
            {
                s = 0.92f * U;
                float yBottom = SafePx.yMin + 18f * U;
                x = SafePx.xMin + 20f * U;
                yTop = H - (yBottom + 202f * s);
                subRoot.localScale = new Vector3(s, s, 1f);
                subRoot.anchoredPosition = new Vector2(x, -yTop);
                PlaceTopLeft(subPaper.rectTransform, 0f, 0f, 800f, 202f);
                PlaceTopLeft(subWave.rectTransform, 0f, 113f, 788f, 102f);
                PlaceTopLeft(subNameBrush.rectTransform, 6.4f, -38.4f, 228f, 72f);
                PlaceTopLeft(subCrest.rectTransform, 54.4f, -28f, 41.6f, 36f);
                PlaceTopLeft(subName.rectTransform, 105.6f, -30.4f, 176f, 45f);
                subName.fontSize = 30f;
                PlaceTopLeft(subBody.rectTransform, 65.6f, 35.2f, 694f, 142f);
                subBody.fontSize = 29f;
                subBody.lineSpacing = 10f;
                SubtitlePaperTopLeft = Rect.MinMaxRect(x, yTop, x + 800f * s, yTop + 202f * s);
                SubtitleVisualTopLeft = Rect.MinMaxRect(x, yTop - 38.4f * s, x + 800f * s, yTop + 215f * s);
            }
            else
            {
                s = 0.86f * U;
                float yBottom = SafePx.yMin + 18f * U;
                x = Slot == FlashbackSubtitleSlot.Right ? SafePx.xMax - 20f * U - 1000f * s : (W - 1000f * s) * 0.5f;
                yTop = H - (yBottom + 253f * s);
                subRoot.localScale = new Vector3(s, s, 1f);
                subRoot.anchoredPosition = new Vector2(x, -yTop);
                PlaceTopLeft(subPaper.rectTransform, 0f, 0f, 1000f, 253f);
                PlaceTopLeft(subWave.rectTransform, 0f, 141f, 985f, 128f);
                PlaceTopLeft(subNameBrush.rectTransform, 8f, -48f, 285f, 90f);
                PlaceTopLeft(subCrest.rectTransform, 68f, -35f, 52f, 45f);
                PlaceTopLeft(subName.rectTransform, 132f, -38f, 220f, 56f);
                subName.fontSize = 36f;
                PlaceTopLeft(subBody.rectTransform, 82f, 44f, 868f, 178f);
                subBody.fontSize = 36f;
                subBody.lineSpacing = 16f;
                SubtitlePaperTopLeft = Rect.MinMaxRect(x, yTop, x + 1000f * s, yTop + 253f * s);
                SubtitleVisualTopLeft = Rect.MinMaxRect(x, yTop - 48f * s, x + 1000f * s, yTop + 269f * s);
            }
        }

        private void LayoutSkip()
        {
            float bw = 178f * U, bh = 84f * U;
            float x = SafePx.xMax - 20f * U - bw;
            float y = SafePx.yMax - 12f * U - bh;
            if (x < SafePx.xMin) x = SafePx.xMin;
            skipRoot.sizeDelta = new Vector2(bw, bh);
            skipRoot.anchoredPosition = new Vector2(x, -(H - SafePx.yMax + 12f * U));
            skipRoot.localScale = Vector3.one * skipScale;
            SkipVisualTopLeft = Rect.MinMaxRect(x, H - SafePx.yMax + 12f * U, x + bw, H - SafePx.yMax + 12f * U + bh);
            float pad = 20f * U;
            SkipHitTopLeft = Rect.MinMaxRect(x - pad, H - SafePx.yMax + 12f * U - pad, x + bw + pad, H - SafePx.yMax + 12f * U + bh + pad);
        }

        public Rect SkipHitBottomLeft
        {
            get { return Rect.MinMaxRect(SkipHitTopLeft.xMin, H - SkipHitTopLeft.yMax, SkipHitTopLeft.xMax, H - SkipHitTopLeft.yMin); }
        }

        public void SetVisible(bool on, float fadeAlpha)
        {
            SetActive(on);
            if (rootGroup != null) rootGroup.alpha = on ? fadeAlpha : 0f;
        }

        public void SetFade(float alpha)
        {
            if (rootGroup != null) rootGroup.alpha = Mathf.Clamp01(alpha);
        }

        public void SetBackdrop(Color c)
        {
            if (backdrop != null) backdrop.color = new Color(c.r, c.g, c.b, 1f);
        }

        public void SetShot(Texture2D tex, FlashbackR6Shot shot, float localT, bool zoomOn, bool reduceMotion)
        {
            if (shotCurrent == null) return;
            if (shotCurrent.texture != tex) shotCurrent.texture = tex;
            shotCurrent.color = Color.white;
            ApplyShotTransform(shotCurrent, shot, localT, zoomOn, reduceMotion);
        }

        public void SetDissolve(Texture2D prevTex, FlashbackR6Shot prevShot, float k, bool zoomOn, bool reduceMotion)
        {
            if (prevTex == null) { ClearUnder(); return; }
            shotUnder.gameObject.SetActive(true);
            if (shotUnder.texture != prevTex) shotUnder.texture = prevTex;
            shotUnder.color = Color.white;
            ApplyShotTransform(shotUnder, prevShot, prevShot.seconds, zoomOn, reduceMotion);
            shotCurrent.color = new Color(1f, 1f, 1f, Mathf.Clamp01(k));
        }

        public void ClearUnder()
        {
            if (shotUnder == null) return;
            shotUnder.texture = null;
            shotUnder.gameObject.SetActive(false);
        }

        public void EndDissolve()
        {
            if (shotCurrent != null) shotCurrent.color = Color.white;
            ClearUnder();
        }

        private void ApplyShotTransform(RawImage img, FlashbackR6Shot shot, float localT, bool zoomOn, bool reduceMotion)
        {
            float scale = zoomOn ? FlashbackR6Data.ZoomAt(shot, localT, reduceMotion) : 1f;
            float offX = (shot.pivotX - 0.5f) * ViewportPx.width * (1f - scale);
            img.rectTransform.localScale = new Vector3(scale, scale, 1f);
            img.rectTransform.anchoredPosition = new Vector2(offX, 0f);
        }

        public void ClearShotTextures()
        {
            if (shotCurrent != null) shotCurrent.texture = null;
            if (shotUnder != null) shotUnder.texture = null;
        }

        public void SetEffects(FlashbackShotLook look, bool lightOn, bool particlesOn, float elapsed, float dt, bool paused)
        {
            glowCfg = look.glow;
            if (tint != null)
            {
                tint.color = lightOn ? look.gradeTint : new Color(1f, 1f, 1f, 0f);
            }
            if (vignette != null)
            {
                float pulse = 0.03f * Mathf.Sin(elapsed * 0.8f);
                vignette.color = lightOn ? new Color(0f, 0f, 0f, Mathf.Clamp01(look.vignette + pulse)) : new Color(0f, 0f, 0f, 0f);
            }
            if (grain != null)
            {
                grain.color = lightOn ? new Color(1f, 1f, 1f, look.grain) : new Color(1f, 1f, 1f, 0f);
                if (lightOn)
                {
                    grainScrollX += dt * 0.37f;
                    grainScrollY += dt * 0.29f;
                    float uw = Mathf.Max(1f, W / 192f);
                    float uh = Mathf.Max(1f, H / 192f);
                    grain.uvRect = new Rect(grainScrollX % 1f, grainScrollY % 1f, uw, uh);
                }
            }
            if (glow != null)
            {
                bool on = lightOn && look.glow.on && ViewportPx.width > 0f;
                glow.gameObject.SetActive(on);
                if (on)
                {
                    float flicker = 0.86f + 0.10f * Mathf.Sin(elapsed * 9.1f) + 0.06f * Mathf.Sin(elapsed * 13.7f + 1.3f);
                    float size = look.glow.size * ViewportPx.width;
                    glow.rectTransform.sizeDelta = new Vector2(size, size);
                    glow.rectTransform.anchoredPosition = new Vector2(
                        (look.glow.x - 0.5f) * ViewportPx.width,
                        (0.5f - look.glow.y) * ViewportPx.height);
                    Color gc = look.glow.color;
                    glow.color = new Color(gc.r, gc.g, gc.b, look.glow.alpha * flicker);
                }
            }
            UpdateParticles(particlesOn, paused, dt, elapsed);
        }

        private void UpdateParticles(bool on, bool paused, float dt, float elapsed)
        {
            if (!on)
            {
                for (int i = 0; i < motes.Count; i++)
                    if (motes[i].gameObject.activeSelf) motes[i].gameObject.SetActive(false);
                return;
            }
            int active = particlePrimary + particleEmber;
            for (int i = 0; i < motes.Count; i++)
            {
                bool vis = i < active;
                if (motes[i].gameObject.activeSelf != vis) motes[i].gameObject.SetActive(vis);
                if (!vis) continue;
                Vector4 st = moteState[i];
                if (!paused)
                {
                    st.x += st.z * dt;
                    st.y += st.w * dt;
                    float span = W + 120f * U;
                    float spanH = H + 120f * U;
                    if (st.x > span) st.x = -60f * U;
                    if (st.x < -60f * U) st.x = span;
                    if (st.y > spanH) st.y = -60f * U;
                    if (st.y < -60f * U) st.y = spanH;
                    moteState[i] = st;
                }
                float size = moteSize[i];
                motes[i].rectTransform.sizeDelta = new Vector2(size, size);
                float sway = Mathf.Sin(elapsed * 0.7f + motePhase[i]) * 14f * U;
                motes[i].rectTransform.anchoredPosition = new Vector2(st.x + sway, -st.y);
                float tw = 0.75f + 0.25f * Mathf.Sin(elapsed * 1.3f + motePhase[i] * 2f);
                Color c = i < particlePrimary ? particleColorA : particleColorB;
                motes[i].color = new Color(c.r, c.g, c.b, c.a * tw);
            }
        }

        public void ConfigureParticles(int day, int shotIdx, bool on)
        {
            if (particleDay == day && particleShot == shotIdx) return;
            particleDay = day;
            particleShot = shotIdx;
            float u = U > 0.01f ? U : 1f;
            int total = 0;
            particleEmber = 0;
            if (day == 4)
            {
                particlePrimary = 16; particleColorA = new Color(1f, 0.94f, 0.72f, 0.28f); particleColorB = particleColorA;
                total = 16;
            }
            else if (day == 6)
            {
                particlePrimary = 10; particleColorA = new Color(1f, 0.84f, 0.70f, 0.22f); particleColorB = particleColorA;
                total = 10;
            }
            else
            {
                particlePrimary = 14; particleColorA = new Color(0.72f, 0.84f, 1f, 0.20f); particleColorB = new Color(1f, 0.62f, 0.26f, 0.72f);
                particleEmber = shotIdx == 2 ? 9 : (shotIdx == 3 ? 3 : 0);
                total = particlePrimary + particleEmber;
            }
            var rng = new System.Random(7000 + day * 31 + shotIdx);
            float w = W > 0f ? W : 1920f;
            float h = H > 0f ? H : 1080f;
            for (int i = 0; i < motes.Count; i++)
            {
                motePhase[i] = (float)(rng.NextDouble() * 6.2831853);
                if (i < particlePrimary)
                {
                    moteSize[i] = (float)(rng.NextDouble() * 5.5 + 2.0) * u;
                    float vx, vy;
                    if (day == 4) { vx = (float)(rng.NextDouble() * 16.0 + 6.0) * u; vy = -(float)(rng.NextDouble() * 12.0 + 4.0) * u; }
                    else if (day == 6) { vx = (float)(rng.NextDouble() * 8.0 - 4.0) * u; vy = (float)(rng.NextDouble() * 8.0 - 4.0) * u; }
                    else { vx = (float)(rng.NextDouble() * 6.0 - 3.0) * u; vy = -(float)(rng.NextDouble() * 4.0 + 0.5f) * u; }
                    moteState[i] = new Vector4((float)(rng.NextDouble() * w), (float)(rng.NextDouble() * h), vx, vy);
                }
                else
                {
                    moteSize[i] = (float)(rng.NextDouble() * 2.6 + 1.8) * u;
                    float gx = ViewportPx.xMin + 0.476f * ViewportPx.width;
                    float gy = ViewportPx.yMin + 0.594f * ViewportPx.height;
                    float ox = gx + (float)(rng.NextDouble() * 80.0 - 40.0) * u;
                    float oy = (h - gy) + (float)(rng.NextDouble() * 30.0 - 15.0) * u;
                    moteState[i] = new Vector4(ox, oy, (float)(rng.NextDouble() * 10.0 - 5.0) * u, -(float)(rng.NextDouble() * 26.0 + 14.0) * u);
                }
            }
        }

        public void SetSubtitle(FlashbackR6Line line, bool lineActive, float dt, FlashbackSubtitleSlot slot)
        {
            if (subSlot != slot) { subSlot = slot; }
            string txt = lineActive && line != null ? (line.text ?? "") : "";
            if (txt != subtitleText)
            {
                subtitleText = txt;
                if (subBody != null) subBody.text = txt;
            }
            if (subGroup != null)
            {
                float target = lineActive && !string.IsNullOrEmpty(txt) ? 1f : 0f;
                subGroup.alpha = Mathf.MoveTowards(subGroup.alpha, target, dt / 0.16f);
            }
        }

        private FlashbackSubtitleSlot subSlot = (FlashbackSubtitleSlot)(-1);

        public void SetSkipState(float progress, bool holding, float dt)
        {
            if (skipBar == null) return;
            bool show = holding && progress > 0.001f;
            if (skipBar.gameObject.activeSelf != show) skipBar.gameObject.SetActive(show);
            if (show)
            {
                float bw = 178f * U;
                skipBar.rectTransform.sizeDelta = new Vector2(Mathf.Max(0f, (bw - 24f * U) * Mathf.Clamp01(progress)), 5f * U);
            }
            float targetScale = holding && progress > 0.001f ? 1.035f : 1f;
            skipScale = Mathf.MoveTowards(skipScale, targetScale, dt * 6f);
            if (skipRoot != null) skipRoot.localScale = Vector3.one * skipScale;
        }

        public void SetPaused(bool paused, bool byBackground, float dt)
        {
            if (pauseGroup == null) return;
            pauseGroup.alpha = Mathf.MoveTowards(pauseGroup.alpha, paused ? 1f : 0f, dt / 0.14f);
            if (paused)
            {
                if (pauseTitle != null) pauseTitle.text = "已暂停";
                if (pauseSub != null) pauseSub.text = byBackground ? "轻触画面继续" : "轻触画面继续 · 按住右上角跳过";
            }
        }

        public void HidePause()
        {
            if (pauseGroup != null) pauseGroup.alpha = 0f;
        }

        public void RebindCreatedTextures()
        {
            if (glow != null) glow.texture = DotTex;
            if (vignette != null) vignette.texture = VignetteTex;
            if (grain != null) grain.texture = GrainTex;
            for (int i = 0; i < motes.Count; i++) motes[i].texture = DotTex;
        }

        public void DisposeCreatedTextures()
        {
            if (glow != null) glow.texture = null;
            if (vignette != null) vignette.texture = null;
            if (grain != null) grain.texture = null;
            for (int i = 0; i < motes.Count; i++) motes[i].texture = null;
            if (vignetteTex != null) { Object.Destroy(vignetteTex); vignetteTex = null; }
            if (grainTex != null) { Object.Destroy(grainTex); grainTex = null; }
            if (dotTex != null) { Object.Destroy(dotTex); dotTex = null; }
        }
    }
}
