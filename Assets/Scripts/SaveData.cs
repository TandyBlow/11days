// SaveData.cs
using System.Collections.Generic;

[System.Serializable]
public class SaveData
{
    // 存档格式版本。以后改动字段语义时用它做迁移判断，现在只是写入。
    // v2：新增建议计数与伪建议原文，用于结局回收。旧存档缺这些字段时读成 0/null，行为不会崩。
    // v3：网格改成 2:1，gridOrigin.y 从 -8 下移到 -12.4；旧坐标上移 22 格，世界位置不变。
    // v4：新增施工阶段与作物类型；旧存档的建筑一律视为已完工。
    // v5：每日结算检查点。
    // v6：R12.4 成长/掉落/装饰状态随 ecosave 存档。
    public const int CurrentVersion = 6;
    public const int V3GridYOffset = 22;

    public int version = CurrentVersion;

    public int day;
    public bool checkpoint;
    public int completedDay;
    public int resumeDay;
    public int money;
    public int goods;
    public int population;
    public List<BuildingSaveData> placedBuildings;
    public List<string> unlockedBuildingNames;

    // 二周目标记必须跟着存档走，否则“继续”会把 NG+ 变成一周目，真建筑与海洋之心全部失效。
    public bool isNewGamePlus;

    // 本周目琪拉给过多少条建议、其中多少条是伪建议，以及伪建议原文（给结局用）
    public int suggestionCount;
    public int misleadingSuggestionCount;
    public List<string> misleadingSuggestionTexts;

    // R3 经营存档（JSON：引擎状态 + 当日剩余时间）；旧存档为空表示旧经营系统
    public string economyR3State;

    // R12.3.4 手动教程中途退出后可续接
    public bool tutorialActive;
    public int tutorialStep;

    public SaveData()
    {
        placedBuildings = new List<BuildingSaveData>();
        misleadingSuggestionTexts = new List<string>();
    }
}

[System.Serializable]
public class BuildingSaveData
{
    public string buildingName; // 用于从BuildingDatabase中找回BuildingData
    public int gridX;
    public int gridY;

    // --- 需要保存的 BuildingInstance 状态 ---
    public BuildingInstance.BuildingState currentState;
    public float timer;
    public int stockCounter;

    // v4：田里种的作物；施工阶段（-1 = 已完工）
    public int cropType = 1;
    public int constructionStage = -1;
    // 朝向 0..3（无多方向素材的建筑始终为 0）
    public int rotation = 0;
}

/// <summary>自由建造布局存档，与正式存档完全分离。</summary>
[System.Serializable]
public class FreeBuildLayout
{
    public const int CurrentVersion = 1;
    public int version = CurrentVersion;
    public List<BuildingSaveData> buildings = new List<BuildingSaveData>();
}
