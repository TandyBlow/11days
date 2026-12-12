// Applies only the Toon paper pass to a layer render; used for a weak sprite wash.
using UnityEngine;

namespace WaterColorFilterSystem
{
    [ExecuteAlways, RequireComponent(typeof(Camera))]
    public sealed class PaperWash : MonoBehaviour
    {
        public Texture2D paper;
        public float paperScale = 1.5f;
        public float paperPower = 0.35f;

        Material mat;

        public void Setup(Texture2D tex, float scale, float power)
        {
            paper = tex;
            paperScale = scale;
            paperPower = power;
        }

        void OnEnable()
        {
            mat = new Material(Resources.Load<Shader>("Toon"));
        }

        void OnDisable()
        {
            if (!mat) return;
            if (Application.isPlaying) Destroy(mat); else DestroyImmediate(mat);
            mat = null;
        }

        void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            if (!paper || paperPower <= 0f) { Graphics.Blit(source, destination); return; }
            float aspect = (float)source.width / source.height;
            mat.SetTexture("_Paper_Tex", paper);
            mat.SetVector("_Paper_Scale_Power", new Vector4(paperScale * aspect, paperScale, paperPower, 1));
            Graphics.Blit(source, destination, mat, 3);
        }
    }
}
