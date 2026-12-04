// TowerAI.cs
using UnityEngine;
using System.Collections.Generic;

public class TowerAI : MonoBehaviour
{
    private Health targetMonster;
    private float attackTimer;
    private BuildingData data;

    public Health TargetMonster => targetMonster;
    public float LastShotTime { get; private set; } = -999f;
    public TowerRole Role => data != null ? data.towerRole : TowerRole.Single;
    public float AttackRange => TowerRoles.Range(Role);
    public bool IsAttackTower => Role == TowerRole.Single || Role == TowerRole.Aoe;

    void Awake()
    {
        // FinaleManager 在 BuildingInstance.Initialize 之后挂载本组件，数据可直接取
        data = GetComponent<BuildingInstance>()?.GetBuildingData();
    }

    void Update()
    {
        // 场景卸载/结局收尾时 FinaleManager 可能先于塔消失，不能让它刷空引用
        if (FinaleManager.Instance == null) return;

        switch (Role)
        {
            case TowerRole.Slow:
                ApplySlowAura();
                return;
            case TowerRole.Protect:
            case TowerRole.Support:
                return; // 光环由 FinaleManager 在受击/开火时结算
        }

        // 如果目标被摧毁 (gameObject 变为 null)，或者其 Health 组件被禁用/移除
        if (targetMonster != null && (targetMonster.gameObject == null || !targetMonster.enabled))
        {
            targetMonster = null;
        }

        if (targetMonster == null)
        {
            FindNearestMonster();
        }
        else
        {
            attackTimer -= Time.deltaTime;
            if (attackTimer <= 0)
            {
                Shoot();
                attackTimer = FinaleManager.Instance.towerAttackSpeed * TowerRoles.IntervalScale(Role);
            }

            // 目标跑出范围，重新寻找
            if (Vector3.Distance(transform.position, targetMonster.transform.position) > AttackRange)
            {
                targetMonster = null;
            }
        }
    }

    // 喷泉减速场：范围内怪物持续减速，离开 0.3 秒后恢复
    private void ApplySlowAura()
    {
        List<MonsterAI> monsters = FinaleManager.Instance.activeMonsters;
        if (monsters == null) return;
        float sqr = TowerRoles.SlowRange * TowerRoles.SlowRange;
        for (int i = monsters.Count - 1; i >= 0; i--)
        {
            MonsterAI monster = monsters[i];
            if (monster == null) continue;
            if ((monster.transform.position - transform.position).sqrMagnitude <= sqr)
                monster.ApplySlow(TowerRoles.SlowMultiplier, TowerRoles.SlowRefreshSeconds);
        }
    }

    void FindNearestMonster()
    {
        Health closest = null;
        float minDistance = AttackRange;

        List<MonsterAI> activeMonsters = FinaleManager.Instance.activeMonsters;
        if (activeMonsters == null || activeMonsters.Count == 0)
        {
            targetMonster = null;
            return;
        }

        foreach (var monsterAI in activeMonsters)
        {
            if (monsterAI == null || !monsterAI.TryGetComponent<Health>(out var monsterHealth)) continue;

            float distance = Vector3.Distance(transform.position, monsterHealth.transform.position);
            if (distance >= minDistance) continue;
            minDistance = distance;
            closest = monsterHealth;
        }

        // 范围塔优先打怪最密的位置，而不是最近的一只
        if (Role == TowerRole.Aoe && activeMonsters.Count > 1)
        {
            int bestCluster = -1;
            float bestDistance = float.MaxValue;
            foreach (var monsterAI in activeMonsters)
            {
                if (monsterAI == null || !monsterAI.TryGetComponent<Health>(out var monsterHealth)) continue;
                float distance = Vector3.Distance(transform.position, monsterHealth.transform.position);
                if (distance >= AttackRange) continue;
                int cluster = 0;
                float sqr = TowerRoles.AoeSplashRadius * TowerRoles.AoeSplashRadius;
                foreach (var other in activeMonsters)
                {
                    if (other == null || other == monsterAI) continue;
                    if ((other.transform.position - monsterHealth.transform.position).sqrMagnitude <= sqr) cluster++;
                }
                if (cluster > bestCluster || (cluster == bestCluster && distance < bestDistance))
                {
                    bestCluster = cluster;
                    bestDistance = distance;
                    closest = monsterHealth;
                }
            }
        }

        targetMonster = closest;
    }

    void Shoot()
    {
        if (targetMonster == null) return;

        AudioManager.PlaySfx("tower_shoot", 0.4f, Random.Range(0.9f, 1.15f));
        LastShotTime = Time.time;
        FeedbackFx.Crystal(transform.position + Vector3.up * 0.35f, new Color(1f, 0.85f, 0.5f, 0.9f), 3, 0.25f);
        // 弹道线让玩家立刻看懂这发打向谁
        FeedbackFx.Tracer(transform.position + Vector3.up * 0.35f, targetMonster.transform.position,
            new Color(1f, 0.82f, 0.45f, 0.8f), 0.12f);

        GameObject projGO = Instantiate(FinaleManager.Instance.projectilePrefab, transform.position, Quaternion.identity);
        Projectile projectile = projGO.GetComponent<Projectile>();
        if (projectile == null)
        {
            Debug.LogError("子弹Prefab上没有找到Projectile脚本，正在动态添加！");
            projectile = projGO.AddComponent<Projectile>();
        }

        float damage = FinaleManager.Instance.towerDamage
                       * FinaleManager.Instance.TowerDamageMultiplier(transform.position);
        float splash = 0f;
        int maxTargets = 1;
        if (Role == TowerRole.Aoe)
        {
            damage *= TowerRoles.AoeDamageScale;
            splash = TowerRoles.AoeSplashRadius;
            maxTargets = TowerRoles.AoeMaxTargets;
        }
        projectile.Initialize(targetMonster.transform, damage, splash, maxTargets);
    }
}
