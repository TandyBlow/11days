using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using D10 = Day10;

namespace Day10R7
{
    // Quick-start fixtures only: builds the visual town from a snapshot for testing, never used in normal play.
    public static class R7FixtureTown
    {
        public static IEnumerator QuickRoutine(GameManager gm)
        {
            float wait = 0f;
            while ((BuildManager.Instance == null || BuildManager.Instance.GetGrid() == null) && wait < 8f)
            {
                wait += Time.unscaledDeltaTime;
                yield return null;
            }
            string name = R7Day10Mode.FixtureName;
            D10.Snapshot snap = R7TownSnapshotBuilder.LoadFixture(name);
            if (snap == null)
            {
                Debug.LogError("[R7] fixture missing: " + name);
                yield break;
            }
            var stats = new Dictionary<string, object> { ["source"] = "fixture:" + name };
            int spawned = Build(snap, stats);
            gm.day = 10;
            gm.population = snap.populationTotal ?? 0;
            gm.UpdateGameState(GameState.Finale);
            var flowGo = new GameObject("[R7Day10Flow]");
            var flow = flowGo.AddComponent<R7Day10Flow>();
            flow.BeginWithSnapshot(snap, "fixture:" + name, stats, false);
            Debug.Log("[R7] fixture town started: " + name + " spawned=" + spawned + " buildings=" + snap.buildings.Count);
        }

        public static int Build(D10.Snapshot snap, Dictionary<string, object> stats)
        {
            BuildManager bm = BuildManager.Instance;
            GridSystem grid = bm != null ? bm.GetGrid() : null;
            if (bm == null || grid == null || snap == null) return 0;
            BuildingDatabase db = EconomyR3Mode.Database;
            int spawned = 0, missing = 0, road = 0;
            var missingIds = new List<string>();
            BuildingData fountainData = db != null ? FindFountainData(db) : null;
            if (fountainData != null && fountainData.prefab != null)
            {
                Vector3 fpos = grid.GetWorldPosition(snap.fx, snap.fy);
                GameObject fgo = UnityEngine.Object.Instantiate(fountainData.prefab, fpos, Quaternion.identity, bm.buildingParent);
                var finst = fgo.GetComponent<BuildingInstance>();
                if (finst != null)
                {
                    finst.Er3Init(fountainData, 1);
                    finst.Er3SetConstructing(false);
                    finst.Er3SetConnected(true);
                    FountainZone.RegisterOnGrid(grid, fountainData, snap.fx, snap.fy, snap.fw, snap.fh, finst);
                    R55FountainVisual fv = finst.GetComponent<R55FountainVisual>();
                    if (fv == null) fv = finst.gameObject.AddComponent<R55FountainVisual>();
                    fv.Initialize(finst, fountainData);
                    spawned++;
                    stats["fixture_fountain"] = true;
                }
                else UnityEngine.Object.Destroy(fgo);
            }
            foreach (D10.SnapshotBuilding sb in snap.buildings)
            {
                BuildingData data = Resolve(db, sb);
                if (data == null || data.prefab == null)
                {
                    missing++;
                    string id = string.IsNullOrEmpty(sb.defId) ? sb.baseId : sb.defId;
                    if (!missingIds.Contains(id)) missingIds.Add(id);
                    continue;
                }
                int w = sb.w > 0 ? sb.w : data.width, h = sb.h > 0 ? sb.h : data.height;
                Vector3 pos = grid.GetWorldPosition(sb.x, sb.y);
                GameObject go = UnityEngine.Object.Instantiate(data.prefab, pos, Quaternion.identity, bm.buildingParent);
                var inst = go.GetComponent<BuildingInstance>();
                if (inst == null) { UnityEngine.Object.Destroy(go); missing++; continue; }
                inst.Er3Init(data, sb.uid);
                inst.Er3SetConstructing(false);
                inst.Er3SetConnected(true);
                R56Storefront store = inst.GetComponent<R56Storefront>();
                if (store != null && sb.rot != 0) store.SetState(sb.rot);
                else
                {
                    R55Orientable orient = inst.GetComponent<R55Orientable>();
                    if (orient != null && sb.rot != 0) orient.SetState(sb.rot);
                }
                FountainZone.RegisterOnGrid(grid, data, sb.x, sb.y, w, h, inst);
                if (data.buildingType == BuildingType.Road) { inst.RefreshRoadSprite(); road++; }
                if (WatercolorBuildingMap.IsFountain(data.name))
                {
                    R55FountainVisual fv = inst.GetComponent<R55FountainVisual>();
                    if (fv == null) fv = inst.gameObject.AddComponent<R55FountainVisual>();
                    fv.Initialize(inst, data);
                }
                spawned++;
            }
            stats["fixture_spawned"] = spawned;
            stats["fixture_missing"] = missing;
            stats["fixture_missing_ids"] = missingIds;
            stats["fixture_roads"] = road;
            if (missing > 0) Debug.LogWarning("[R7] fixture missing prefabs: " + string.Join(",", missingIds.ToArray()));
            return spawned;
        }

        static BuildingData FindFountainData(BuildingDatabase db)
        {
            if (db == null || db.allBuildings == null) return null;
            foreach (BuildingData b in db.allBuildings)
                if (b != null && b.prefab != null && (b.name == "fountain" || b.name == "fountain_True" || WatercolorBuildingMap.IsFountain(b.name))) return b;
            return null;
        }

        static BuildingData Resolve(BuildingDatabase db, D10.SnapshotBuilding sb)
        {
            if (db == null || db.allBuildings == null) return null;
            string id = !string.IsNullOrEmpty(sb.defId) ? sb.defId : sb.baseId;
            if (sb.kind == D10.BuildingKind.Road) id = "road";
            BuildingData skin = R6SkinCatalog.DataFor(id, sb.isTrue, db);
            if (skin != null) return skin;
            if (id == "r56_bookstore" || id == "r56_fruit_shop")
            {
                // inspection fixture only: these R56 prefabs have no economy base entry
                GameObject p = Resources.Load<GameObject>("R56/Prefabs/" + id);
                BuildingData g = null;
                foreach (BuildingData b in db.allBuildings) if (b != null && b.name == "grocery") { g = b; break; }
                if (p != null && g != null)
                {
                    BuildingData clone = UnityEngine.Object.Instantiate(g);
                    clone.name = id; clone.prefab = p; clone.hideFlags = HideFlags.HideAndDontSave;
                    return clone;
                }
            }
            WatercolorMapEntry wm = WatercolorBuildingMap.EntryFor(id);
            if (wm != null && !string.IsNullOrEmpty(wm.prefab))
            {
                GameObject wp = Resources.Load<GameObject>(wm.prefab);
                BuildingData mapped = null;
                foreach (BuildingData b in db.allBuildings) if (b != null && b.name == id) { mapped = b; break; }
                if (wp != null && mapped != null)
                {
                    BuildingData clone = UnityEngine.Object.Instantiate(mapped);
                    clone.prefab = wp;
                    clone.hideFlags = HideFlags.HideAndDontSave;
                    return clone;
                }
            }
            if (sb.isTrue && !id.EndsWith(UnlockManager.TrueVersionSuffix, StringComparison.Ordinal))
            {
                BuildingData ts = R6SkinCatalog.DataFor(id + UnlockManager.TrueVersionSuffix, true, db);
                if (ts != null) return ts;
            }
            foreach (BuildingData b in db.allBuildings)
            {
                if (b == null) continue;
                if (b.name == id || b.name == sb.baseId) return b;
            }
            if (sb.isTrue)
            {
                string tn = id + UnlockManager.TrueVersionSuffix;
                foreach (BuildingData b in db.allBuildings)
                    if (b != null && b.name == tn) return b;
            }
            return null;
        }
    }
}
