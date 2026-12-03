// KiraVoice.cs
using System.Collections.Generic;
using UnityEngine;

/// 琪拉离线语音：按台词文本匹配 Resources/Voice/manifest.json 里的片段。
public class KiraVoice : MonoBehaviour
{
    [System.Serializable] private class Entry { public string text; public string clip; }
    [System.Serializable] private class Manifest { public Entry[] entries; }

    private static KiraVoice instance;
    private readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        var go = new GameObject("[KiraVoice]");
        DontDestroyOnLoad(go);
        go.AddComponent<KiraVoice>();
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        TextAsset asset = Resources.Load<TextAsset>("Voice/manifest");
        if (asset == null) return;
        Manifest manifest = JsonUtility.FromJson<Manifest>(asset.text);
        if (manifest?.entries == null) return;
        foreach (Entry e in manifest.entries)
        {
            if (string.IsNullOrEmpty(e.text) || string.IsNullOrEmpty(e.clip)) continue;
            AudioClip clip = Resources.Load<AudioClip>("Voice/" + e.clip);
            if (clip != null) clips[e.text] = clip;
        }
    }

    public static AudioClip GetClip(string text)
    {
        if (instance == null || string.IsNullOrEmpty(text)) return null;
        instance.clips.TryGetValue(text, out AudioClip clip);
        return clip;
    }

    public static void PlayFor(string text)
    {
        AudioClip clip = GetClip(text);
        if (clip != null) AudioManager.PlayVoice(clip);
    }

    public static void Stop() => AudioManager.StopVoice();
}
