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

    public float CurrentHealth => Mathf.Max(0f, currentHealth);
    public float MaxHealth => maxHealth;
    public float Normalized => maxHealth > 0f ? Mathf.Clamp01(currentHealth / maxHealth) : 0f;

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
        bool isMonster = TryGetComponent<MonsterAI>(out _);
        if (!isMonster && burnFlicker != null) burnFlicker.SetBurning(true);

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
        if (isMonster)
        {
            FinaleManager.Instance?.OnMonsterDefeated(GetComponent<MonsterAI>());
            AudioManager.PlaySfx("monster_die", 0.55f, Random.Range(0.9f, 1.1f));
            FeedbackFx.Crystal(transform.position + Vector3.up * 0.1f, new Color(0.45f, 0.28f, 0.5f, 0.9f), 7, 0.55f);
        }
        else if (TryGetComponent<BuildingInstance>(out _))
        {
            FinaleManager.Instance?.OnBuildingDestroyed(this);
            AudioManager.PlaySfx("building_destroy", 0.8f);
            FeedbackFx.Crystal(transform.position + Vector3.up * 0.2f, new Color(0.55f, 0.48f, 0.38f, 0.95f), 14, 1.1f);
            FeedbackFx.Shake(0.07f, 0.3f);
            if (ruinPrefab != null)
            {
                Instantiate(ruinPrefab, transform.position, transform.rotation);
            }
        }

        Destroy(gameObject);
    }
}
