// R123PlacementConfig.cs
// R12.3 放置交互集中配置：两段道路与按钮半径/偏移
public enum R123RoadPhase { Start, End }

public static class R123PlacementConfig
{
    public const bool RoadTwoPhase = true;

    public const float ActionVisualDiameter = 96f;
    public const float ActionHitDiameter = 140f;
    public const float ActionButtonRadius = 70f;
    public const float ActionSpread = 84f;
    public const float ActionAboveGap = 22f;
    public const float RotateButtonRadius = 58f;
    public const float RotateSideGap = 18f;
    public const float SafeClampMargin = 6f;
    public const float LabelBelowGap = 16f;
    public const float BubbleGap = 8f;
    public const float RoadStartHitPad = 28f;

    public const float RoadBarW = 760f;
    public const float RoadBarH = 84f;
    public const float RoadBarPadL = 36f;
    public const float RoadBarPadR = 36f;
    public const float RoadBarBottomMin = 18f;
    public const float RoadBarBottomRatio = 0.022f;
    public const float RoadHintY = 58f;
    public const float RoadSubY = 36f;
    public const float RoadRowY = 74f;
    public const string RoadStartHint = "拖动地图，把起点对准广场旁的空地";
    public const string RoadLockHint = "按住起点，沿直线拖到终点，松手后点 ✓ 铺路";
}
