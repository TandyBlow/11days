"""Collect every Kira text from the Unity sources into lines.json.

Sources: KiraLineBank, MorningLines, reversal lines, BuildManager comments,
FinalePresentation subtitles, SuggestionData assets.
Output: Tools/voice/lines.json  [{id, text, emotion, source}]
"""
import json
import pathlib
import re

ROOT = pathlib.Path(__file__).resolve().parents[2]
OUT = pathlib.Path(__file__).resolve().parent / "lines.json"

seen = {}
items = []


def add(text, emotion, source):
    text = text.strip()
    if not text or text in seen:
        return
    seen[text] = True
    items.append({"id": "line_%03d" % (len(items) + 1), "text": text,
                  "emotion": emotion, "source": source})


def read(rel):
    return (ROOT / rel).read_text(encoding="utf-8")


# 1. KiraLineBank: expression state per line
bank = read("Assets/Scripts/KiraLineBank.cs")
state_map = {"Warm": "warm", "Worried": "worried", "Grieving": "grieving",
             "Cold": "cold", "Hollow": "hollow", "TurnedAway": "cold",
             "Tearful": "tearful", "Soft": "soft"}
for m in re.finditer(r'KiraExpression\.State\.(\w+),\s*"([^"]+)"', bank):
    add(m.group(2), state_map.get(m.group(1), "soft"), "KiraLineBank")

# 2. MorningLines by day index
ctrl = read("Assets/Scripts/KiraController.cs")
morning = re.search(r"MorningLines\s*=\s*\{(.*?)\};", ctrl, re.S).group(1)
lines = re.findall(r'"([^"]*)"', morning)
morning_mood = {5: "worried", 6: "worried", 7: "cold", 9: "concealing"}
for day, text in enumerate(lines):
    if text:
        add(text, morning_mood.get(day, "soft"), "MorningLines day %d" % day)
for m in re.finditer(r'line = "([^"]+)"', ctrl):
    add(m.group(1), "soft", "NG+ morning")

# 3. ReversalText literals
for text, emo in (("你防着我……", "cold"), ("你听了我这么多话……", "cold")):
    add(text, emo, "ReversalText")

# 4. BuildManager comments
bm = read("Assets/Scripts/BuildManager.cs")
for m in re.finditer(r'ShowComment\("([^"]+)"', bm):
    add(m.group(1), "warm" if "第一栋" in m.group(1) else "soft", "BuildManager")
for m in re.finditer(r'return\s+(?:day >= \d+ \? )?"([^"]+)"(?:\s*:\s*"([^"]+)")?', bm):
    for text in m.groups():
        if text:
            add(text, "soft", "PlacementComment")

# 5. FinalePresentation hardcoded subtitle lines
fin = read("Assets/Scripts/FinalePresentation.cs")
for m in re.finditer(r'ShowSubtitle\("琪拉：([^"]+)"', fin):
    text = m.group(1)
    add(text, "concealing" if "什么都不会发生" in text else "warm", "Finale")

# 5b. FinaleManager reversal line
fm = read("Assets/Scripts/FinaleManager.cs")
for m in re.finditer(r'ShowSubtitle\("琪拉：([^"]+)"', fm):
    add(m.group(1), "hollow", "FinaleManager")

# 6. SuggestionData assets
for asset in sorted((ROOT / "Assets/Data").glob("Suggestion_*.asset")):
    m = re.search(r'suggestionText:\s*("(?:[^"\\]|\\.)*")', asset.read_text(encoding="utf-8"))
    if not m:
        continue
    text = json.loads(m.group(1))
    name = asset.name
    if "Misleading" in name:
        emo = "concealing"
    elif "Doubt" in name:
        emo = "worried"
    else:
        emo = "soft"
    add(text, emo, name)

OUT.write_text(json.dumps(items, ensure_ascii=False, indent=2), encoding="utf-8")
print("wrote", OUT, len(items), "lines")
from collections import Counter
print(Counter(i["emotion"] for i in items))
