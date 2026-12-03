// VoiceMeter.cs
using UnityEngine;

/// 读语音源输出电平，供口型开合；音频线程写入，主线程读取。
public class VoiceMeter : MonoBehaviour
{
    public static float Level { get; private set; }

    private void OnAudioFilterRead(float[] data, int channels)
    {
        float sum = 0f;
        for (int i = 0; i < data.Length; i += channels)
        {
            float s = data[i];
            sum += s * s;
        }
        float rms = Mathf.Sqrt(sum / Mathf.Max(1, data.Length / channels));
        Level = Mathf.Max(rms, Level * 0.8f);
    }
}
