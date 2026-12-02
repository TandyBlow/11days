// FlashbackManager.cs (已修改为使用SpriteRenderer)
using UnityEngine;
using System.Collections.Generic;
using System.Linq;

public class FlashbackManager : MonoBehaviour
{
    public static FlashbackManager Instance { get; private set; }

    [System.Serializable]
    public class FlashbackEntry
    {
        public int day;
        public Sprite flashbackImage;
        public Color backgroundColor = Color.black; 
    }

    [Header("闪回设置")]
    [SerializeField] private List<FlashbackEntry> flashbacks;
    // 【改动】将UI Image替换为SpriteRenderer
    [SerializeField] private SpriteRenderer flashbackSpriteRenderer;

    private Color originalCameraColor;
    private bool showing;
    private Vector3 flashbackBaseScale;
    private Vector3 flashbackBasePosition;
    private float flashbackTime;

    private void Awake()
    {
        if (Instance != null)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        // 确保一开始闪回对象是隐藏的
        if (flashbackSpriteRenderer != null)
        {
            flashbackSpriteRenderer.gameObject.SetActive(false);
        }
        else
        {
            Debug.LogError("FlashbackManager上的Flashback Sprite Renderer字段未设置！");
        }
    }

    public FlashbackEntry GetFlashbackForDay(int day)
    {
        return flashbacks.FirstOrDefault(e => e.day == day);
    }

    public void ShowFlashback(FlashbackEntry entry)
    {
        if (entry == null || entry.flashbackImage == null || flashbackSpriteRenderer == null)
        {
            Debug.LogWarning($"请求的闪回数据或SpriteRenderer为空。");
            return;
        }

        Debug.Log($"--- 准备显示第 {entry.day} 天的闪回Sprite ---");
        
        originalCameraColor = Camera.main.backgroundColor;
        Camera.main.backgroundColor = entry.backgroundColor;

        // 【改动】操作SpriteRenderer来显示图片
        flashbackSpriteRenderer.sprite = entry.flashbackImage;
        flashbackSpriteRenderer.gameObject.SetActive(true);
        flashbackSpriteRenderer.color = entry.day >= 8
            ? new Color(1f, 0.8f, 0.7f)
            : entry.day >= 6
                ? new Color(0.72f, 0.76f, 0.78f)
                : new Color(1f, 0.94f, 0.86f);
        flashbackBaseScale = flashbackSpriteRenderer.transform.localScale;
        flashbackBasePosition = flashbackSpriteRenderer.transform.localPosition;
        flashbackTime = 0f;
        showing = true;
        FlashbackPresentation.Instance?.Begin(entry.day);
        AudioManager.PlaySfx("whoosh", 0.85f);
        AudioManager.PlayAmbience("amb_wind", 0.8f, 1.2f);
        FeedbackFx.Shake(0.05f, 0.4f);
    }

    public void HideFlashback()
    {
        Debug.Log("--- 隐藏闪回Sprite ---");

        Camera.main.backgroundColor = originalCameraColor;
        showing = false;
        FlashbackPresentation.Instance?.End();

        // 【改动】禁用SpriteRenderer的游戏对象
        if (flashbackSpriteRenderer != null)
        {
            flashbackSpriteRenderer.transform.localScale = flashbackBaseScale;
            flashbackSpriteRenderer.transform.localPosition = flashbackBasePosition;
            flashbackSpriteRenderer.color = Color.white;
            flashbackSpriteRenderer.gameObject.SetActive(false);
        }
        AudioManager.PlayAmbience("amb_sea", 0.55f, 2f);
    }

    private void Update()
    {
        if (!showing || flashbackSpriteRenderer == null) return;
        // 3.4 秒里缓慢推近并轻微移动，让静态图有呼吸
        flashbackTime += Time.unscaledDeltaTime;
        float p = Mathf.Clamp01(flashbackTime / 3.4f);
        float eased = 1f - (1f - p) * (1f - p);
        flashbackSpriteRenderer.transform.localScale = flashbackBaseScale * Mathf.Lerp(1f, 1.075f, eased);
        flashbackSpriteRenderer.transform.localPosition = flashbackBasePosition + new Vector3(0.06f * eased, 0.03f * eased, 0f);
    }
}
