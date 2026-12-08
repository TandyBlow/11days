# C capture — main project R41 route

1. `touch _simshots/r41_presentation.flag` before entering Play Mode
   (`R41Route.Enabled` is cached at startup).
2. Open `SampleScene`, enter Play Mode, wait for `BuildManager`.
3. Clear the initial layout and place the same four buildings + fountain + roads:

```csharp
var bm = BuildManager.Instance;
bm.LoadBuildingsFromSave(new List<BuildingSaveData>());
Vector3 town = new Vector3(2.92f, 0.69f, 0f);
var items = new[] {
    ("Resident_01",   town + new Vector3(-2.4f,  1.4f, 0f)),
    ("Resident_02",   town + new Vector3( 2.4f,  1.4f, 0f)),
    ("Commercial_04", town + new Vector3(-2.4f, -1.4f, 0f)),
    ("Decoration_04", town + new Vector3( 2.4f, -1.4f, 0f)),
    ("Decoration_02", town),
};
foreach (var it in items) {
    var data = bm.FindBuildingData(it.Item1);
    var go = Object.Instantiate(data.prefab, it.Item2, Quaternion.identity, bm.buildingParent);
    go.GetComponent<BuildingInstance>().Initialize(data);
}
// Road_01 at town + (i*0.4, 0) for i=-5..5 and town + (0, j*0.2) for j=-3..3.
```

4. Hide `UIManager` in-game UI and `KiraController`; disable `CameraController`.
5. Wait ~3 s for `[R41BuildingVisuals]` to attach the four `R41ThreeDVisual`s and for
   `IslandGroundR41` / `[R41ContactRoots]` to build. Confirm `island_draw_1` material is
   `IslandGroundV2 (Runtime)` and `threeD=4`.
6. Set camera `(2.92, 0.69, -10)`, orthographic size 7.5. Do this **after**
   `Day1Composition.Start`/`Day1ArtDirector.Start` have run; they set 3.75 / 4.40.
7. For `t in {0.25, 0.70, 0.95}`: `DayLighting.ProgressOverride = t`, wait 1.2 s,
   `ScreenCapture.CaptureScreenshot("_simshots/p1_c/p1_C_" + t*100 + ".png")`, wait 1 s.
8. Exit Play Mode and delete `_simshots/r41_presentation.flag`.

Editor Play Mode isolates saves automatically (`SaveIsolationBootstrap`); the real save
SHA-256 stayed `c15e99d1…`. The captured state is in `state/C_state.txt`.
