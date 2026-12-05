// WorldHealthBar.cs
using UnityEngine;

/// <summary>受损建筑/炮塔头顶的世界空间血条；只在受伤时出现，结局前统一隐藏。</summary>
public class WorldHealthBar : MonoBehaviour
{
    private const int BarOrder = 29900;
    private static Sprite barSprite;

    private Health health;
    private SpriteRenderer background;
    private SpriteRenderer fill;
    private float barWidth = 0.9f;
    private bool hidden;
    private bool isTower;
    private bool towerChecked;

    public float FillAmount { get; private set; } = 1f;
    public bool IsVisible { get; private set; }

    public static WorldHealthBar Attach(Health target)
    {
        if (target == null) return null;
        var go = new GameObject("[HealthBar]");
        var bar = go.AddComponent<WorldHealthBar>();
        bar.health = target;
        bar.Build();
        return bar;
    }

    private void Build()
    {
        if (barSprite == null) barSprite = MenuSpriteFactory.CreateRoundedRect(2, 0, 1f, 1f);
        float unit = Mathf.Max(0.001f, barSprite.bounds.size.x);
        background = CreatePart("Back", new Color(0.05f, 0.03f, 0.02f, 0.66f), BarOrder);
        fill = CreatePart("Fill", new Color(0.86f, 0.72f, 0.28f, 1f), BarOrder + 1);
        background.transform.localScale = new Vector3(barWidth / unit, 0.12f / unit, 1f);
        fill.transform.localScale = new Vector3(barWidth / unit, 0.08f / unit, 1f);
        SetVisible(false);
    }

    private SpriteRenderer CreatePart(string partName, Color color, int order)
    {
        var go = new GameObject(partName);
        go.transform.SetParent(transform, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = barSprite;
        sr.color = color;
        sr.sortingLayerID = SortingLayer.NameToID("Building");
        sr.sortingOrder = order;
        return sr;
    }

    private void LateUpdate()
    {
        if (health == null)
        {
            Destroy(gameObject);
            return;
        }

        FillAmount = health.Normalized;
        SpriteRenderer owner = health.GetComponent<SpriteRenderer>();
        Vector3 anchor = owner != null
            ? new Vector3(owner.bounds.center.x, owner.bounds.max.y + 0.12f, 0f)
            : health.transform.position + Vector3.up * 0.9f;
        transform.position = anchor;
        if (!towerChecked)
        {
            isTower = health.GetComponent<TowerAI>() != null;
            towerChecked = true;
        }
        // 树塔数量多，血条再短一截，别把城镇盖满
        if (owner != null)
        {
            barWidth = isTower
                ? Mathf.Clamp(owner.bounds.size.x * 0.26f, 0.26f, 0.5f)
                : Mathf.Clamp(owner.bounds.size.x * 0.42f, 0.38f, 0.7f);
        }
        if (background != null)
        {
            Color bg = background.color;
            bg.a = isTower ? 0.30f : 0.45f;
            background.color = bg;
        }

        float recentWindow = isTower ? 1.8f : 2.0f;
        bool recent = Time.time - health.LastDamageTime < recentWindow;
        SetVisible(!hidden && recent && FillAmount < 0.999f && FillAmount > 0f);
        if (!IsVisible) return;

        if (barSprite == null) barSprite = MenuSpriteFactory.CreateRoundedRect(2, 0, 1f, 1f);
        if (barSprite == null) return;
        float unit = Mathf.Max(0.001f, barSprite.bounds.size.x);
        background.transform.localScale = new Vector3(barWidth / unit, 0.12f / unit, 1f);
        fill.transform.localScale = new Vector3(barWidth * FillAmount / unit, 0.08f / unit, 1f);
        fill.transform.localPosition = new Vector3(-barWidth * 0.5f + barWidth * FillAmount * 0.5f, 0f, 0f);
        fill.color = Color.Lerp(new Color(0.85f, 0.18f, 0.1f), new Color(0.86f, 0.72f, 0.28f), FillAmount);
    }

    private void SetVisible(bool visible)
    {
        IsVisible = visible;
        if (background != null) background.enabled = visible;
        if (fill != null) fill.enabled = visible;
    }

    public static void HideAll()
    {
        foreach (WorldHealthBar bar in FindObjectsOfType<WorldHealthBar>())
        {
            if (bar == null) continue;
            bar.hidden = true;
            bar.SetVisible(false);
        }
    }
}
