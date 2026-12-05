// Health.cs
using System.Collections;
using UnityEngine;

public class Health : MonoBehaviour
{
    private float currentHealth;
    private float maxHealth;
    private GameObject ruinPrefab;
    private SpriteRenderer spriteRenderer;
    private Color baseColor;
    private Coroutine flashRoutine;
    private BuildingBurnFlicker burnFlicker;
    private static float lastHitSfxTime;
    private bool dying;

    public float CurrentHealth => Mathf.Max(0f, currentHealth);
    public float MaxHealth => maxHealth;
    public float Normalized => maxHealth > 0f ? Mathf.Clamp01(currentHealth / maxHealth) : 0f;
    public float LastDamageTime { get; private set; } = -999f;

    public void Initialize(float maxHealth, GameObject ruinPrefab)
    {
        this.maxHealth = maxHealth;
        this.currentHealth = maxHealth;
        this.ruinPrefab = ruinPrefab;
        spriteRenderer = GetComponent<SpriteRenderer>();
        if (spriteRenderer != null) baseColor = spriteRenderer.color;
        burnFlicker = GetComponent<BuildingBurnFlicker>();
    }

    public void TakeDamage(float amount)
    {
        if (currentHealth <= 0) return;

        currentHealth -= amount;
        LastDamageTime = Time.time;
        bool isMonster = TryGetComponent<MonsterAI>(out var monsterAI);
        if (isMonster) monsterAI.ReactToHit();
        if (!isMonster)
        {
            if (burnFlicker != null)
            {
                burnFlicker.SetBurning(true);
                burnFlicker.SetDamage(Normalized);
            }
            FinaleManager.Instance?.OnBuildingDamaged(this);
        }

        if (isMonster && Time.unscaledTime - lastHitSfxTime > 0.09f)
        {
            lastHitSfxTime = Time.unscaledTime;
            AudioManager.PlaySfx("hit", Random.Range(0.3f, 0.5f), Random.Range(0.85f, 1.15f));
        }
        Flash(isMonster ? Color.white : new Color(1f, 0.55f, 0.45f));

        if (currentHealth <= 0) Die(isMonster);
    }

    private void Flash(Color color)
    {
        if (spriteRenderer == null) return;
        if (flashRoutine != null) StopCoroutine(flashRoutine);
        flashRoutine = StartCoroutine(FlashRoutine(color));
    }

    private IEnumerator FlashRoutine(Color color)
    {
        Color before = spriteRenderer.color;
        spriteRenderer.color = Color.Lerp(before, color, 0.55f);
        yield return new WaitForSeconds(0.07f);
        if (spriteRenderer != null) spriteRenderer.color = before;
        flashRoutine = null;
    }

    private void Die(bool isMonster)
    {
        if (dying) return;
        dying = true;

        if (isMonster)
        {
            MonsterAI ai = GetComponent<MonsterAI>();
            // 死亡动画独占位移/旋转/缩放，AI 停手
            if (ai != null) ai.enabled = false;
            FinaleManager.Instance?.OnMonsterDefeated(ai);
            AudioManager.PlaySfx("monster_die", 0.55f, Random.Range(0.9f, 1.1f));
            FeedbackFx.Crystal(transform.position + Vector3.up * 0.1f, new Color(0.45f, 0.28f, 0.5f, 0.9f), 7, 0.55f);
            StartCoroutine(MonsterDeathRoutine());
        }
        else if (TryGetComponent<BuildingInstance>(out _))
        {
            FinaleManager.Instance?.OnBuildingDestroyed(this);
            AudioManager.PlaySfx("building_destroy", 0.8f);
            FeedbackFx.Dust(transform.position + Vector3.up * 0.15f, 1.1f);
            FeedbackFx.Debris(transform.position + Vector3.up * 0.25f, 1f);
            FeedbackFx.Shake(0.08f, 0.4f);
            if (burnFlicker != null) burnFlicker.SetBurning(false);
            StartCoroutine(CollapseRoutine());
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private IEnumerator MonsterDeathRoutine()
    {
        Vector3 baseScale = transform.localScale;
        var renderers = GetComponentsInChildren<SpriteRenderer>(true);
        var colors = new Color[renderers.Length];
        for (int i = 0; i < renderers.Length; i++) colors[i] = renderers[i].color;
        float deathTilt = Random.value < 0.5f ? -22f : 22f;
        float t = 0f;
        const float duration = 0.35f;
        while (t < duration)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / duration);
            transform.localScale = baseScale * (1f - 0.55f * k);
            transform.localRotation = Quaternion.Euler(0f, 0f, deathTilt * k);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null) continue;
                Color c = colors[i];
                c.a *= 1f - k;
                renderers[i].color = c;
            }
            yield return null;
        }
        Destroy(gameObject);
    }

    // 倒塌：抖动、下沉、倾倒、淡出，再换废墟
    private IEnumerator CollapseRoutine()
    {
        Vector3 baseScale = transform.localScale;
        Vector3 basePos = transform.localPosition;
        float t = 0f;
        const float duration = 0.85f;
        while (t < duration && spriteRenderer != null)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / duration);
            float shake = (1f - k) * 0.05f;
            transform.localPosition = basePos + new Vector3(Random.Range(-shake, shake), -0.12f * k, 0f);
            transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(0f, -8f, k));
            transform.localScale = new Vector3(baseScale.x * (1f + 0.05f * k),
                baseScale.y * (1f - 0.32f * Mathf.SmoothStep(0f, 1f, k)), baseScale.z);
            Color c = spriteRenderer.color;
            spriteRenderer.color = new Color(c.r, c.g, c.b, Mathf.Lerp(1f, 0.25f, k));
            yield return null;
        }
        if (ruinPrefab != null)
        {
            GameObject ruin = Instantiate(ruinPrefab, transform.position, transform.rotation);
            var ruinSr = ruin.GetComponent<SpriteRenderer>();
            if (ruinSr != null)
            {
                // 废墟按被毁建筑的实际尺寸缩放，心和塔不能只剩一块小石头
                float targetW = spriteRenderer != null ? spriteRenderer.bounds.size.x : 0f;
                float ruinW = ruinSr.bounds.size.x;
                if (targetW > 0.01f && ruinW > 0.01f)
                    ruin.transform.localScale *= targetW / ruinW;
                if (ruin.GetComponent<IsometricSorter>() == null)
                    ruin.AddComponent<IsometricSorter>().Initialize(true);
                GroundShadow.AttachProp(ruinSr);
            }
        }
        Destroy(gameObject);
    }
}
