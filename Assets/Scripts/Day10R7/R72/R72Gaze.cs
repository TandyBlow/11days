using System;
using UnityEngine;

namespace Day10R7
{
    // Gaze pack resources: crowd whole bodies, six torso+face close-ups, baker angled body with 9-frame head turn.
    public sealed class R72GazeArt : IDisposable
    {
        public const float Ppu = 1970f;
        public const float BakerScaleRef = 0.9989f;
        public const float BakerWaistLocal = 0.6335f;
        public const float BakerHeadScale = 0.80f;
        public static readonly Vector2 BakerHeadLocal = new Vector2(0.03503f, 0.84416f);
        public const float CloseFill = 0.78f;
        public const float BottomBelowWaist = 0.015f;

        static readonly float[] CrowdFootX = { 100f, 110.5f, 103.5f, 98f, 97.5f, 103f };
        static readonly float[] CrowdBottomPx = { 13f, 14f, 16f, 13f, 12f, 12f };
        static readonly float[] CrowdContentH = { 691f, 685f, 694f, 687f, 694f, 682f };
        static readonly float[] CutContentH = { 692f, 687f, 692f, 679f, 683f, 678f };
        // Visible alpha bounds of Crowd/01..06 (362x724, top-left origin) for dynamic island framing.
        static readonly float[] CrowdMinX = { 13f, 38f, 49f, 31f, 41f, 25f };
        static readonly float[] CrowdMaxX = { 307f, 315f, 317f, 328f, 319f, 324f };
        static readonly float[] CrowdTopPx = { 20f, 25f, 14f, 24f, 18f, 30f };
        static readonly float[] CrowdBotPx = { 710f, 709f, 707f, 710f, 711f, 711f };
        const float CrowdTexH = 724f;
        const float CrowdTexW = 362f;

        public Sprite[] crowd = new Sprite[6];
        public Sprite[] cuts = new Sprite[6];
        public Sprite bakerBody;
        public Sprite[] bakerHeads = new Sprite[9];
        public bool Loaded { get; private set; }
        public string Error { get; private set; } = "";

        public R72GazeArt()
        {
            try
            {
                for (int i = 0; i < 6; i++)
                {
                    Sprite c = CrowdSprite(i);
                    Sprite cut = CutSprite(i);
                    if (c == null || cut == null) { Error = "crowd/cut missing " + (i + 1); return; }
                    crowd[i] = c; cuts[i] = cut;
                }
                Texture2D body = Resources.Load<Texture2D>("Day10R7/R72/Gaze/Close/body");
                Texture2D heads = Resources.Load<Texture2D>("Day10R7/R72/Gaze/Close/heads_gaze");
                if (body == null || heads == null || body.width != 887 || body.height != 1774 || heads.width != 1254 || heads.height != 1254)
                { Error = "baker body/heads missing or wrong size"; return; }
                bakerBody = Sprite.Create(body, new Rect(0, 0, 887, 1774), new Vector2(445f / 887f, 26f / 1774f), Ppu, 0, SpriteMeshType.FullRect);
                for (int i = 0; i < 9; i++)
                {
                    int col = i % 3, row = i / 3;
                    bakerHeads[i] = Sprite.Create(heads, new Rect(col * 418, (2 - row) * 418, 418, 418), new Vector2(209f / 418f, 23f / 418f), Ppu, 0, SpriteMeshType.FullRect);
                }
                Loaded = true;
            }
            catch (Exception e) { Error = e.Message; }
        }

        Sprite CrowdSprite(int i)
        {
            Texture2D tex = Resources.Load<Texture2D>("Day10R7/R72/Gaze/Crowd/crowd_0" + (i + 1));
            if (tex == null || tex.width != 362 || tex.height != 724) return null;
            return Sprite.Create(tex, new Rect(0, 0, 362, 724), new Vector2(CrowdFootX[i] / 362f, CrowdBottomPx[i] / 724f), Ppu, 0, SpriteMeshType.FullRect);
        }

        Sprite CutSprite(int i)
        {
            Texture2D tex = Resources.Load<Texture2D>("Day10R7/R72/Gaze/Close/cut_0" + (i + 1));
            if (tex == null || tex.width != 512 || tex.height != 736) return null;
            return Sprite.Create(tex, new Rect(0, 0, 512, 736), new Vector2(256f / 512f, 4f / 736f), Ppu, 0, SpriteMeshType.FullRect);
        }

        // Visible content rect in unscaled sprite-local units (pivot-relative, y up, before flipX/rotation).
        public bool CrowdContentLocalRect(int idx, out float minX, out float maxX, out float minY, out float maxY)
        {
            idx = Mathf.Clamp(idx, 0, 5);
            minX = (CrowdMinX[idx] - CrowdFootX[idx]) / Ppu;
            maxX = (CrowdMaxX[idx] - CrowdFootX[idx]) / Ppu;
            maxY = ((CrowdTexH - CrowdTopPx[idx]) - CrowdBottomPx[idx]) / Ppu;
            minY = ((CrowdTexH - CrowdBotPx[idx]) - CrowdBottomPx[idx]) / Ppu;
            return true;
        }

        public float CrowdContentWorld(int idx) { return CrowdContentH[Mathf.Clamp(idx, 0, 5)] / Ppu; }
        public float CutContentWorld(int faceIdx) { return CutContentH[Mathf.Clamp(faceIdx - 1, 0, 5)] / Ppu; }

        public float BakerRootScale(float residentHeight) { return Mathf.Max(0.08f, residentHeight) / BakerScaleRef; }
        public float BakerUpperWorld(float sc) { return (BakerScaleRef - BakerWaistLocal) * sc; }
        public float BakerBottomLocal(float sc) { return (BakerWaistLocal - BottomBelowWaist) * sc; }

        public void Dispose()
        {
            foreach (Sprite s in crowd) if (s != null) UnityEngine.Object.Destroy(s);
            foreach (Sprite s in cuts) if (s != null) UnityEngine.Object.Destroy(s);
            foreach (Sprite s in bakerHeads) if (s != null) UnityEngine.Object.Destroy(s);
            if (bakerBody != null) UnityEngine.Object.Destroy(bakerBody);
            crowd = new Sprite[6]; cuts = new Sprite[6]; bakerHeads = new Sprite[9]; bakerBody = null;
            Loaded = false;
        }
    }

    public sealed class R72GazeCrowd
    {
        public int id, crowdIdx;
        public GameObject go;
        public SpriteRenderer sr;
        public Vector3 foot;
    }

    public sealed class R72GazeBakerActor : IDisposable
    {
        GameObject go;
        SpriteRenderer body, head;
        R72GazeArt art;

        public R72GazeBakerActor(R72GazeArt a, Transform parent, Vector3 foot, float rootScale)
        {
            art = a;
            go = new GameObject("[R72GazeBaker]");
            go.transform.SetParent(parent, false);
            go.transform.position = foot;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = new Vector3(rootScale, rootScale, 1f);
            body = Part("Body", parent: go.transform, layer: "Building", order: 20000);
            body.sprite = art.bakerBody;
            head = Part("Head", parent: go.transform, layer: "Building", order: 20001);
            head.transform.localPosition = new Vector3(R72GazeArt.BakerHeadLocal.x, R72GazeArt.BakerHeadLocal.y, 0f);
            head.transform.localScale = Vector3.one * R72GazeArt.BakerHeadScale;
            Hide();
        }

        static SpriteRenderer Part(string name, Transform parent, string layer, int order)
        {
            var c = new GameObject(name);
            c.transform.SetParent(parent, false);
            var r = c.AddComponent<SpriteRenderer>();
            r.sortingLayerName = layer;
            r.sortingOrder = order;
            return r;
        }

        public void SetFrame(int idx)
        {
            int i = Mathf.Clamp(idx, 0, 8);
            if (head != null && art != null) head.sprite = art.bakerHeads[i];
        }

        public void Show(int frame)
        {
            if (go != null) go.SetActive(true);
            if (body != null) body.enabled = true;
            if (head != null) head.enabled = true;
            SetFrame(frame);
        }

        public void Hide()
        {
            if (body != null) body.enabled = false;
            if (head != null) head.enabled = false;
            if (go != null) go.SetActive(false);
        }

        public void Dispose()
        {
            if (go != null) UnityEngine.Object.Destroy(go);
            go = null; body = null; head = null;
        }
    }

    public sealed class R72GazeCutActor : IDisposable
    {
        GameObject go;
        SpriteRenderer sr;
        R72GazeArt art;
        int shown = -1;

        public R72GazeCutActor(R72GazeArt a, Transform parent)
        {
            art = a;
            go = new GameObject("[R72GazeCut]");
            go.transform.SetParent(parent, false);
            sr = go.AddComponent<SpriteRenderer>();
            sr.sortingLayerName = "Building";
            sr.sortingOrder = 20010;
            Hide();
        }

        public void Show(int faceIdx, Vector3 contentBottomWorld, float upperWorld)
        {
            int idx = Mathf.Clamp(faceIdx, 1, 6) - 1;
            if (go == null || art == null) return;
            sr.sprite = art.cuts[idx];
            float scale = upperWorld / Mathf.Max(0.0001f, art.CutContentWorld(idx + 1));
            go.transform.position = contentBottomWorld;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = new Vector3(scale, scale, 1f);
            sr.enabled = true;
            if (go.activeSelf == false) go.SetActive(true);
            shown = idx;
        }

        public int ShownFace => shown;

        public void Hide()
        {
            if (sr != null) sr.enabled = false;
            if (go != null) go.SetActive(false);
            shown = -1;
        }

        public void Dispose()
        {
            if (go != null) UnityEngine.Object.Destroy(go);
            go = null; sr = null;
        }
    }
}
