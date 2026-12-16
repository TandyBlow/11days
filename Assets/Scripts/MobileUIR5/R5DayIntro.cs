using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MobileUIR5
{
    public class R5DayIntro
    {
        private static readonly string[] DayTitles =
        {
            "", "海风，与陌生的她", "第一笔租金", "岛的另一面", "荡秋千的人",
            "越来越热闹", "灰色的雾", "火光", "第十天会来吗", "她不再看你的眼睛",
        };

        private R5MobileUI ui;
        private RectTransform root;
        private CanvasGroup group;
        private Image backdrop;
        private RectTransform portraitRt;
        private Image portrait;
        private TextMeshProUGUI titleText;
        private TextMeshProUGUI subText;
        private Image line;
        private Image line2;
        private Sprite prologueSprite;
        private float t;
        private float hold = 1.55f;
        private bool showing;
        private float lastU = -1f;

        public bool Visible { get { return showing; } }
        public int ShownDay { get; private set; }
        public float Elapsed { get { return t; } }
        public float Duration { get { return 0.35f + hold + 0.35f; } }

        public void CollectBounds(List<KeyValuePair<string, Rect>> outList, RectTransform space)
        {
            if (!showing || root == null || !root.gameObject.activeInHierarchy) return;
            if (portraitRt != null) R5Catalog.AddBounds(outList, "intro.portrait", portraitRt, space);
            if (titleText != null) R5Catalog.AddBounds(outList, "intro.title", titleText.rectTransform, space);
            if (subText != null) R5Catalog.AddBounds(outList, "intro.sub", subText.rectTransform, space);
        }

        public R5DayIntro(R5MobileUI owner)
        {
            ui = owner;
        }

        private void EnsureRoot()
        {
            if (root != null) return;
            root = R5UiKit.Stretch(ui.safeRoot, "R5DayIntro");
            group = R5UiKit.Group(root);
            group.alpha = 0f;
            group.blocksRaycasts = false;
            root.gameObject.SetActive(false);
        }

        private Sprite PrologueSprite()
        {
            if (prologueSprite != null) return prologueSprite;
            Texture2D tex = Resources.Load<Texture2D>("Prologue/Kira/Idle");
            if (tex == null) return null;
            prologueSprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0f), 100f);
            prologueSprite.name = "R5KiraPrologueIdle";
            return prologueSprite;
        }

        public void Layout(R5Metrics m)
        {
            EnsureRoot();
            float u = m.u;
            lastU = u;
            for (int i = root.childCount - 1; i >= 0; i--) Object.Destroy(root.GetChild(i).gameObject);
            backdrop = R5UiKit.Rect(root, "Backdrop").gameObject.AddComponent<Image>();
            RectTransform bdr = (RectTransform)backdrop.transform;
            bdr.anchorMin = Vector2.zero; bdr.anchorMax = Vector2.one;
            bdr.offsetMin = Vector2.zero; bdr.offsetMax = Vector2.zero;
            backdrop.color = new Color(0.045f, 0.10f, 0.24f, 0.62f);
            backdrop.raycastTarget = true;
            R5UiKit.MakeButton(bdr, Skip, "ui_click", 0.5f);

            Sprite sp = PrologueSprite();
            portraitRt = R5UiKit.Rect(root, "Portrait");
            portrait = R5UiKit.AddImage(portraitRt, sp, Color.white, false);
            portrait.preserveAspect = true;
            portrait.type = Image.Type.Simple;

            titleText = R5UiKit.Text(root, "DayTitle", "", 96f * u, R5Colors.Paper, TextAlignmentOptions.Left, true, true);
            titleText.enableWordWrapping = false;
            titleText.enableAutoSizing = true;
            titleText.fontSizeMin = 52f * u;
            titleText.fontSizeMax = 96f * u;
            subText = R5UiKit.Text(root, "DaySub", "", 44f * u, R5Colors.A(HexPaper(), 0.94f), TextAlignmentOptions.Left, false, false);
            subText.enableWordWrapping = false;
            subText.enableAutoSizing = true;
            subText.fontSizeMin = 26f * u;
            subText.fontSizeMax = 44f * u;
            line = R5UiKit.AddImage(R5UiKit.Rect(root, "Line"), null, R5Colors.A(HexPaper(), 0.6f), false);
            line2 = R5UiKit.AddImage(R5UiKit.Rect(root, "Line2"), null, R5Colors.A(HexPaper(), 0.3f), false);
            ApplyLayout(m, ShownDay);
            root.gameObject.SetActive(showing);
        }

        private static Color HexPaper()
        {
            return R5Colors.Paper;
        }

        private void ApplyLayout(R5Metrics m, int day)
        {
            float u = m.u;
            float W = m.W, H = m.H;
            Sprite sp = PrologueSprite();
            float aspect = sp != null && sp.rect.height > 0 ? sp.rect.width / sp.rect.height : (1024f / 1536f);
            float pH = 0.82f * H;
            float pW = pH * aspect;
            float px = Mathf.Max(0.08f * W, 60f * u);
            R5UiKit.Place(portraitRt, R5UiKit.BottomLeft, R5UiKit.BottomLeft, px, -0.02f * H, pW, pH);
            float tx = px + pW + 40f * u;
            float availW = W - tx - 60f * u;
            R5UiKit.Place(titleText.rectTransform, R5UiKit.CenterLeft, R5UiKit.CenterLeft, tx, 0.06f * H, availW, 130f * u);
            R5UiKit.Place(line.rectTransform, R5UiKit.CenterLeft, R5UiKit.CenterLeft, tx, -0.03f * H + 64f * u, Mathf.Min(360f * u, availW * 0.6f), 4f * u);
            R5UiKit.Place(subText.rectTransform, R5UiKit.CenterLeft, R5UiKit.CenterLeft, tx, -0.03f * H + 8f * u, availW, 64f * u);
            R5UiKit.Place(line2.rectTransform, R5UiKit.CenterLeft, R5UiKit.CenterLeft, tx, -0.03f * H - 46f * u, Mathf.Min(220f * u, availW * 0.4f), 2f * u);
            if (day >= 1 && day < DayTitles.Length)
            {
                titleText.text = R5Clock.DayName(day);
                subText.text = DayTitles[day];
            }
        }

        public void Show(int day)
        {
            EnsureRoot();
            ShownDay = day;
            if (lastU < 0f || Mathf.Abs(lastU - ui.Meta.u) > 0.0001f || titleText == null) Layout(ui.Meta);
            else ApplyLayout(ui.Meta, day);
            showing = true;
            t = 0f;
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            group.blocksRaycasts = true;
            Apply(0f);
        }

        public void Skip()
        {
            if (!showing) return;
            if (t < 0.25f) return;
            t = Mathf.Max(t, 0.35f + hold);
        }

        public void HideImmediate()
        {
            showing = false;
            t = 0f;
            if (group != null) { group.alpha = 0f; group.blocksRaycasts = false; }
            if (root != null && root.gameObject.activeSelf) root.gameObject.SetActive(false);
        }

        private void Apply(float time)
        {
            float inT = Mathf.Clamp01(time / 0.35f);
            float outT = Mathf.Clamp01((time - (0.35f + hold)) / 0.35f);
            float a = Mathf.SmoothStep(0f, 1f, inT) * (1f - Mathf.SmoothStep(0f, 1f, outT));
            group.alpha = a;
            float slide = (1f - Mathf.SmoothStep(0f, 1f, inT)) * 26f;
            if (portraitRt != null) portraitRt.anchoredPosition = new Vector2(portraitRt.anchoredPosition.x, -0.02f * ui.Meta.H - slide);
            float ta = Mathf.Clamp01((time - 0.12f) / 0.35f) * (1f - outT);
            if (titleText != null) titleText.alpha = ta;
            if (subText != null) subText.alpha = ta * 0.94f;
            if (line != null) line.color = R5Colors.A(R5Colors.Paper, 0.6f * ta);
            if (line2 != null) line2.color = R5Colors.A(R5Colors.Paper, 0.3f * ta);
        }

        public void Tick(float dt)
        {
            if (!showing) return;
            if (Mathf.Abs(lastU - ui.Meta.u) > 0.0001f) Layout(ui.Meta);
            t += dt;
            Apply(t);
            if (t >= 0.35f + hold + 0.35f)
            {
                showing = false;
                group.blocksRaycasts = false;
                root.gameObject.SetActive(false);
                ui.OnIntroFinished();
            }
        }
    }
}
