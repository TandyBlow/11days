# -*- coding: utf-8 -*-
import sys, xml.etree.ElementTree as ET

HIST = {
    "FinaleTests.Ending_BackdropIsIslandCapture_WithKiraBesideBody",
    "FinaleTests.Ending_FallsBackToSolidColor_WhenCameraUnavailable",
    "FinaleTests.Ending_ShowsDayOneMemoryBehindCurrentIsland",
    "GameplayTests.HighPopulation_UnpreparedTown_ReachesBadEnding",
    "GameplayTests.NewGamePlus_HeartPath_ReachesTrueEnding",
    "GroundLayerTests.DoorstepPath_ConnectsConnectedHouseToRoad",
    "GroundLayerTests.GroundLayers_ApronFollowsDemolishAndBuild",
    "GroundLayerTests.GroundLayers_ResidenceHasEntranceApron",
    "LightingTests.StreetLanterns_PlacedAlongRoads",
    "Zenject.Tests.TestSceneContextEvents.TestScene",
}


def main():
    p = sys.argv[1]
    r = ET.parse(p).getroot()
    cs = r.findall(".//test-case")
    failed = [c.attrib.get("fullname") for c in cs if c.attrib.get("result") == "Failed"]
    skipped = [c.attrib.get("fullname") for c in cs if c.attrib.get("result") == "Skipped"]
    new = [f for f in failed if f not in HIST]
    missing = [h for h in HIST if h not in failed]
    print(r.attrib)
    print("failed", len(failed), "skipped", len(skipped), "new", new, "historical_missing", missing)
    for c in cs:
        if c.attrib.get("result") == "Failed":
            print(" -", c.attrib.get("fullname"), "|", (c.findtext(".//message") or "").strip().replace("\n", " ")[:160])


if __name__ == "__main__":
    main()
