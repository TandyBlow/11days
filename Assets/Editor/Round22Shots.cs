// Round22Shots.cs (editor-only staging helpers for reproducible evidence)
using System.Collections.Generic;
using UnityEngine;

/// <summary>Round22 截图/录像的固定布景：空岛、初期、成熟、战斗。</summary>
public static class Round22Shots
{
    public static void HideHud()
    {
        var ui = Object.FindObjectOfType<UIManager>();
        if (ui != null) ui.HideInGameUI();
        var dawn = Object.FindObjectOfType<DawnFocusCard>();
        if (dawn != null) dawn.gameObject.SetActive(false);
    }

    public static void HideBubbles()
    {
        foreach (var bi in Object.FindObjectsOfType<BuildingInstance>())
            foreach (var t in bi.GetComponentsInChildren<Transform>(true))
                if (t.name == "InteractionBubble") t.gameObject.SetActive(false);
    }

    public static void Clear()
    {
        var bm = Object.FindObjectOfType<BuildManager>();
        bm.LoadBuildingsFromSave(new List<BuildingSaveData>());
    }

    public static void LoadInitial()
    {
        var bm = Object.FindObjectOfType<BuildManager>();
        var layout = Resources.Load<LayoutData>("InitialLayout");
        bm.LoadLayout(layout);
        bm.CompleteAllConstruction();
        HideBubbles();
    }

    public static void LoadTown(bool curated)
    {
        var bm = Object.FindObjectOfType<BuildManager>();
        var gm = Object.FindObjectOfType<GameManager>();
        var layout = Resources.Load<LayoutData>("InitialLayout");
        var list = layout.GetBuildingSaveData();
        void Add(string name, int x, int y)
        {
            var d = new BuildingSaveData { buildingName = name, gridX = x, gridY = y,
                currentState = BuildingInstance.BuildingState.waiting, cropType = 1 };
            list.Add(d);
        }

        int[] roadX = { 3,5,7,9,11,13,15,17,19,21,23,25,27,29,31,33,35,37,39,41,43,45,47 };
        foreach (int x in roadX) { Add("Road_01", x, 54); Add("Road_01", x, 56); }
        Add("Road_01",45,48); Add("Road_01",45,50); Add("Road_01",45,52);
        Add("Road_01",45,58); Add("Road_01",45,60); Add("Road_01",45,62); Add("Road_01",45,64); Add("Road_01",45,66);
        foreach (int x in new[] { 37, 39, 41, 43 }) { Add("Road_01", x, 58); Add("Road_01", x, 46); }
        if (curated)
        {
            Add("Road_01",45,44); Add("Road_01",45,46); Add("Road_01",47,44); Add("Road_01",49,44);
        }

        string[] shops = { "Commercial_01","Commercial_02","Commercial_03","Commercial_04","Commercial_05","Commercial_06" };
        int[][] shopXY = curated
            ? new[] { new[]{7,62}, new[]{19,62}, new[]{37,62}, new[]{7,46}, new[]{19,46}, new[]{37,46} }
            : new[] { new[]{7,62}, new[]{19,62}, new[]{37,62}, new[]{49,62}, new[]{7,46}, new[]{19,46}, new[]{37,46}, new[]{49,46} };
        for (int i = 0; i < shopXY.Length; i++) Add(shops[i % shops.Length], shopXY[i][0], shopXY[i][1]);

        string[] res = { "Resident_02","Resident_03","Resident_04","Resident_05","Resident_06" };
        int[][] resXY = curated
            ? new[] { new[]{3,40}, new[]{9,40}, new[]{49,66}, new[]{51,40} }
            : new[] { new[]{3,40}, new[]{9,40}, new[]{49,40}, new[]{55,40}, new[]{49,66}, new[]{55,66} };
        for (int i = 0; i < resXY.Length; i++) Add(res[i % res.Length], resXY[i][0], resXY[i][1]);

        int[][] farmXY = { new[]{15,68}, new[]{19,68}, new[]{15,72}, new[]{19,72}, new[]{23,64}, new[]{23,68}, new[]{7,76}, new[]{11,76} };
        foreach (var p in farmXY) Add("FarmLand_01", p[0], p[1]);

        int[][] treeXY = { new[]{9,60}, new[]{21,60}, new[]{35,60}, new[]{41,60}, new[]{41,48}, new[]{47,48} };
        foreach (var p in treeXY) Add("Decoration_01", p[0], p[1]);

        bm.LoadBuildingsFromSave(list);
        bm.CompleteAllConstruction();
        if (gm != null) gm.RecalculatePopulation();
        HideBubbles();
    }

    public static void SetCamera(float x, float y, float size)
    {
        var cam = Camera.main;
        cam.transform.position = new Vector3(x, y, -10f);
        cam.orthographicSize = size;
    }

    public static void Capture(string name)
    {
        ScreenCapture.CaptureScreenshot("_simshots/" + name + ".png");
    }
}
