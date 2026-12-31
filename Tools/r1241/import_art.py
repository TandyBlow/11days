"""R12.4.1 settings/demolish/dust art intake: verify SHA256, copy to Resources with sprite .meta, audit."""
import hashlib
import json
import os
import shutil
import sys

from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SRC_DIR = r"D:\others\TapTapGameJam\_r1241_pkg\R1241\art"
DST_DIR = os.path.join(ROOT, "Assets", "Resources", "R1241", "UI")
EVID_DIR = os.path.join(ROOT, "docs", "r1241", "art")
# name: (sha256, border left,bottom,right,top, usage)
PINNED = {
    "settings_panel.png": ("3d8a95de06339d9ff69d2679e561b1b5d541c06017c156125aa8decef510fc88", (140, 130, 140, 80), "设置面板底图 9-slice"),
    "settings_track.png": ("4005371f1b828d04aa21c2e5f2a4427a8b13f4d3351d6396e1919821e874029a", (52, 0, 52, 0), "音量水槽空槽 9-slice"),
    "settings_knob.png": ("23d18b15c1bcbdc60f504542f0bf011002c68ad62a3c2c3b185c5fac734d4d2a", (0, 0, 0, 0), "贝壳玻璃珠滑块"),
    "settings_primary.png": ("c36d55ee88bd22553a6896e33b49313b716ee1f2a74bd52f2debd4060d5502c8", (99, 0, 99, 0), "主按钮 继续 9-slice"),
    "settings_secondary.png": ("28751e14dc60a2b30798d92382d98e6eeca5f2c6a800bea739eee222d3fd0b97", (101, 0, 101, 0), "次按钮 回主菜单 9-slice"),
    "ui_demolish.png": ("58f420c03b28456a748b8352981f92b7dbceb884a407641635217c7b44e158b4", (0, 0, 0, 0), "拆除锤图标"),
    "dust_cover.png": ("6d4b3791cce004f3dd89230fe59107f52240ba102b11f824612f39b54da48ce2", (0, 0, 0, 0), "施工烟尘遮挡主层"),
    "dust_base.png": ("d244b8a2b5ab7a8ee031c6e6478bc5487325c4d3c546c4546828a4faba032a54", (0, 0, 0, 0), "施工烟尘贴底层"),
}

META_TEMPLATE = """fileFormatVersion: 2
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
  isReadable: 0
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
  spriteMode: 1
  spriteExtrude: 1
  spriteMeshType: 0
  alignment: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: 100
  spriteBorder: {{x: {bl}, y: {bb}, z: {br}, w: {bt}}}
  spriteGenerateFallbackPhysicsShape: 0
  alphaUsage: 1
  alphaIsTransparency: 1
  spriteTessellationDetail: -1
  textureType: 8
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
    spriteID: {spriteid}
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


def sha256(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 16), b""):
            h.update(chunk)
    return h.hexdigest()


def guid_for(name):
    return hashlib.md5(("r1241_ui_" + name).encode("utf-8")).hexdigest()


def main():
    os.makedirs(DST_DIR, exist_ok=True)
    os.makedirs(EVID_DIR, exist_ok=True)
    audit = {"source_dir": SRC_DIR, "destination": "Assets/Resources/R1241/UI", "files": []}
    ok = True
    for name, (pinned, (bl, bb, br, bt), usage) in PINNED.items():
        src = os.path.join(SRC_DIR, name)
        if not os.path.isfile(src):
            print("MISSING", src)
            ok = False
            continue
        digest = sha256(src)
        if digest != pinned:
            print("SHA MISMATCH", name, digest)
            ok = False
            continue
        dst = os.path.join(DST_DIR, name)
        shutil.copyfile(src, dst)
        guid = guid_for(name)
        sprite_id = hashlib.md5(("r1241_sprite_" + name).encode("utf-8")).hexdigest()[:16] + "0800000000000000"
        with open(dst + ".meta", "w", encoding="utf-8", newline="\n") as f:
            f.write(META_TEMPLATE.format(guid=guid, spriteid=sprite_id, bl=bl, bb=bb, br=br, bt=bt))
        im = Image.open(dst)
        alpha = im.getchannel("A")
        bbox = alpha.getbbox()
        audit["files"].append({
            "name": name, "sha256": digest, "sha256_match": True,
            "source": os.path.join(SRC_DIR, name),
            "unity_path": "Assets/Resources/R1241/UI/" + name,
            "guid": guid, "border_lbrt": [bl, bb, br, bt],
            "size": list(im.size), "mode": im.mode,
            "alpha_bbox": list(bbox) if bbox else None,
            "opaque_ratio": round(sum(1 for a in alpha.getdata() if a > 0) / float(im.size[0] * im.size[1]), 4),
            "usage": usage, "status": "adopted",
        })
        print(name, im.size, im.mode, "border", (bl, bb, br, bt), "guid", guid)
    if not ok:
        sys.exit(2)
    with open(os.path.join(EVID_DIR, "asset_audit.json"), "w", encoding="utf-8") as f:
        json.dump(audit, f, ensure_ascii=False, indent=2)
    print("OK", len(audit["files"]), "files ->", DST_DIR)


if __name__ == "__main__":
    main()
