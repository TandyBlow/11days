// CropTable.cs
using UnityEngine;

/// <summary>快作物货/分最高，慢作物货/次点击最高。</summary>
public static class CropTable
{
    public struct Crop
    {
        public string Name;
        public float Seconds;
        public int Goods;
        public string Icon;
        public Color Tint;
    }

    public static readonly Crop[] All =
    {
        new Crop { Name = "萝卜", Seconds = 15f, Goods = 6, Icon = "UI/crop_radish", Tint = new Color(0.94f, 1f, 0.92f, 1f) },
        new Crop { Name = "小麦", Seconds = 45f, Goods = 15, Icon = "UI/crop_wheat", Tint = new Color(1f, 0.97f, 0.86f, 1f) },
        new Crop { Name = "南瓜", Seconds = 120f, Goods = 36, Icon = "UI/crop_pumpkin", Tint = new Color(1f, 0.88f, 0.74f, 1f) },
    };

    public static Crop Get(int index)
    {
        if (index < 0 || index >= All.Length) return All[1];
        return All[index];
    }
}
