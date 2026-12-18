using System;
using UnityEngine;

namespace Day10R7
{
    // R7.2 layered baker street stand-in: back torso + three-pose head, feet-anchored root.
    public sealed class R72BakerTurn : MonoBehaviour
    {
        public const float Ppu = 1970f;
        public const float NativeFootY = -26f / Ppu;
        public const float NativeHeadTopY = 1658f / Ppu + (666f / 724f) * (724f / Ppu) * 0.44f;
        public const float NativeHeight = 1.0035f;
        public const float NativeWaistY = 0.652f;
        [Range(.1f, .15f)] public float turnSeconds = .12f;
        [Range(.35f, .55f)] public float headScale = .44f;
        public Vector2 neckOffset;
        public float turnSoundGain = .75f;
        SpriteRenderer body, head;
        Sprite[] poses;
        Sprite torso;
        AudioSource fx;
        AudioClip tick;
        bool sounded, pendingFront;
        int lastPose = -1;
        public int CurrentPose => lastPose;
        public bool Initialized => body != null;

        public void Init(Texture2D back, Texture2D heads, AudioClip tickClip, AudioSource source, string layer, int order)
        {
            if (body != null) return;
            if (back == null || heads == null || heads.width != 2172 || heads.height != 724 ||
                back.width != 887 || back.height != 1774)
                throw new InvalidOperationException("Turn textures must import native: Back 887x1774, Heads 2172x724.");
            fx = source;
            tick = tickClip;
            torso = Sprite.Create(back, new Rect(0, 0, 887, 1774), new Vector2(445f / 887, 26f / 1774), Ppu, 0, SpriteMeshType.FullRect);
            poses = new Sprite[3];
            float[] x = { 364, 343, 361 };
            for (int i = 0; i < 3; i++)
                poses[i] = Sprite.Create(heads, new Rect(i * 724, 0, 724, 724), new Vector2(x[i] / 724, 58f / 724), Ppu, 0, SpriteMeshType.FullRect);
            body = Part("Back", 0, layer, order);
            head = Part("Head", 1, layer, order);
            body.sprite = torso;
            body.enabled = head.enabled = false;
        }

        SpriteRenderer Part(string id, int index, string layer, int order)
        {
            var go = new GameObject(id);
            go.layer = gameObject.layer;
            go.transform.SetParent(transform, false);
            var r = go.AddComponent<SpriteRenderer>();
            r.sortingLayerName = string.IsNullOrEmpty(layer) ? "Building" : layer;
            r.sortingOrder = order + index;
            return r;
        }

        public void Begin()
        {
            if (body == null) throw new InvalidOperationException("R72BakerTurn.Init required.");
            sounded = false;
            pendingFront = false;
            lastPose = 0;
            body.enabled = head.enabled = true;
            SetPose(0);
        }

        // t: seconds since street reveal on the foreground clock (pauses excluded).
        public void Sample(float t)
        {
            if (body == null) return;
            float u = Mathf.Clamp01((t - 2f) / turnSeconds);
            int want = u <= 0f ? 0 : (u < 1f ? 1 : 2);
            if (want == 2 && lastPose == 0) want = 1; // guarantee at least one side frame at low fps
            lastPose = want;
            SetPose(want);
            if (!sounded && t >= 2f)
            {
                sounded = true;
                if (fx != null && tick != null) fx.PlayOneShot(tick, turnSoundGain);
            }
        }

        // 0 = front, 1 = back. Never re-triggers the turn sound.
        public void TurnAway(float progress)
        {
            if (body == null) return;
            float u = 1f - Mathf.Clamp01(progress);
            int idx = u <= 0f ? 0 : (u < 1f ? 1 : 2);
            lastPose = idx;
            SetPose(idx);
        }

        void SetPose(int i)
        {
            if (head == null || poses == null) return;
            head.sprite = poses[i];
            head.transform.localPosition = new Vector3(neckOffset.x, 1658f / Ppu + neckOffset.y, 0f);
            head.transform.localScale = Vector3.one * headScale;
        }

        public void Hide()
        {
            if (body != null) body.enabled = false;
            if (head != null) head.enabled = false;
        }

        void OnDestroy()
        {
            if (torso != null) Destroy(torso);
            if (poses != null) foreach (Sprite s in poses) if (s != null) Destroy(s);
            if (body != null) Destroy(body.gameObject);
            if (head != null) Destroy(head.gameObject);
        }
    }
}
