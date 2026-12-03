// SuggestionTracker.cs
using System.Collections.Generic;

/// <summary>
/// 记录本周目里琪拉一共给过多少条建议、其中多少条是伪建议。
/// 存在的唯一理由：让第 10 天的反悔有据可查——玩家应该能指着结局说“就是这几句话骗了我”。
/// 数据跟着存档走，因为玩家可能在任意一天退出再继续。
/// </summary>
public static class SuggestionTracker
{
    // 记住最近几条伪建议原文，用于结局回收。上限只为避免无限增长。
    private const int MaxRememberedTexts = 8;

    private static int shownCount;
    private static int misleadingCount;
    private static readonly List<string> misleadingTexts = new List<string>();

    public static int ShownCount => shownCount;
    public static int MisleadingCount => misleadingCount;

    public static void Record(SuggestionData suggestion)
    {
        if (suggestion == null) return;

        shownCount++;

        if (!suggestion.isMisleading) return;

        misleadingCount++;
        string text = suggestion.suggestionText;
        if (string.IsNullOrEmpty(text)) return;
        if (misleadingTexts.Contains(text)) return;
        if (misleadingTexts.Count >= MaxRememberedTexts) misleadingTexts.RemoveAt(0);
        misleadingTexts.Add(text);
    }

    public static void Reset()
    {
        shownCount = 0;
        misleadingCount = 0;
        misleadingTexts.Clear();
    }

    /// 读档时恢复计数；旧存档没有这些字段，会传 0/null。
    public static void LoadFrom(int shown, int misleading, List<string> texts)
    {
        shownCount = shown;
        misleadingCount = misleading;
        misleadingTexts.Clear();
        if (texts == null) return;
        foreach (string text in texts)
        {
            if (string.IsNullOrEmpty(text)) continue;
            if (misleadingTexts.Count >= MaxRememberedTexts) break;
            misleadingTexts.Add(text);
        }
    }

    public static void CopyTextsTo(List<string> destination)
    {
        if (destination == null) return;
        destination.Clear();
        destination.AddRange(misleadingTexts);
    }

    /// 结局结算文案。刻意不给“正确答案”，只把账摊开。
    public static string BuildEndingLine()
    {
        string decision = KiraMood.HeededCount + KiraMood.IgnoredCount > 0
            ? $"\n你顺着她的安排做了 {KiraMood.HeededCount} 次，没听 {KiraMood.IgnoredCount} 次。"
            : string.Empty;

        if (shownCount <= 0) return decision.TrimStart('\n');

        if (misleadingCount <= 0)
        {
            return $"她给过你 {shownCount} 条建议。\n一条都没骗你。" + decision;
        }

        string line = $"她给过你 {shownCount} 条建议。\n其中 {misleadingCount} 条，是想让你输。" + decision;

        if (misleadingTexts.Count > 0)
        {
            // 项目字体（MaoKenZhuYuanTi SDF）不含「」（U+300C/U+300D），用中文引号“”代替，
            // 否则会被渲染成方块。
            line += $"\n“{misleadingTexts[misleadingTexts.Count - 1]}”";
        }

        return line;
    }
}
