// Projectile.cs
using System.Collections.Generic;
using UnityEngine;

public class Projectile : MonoBehaviour
{
    private Transform target;
    private float damage;
    private float splashRadius;
    private int maxTargets = 1;
    private float speed = 15f;

    public void Initialize(Transform target, float damage, float splashRadius = 0f, int maxTargets = 1)
    {
        this.target = target;
        this.damage = damage;
        this.splashRadius = splashRadius;
        this.maxTargets = Mathf.Max(1, maxTargets);

        // Prefab 上已经挂了 IsometricSorter 时不要再加一个（两个实例会互相覆盖 sortingOrder）
        if (!TryGetComponent(out IsometricSorter sorter))
        {
            sorter = gameObject.AddComponent<IsometricSorter>();
        }
        sorter.Initialize(false, 100f, 10);
    }

    void Update()
    {
        if (target == null)
        {
            Destroy(gameObject);
            return;
        }

        transform.position = Vector3.MoveTowards(transform.position, target.position, speed * Time.deltaTime);

        if (Vector3.Distance(transform.position, target.position) < 0.5f)
        {
            if (splashRadius > 0f && FinaleManager.Instance != null)
            {
                // 范围弹只结算最近的几个目标，避免瞭望塔无上限清屏
                var monsters = FinaleManager.Instance.activeMonsters;
                float sqr = splashRadius * splashRadius;
                var hits = new List<MonsterAI>();
                for (int i = 0; i < monsters.Count; i++)
                {
                    MonsterAI monster = monsters[i];
                    if (monster == null) continue;
                    if ((monster.transform.position - transform.position).sqrMagnitude > sqr) continue;
                    hits.Add(monster);
                }
                hits.Sort((a, b) => (a.transform.position - transform.position).sqrMagnitude
                    .CompareTo((b.transform.position - transform.position).sqrMagnitude));
                for (int i = 0; i < hits.Count && i < maxTargets; i++)
                {
                    MonsterAI monster = hits[i];
                    if (monster == null) continue;
                    if (monster.TryGetComponent<Health>(out var splashHealth)) splashHealth.TakeDamage(damage);
                }
                FeedbackFx.Crystal(transform.position, new Color(1f, 0.55f, 0.3f, 0.95f), 8, 0.4f);
                FeedbackFx.Shockwave(transform.position, splashRadius, new Color(1f, 0.55f, 0.3f, 0.8f));
            }
            else if (target.TryGetComponent<Health>(out var health))
            {
                health.TakeDamage(damage);
                FeedbackFx.Crystal(transform.position, new Color(1f, 0.75f, 0.4f, 0.95f), 4, 0.3f);
            }
            AudioManager.PlaySfx("projectile_hit", 0.35f, Random.Range(0.9f, 1.2f));
            Destroy(gameObject);
        }
    }
}
