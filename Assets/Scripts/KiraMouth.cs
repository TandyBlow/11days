// KiraMouth.cs
using UnityEngine;
using UnityEngine.UI;

/// 用一块肤色小贴片盖住立绘的嘴：有语音时开合，没语音时闭嘴。
public class KiraMouth : MonoBehaviour
{
    // 两张立绘的嘴都在 (300,172) / 649x1009 附近
    private const float MouthU = 300f / 649f;
    private const float MouthV = 172f / 1009f;
    private static Sprite patchSprite;
    private Image portrait;
    private Image patch;
    private RectTransform rect;
    private float openLevel;

    public static void Attach(Image target)
    {
        if (target == null || target.GetComponent<KiraMouth>() != null) return;
        var mouth = target.gameObject.AddComponent<KiraMouth>();
        mouth.portrait = target;
    }

    private void Awake()
    {
        rect = (RectTransform)transform;
        if (portrait == null) portrait = GetComponent<Image>();
        if (patchSprite == null) patchSprite = Resources.Load<Sprite>("UI/mouth_patch");
        if (patchSprite == null) return;

        var go = new GameObject("MouthPatch", typeof(RectTransform));
        go.transform.SetParent(transform, false);
        patch = go.AddComponent<Image>();
        patch.sprite = patchSprite;
        patch.raycastTarget = false;
        go.transform.SetAsLastSibling();
    }

    private void LateUpdate()
    {
        if (patch == null || portrait == null) return;
        if (!gameObject.activeInHierarchy) return;
        Rect r = rect.rect;
        patch.rectTransform.sizeDelta = new Vector2(r.width * 36f / 649f, r.height * 26f / 1009f);
        patch.rectTransform.anchoredPosition = new Vector2(
            (MouthU - 0.5f) * r.width,
            (0.5f - MouthV) * r.height);

        bool speaking = AudioManager.IsVoicePlaying;
        float amp = AudioManager.VoiceLevel;
        float target = !speaking ? 0f
            : amp > 0.0005f ? Mathf.Clamp01(amp * 12f)
            : Mathf.Repeat(Time.unscaledTime * 9f, 1f) < 0.55f ? 1f : 0f;
        openLevel = Mathf.MoveTowards(openLevel, target, Time.unscaledDeltaTime * 10f);
        patch.enabled = openLevel < 0.5f;
    }
}
