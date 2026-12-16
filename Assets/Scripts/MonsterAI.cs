// MonsterAI.cs (完整版)

using UnityEngine;
using System.Collections;
using System.Collections.Generic;

[RequireComponent(typeof(Health))]
public class MonsterAI : MonoBehaviour
{
    // 怪物AI状态
    private enum State { Seeking, Moving, Attacking, GoToSea }
    private State currentState = State.Seeking;

    [Header("AI参数")]
    [SerializeField] private float moveSpeed = 2f;

    private float slowTimer;
    private float slowMultiplier = 1f;
    public float SpeedMultiplier => slowTimer > 0f ? slowMultiplier : 1f;

    /// <summary>喷泉减速场调用；取最强减速并刷新持续时间。</summary>
    public void ApplySlow(float multiplier, float duration)
    {
        slowMultiplier = Mathf.Min(slowMultiplier, multiplier);
        slowTimer = Mathf.Max(slowTimer, duration);
    }
    
    [Header("二周目机制")]
    [Tooltip("怪物被净化后生成的居民Prefab")]
    [SerializeField] private GameObject residentPrefab;

    // 内部状态变量
    private Health targetBuilding;
    private float attackTimer;
    private bool isExecutingAttack = false;
    // 每只怪物围绕目标建筑的个人站位，避免几十只叠成一团黑块
    private Vector3 personalOffset;
    private SpriteRenderer shadowRenderer;
    private SpriteRenderer glowRenderer;
    private SpriteRenderer eyeLeft;
    private SpriteRenderer eyeRight;
    private static Sprite sharedShadowSprite;
    private static readonly Color[] BodyColors =
    {
        new Color(0.84f, 0.76f, 1f),
        new Color(0.58f, 0.72f, 1f),
        new Color(1f, 0.58f, 0.82f),
        new Color(0.62f, 0.9f, 0.95f),
    };
    private static readonly Color[] EyeColors =
    {
        new Color(1f, 0.1f, 0.06f),
        new Color(1f, 0.5f, 0.12f),
        new Color(0.95f, 0.12f, 0.5f),
        new Color(0.95f, 0.85f, 0.2f),
    };
    private float moveLean;
    private float bobPhase;
    private float hitTilt;
    private bool elite;
    private Color eyeColor = new Color(1f, 0.1f, 0.06f);

    public Health TargetBuilding => targetBuilding;
    public float TintFactor { get; private set; } = 1f;
    public bool IsElite => elite;

    // --- 新增：净化相关变量 ---
    private float purificationLevel = 0f;
    private bool isPurified = false;
    private SpriteRenderer spriteRenderer; // 用于净化时改变颜色

    private void Awake()
    {
        var sorter = gameObject.AddComponent<IsometricSorter>();
        sorter.Initialize(false); // 'false' 因为怪物是动态的
        spriteRenderer = GetComponent<SpriteRenderer>();
        TintFactor = Random.Range(0.9f, 1f);
        int variant = Random.Range(0, BodyColors.Length);
        // 四档体型/宽高比 + 随机镜像，密集怪群不再是一排复制品
        Vector3 baseScale = transform.localScale;
        float bulk = 0.88f + variant * 0.06f;
        float aspectX = variant == 1 ? 0.9f : variant == 2 ? 1.12f : 1f;
        float aspectY = variant == 1 ? 1.08f : variant == 2 ? 0.9f : 1f;
        transform.localScale = new Vector3(
            baseScale.x * bulk * aspectX, baseScale.y * bulk * aspectY, baseScale.z * bulk);
        eyeColor = EyeColors[variant];
        if (spriteRenderer != null)
        {
            spriteRenderer.flipX = Random.value < 0.5f;
            Color body = BodyColors[variant];
            spriteRenderer.color = new Color(body.r * TintFactor, body.g * TintFactor, body.b * TintFactor, 1f);
        }
        bobPhase = Random.Range(0f, 10f);
        float angle = Random.Range(0f, Mathf.PI * 2f);
        float radius = Random.Range(1.4f, 2.6f);
        personalOffset = new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius * 0.6f, 0f);
        CreateShadow();
        CreateGlow();
        CreateEye();
    }

    /// <summary>精英个体只做视觉强化，不改任何数值。</summary>
    public void MarkElite()
    {
        if (elite) return;
        elite = true;
        transform.localScale *= 1.16f;
        if (eyeLeft != null) eyeLeft.transform.localScale *= 1.4f;
        if (eyeRight != null) eyeRight.transform.localScale *= 1.4f;
    }

    // 头顶两只红眼：群体里一眼能认出怪物
    private void CreateEye()
    {
        if (eyeLeft != null || spriteRenderer == null) return;
        Vector3 size = spriteRenderer.bounds.size;
        float s = Mathf.Max(0.06f, size.x * 0.09f);
        eyeLeft = MakeEye("MonsterEyeL", -size.x * 0.09f, size.y * 0.22f, s);
        eyeRight = MakeEye("MonsterEyeR", size.x * 0.09f, size.y * 0.22f, s);
    }

    private SpriteRenderer MakeEye(string name, float x, float y, float size)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        // 怪物根节点带 ~0.18 缩放；子物体参数是世界尺寸，必须除掉父缩放。
        float ps = Mathf.Max(0.001f, transform.lossyScale.x);
        go.transform.localPosition = new Vector3(x / ps, y / ps, 0f);
        go.transform.localScale = new Vector3(size / ps, size / ps, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = MenuSpriteFactory.CreateSoftDot(32);
        sr.color = new Color(1f, 0.1f, 0.06f, 0.9f);
        sr.sortingLayerID = SortingLayer.NameToID("Building");
        return sr;
    }

    // 紫黑灵光：把怪物从建筑的深色块里分离出来
    private void CreateGlow()
    {
        if (glowRenderer != null) return;
        var go = new GameObject("MonsterGlow");
        go.transform.SetParent(transform, false);
        glowRenderer = go.AddComponent<SpriteRenderer>();
        glowRenderer.sprite = MenuSpriteFactory.CreateSoftDot(32);
        glowRenderer.color = new Color(0.55f, 0.16f, 0.6f, 0.16f);
        glowRenderer.sortingLayerID = SortingLayer.NameToID("Building");
        glowRenderer.sortingOrder = -2;
        float width = spriteRenderer != null ? spriteRenderer.bounds.size.x * 0.9f : 0.7f;
        float ps = Mathf.Max(0.001f, transform.lossyScale.x);
        go.transform.localScale = new Vector3(width / ps, width / ps, 1f);
        go.transform.localPosition = new Vector3(0f, 0.05f / ps, 0f);
    }

    // 小地面阴影，让黑块从草皮上“落地”
    private void CreateShadow()
    {
        if (shadowRenderer != null) return;
        if (sharedShadowSprite == null) sharedShadowSprite = MenuSpriteFactory.CreateSoftDot(32);

        var go = new GameObject("MonsterShadow");
        go.transform.SetParent(transform, false);
        shadowRenderer = go.AddComponent<SpriteRenderer>();
        shadowRenderer.sprite = sharedShadowSprite;
        shadowRenderer.color = new Color(0f, 0f, 0f, 0.32f);
        shadowRenderer.sortingLayerID = SortingLayer.NameToID("Building");
        shadowRenderer.sortingOrder = -1;

        Vector3 parentScale = transform.lossyScale;
        float width = spriteRenderer != null ? spriteRenderer.bounds.size.x * 0.7f : 0.6f;
        float height = width * 0.34f;
        float unit = Mathf.Max(0.001f, sharedShadowSprite.bounds.size.x);
        go.transform.localScale = new Vector3(
            width / Mathf.Max(0.001f, unit * parentScale.x),
            height / Mathf.Max(0.001f, unit * parentScale.y), 1f);
        go.transform.localPosition = new Vector3(0f, -0.42f / Mathf.Max(0.001f, parentScale.y), 0f);
    }

    private void LateUpdate()
    {
        if (shadowRenderer != null && spriteRenderer != null)
        {
            shadowRenderer.sortingOrder = spriteRenderer.sortingOrder - 1;
        }
        if (glowRenderer != null && spriteRenderer != null)
        {
            glowRenderer.sortingOrder = spriteRenderer.sortingOrder - 2;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 2.2f + GetInstanceID() * 0.001f);
            Color glow = elite ? new Color(0.78f, 0.22f, 0.86f) : new Color(0.55f, 0.16f, 0.6f);
            glowRenderer.color = new Color(glow.r, glow.g, glow.b, (elite ? 0.16f : 0.10f) + 0.10f * pulse);
        }
        if (eyeLeft != null && eyeRight != null && spriteRenderer != null)
        {
            eyeLeft.sortingOrder = spriteRenderer.sortingOrder + 1;
            eyeRight.sortingOrder = spriteRenderer.sortingOrder + 1;
            float pulse = 0.6f + 0.4f * Mathf.Sin(Time.unscaledTime * 6f + GetInstanceID() * 0.01f);
            var color = new Color(eyeColor.r, eyeColor.g, eyeColor.b, 0.55f + 0.4f * pulse);
            eyeLeft.color = color;
            eyeRight.color = color;
        }
    }

    /// <summary>出生时分流目标；index 用于错开围绕同一目标的站位。</summary>
    public void SetTarget(Health target, int index)
    {
        targetBuilding = target;
        currentState = target != null ? State.Moving : State.Seeking;
        if (FinaleManager.Instance != null) attackTimer = FinaleManager.Instance.monsterAttackSpeed;

        // 站位贴着建筑底座的 2:1 菱形，而不是围着锚点画大圈。
        var sr = target != null ? target.GetComponent<SpriteRenderer>() : null;
        float halfW = sr != null ? sr.bounds.size.x * 0.5f : 0.55f;
        float baseCenterY = sr != null ? sr.bounds.size.x * 0.25f : 0.28f;
        int slot = Mathf.Abs(index) % 6;
        float angle = (slot + 0.5f) * (Mathf.PI * 2f / 6f);
        float rx = halfW + 0.80f;
        float ry = halfW * 0.5f + 0.65f;
        personalOffset = new Vector3(Mathf.Cos(angle) * rx, baseCenterY + Mathf.Sin(angle) * ry, 0f);
    }

    void Update()
    {
        if (FinaleManager.Instance == null) return;

        if (slowTimer > 0f)
        {
            slowTimer -= Time.deltaTime;
            if (slowTimer <= 0f) slowMultiplier = 1f;
        }

        // 如果正在执行攻击动画或已被净化，则不执行任何逻辑
        if (isExecutingAttack || isPurified) return;

        // 检查目标建筑是否仍然存在
        if (targetBuilding != null && (targetBuilding.gameObject == null || !targetBuilding.enabled))
        {
            targetBuilding = null;
            currentState = State.Seeking;
        }
        
        // AI状态机
        switch (currentState)
        {
            case State.Seeking:
                FindNearestBuilding();
                break;
            case State.Moving:
                MoveToTarget();
                break;
            case State.Attacking:
                AttackTarget();
                break;
            case State.GoToSea: // 坏结局时，走向大海
                transform.position = Vector3.MoveTowards(transform.position, FinaleManager.Instance.seaPosition, moveSpeed * Time.deltaTime);
                if (Vector3.Distance(transform.position, FinaleManager.Instance.seaPosition) < 1f)
                {
                    Destroy(gameObject); // 到达后消失
                }
                break;
        }

        ApplyPose();
    }

    // 移动摇摆 + 待机呼吸 + 受击回弹，全用旋转实现，不抢缩放/位置动画
    private void ApplyPose()
    {
        hitTilt = Mathf.MoveTowards(hitTilt, 0f, Time.deltaTime * 55f);
        float lean = currentState == State.Moving
            ? moveLean + Mathf.Sin((Time.time + bobPhase) * 7.5f) * 2f
            : 0f;
        float breath = Mathf.Sin((Time.time + bobPhase) * 2.2f) * 1.2f;
        transform.localRotation = Quaternion.Euler(0f, 0f, lean + breath + hitTilt);
    }

    public void ReactToHit()
    {
        hitTilt = Random.Range(-16f, 16f);
    }

    /// <summary>
    /// 寻找最近的建筑作为攻击目标
    /// </summary>
    void FindNearestBuilding()
    {
        Health closest = null;
        float minDistance = float.MaxValue;

        List<Health> buildings = FinaleManager.Instance.activeBuildings;
        if (buildings == null || buildings.Count == 0)
        {
            // 如果没有可攻击的建筑，原地待命
            currentState = State.Seeking;
            return;
        }

        // 遍历所有可攻击的建筑和塔；已挤满的目标加距离惩罚，避免全挤一栋
        foreach(var building in buildings)
        {
            if (building == null) continue;

            float distance = Vector3.Distance(transform.position, building.transform.position);
            int crowd = 0;
            List<MonsterAI> monsters = FinaleManager.Instance.activeMonsters;
            if (monsters != null)
            {
                for (int i = 0; i < monsters.Count; i++)
                {
                    MonsterAI other = monsters[i];
                    if (other != null && other != this && other.targetBuilding == building) crowd++;
                }
            }
            float score = distance + Mathf.Max(0, crowd - 2) * 0.8f;
            if (FinaleManager.Instance.IsCoveredByTower(building.transform.position, building.transform)) score += 3f;
            if (score < minDistance)
            {
                minDistance = score;
                closest = building;
            }
        }

        if (closest != null)
        {
            targetBuilding = closest;
            currentState = State.Moving;
            attackTimer = FinaleManager.Instance.monsterAttackSpeed;
        }
    }

    /// <summary>
    /// 向目标移动，直到进入攻击范围
    /// </summary>
    void MoveToTarget()
    {
        if (targetBuilding == null)
        {
            currentState = State.Seeking;
            return;
        }

        // 0.45 覆盖内圈，避免拥挤时无人出手
        float attackRange = 0.45f + moveSpeed * SpeedMultiplier * Time.deltaTime;
        Vector3 slot = targetBuilding.transform.position + personalOffset;

        float distanceToTarget = Vector3.Distance(transform.position, slot);
        if (distanceToTarget > attackRange)
        {
            Vector3 direction = (slot - transform.position).normalized;
            Vector3 push = Separation();
            if (push != Vector3.zero) direction = (direction + push * 0.4f).normalized;
            transform.position = Vector3.MoveTowards(transform.position, transform.position + direction,
                moveSpeed * SpeedMultiplier * Time.deltaTime);
            moveLean = Mathf.Clamp(-direction.x * 7f, -7f, 7f);
        }
        else
        {
            // 保留计时器，避免互斥抖动反复重置
            currentState = State.Attacking;
        }
    }

    // 0.9 内同伴互斥，避免全部叠成一个黑块；斥力封顶防抖
    private Vector3 Separation()
    {
        List<MonsterAI> monsters = FinaleManager.Instance != null ? FinaleManager.Instance.activeMonsters : null;
        if (monsters == null) return Vector3.zero;

        Vector3 push = Vector3.zero;
        for (int i = 0; i < monsters.Count; i++)
        {
            MonsterAI other = monsters[i];
            if (other == null || other == this) continue;
            Vector3 delta = transform.position - other.transform.position;
            delta.z = 0f;
            float sqr = delta.sqrMagnitude;
            if (sqr > 0.0001f && sqr < 1.82f) push += delta / sqr;
        }
        return push.sqrMagnitude > 4f ? push.normalized : push * 0.5f;
    }

    /// <summary>
    /// 攻击目标
    /// </summary>
    void AttackTarget()
    {
        if (targetBuilding == null)
        {
            currentState = State.Seeking;
            return;
        }

        Vector3 push = Separation();
        if (push != Vector3.zero)
        {
            // 围攻时也持续分开，避免站定后叠成一团
            transform.position += Vector3.ClampMagnitude(push, 2f) * (moveSpeed * 0.6f) * Time.deltaTime;
        }
        moveLean = Mathf.MoveTowards(moveLean, 0f, Time.deltaTime * 30f);

        attackTimer -= Time.deltaTime;
        if (attackTimer <= 0)
        {
            StartCoroutine(LungeAttackCoroutine());
        }

        // 如果目标跑出范围，回去追（同样覆盖一帧移动量）
        float escapeRange = 1.0f + moveSpeed * SpeedMultiplier * Time.deltaTime;
        if (Vector3.Distance(transform.position, targetBuilding.transform.position + personalOffset) > escapeRange)
        {
            currentState = State.Moving;
        }
    }
    
    /// <summary>
    /// 执行一个向前冲刺的攻击动画，并对目标造成伤害
    /// </summary>
    private static float lastAttackSfxTime;

    private IEnumerator LungeAttackCoroutine()
    {
        isExecutingAttack = true; // 锁定AI

        if (Time.unscaledTime - lastAttackSfxTime > 0.12f)
        {
            lastAttackSfxTime = Time.unscaledTime;
            AudioManager.PlaySfx("monster_attack", Random.Range(0.3f, 0.5f), Random.Range(0.85f, 1.1f));
        }
        
        Vector3 originalPosition = transform.position;
        
        // 再次检查目标，防止在协程开始时目标消失
        if (targetBuilding == null)
        {
            isExecutingAttack = false;
            currentState = State.Seeking;
            yield break;
        }

        // 扑向墙体底部，而不是扑向自己的站位点（那样原地不动）。
        var targetRenderer = targetBuilding.GetComponent<SpriteRenderer>();
        Vector3 wall = targetRenderer != null
            ? new Vector3(targetRenderer.bounds.center.x,
                targetRenderer.bounds.min.y + targetRenderer.bounds.size.x * 0.25f, 0f)
            : targetBuilding.transform.position;
        Vector3 lungeDir = (wall - originalPosition).normalized;
        Vector3 lungePosition = originalPosition + lungeDir * 0.50f;
        float tiltSign = lungeDir.x >= 0f ? -1f : 1f;
        hitTilt = 0f;

        // 先蓄力后仰再扑出，攻击有前摇，密集怪群也能看清节奏
        float timer = 0f;
        const float windup = 0.26f;
        Vector3 windupPos = originalPosition - lungeDir * 0.08f;
        float windupTilt = -tiltSign * 12f;
        while (timer < windup)
        {
            timer += Time.deltaTime;
            float k = Mathf.Clamp01(timer / windup);
            transform.position = Vector3.Lerp(originalPosition, windupPos, k);
            transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(0f, windupTilt, k));
            yield return null;
        }

        // 向前冲
        float lungeDuration = 0.12f;
        timer = 0f;
        while (timer < lungeDuration)
        {
            timer += Time.deltaTime;
            float k = Mathf.Clamp01(timer / lungeDuration);
            transform.position = Vector3.Lerp(windupPos, lungePosition, k);
            transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(windupTilt, tiltSign * 6f, k));
            yield return null;
        }
        transform.position = lungePosition;
        transform.localRotation = Quaternion.Euler(0f, 0f, tiltSign * 6f);

        // 造成伤害；炮塔覆盖范围内的建筑有交叉火力压制，少吃 25% 伤害
        if (targetBuilding != null)
        {
            float damage = FinaleManager.Instance.currentMonsterDamage;
            float taken = 1f;
            if (FinaleManager.Instance.IsCoveredByTower(targetBuilding.transform.position, targetBuilding.transform))
                taken *= 0.75f;
            // 真住宅护盾光环再减伤；总减伤封顶 40%
            taken *= FinaleManager.Instance.DamageTakenMultiplier(targetBuilding.transform.position, targetBuilding.transform);
            damage *= Mathf.Max(taken, 0.6f);
            targetBuilding.TakeDamage(damage);
            if (targetRenderer != null)
            {
                FeedbackFx.Dust(new Vector3(targetRenderer.bounds.center.x,
                    targetRenderer.bounds.min.y + 0.04f, 0f), 0.55f);
            }
            FeedbackFx.Shake(0.025f, 0.06f);
        }

        yield return new WaitForSeconds(0.1f); // 短暂等待，增加打击感

        // 撤回
        float returnDuration = 0.2f;
        timer = 0f;
        while (timer < returnDuration)
        {
            float k = Mathf.Clamp01(timer / returnDuration);
            transform.position = Vector3.Lerp(lungePosition, originalPosition, k);
            transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(tiltSign * 6f, 0f, k));
            timer += Time.deltaTime;
            yield return null;
        }
        transform.position = originalPosition;
        transform.localRotation = Quaternion.identity;
        
        // 重置计时器和状态
        attackTimer = FinaleManager.Instance.monsterAttackSpeed;
        isExecutingAttack = false; // 解锁AI
    }

    /// <summary>
    /// 由FinaleManager在坏结局时调用，命令怪物走向大海
    /// </summary>
    public void GoToSea()
    {
        currentState = State.GoToSea;
    }

    #region 净化逻辑

    /// <summary>
    /// 由PurificationAura调用，对怪物施加净化效果
    /// </summary>
    public void ApplyPurification(float amount)
    {
        if (isPurified) return;

        purificationLevel += amount;
        
        // 视觉效果：怪物颜色逐渐变白
        if (spriteRenderer != null)
        {
            float purityRatio = Mathf.Clamp01(purificationLevel / FinaleManager.Instance.currentMonsterHealth);
            spriteRenderer.color = Color.Lerp(Color.white, new Color(0.8f, 1f, 0.8f, 1f), purityRatio);
        }

        // 当净化值达到其最大生命值时，触发净化
        if (purificationLevel >= FinaleManager.Instance.currentMonsterHealth)
        {
            Purify();
        }
    }

    /// <summary>
    /// 执行净化，将怪物转变为居民
    /// </summary>
    private void Purify()
    {
        isPurified = true;
        Debug.Log("一个怪物被净化了！转变为居民。");

        // 1. 从怪物列表中移除自己
        if (FinaleManager.Instance != null)
        {
            FinaleManager.Instance.OnMonsterDefeated(this);
        }

        // 2. 在当前位置生成一个居民
        if (residentPrefab != null)
        {
            Instantiate(residentPrefab, transform.position, Quaternion.identity);
            AudioManager.PlaySfx("unlock", 0.6f, 1.15f);
            FeedbackFx.Crystal(transform.position + Vector3.up * 0.2f, new Color(0.6f, 1f, 0.75f, 0.95f), 10, 0.8f);
        }
        else
        {
            Debug.LogError("Resident Prefab 未在怪物上指定！无法生成居民。");
        }

        // 3. 销毁自身
        Destroy(gameObject);
    }
    
    #endregion
}
