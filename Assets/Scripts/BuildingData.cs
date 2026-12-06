using UnityEngine;

public enum BuildingType{Residential, Farmland, Commercial, Decoration, Road}

[CreateAssetMenu(fileName = "NewBuildingData", menuName = "Game/Building Data")]
public class BuildingData : ScriptableObject
{
    public string buildingName;
    public GameObject prefab;
    // public Sprite icon;
    public int cost;
    public int width = 2; // 默认值
    public int height = 2; // 默认值
    public BuildingType buildingType;
    public int rewards;
    public float rewardsTime;
    public int population;
    public int goodsNeeded;
    public int unlockDay = 1;
    public bool isTrueVersion = false;
    public bool isSpecialReplacement = false;

    [Tooltip("只在二周目解锁（例如“海洋之心”）。一周目永远不动它")]
    public bool newGamePlusOnly = false;

    [Tooltip("第十日不变成炮塔（例如喷泉这种地标装饰）")]
    public bool doesNotBecomeTower = false;

    [Tooltip("第十日变成炮塔后的角色；普通住宅/商铺不转化，不生效")]
    public TowerRole towerRole = TowerRole.Single;

    [Tooltip("窗光锚点（贴图归一化坐标，x 0=左 1=右，y 0=底 1=顶）；空则用旧的 0.44h 估计")]
    public Vector2[] windowAnchors;

}