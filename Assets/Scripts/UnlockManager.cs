// UnlockManager.cs
using UnityEngine;
using System.Collections.Generic;
using System.Linq;

public class UnlockManager : MonoBehaviour
{
    // 二周目“真建筑”的克隆名字后缀（与存档中的名字一致，改名会导致老存档读不回真建筑）
    public const string TrueVersionSuffix = "_True";

    // public static UnlockManager Instance { get; private set; }
    private static UnlockManager _instance;
    public static UnlockManager Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = FindObjectOfType<UnlockManager>();
            }
            return _instance;
        }
    }
    [SerializeField] private BuildingDatabase buildingDatabase;
    private HashSet<string> unlockedBuildings = new HashSet<string>();
    private List<BuildingData> runtimeTrueBuildings = new List<BuildingData>();

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;

        // R3 模式固定使用 R3 建筑表；旧流程仍在场景未指定时兜底
        if (EconomyR3Mode.Enabled) buildingDatabase = EconomyR3Mode.Database;
        else if (buildingDatabase == null) buildingDatabase = EconomyR3Mode.LoadDatabaseOrDefault();
    }

    private void OnEnable()
    {
        GameManager.OnDayStart += CheckForUnlocks;
    }

    private void OnDisable()
    {
        GameManager.OnDayStart -= CheckForUnlocks;
    }

    // 每天开始时调用，检查是否有新的建筑需要解锁
    public void CheckForUnlocks(int currentDay)
    {
        if (FreeBuildMode.Active) return;
        if (buildingDatabase == null) return;
        if (EconomyR3Mode.Enabled && EconomyR3.EconomyR3Runtime.Active)
        {
            SyncR3Unlocks();
            return;
        }
        bool anyNewUnlock = false;
        List<string> unlockedNames = new List<string>();
        foreach (var building in buildingDatabase.allBuildings)
        {
            if (building == null) continue;

            // “海洋之心”是二周目的奖励，一周目不应出现在建造列表里
            if (building.newGamePlusOnly && !GameManager.Instance.isNewGamePlus) continue;

            if (currentDay >= building.unlockDay && !IsUnlocked(building.name))
            {
                UnlockBuilding(building.name);
                anyNewUnlock = true;
                if (!R6SkinCatalog.IsSkin(building.name)) unlockedNames.Add(building.buildingName);

                // 【修改】 增加建筑类型判断：只为住宅和商业建筑生成真建筑
                if (GameManager.Instance.isNewGamePlus && !building.isTrueVersion && !building.isSpecialReplacement)
                {
                    if (building.buildingType == BuildingType.Residential || building.buildingType == BuildingType.Commercial)
                    {
                        GenerateAndUnlockTrueVersion(building);
                    }
                }
            }
        }

        if (anyNewUnlock && currentDay > 1)
        {
            AudioManager.PlaySfx("unlock", 0.7f);
            if (unlockedNames.Count > 0)
            {
                HudDirector.Toast("新建筑：" + string.Join("、", unlockedNames));
            }
        }
    }

    // R12.4: R3 目录解锁以引擎等级+任务为准，不再读 unlockDay
    private void SyncR3Unlocks()
    {
        EconomyR3.EconomyR3Runtime rt = EconomyR3.EconomyR3Runtime.Instance;
        EconomyR3.ER3Engine e = rt != null ? rt.engine : null;
        if (e == null) return;
        unlockedBuildings.Clear();
        bool ng = GameManager.Instance != null && GameManager.Instance.isNewGamePlus;
        foreach (var building in buildingDatabase.allBuildings)
        {
            if (building == null) continue;
            if (building.isTrueVersion) continue;
            if (building.newGamePlusOnly && !ng) continue;
            string baseId = rt.BaseId(building);
            if (!e.Unlocked(baseId)) continue;
            unlockedBuildings.Add(building.name);
            if (ng && (building.buildingType == BuildingType.Residential || building.buildingType == BuildingType.Commercial))
                CreateTrueVersion(building);
        }
    }

    private void GenerateAndUnlockTrueVersion(BuildingData original)
    {
        if (original == null) return;

        CreateTrueVersion(original);
        Debug.Log($"<color=magenta>为 {original.buildingType} 类建筑 '{original.name}' 生成并解锁了真建筑版本。</color>");
    }

    // 生成（或复用）某个建筑的“真建筑”克隆。幂等，可以在读档重建时反复调用。
    private BuildingData CreateTrueVersion(BuildingData original)
    {
        string trueName = original.name + TrueVersionSuffix;

        BuildingData existing = runtimeTrueBuildings.FirstOrDefault(b => b != null && b.name == trueName);
        if (existing != null) return existing;

        BuildingData trueVersion = Instantiate(original);
        trueVersion.name = trueName;
        trueVersion.isTrueVersion = true;
        // 防御溢价：真建筑第十日会变成炮塔，造价提高 25%，不是免费的纯升级
        trueVersion.cost = Mathf.RoundToInt(original.cost * 1.25f);
        // R3：二周目真建筑造价按 r2_rec 规则（×1.15）
        if (EconomyR3Mode.Enabled && EconomyR3Mode.Config.byId.ContainsKey(original.name))
            trueVersion.cost = (int)System.Math.Floor(EconomyR3Mode.Config.byId[original.name].cost * EconomyR3Mode.Config.rules.ng_mult + 0.5);
        // 真住宅护住周围建筑，真商铺强化周围火力；普通建筑不转化
        trueVersion.towerRole = original.buildingType == BuildingType.Residential
            ? TowerRole.Protect
            : TowerRole.Support;
        runtimeTrueBuildings.Add(trueVersion);
        UnlockBuilding(trueVersion.name);
        return trueVersion;
    }

    /// <summary>
    /// 按存档里的名字取真建筑。读档后 runtimeTrueBuildings 是空的（克隆不是资产，不会被序列化），
    /// 这里按需重建，保证上次解锁过的真建筑在“继续游戏”后依然能加载出来。
    /// </summary>
    public BuildingData GetTrueVersionByName(string buildingName)
    {
        if (string.IsNullOrEmpty(buildingName)) return null;

        BuildingData existing = runtimeTrueBuildings.FirstOrDefault(b => b != null && b.name == buildingName);
        if (existing != null) return existing;

        if (!buildingName.EndsWith(TrueVersionSuffix) || buildingDatabase == null) return null;

        string baseName = buildingName.Substring(0, buildingName.Length - TrueVersionSuffix.Length);
        BuildingData original = buildingDatabase.allBuildings.FirstOrDefault(b => b != null && b.name == baseName);
        if (original == null) return null;

        Debug.Log($"<color=magenta>读档时重建真建筑 '{buildingName}'。</color>");
        return CreateTrueVersion(original);
    }

    // 读档后重建运行时真建筑列表：解锁集合里存在 "<原名>_True" 的，就把对应克隆补回来
    private void RebuildRuntimeTrueVersions()
    {
        runtimeTrueBuildings.Clear();
        if (buildingDatabase == null) return;

        foreach (var building in buildingDatabase.allBuildings)
        {
            if (building == null || building.isTrueVersion || building.isSpecialReplacement) continue;
            if (building.buildingType != BuildingType.Residential && building.buildingType != BuildingType.Commercial) continue;

            if (unlockedBuildings.Contains(building.name + TrueVersionSuffix))
            {
                CreateTrueVersion(building);
            }
        }
    }
    
    // --- NEW: Public method for the UI to get the generated true buildings ---
    public List<BuildingData> GetUnlockedTrueBuildingsForCategory(BuildingType category)
    {
        return runtimeTrueBuildings
            .Where(b => b.buildingType == category && IsUnlocked(b.name))
            .ToList();
    }


    // 供UI查询某个建筑是否已解锁
    public bool IsUnlocked(string buildingName)
    {
        return unlockedBuildings.Contains(buildingName);
    }
    
    // 解锁一个建筑
    private void UnlockBuilding(string buildingName)
    {
        if (unlockedBuildings.Add(buildingName))
        {
            Debug.Log($"<color=cyan>建筑已解锁: {buildingName}</color>");
            // 你可以在这里触发一个事件，让UI显示解锁动画等
        }
    }

    // 自由建造：解锁全部常规建筑（含二周目的海洋之心），不生成真建筑
    public void UnlockAllForFreeBuild()
    {
        unlockedBuildings.Clear();
        runtimeTrueBuildings.Clear();
        if (buildingDatabase == null) return;
        foreach (var building in buildingDatabase.allBuildings)
        {
            if (building == null || building.isTrueVersion) continue;
            unlockedBuildings.Add(building.name);
        }
        Debug.Log($"[FreeBuild] 已解锁全部建筑：{unlockedBuildings.Count}");
    }

    // 清空所有解锁状态（用于开始新游戏）
    public void ResetUnlocks()
    {
        unlockedBuildings.Clear();
        runtimeTrueBuildings.Clear();
        Debug.Log("所有建筑解锁状态已重置。");
    }

    // 从存档数据加载解锁状态
    public void LoadFromSave(List<string> unlockedNames)
    {
        unlockedBuildings = unlockedNames != null ? new HashSet<string>(unlockedNames) : new HashSet<string>();
        // 读档后运行时克隆列表是空的，必须按已解锁的名字重建
        RebuildRuntimeTrueVersions();
        Debug.Log($"已从存档加载 {unlockedBuildings.Count} 个已解锁建筑，重建 {runtimeTrueBuildings.Count} 个真建筑。");
    }

    // 获取要保存的解锁状态
    public List<string> GetSaveData()
    {
        return unlockedBuildings.ToList();
    }
}
