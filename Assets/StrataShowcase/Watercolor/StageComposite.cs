// Composites the filtered scenery and the sprite layer in one camera render.
using UnityEngine;
using UnityEngine.Profiling;

namespace WaterColorFilterSystem
{
    [ExecuteAlways]
    public sealed class StageComposite : MonoBehaviour
    {
        public Camera scenery;
        public Camera sprites;
        public Texture2D paper;
        public float paperScale = 1.5f;
        public float paperPower = 0.35f;

        RenderTexture bg, fg;
        Material blend;

        void OnEnable()
        {
            blend = new Material(Resources.Load<Shader>("Composite"));
            if (paper && sprites)
            {
                var wash = sprites.GetComponent<PaperWash>();
                if (!wash) wash = sprites.gameObject.AddComponent<PaperWash>();
                wash.Setup(paper, paperScale, paperPower);
            }
        }

        void Release()
        {
            foreach (var rt in new[] { bg, fg })
            {
                if (!rt) continue;
                rt.Release();
                if (Application.isPlaying) Destroy(rt); else DestroyImmediate(rt);
            }
            bg = fg = null;
        }

        void OnPreRender()
        {
            if (!scenery || !sprites) return;
            var target = GetComponent<Camera>().targetTexture;
            int w = target ? target.width : Screen.width;
            int h = target ? target.height : Screen.height;
            w = Mathf.Max(1, w); h = Mathf.Max(1, h);
            if (!bg || bg.width != w || bg.height != h)
            {
                Release();
                bg = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
                fg = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            }
            scenery.targetTexture = bg;
            sprites.targetTexture = fg;
            scenery.Render();
            sprites.Render();
            scenery.targetTexture = null;
            sprites.targetTexture = null;
        }

        void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            if (!bg || !fg || !blend) { Graphics.Blit(source, destination); return; }
            Profiler.BeginSample("StageComposite");
            Graphics.Blit(bg, destination);
            Graphics.Blit(fg, destination, blend);
            Profiler.EndSample();
        }

        void OnDisable()
        {
            Release();
            if (!blend) return;
            if (Application.isPlaying) Destroy(blend); else DestroyImmediate(blend);
            blend = null;
        }
    }
}
