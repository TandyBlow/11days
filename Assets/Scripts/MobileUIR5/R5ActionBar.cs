using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MobileUIR5
{
    // Bottom-right round action: build only.
    public class R5ActionBar
    {
        private R5MobileUI ui;
        private RectTransform root;
        private CanvasGroup group;
        private RectTransform buildRt;
        private Button buildBtn;
        private float lastU = -1f;

        public R5ActionBar(R5MobileUI owner)
        {
            ui = owner;
        }

        public RectTransform BuildButtonRect { get { return buildRt; } }

        private void EnsureRoot()
        {
            if (root != null) return;
            root = R5UiKit.Stretch(ui.hudLayer, "R5ActionBar");
            group = R5UiKit.Group(root);
            group.alpha = 1f;
            group.blocksRaycasts = true;
        }

        public void Layout(R5Metrics m)
        {
            EnsureRoot();
            float u = m.u;
            lastU = u;
            for (int i = root.childCount - 1; i >= 0; i--) Object.Destroy(root.GetChild(i).gameObject);
            float rightX = Mathf.Max(0.040f * m.W, 44f * u);
            float bottomY = Mathf.Max(0.036f * m.H, 24f * u);
            float buildVis = 176f, buildHit = 196f;

            buildRt = R5UiKit.Rect(root, "BuildButton");
            R5UiKit.Place(buildRt, R5UiKit.BottomRight, R5UiKit.BottomRight, -rightX, bottomY, buildHit * u, buildHit * u);
            buildBtn = R5UiKit.MakeButton(buildRt, () => ui.OnBuildButton(), "ui_click", 0.7f);
            RectTransform bv = R5UiKit.Stretch(buildRt, "Visual");
            RectTransform bImgRt = R5UiKit.Rect(bv, "Image");
            bImgRt.sizeDelta = new Vector2(buildVis * u, buildVis * u);
            Image bImg = R5UiKit.AddImage(bImgRt, R5Sprites.Get("build"), Color.white, false);
            bImg.preserveAspect = true;
            R5PressFx bfx = buildRt.gameObject.AddComponent<R5PressFx>();
            bfx.visual = bv;
            bfx.button = buildBtn;
            bfx.pressScale = 0.94f;
        }

        public void Tick(float dt)
        {
            if (root == null) return;
            if (Mathf.Abs(lastU - ui.Meta.u) > 0.0001f) Layout(ui.Meta);
            // 两行标注不挡建造按钮，仅详情卡打开时隐藏
            bool show = ui.Active && ui.HudVisible && !ui.dayIntro.Visible
                && !ui.catalog.IsOpen && !ui.detail.IsDetailOpen
                && ui.placement.CurrentMode == R5PlacementUi.Mode.None
                && (ui.planUi == null || !ui.planUi.Active);
            float want = show ? 1f : 0f;
            group.alpha = Mathf.MoveTowards(group.alpha, want, dt / 0.16f);
            group.blocksRaycasts = show;
            group.interactable = show;
            if (root.gameObject.activeSelf != (group.alpha > 0.001f || show))
                root.gameObject.SetActive(group.alpha > 0.001f || show);
        }

        public void CollectBounds(List<KeyValuePair<string, Rect>> outList, RectTransform space)
        {
            if (root == null || !root.gameObject.activeInHierarchy || group == null || group.alpha < 0.05f) return;
            if (buildRt != null) R5Catalog.AddBounds(outList, "action.build", buildRt, space);
        }
    }
}
