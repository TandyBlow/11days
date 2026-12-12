// Mirrors the showcase camera settings onto an offscreen layer camera.
using UnityEngine;

namespace WaterColorFilterSystem
{
    [ExecuteAlways]
    public sealed class CameraSync : MonoBehaviour
    {
        public Camera source;

        void OnPreCull()
        {
            if (!source) return;
            var c = GetComponent<Camera>();
            c.orthographic = source.orthographic;
            c.orthographicSize = source.orthographicSize;
            c.fieldOfView = source.fieldOfView;
            c.nearClipPlane = source.nearClipPlane;
            c.farClipPlane = source.farClipPlane;
            c.aspect = source.aspect;
        }
    }
}
