// UiTheme19.cs
using UnityEngine;

/// <summary>Round 19 的三套实机 UI 方案：和纸木牌、绘本、夜灯玻璃。</summary>
public static class UiTheme19
{
    public enum ThemeId { Washi, PictureBook, NightGlass }

    public static readonly ThemeId[] All = { ThemeId.Washi, ThemeId.PictureBook, ThemeId.NightGlass };

    private static ThemeId current = ThemeId.Washi;
    private static bool loaded;
    private static Theme19 data;

    public static ThemeId Current
    {
        get
        {
            if (!loaded)
            {
                loaded = true;
                current = (ThemeId)Mathf.Clamp(PlayerPrefs.GetInt("ui.theme20", 0), 0, All.Length - 1);
            }
            return current;
        }
    }

    public static Theme19 Active
    {
        get
        {
            if (data == null || data.Id != Current) data = Theme19.Create(Current);
            return data;
        }
    }

    public static void SetTheme(ThemeId id)
    {
        current = id;
        loaded = true;
        PlayerPrefs.SetInt("ui.theme20", (int)id);
        PlayerPrefs.Save();
        data = Theme19.Create(id);
        HudSkin19.RefreshAll();
        BuildMenuSkin19.RefreshOpenMenu();
    }

    public static void Cycle()
    {
        SetTheme(All[(System.Array.IndexOf(All, Current) + 1) % All.Length]);
    }

    private static Sprite Load(string path)
    {
        Sprite sprite = Resources.Load<Sprite>("UI19/" + path);
        if (sprite == null) Debug.LogWarning("UI19 缺少素材: " + path);
        return sprite;
    }

    public sealed class Theme19
    {
        public ThemeId Id;
        public string Name;
        public string Tagline;

        public Color Ink;
        public Color Muted;
        public Color Accent;
        public Color Accent2;
        public Color PanelTint;
        public Color CardText;
        public Color HudText;
        public Color Positive;
        public Color Negative;
        public Color Shadow;

        public Vector2 CardSize;
        public float PanelHeight;
        public float PanelRight;
        public bool VerticalTabs;
        public Vector2 TabSize;
        public float TabGap;
        public float TabStrip;
        public float ScrollTop;
        public float NameSize;
        public float CostSize;
        public float EffectSize;
        public float BuildButtonSize;
        public float HudWidth;
        public float HudHeight;

        private Sprite panel, card, tabOn, tabOff, build, hud, banner, stamp, button;

        public Sprite Panel => panel != null ? panel : panel = UiTheme19.Load(
            Id == ThemeId.Washi ? "a_panel_thin_9s" : idPrefix + "_panel_9s");
        public Sprite Card => card != null ? card : card = UiTheme19.Load(
            Id == ThemeId.Washi ? "a_card_row" : idPrefix + "_card_9s");
        public Sprite TabOn => tabOn != null ? tabOn : tabOn = UiTheme19.Load(
            Id == ThemeId.Washi ? "a_tab_row_on" : idPrefix + "_tab_on");
        public Sprite TabOff => tabOff != null ? tabOff : tabOff = UiTheme19.Load(
            Id == ThemeId.Washi ? "a_tab_row_off" : idPrefix + "_tab_off");
        public Sprite Build => build != null ? build : build = UiTheme19.Load(idPrefix + "_build");
        public Sprite Hud => hud != null ? hud : hud = UiTheme19.Load(
            Id == ThemeId.Washi ? "a_hud_thin" : idPrefix + "_hud");
        public Sprite Banner => banner != null ? banner : banner = UiTheme19.Load(idPrefix + "_banner");
        public Sprite Button => button != null ? button : button = Id == ThemeId.Washi
            ? UiTheme19.Load("a_button_9s") : UiTheme19.Load(idPrefix + "_build");
        public Sprite Stamp => stamp != null ? stamp : stamp = Id == ThemeId.Washi ? UiTheme19.Load("a_stamp") : null;

        private string idPrefix => Id == ThemeId.Washi ? "a" : Id == ThemeId.PictureBook ? "b" : "c";

        public Sprite CategoryIcon(BuildingType type)
        {
            string name = type == BuildingType.Residential ? "ic_house"
                : type == BuildingType.Farmland ? "ic_farm"
                : type == BuildingType.Commercial ? "ic_shop"
                : type == BuildingType.Decoration ? "ic_deco"
                : "ic_road";
            return UiTheme19.Load(name);
        }

        public Color TabText(bool on)
        {
            if (!on) return new Color(Muted.r, Muted.g, Muted.b, 0.82f);
            return Id == ThemeId.NightGlass ? new Color(0.86f, 1f, 0.96f) : Ink;
        }

        public static Theme19 Create(ThemeId id)
        {
            var t = new Theme19 { Id = id };
            if (id == ThemeId.Washi)
            {
                t.Name = "和纸木牌";
                t.Tagline = "暖纸、深木、朱印";
                t.Ink = new Color(0.235f, 0.18f, 0.135f);
                t.Muted = new Color(0.47f, 0.39f, 0.29f);
                t.Accent = new Color(0.705f, 0.28f, 0.18f);
                t.Accent2 = new Color(0.79f, 0.63f, 0.35f);
                t.PanelTint = Color.white;
                t.CardText = t.Ink;
                t.HudText = t.Ink;
                t.Positive = new Color(0.2f, 0.47f, 0.3f);
                t.Negative = new Color(0.68f, 0.2f, 0.16f);
                t.Shadow = new Color(0.12f, 0.08f, 0.05f, 0.35f);
                t.CardSize = new Vector2(372f, 190f);
                t.PanelHeight = 312f;
                t.PanelRight = 24f;
                t.VerticalTabs = false;
                t.TabSize = new Vector2(96f, 84f);
                t.TabGap = 8f;
                t.TabStrip = 84f;
                t.ScrollTop = 100f;
                t.NameSize = 32f;
                t.CostSize = 24f;
                t.EffectSize = 20f;
                t.BuildButtonSize = 160f;
                t.HudWidth = 880f;
                t.HudHeight = 112f;
            }
            else if (id == ThemeId.PictureBook)
            {
                t.Name = "绘本";
                t.Tagline = "奶油纸、珊瑚色、圆角";
                t.Ink = new Color(0.29f, 0.245f, 0.2f);
                t.Muted = new Color(0.55f, 0.44f, 0.36f);
                t.Accent = new Color(0.91f, 0.51f, 0.435f);
                t.Accent2 = new Color(0.66f, 0.85f, 0.91f);
                t.PanelTint = Color.white;
                t.CardText = t.Ink;
                t.HudText = t.Ink;
                t.Positive = new Color(0.33f, 0.55f, 0.36f);
                t.Negative = new Color(0.85f, 0.3f, 0.25f);
                t.Shadow = new Color(0.25f, 0.2f, 0.15f, 0.25f);
                t.CardSize = new Vector2(300f, 340f);
                t.PanelHeight = 480f;
                t.PanelRight = 24f;
                t.VerticalTabs = false;
                t.TabSize = new Vector2(148f, 66f);
                t.TabGap = 10f;
                t.TabStrip = 76f;
                t.ScrollTop = 88f;
                t.NameSize = 36f;
                t.CostSize = 28f;
                t.EffectSize = 22f;
                t.BuildButtonSize = 178f;
                t.HudWidth = 1250f;
                t.HudHeight = 132f;
            }
            else
            {
                t.Name = "夜灯";
                t.Tagline = "深玻璃、青绿、紧凑横卡";
                t.Ink = new Color(0.93f, 0.94f, 0.93f);
                t.Muted = new Color(0.62f, 0.71f, 0.73f);
                t.Accent = new Color(0.34f, 0.83f, 0.77f);
                t.Accent2 = new Color(0.91f, 0.71f, 0.3f);
                t.PanelTint = Color.white;
                t.CardText = t.Ink;
                t.HudText = t.Ink;
                t.Positive = new Color(0.48f, 0.86f, 0.62f);
                t.Negative = new Color(0.95f, 0.45f, 0.38f);
                t.Shadow = new Color(0f, 0f, 0f, 0.4f);
                t.CardSize = new Vector2(356f, 176f);
                t.PanelHeight = 308f;
                t.PanelRight = 24f;
                t.VerticalTabs = false;
                t.TabSize = new Vector2(92f, 80f);
                t.TabGap = 8f;
                t.TabStrip = 92f;
                t.ScrollTop = 96f;
                t.NameSize = 30f;
                t.CostSize = 26f;
                t.EffectSize = 20f;
                t.BuildButtonSize = 160f;
                t.HudWidth = 790f;
                t.HudHeight = 112f;
            }
            return t;
        }
    }
}
