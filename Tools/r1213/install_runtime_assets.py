# -*- coding: utf-8 -*-
"""Copy selected R12.1.3 runtime art (single resolution) into Resources with readable metas."""
import hashlib, json, os, shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
UNP = ROOT / "_r1213/unpacked"
DST = ROOT / "Assets/Resources/R1213"
COMBO = sorted(p.stem for p in (UNP / "combo/256").glob("*.png"))
ICONS = ["road_off", "stock_empty", "stock_full", "low_visits", "revenue_up", "revenue_down", "ready", "combo", "work"]
POSES = ["Joy", "Think", "Map", "Sleepy"]

META = """fileFormatVersion: 2
guid: {guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 0
    sRGBTexture: 1
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
    alphaTestReferenceValue: 0.5
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
  bumpmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightScale: 0.25
    normalMapFilter: 0
    flipGreenChannel: 0
  isReadable: 1
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  ignoreMipmapLimit: 0
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: 2048
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    aniso: 1
    mipBias: 0
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 0
  lightmap: 0
  compressionQuality: 50
  spriteMode: 0
  spriteExtrude: 1
  spriteMeshType: 0
  alignment: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: 100
  spriteBorder: {{x: 0, y: 0, z: 0, w: 0}}
  spriteGenerateFallbackPhysicsShape: 0
  alphaUsage: 1
  alphaIsTransparency: 1
  spriteTessellationDetail: -1
  textureType: 0
  textureShape: 1
  singleChannelComponent: 0
  flipbookRows: 1
  flipbookColumns: 1
  maxTextureSizeSet: 0
  compressionQualitySet: 0
  textureFormatSet: 0
  ignorePngGamma: 0
  applyGammaDecoding: 0
  swizzle: 50462976
  cookieLightType: 0
  platformSettings:
  - serializedVersion: 3
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 2048
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 0
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
    physicsShape: []
    bones: []
    spriteID: 5e97eb03825dee720800000000000000
    internalID: 0
    vertices: []
    indices:
    edges: []
    weights: []
    secondaryTextures: []
    nameFileIdTable: {{}}
  mipmapLimitGroupName:
  pSDRemoveMatte: 0
  userData:
  assetBundleName:
  assetBundleVariant:
"""

def guid_for(rel):
    return hashlib.md5(("r1213:" + rel).encode("utf-8")).hexdigest()

def install(src, rel):
    dst = DST / rel
    dst.parent.mkdir(parents=True, exist_ok=True)
    shutil.copy2(src, dst)
    (dst.parent / (dst.name + ".meta")).write_text(META.format(guid=guid_for(rel)), encoding="utf-8", newline="\n")

def main():
    if DST.exists():
        shutil.rmtree(DST)
    for cid in COMBO:
        install(UNP / "combo/256" / (cid + ".png"), "Combo/" + cid + ".png")
    for ico in ICONS:
        install(UNP / "kira_town/128" / (ico + ".png"), "Status/" + ico + ".png")
    for pose in POSES:
        install(UNP / "kira_eyes/Base" / (pose + ".png"), "Kira/Base/" + pose + ".png")
    for p in sorted((UNP / "kira_eyes/Patch").glob("*.png")):
        install(p, "Kira/Patch/" + p.name)
    man_src = UNP / "kira_eyes/manifest.json"
    man = json.load(open(man_src, encoding="utf-8"))
    (DST / "Kira/kira_eyes.json").write_text(json.dumps({
        "left": man["left"], "top": man["top"], "width": man["width"], "height": man["height"],
        "frames": [{"pose": f["pose"], "day": f["day"], "part": f["part"]} for f in man["frames"]],
    }, ensure_ascii=False, indent=1), encoding="utf-8")
    # TextAsset meta for manifest
    (DST / "Kira/kira_eyes.json.meta").write_text(
        "fileFormatVersion: 2\nguid: %s\nTextScriptImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n" % hashlib.md5(b"r1213:kira_eyes.json").hexdigest(),
        encoding="utf-8", newline="\n")
    # ensure directory metas exist minimally
    print(json.dumps({"combos": len(COMBO), "icons": len(ICONS), "bases": len(POSES),
                      "patches": len(list((UNP / 'kira_eyes/Patch').glob('*.png'))),
                      "res": [128, 256], "dst": str(DST)}, ensure_ascii=False))

if __name__ == "__main__":
    main()
