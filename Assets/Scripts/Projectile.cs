// Projectile.cs
using UnityEngine;

public class Projectile : MonoBehaviour
{
    private Transform target;
    private float damage;
    private float speed = 15f;

    public void Initialize(Transform target, float damage)
    {
        this.target = target;
        this.damage = damage;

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
            if (target.TryGetComponent<Health>(out var health))
            {
                health.TakeDamage(damage);
            }
            AudioManager.PlaySfx("projectile_hit", 0.35f, Random.Range(0.9f, 1.2f));
            FeedbackFx.Crystal(transform.position, new Color(1f, 0.75f, 0.4f, 0.95f), 4, 0.3f);
            Destroy(gameObject);
        }
    }
}
