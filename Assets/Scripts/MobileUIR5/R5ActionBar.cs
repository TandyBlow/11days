using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MobileUIR5
{
    // Bottom-right round actions: demolish / move / build (build is the primary, larger button).
    public class R5ActionBar
    {
        private R5MobileUI ui;
        private RectTransform root;
        private CanvasGroup group;
        private RectTransform buildRt, moveRt, demolishRt;
        private Button buildBtn, moveBtn, demolishBtn;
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
            float smallVis = 126f, smallHit = 150f;
            float gap = 2f * u;
            float step = smallHit + gap;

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

            moveRt = R5UiKit.Rect(root, "MoveButton");
            R5UiKit.Place(moveRt, R5UiKit.BottomRight, R5UiKit.BottomRight, -(rightX + buildHit * u * 0.86f + step), bottomY + 14f * u, smallHit * u, smallHit * u);
            moveBtn = R5UiKit.MakeButton(moveRt, () => ui.OnMoveButton(), "ui_click", 0.7f);
            RectTransform mv = R5UiKit.Stretch(moveRt, "Visual");
            RectTransform mImgRt = R5UiKit.Rect(mv, "Image");
            mImgRt.sizeDelta = new Vector2(smallVis * u, smallVis * u);
            Image mImg = R5UiKit.AddImage(mImgRt, R5Sprites.Get("move"), Color.white, false);
            mImg.preserveAspect = true;
            R5PressFx mfx = moveRt.gameObject.AddComponent<R5PressFx>();
            mfx.visual = mv;
            mfx.button = moveBtn;
            mfx.pressScale = 0.94f;

            demolishRt = R5UiKit.Rect(root, "DemolishButton");
            R5UiKit.Place(demolishRt, R5UiKit.BottomRight, R5UiKit.BottomRight, -(rightX + buildHit * u * 0.86f + step * 2f), bottomY + 14f * u, smallHit * u, smallHit * u);
            demolishBtn = R5UiKit.MakeButton(demolishRt, () => ui.OnDemolishButton(), "ui_click", 0.7f);
            RectTransform dv = R5UiKit.Stretch(demolishRt, "Visual");
            RectTransform dImgRt = R5UiKit.Rect(dv, "Image");
            dImgRt.sizeDelta = new Vector2(smallVis * u, smallVis * u);
            Image dImg = R5UiKit.AddImage(dImgRt, R5Sprites.Get("demolish"), Color.white, false);
            dImg.preserveAspect = true;
            R5PressFx dfx = demolishRt.gameObject.AddComponent<R5PressFx>();
            dfx.visual = dv;
            dfx.button = demolishBtn;
            dfx.pressScale = 0.94f;
        }

        public void Tick(float dt)
        {
            if (root == null) return;
            if (Mathf.Abs(lastU - ui.Meta.u) > 0.0001f) Layout(ui.Meta);
            bool show = ui.Active && ui.HudVisible && !ui.dayIntro.Visible
                && !ui.catalog.IsOpen && !ui.detail.IsOpen
                && ui.placement.CurrentMode == R5PlacementUi.Mode.None
                && (ui.planUi == null || !ui.planUi.Active);
            if (root.gameObject.activeSelf != show && group.alpha <= 0.01f)
            {
                // keep active for fade-out; only toggle alpha below
            }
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
            if (moveRt != null) R5Catalog.AddBounds(outList, "action.move", moveRt, space);
            if (demolishRt != null) R5Catalog.AddBounds(outList, "action.demolish", demolishRt, space);
        }
    }
}
