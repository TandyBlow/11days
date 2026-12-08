using System;

[Serializable]
public class P2Point
{
    public string name;
    public float x;
    public float y;
}

[Serializable]
public class P2Item
{
    public string name;
    public float[] pivot;
    public P2Point[] window_anchors;
    public P2Point[] data_window_anchors_px;
    public P2Point[] animation_anchors;
}

[Serializable]
public class P2List
{
    public P2Item[] items;
}
