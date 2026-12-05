// FinaleEnvironment.cs
using UnityEngine;

/// <summary>第十日环境阶跃：岛面/海面从绿松石褪成焦土与铁灰，按波次推进。</summary>
public class FinaleEnvironment : MonoBehaviour
{
    private static readonly Color IslandEmber = new Color(0.58f, 0.46f, 0.32f, 1f);
    private static readonly Color OceanEmber = new Color(0.30f, 0.34f, 0.38f, 1f);
    private static readonly Color SceneryEmber = new Color(0.55f, 0.48f, 0.36f, 1f);

    private SpriteRenderer island;
    private SpriteRenderer ocean;
    private Color islandBase = Color.white;
    private Color oceanBase = Color.white;
    private float scanTimer;
    private float factor;
    private Sprite softDot;
    private readonly System.Collections.Generic.List<SpriteRenderer> edgeFires =
        new System.Collections.Generic.List<SpriteRenderer>();
    private readonly System.Collections.Generic.List<float> edgePhases =
        new System.Collections.Generic.List<float>();
    private readonly System.Collections.Generic.List<float> edgeSizes =
        new System.Collections.Generic.List<float>();
    private readonly System.Collections.Generic.List<SpriteRenderer> farms =
        new System.Collections.Generic.List<SpriteRenderer>();
    private readonly System.Collections.Generic.List<Color> farmBases =
        new System.Collections.Generic.List<Color>();
    private float farmScanTimer;

    private void Update()
    {
        if (island == null || ocean == null)
        {
            scanTimer -= Time.deltaTime;
            if (scanTimer <= 0f)
            {
                scanTimer = 0.6f;
                Scan();
            }
        }

        float target = 0f;
        FinaleManager fm = FinaleManager.Instance;
        if (fm != null)
            target = Mathf.Clamp01((fm.CurrentWave - 1) / 2f);

        factor = Mathf.MoveTowards(factor, target, Time.deltaTime * 0.35f);
        if (island != null) island.color = Color.Lerp(islandBase, IslandEmber, factor);
        if (ocean != null) ocean.color = Color.Lerp(oceanBase, OceanEmber, factor);

        if (farms.Count == 0)
        {
            farmScanTimer -= Time.deltaTime;
            if (farmScanTimer <= 0f)
            {
                farmScanTimer = 0.8f;
                ScanFarms();
            }
        }
        for (int i = 0; i < farms.Count; i++)
        {
            if (farms[i] == null) continue;
            farms[i].color = Color.Lerp(farmBases[i], new Color(0.55f, 0.42f, 0.28f), factor * 0.85f);
        }

        // 岩石/灌木也要跟着焦土化，不能还是鲜绿
        for (int i = IslandScenery.All.Count - 1; i >= 0; i--)
        {
            SpriteRenderer scenery = IslandScenery.All[i];
            if (scenery == null) { IslandScenery.All.RemoveAt(i); continue; }
            scenery.color = Color.Lerp(Color.white, SceneryEmber, factor * 0.75f);
        }

        if (factor > 0.2f && edgeFires.Count == 0) SpawnEdgeFires();
        for (int i = 0; i < edgeFires.Count; i++)
        {
            SpriteRenderer fire = edgeFires[i];
            if (fire == null) continue;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 2.1f + edgePhases[i]);
            Color c = fire.color;
            c.a = (0.22f + 0.2f * pulse) * factor;
            fire.color = c;
            fire.transform.localScale = Vector3.one * edgeSizes[i] * (0.9f + 0.18f * pulse);
        }
    }

    // 岛缘火点：让“第十日”不是一层红色滤镜，而是海岸真的在烧
    private void SpawnEdgeFires()
    {
        if (island == null) return;
        if (softDot == null) softDot = MenuSpriteFactory.CreateSoftDot(64);
        Bounds b = island.bounds;
        Vector2[] spots =
        {
            new Vector2(-0.42f, -0.10f), new Vector2(-0.34f, 0.30f), new Vector2(0.10f, 0.42f),
            new Vector2(0.45f, 0.15f), new Vector2(0.36f, -0.30f), new Vector2(0.02f, -0.42f),
            new Vector2(0.28f, 0.34f), new Vector2(-0.18f, -0.34f),
        };
        for (int i = 0; i < spots.Length; i++)
        {
            var go = new GameObject("EdgeFire" + i);
            go.transform.position = new Vector3(
                b.center.x + spots[i].x * b.size.x * 0.45f,
                b.center.y + spots[i].y * b.size.y * 0.45f, 0f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = softDot;
            sr.color = new Color(1f, i % 2 == 0 ? 0.42f : 0.55f, 0.12f, 0.35f);
            sr.sortingLayerID = island.sortingLayerID;
            sr.sortingOrder = island.sortingOrder + 2;
            float size = Random.Range(1.3f, 2.4f);
            go.transform.localScale = Vector3.one * size;
            edgeFires.Add(sr);
            edgePhases.Add(Random.Range(0f, Mathf.PI * 2f));
            edgeSizes.Add(size);
        }
    }

    // 农田是 Building 层贴图，不会被岛面色调影响；不压暗就会在焦土里留一块鲜绿
    private void ScanFarms()
    {
        foreach (BuildingInstance b in Object.FindObjectsOfType<BuildingInstance>())
        {
            BuildingData data = b.GetBuildingData();
            if (data == null || data.buildingType != BuildingType.Farmland) continue;
            var sr = b.GetComponent<SpriteRenderer>();
            if (sr == null) continue;
            farms.Add(sr);
            farmBases.Add(sr.color);
        }
    }

    private void Scan()
    {
        if (island == null)
        {
            GameObject go = GameObject.Find("island_draw_1");
            if (go != null)
            {
                island = go.GetComponent<SpriteRenderer>();
                if (island != null) islandBase = island.color;
            }
        }
        if (ocean == null)
        {
            GameObject go = GameObject.Find("OceanBackdrop");
            if (go != null)
            {
                ocean = go.GetComponent<SpriteRenderer>();
                if (ocean != null) oceanBase = ocean.color;
            }
        }
    }
}
