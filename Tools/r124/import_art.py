"""R12.4 drop sprite intake: verify SHA256, copy into Resources with sprite .meta, render previews."""
import hashlib
import json
import os
import shutil
import sys

from PIL import Image, ImageDraw

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SRC_DIR = r"G:\我的云端硬盘\11days-review\03_美术原画\R12.4_Drop_Icons"
DST_DIR = os.path.join(ROOT, "Assets", "Resources", "R124", "Drops")
EVID_DIR = os.path.join(ROOT, "docs", "r124", "art")
PINNED = {
    "drop_coin.png": "fe82be7b2b3eab790bdaecc70b0bd44dee85097dbedb7c213c8c24bd00797117",
    "drop_goods.png": "dc703818fb88987ad6be665f1005d49a74d7ececfdbd2995edd2d4dfda6b67d5",
    "drop_xp.png": "02073b90357cd6606f7413bff408303350845a10b9a3378a81c32cd84c1a3d18",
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
  spriteBorder: {{x: 0, y: 0, z: 0, w: 0}}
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
    return hashlib.md5(("r124_drop_" + name).encode("utf-8")).hexdigest()


def main():
    os.makedirs(DST_DIR, exist_ok=True)
    os.makedirs(EVID_DIR, exist_ok=True)
    audit = {"source_dir": SRC_DIR, "destination": "Assets/Resources/R124/Drops", "files": []}
    ok = True
    for name, pinned in PINNED.items():
        src = os.path.join(SRC_DIR, name)
        if not os.path.isfile(src):
            print("MISSING", src)
            ok = False
            continue
        digest = sha256(src)
        match = digest == pinned
        if not match:
            print("SHA MISMATCH", name, digest)
            ok = False
            continue
        dst = os.path.join(DST_DIR, name)
        shutil.copyfile(src, dst)
        guid = guid_for(name)
        meta_path = dst + ".meta"
        sprite_id = hashlib.md5(("r124_sprite_" + name).encode("utf-8")).hexdigest()[:16] + "0800000000000000"
        with open(meta_path, "w", encoding="utf-8", newline="\n") as f:
            f.write(META_TEMPLATE.format(guid=guid, spriteid=sprite_id))
        im = Image.open(dst)
        alpha = im.getchannel("A")
        bbox = alpha.getbbox()
        audit["files"].append({
            "name": name, "sha256": digest, "sha256_match": True,
            "source": src, "unity_path": "Assets/Resources/R124/Drops/" + name,
            "guid": guid, "size": list(im.size), "mode": im.mode,
            "alpha_bbox": list(bbox) if bbox else None,
            "opaque_ratio": round(sum(1 for a in alpha.getdata() if a > 0) / float(im.size[0] * im.size[1]), 4),
        })
        print(name, im.size, im.mode, "bbox", bbox, "guid", guid)
    if not ok:
        sys.exit(2)

    # 32/48/64 px preview on roof / grass / sand backgrounds + full 256
    bgs = {
        "roof": (168, 108, 84),
        "grass": (132, 168, 104),
        "sand": (222, 205, 170),
    }
    sizes = [32, 48, 64]
    pad = 16
    cell_w = 64
    sheet_w = max(len(sizes) * (cell_w * 3 + pad) + pad, len(PINNED) * (256 + pad) + pad)
    sheet = Image.new("RGBA", (sheet_w, 3 * (64 + 34) + pad + 280), (246, 240, 228, 255))
    draw = ImageDraw.Draw(sheet)
    y = pad
    for name in PINNED:
        im = Image.open(os.path.join(DST_DIR, name)).convert("RGBA")
        x = pad
        for s in sizes:
            small = im.resize((s, s), Image.LANCZOS)
            for key, (r, g, b) in bgs.items():
                cell = Image.new("RGBA", (cell_w, 64), (r, g, b, 255))
                cell.alpha_composite(small, ((cell_w - s) // 2, (64 - s) // 2))
                sheet.paste(cell, (x, y))
                x += cell_w + pad
        y += 64 + 34
    # full-size row (3 sprites at 256)
    x = pad
    y += 10
    for name in PINNED:
        im = Image.open(os.path.join(DST_DIR, name)).convert("RGBA").resize((256, 256), Image.LANCZOS)
        sheet.paste(im, (x, y), im)
        x += 256 + pad
    preview = os.path.join(EVID_DIR, "drop_preview_32_48_64_256.png")
    sheet.save(preview)
    audit["preview"] = "docs/r124/art/drop_preview_32_48_64_256.png"

    # existing related assets for the audit table
    related = [
        "Assets/Resources/MobileUIR5/Sprites/coins.png",
        "Assets/Resources/MobileUIR5/Sprites/goods.png",
        "Assets/Resources/MobileUIR5/Sprites/people.png",
        "Assets/Resources/R1213/Status/work.png",
        "Assets/Resources/R1213/Status/road_off.png",
        "Assets/Resources/R1213/Status/stock_empty.png",
        "Assets/Resources/R1213/Status/revenue_up.png",
        "Assets/Resources/R123/Status/sow.png",
        "Assets/Resources/R123/Status/harvest.png",
    ]
    existing = []
    for rel in related:
        p = os.path.join(ROOT, rel)
        if not os.path.isfile(p):
            existing.append({"path": rel, "exists": False})
            continue
        meta = p + ".meta"
        guid = ""
        if os.path.isfile(meta):
            for line in open(meta, encoding="utf-8"):
                if line.startswith("guid:"):
                    guid = line.split(":", 1)[1].strip()
                    break
        im = Image.open(p)
        existing.append({"path": rel, "exists": True, "guid": guid, "size": list(im.size), "mode": im.mode})
    audit["existing"] = existing
    with open(os.path.join(EVID_DIR, "asset_audit.json"), "w", encoding="utf-8") as f:
        json.dump(audit, f, ensure_ascii=False, indent=2)
    print("OK preview:", preview)


if __name__ == "__main__":
    main()
