// PrologueData.cs
using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class ProloguePoint { public float x; public float y; }

[Serializable]
public class PrologueLine
{
    public string id;
    public int cg;
    public string text;
    public string plus;
    public string a;
    public string b;
}

[Serializable]
public class PrologueJson
{
    public int width;
    public int height;
    public ProloguePoint[] handPolygonTopLeft;
    public PrologueLine[] lines;
}

public struct PatchBox
{
    public float left, top, width, height;
    public PatchBox(float l, float t, float w, float h) { left = l; top = t; width = w; height = h; }
}

public static class PrologueData
{
    public const int Width = 1672;
    public const int Height = 941;
    public const float StageHeight = 1080f;
    public const float StageScale = StageHeight / Height;

    public static PrologueJson Load()
    {
        TextAsset ta = Resources.Load<TextAsset>("Prologue/Prologue");
        if (ta == null) { Debug.LogError("[Prologue] missing Prologue.json"); return null; }
        return JsonUtility.FromJson<PrologueJson>(ta.text);
    }

    public static PrologueLine Find(PrologueJson json, string id)
    {
        if (json == null || json.lines == null) return null;
        for (int i = 0; i < json.lines.Length; i++)
            if (json.lines[i].id == id) return json.lines[i];
        return null;
    }

    public static string TextFor(PrologueLine line, bool plus)
    {
        if (line == null) return "";
        if (plus && !string.IsNullOrEmpty(line.plus)) return line.plus;
        return line.text ?? "";
    }

    // 原画左上像素 → 画布中心逻辑坐标
    public static Vector2 OrigToCanvas(float x, float y)
    {
        return new Vector2((x - Width * 0.5f) * StageScale, (Height * 0.5f - y) * StageScale);
    }

    public static PatchBox EyeBox(int cg)
    {
        if (cg == 1) return new PatchBox(890, 214, 190, 242);
        if (cg == 2) return new PatchBox(920, 176, 230, 184);
        return new PatchBox(1144, 193, 130, 80);
    }

    public static PatchBox MouthBox(int cg)
    {
        if (cg == 1) return new PatchBox(1042, 355, 80, 80);
        if (cg == 2) return new PatchBox(1060, 312, 88, 80);
        return new PatchBox(1198, 261, 44, 40);
    }

    // 对话框安全区（原画像素）：避开脸与手，CG02 在左侧天空
    public static Rect DialogueRect(int cg)
    {
        if (cg == 1) return Rect.MinMaxRect(56, 690, 872, 896);
        if (cg == 2) return Rect.MinMaxRect(24, 717, 495, 900);
        return Rect.MinMaxRect(40, 690, 640, 900);
    }

    public static Vector2 FaceCenterOrig(int cg)
    {
        if (cg == 1) return new Vector2(1006, 330);
        if (cg == 2) return new Vector2(1035, 290);
        return new Vector2(1209, 247);
    }

    public static float FaceCloseupOrtho(int cg)
    {
        if (cg == 1) return 2.05f;
        if (cg == 2) return 2.05f;
        return 1.35f;
    }

    public static string CgKey(int cg) => cg == 1 ? "cg01" : cg == 2 ? "cg02" : "cg03";

    private static readonly string[] MoonChars = { "啊", "呀", "吧", "啦", "吗", "哪", "大", "那", "哈", "来", "开", "家", "帮", "忙" };
    private static readonly string[] RoundChars = { "哦", "我", "你", "后", "手", "走", "头", "口", "桌", "空", "都", "有", "楼", "路", "住", "不" };
    private static readonly string[] SmallChars = { "的", "了", "呢", "是", "在", "这", "起", "去", "等", "一", "个", "们", "认", "识", "叫", "神" };

    // 口型选择：0 闭 (MouthRest) 1 小 (Small) 2 宽 (Wide) 3 圆 (Round)
    public static int MouthForChar(char c, int seq)
    {
        string s = c.ToString();
        for (int i = 0; i < MoonChars.Length; i++) if (MoonChars[i] == s) return 2;
        for (int i = 0; i < RoundChars.Length; i++) if (RoundChars[i] == s) return 3;
        for (int i = 0; i < SmallChars.Length; i++) if (SmallChars[i] == s) return 1;
        return 1 + ((seq * 5 + 2) % 3);
    }

    public static bool IsPunctuation(char c)
    {
        return c == '，' || c == '。' || c == '！' || c == '？' || c == '…' || c == '、' ||
               c == '：' || c == '；' || c == '—' || c == '·' || c == '“' || c == '”';
    }

    public static float PauseAfter(char c)
    {
        switch (c)
        {
            case '，': case '、': case '：': case '；': return 0.16f;
            case '。': case '！': case '？': return 0.24f;
            case '…': return 0.09f;
            case '—': return 0.12f;
            default: return 0f;
        }
    }

    // R2 对话纸面布局（CG 原图像素，左上角原点）
    public struct DialogueLayout
    {
        public float scale;
        public float paperX, paperY, paperW, paperH;
        public float waveX, waveY, waveW, waveH;
        public float nameX, nameY, nameW, nameH, nameFontSize;
        public float crestX, crestY, crestW, crestH;
        public float textX, textY, fontSize, lineStep, textMaxWidth, textH;
        public float nextX, nextY, nextW, nextH;
        public int maxLines;
    }

    public static DialogueLayout GetDialogueLayout(int cg)
    {
        if (cg == 2)
        {
            return new DialogueLayout
            {
                scale = 0.80f,
                paperX = 24f, paperY = 352f, paperW = 800f, paperH = 202f,
                waveX = 11f, waveY = 465f, waveW = 788f, waveH = 102f,
                nameX = 30f, nameY = 314f, nameW = 228f, nameH = 72f, nameFontSize = 30f,
                crestX = 78f, crestY = 324f, crestW = 42f, crestH = 36f,
                textX = 90f, textY = 387f, fontSize = 29f, lineStep = 50f, textMaxWidth = 660f, textH = 149f,
                nextX = 746f, nextY = 502f, nextW = 35f, nextH = 35f,
                maxLines = 3
            };
        }
        return new DialogueLayout
        {
            scale = 1f,
            paperX = 16f, paperY = 645f, paperW = 1000f, paperH = 253f,
            waveX = 0f, waveY = 786f, waveW = 985f, waveH = 128f,
            nameX = 24f, nameY = 597f, nameW = 285f, nameH = 90f, nameFontSize = 36f,
            crestX = 84f, crestY = 610f, crestW = 52f, crestH = 45f,
            textX = 98f, textY = 689f, fontSize = 36f, lineStep = 62f, textMaxWidth = 848f, textH = 178f,
            nextX = 919f, nextY = 832f, nextW = 44f, nextH = 44f,
            maxLines = 3
        };
    }

    public static float[] BuildCharTimes(string text, float interval, float leadIn)
    {
        int n = text != null ? text.Length : 0;
        var times = new float[n];
        float t = leadIn;
        for (int i = 0; i < n; i++)
        {
            times[i] = t;
            char c = text[i];
            if (c == '\n') continue;
            t += interval + PauseAfter(c);
        }
        return times;
    }

    private static bool IsSentenceEnd(string s, int i)
    {
        char c = s[i];
        if (c == '。' || c == '！' || c == '？' || c == '；') return true;
        if (c == '…') return i + 1 >= s.Length || s[i + 1] != '…';
        return false;
    }

    private static bool IsClosingPunct(char c)
    {
        return c == '，' || c == '。' || c == '！' || c == '？' || c == '…' || c == '、' ||
               c == '：' || c == '；' || c == '”' || c == '」' || c == '）' || c == '—';
    }

    // 按句末标点分句，整句放不下再按宽度/逗号拆行；超过最大行数自动分页
    public static string WrapAndPaginate(string raw, DialogueLayout L, Func<string, float> measure, out List<string> pages)
    {
        raw = raw ?? "";
        var chunks = new List<string>();
        string seg = "";
        for (int i = 0; i < raw.Length; i++)
        {
            char c = raw[i];
            if (c == '\n') { if (seg.Length > 0) { chunks.Add(seg); seg = ""; } continue; }
            seg += c;
            if (IsSentenceEnd(raw, i))
            {
                while (i + 1 < raw.Length && (raw[i + 1] == '”' || raw[i + 1] == '」' || raw[i + 1] == '）')) { i++; seg += raw[i]; }
                chunks.Add(seg);
                seg = "";
            }
        }
        if (seg.Length > 0) chunks.Add(seg);
        if (chunks.Count == 0) chunks.Add("");

        float maxW = Mathf.Max(1f, L.textMaxWidth);
        var lines = new List<string>();
        string cur = "";
        foreach (string chunk in chunks)
        {
            if (cur.Length > 0)
            {
                if (measure(cur + chunk) <= maxW) { cur += chunk; continue; }
                lines.Add(cur);
                cur = "";
            }
            string rest = chunk;
            while (rest.Length > 0)
            {
                if (measure(rest) <= maxW) { cur = rest; rest = ""; break; }
                int fit = 0;
                for (int k = 1; k <= rest.Length; k++)
                {
                    if (measure(rest.Substring(0, k)) > maxW) break;
                    fit = k;
                }
                if (fit <= 0) fit = 1;
                if (fit < rest.Length && IsClosingPunct(rest[fit]) && fit > 1) fit++;
                int bp = -1;
                for (int k = Mathf.Min(fit, rest.Length - 1); k >= 2; k--)
                {
                    char pc = rest[k - 1];
                    if (pc == '，' || pc == '、' || pc == '：') { bp = k; break; }
                }
                int take = bp > 0 ? bp : Mathf.Min(fit, rest.Length);
                lines.Add(rest.Substring(0, take));
                rest = rest.Substring(take);
            }
        }
        if (cur.Length > 0) lines.Add(cur);
        if (lines.Count == 0) lines.Add("");

        int maxLines = Mathf.Max(1, L.maxLines);
        pages = new List<string>();
        for (int i = 0; i < lines.Count; i += maxLines)
        {
            int end = Mathf.Min(lines.Count, i + maxLines);
            pages.Add(string.Join("\n", lines.GetRange(i, end - i).ToArray()));
        }
        return string.Join("\n", lines.ToArray());
    }
}
