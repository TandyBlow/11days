// TownMemory.cs
using System.Collections;
using UnityEngine;

/// <summary>开局留一张岛景，结尾与现在的岛交叉淡入，直观看清失去了什么。</summary>
public static class TownMemory
{
    public static RenderTexture Initial { get; private set; }

    public static IEnumerator CaptureInitialAfter(float delay)
    {
        yield return new WaitForSecondsRealtime(delay);
        if (Initial != null) yield break;
        if (GameManager.Instance == null || GameManager.Instance.CurrentState != GameState.Normal) yield break;

        Camera cam = Camera.main;
        if (cam == null) yield break;

        var rt = new RenderTexture(1920, 1080, 16, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
        {
            name = "TownMemoryInitial"
        };
        if (!rt.Create())
        {
            Object.Destroy(rt);
            yield break;
        }

        RenderTexture previousTarget = cam.targetTexture;
        Color previousBackground = cam.backgroundColor;
        cam.backgroundColor = new Color(previousBackground.r, previousBackground.g, previousBackground.b, 1f);
        cam.targetTexture = rt;
        cam.Render();
        cam.targetTexture = previousTarget;
        cam.backgroundColor = previousBackground;
        Initial = rt;
    }

    public static void Release()
    {
        if (Initial == null) return;
        Initial.Release();
        Object.Destroy(Initial);
        Initial = null;
    }
}
