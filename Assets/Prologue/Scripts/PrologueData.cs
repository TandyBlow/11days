// PrologueData.cs
using System;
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
}
