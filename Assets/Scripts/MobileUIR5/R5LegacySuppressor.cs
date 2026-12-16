using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

namespace MobileUIR5
{
    // After tutorial ends R5 owns the in-game HUD: hide legacy roots under mama, keep logic objects alive.
    public class R5LegacySuppressor
    {
        private R5MobileUI ui;
        private Transform mama;
        private Canvas canvas;
        private bool applied;
        private KiraController kc;
        private CanvasGroup kiraGroup;
        private CanvasGroup bubbleGroup;
        private Transform kiraRoot;
        private Transform kiraBubble;
        private int lastHideFrame = -1;
        private int lastScanFrame = -1;

        public bool Applied { get { return applied; } }

        public R5LegacySuppressor(R5MobileUI owner)
        {
            ui = owner;
        }

        public void Apply()
        {
            if (applied) return;
            applied = true;
            UIManager mgr = UIManager.Instance;
            mama = mgr != null ? mgr.InGameUIParent : null;
            canvas = mgr != null ? mgr.MainCanvas : Object.FindObjectOfType<Canvas>();

            TownHud th = Object.FindObjectOfType<TownHud>();
            if (th != null) th.enabled = false;
            HudDirector hd = Object.FindObjectOfType<HudDirector>();
            if (hd != null) hd.enabled = false;
            BuildingTooltip.Suppressed = true;

            BuildMenuUI menu = Object.FindObjectOfType<BuildMenuUI>();
            if (menu != null)
            {
                menu.CloseMenuIfOpen();
                menu.enabled = false;
                if (menu.gameObject != null) menu.gameObject.SetActive(false);
            }
            EconomyR3.EconomyR3Runtime rt = EconomyR3.EconomyR3Runtime.Instance;
            if (rt != null)
            {
                if (rt.panel != null)
                {
                    rt.panel.enabled = false;
                    rt.panel = null;
                }
                EconomyR3.EconomyR3Api.RaiseSelection(-1);
            }
            PauseMenu pm = Object.FindObjectOfType<PauseMenu>();
            if (pm != null)
            {
                pm.enabled = false;
                ui.pauseMenu = pm;
            }

            kc = KiraController.Instance;
            if (kc != null)
            {
                kiraRoot = kc.transform;
                kiraGroup = kiraRoot.gameObject.GetComponent<CanvasGroup>();
                if (kiraGroup == null) kiraGroup = kiraRoot.gameObject.AddComponent<CanvasGroup>();
                kiraGroup.alpha = 0f;
                kiraGroup.interactable = false;
                kiraGroup.blocksRaycasts = false;
                if (kc.SpeechBubbleRect != null)
                {
                    kiraBubble = kc.SpeechBubbleRect;
                    bubbleGroup = kiraBubble.gameObject.GetComponent<CanvasGroup>();
                    if (bubbleGroup == null) bubbleGroup = kiraBubble.gameObject.AddComponent<CanvasGroup>();
                    bubbleGroup.alpha = 0f;
                    bubbleGroup.interactable = false;
                    bubbleGroup.blocksRaycasts = false;
                }
            }
            HideLegacyNow();
        }

        public void LateTick()
        {
            if (!applied) return;
            if (Time.frameCount == lastHideFrame) return;
            lastHideFrame = Time.frameCount;
            HideLegacyNow();
        }

        private void HideLegacyNow()
        {
            if (mama == null)
            {
                UIManager mgr = UIManager.Instance;
                mama = mgr != null ? mgr.InGameUIParent : null;
                canvas = mgr != null ? mgr.MainCanvas : canvas;
                if (mama == null) return;
            }
            Transform r5 = ui.root;
            for (int i = mama.childCount - 1; i >= 0; i--)
            {
                Transform c = mama.GetChild(i);
                if (c == r5) continue;
                if (c.name == "DayGrade") continue;
                if (c == kiraRoot)
                {
                    if (kiraGroup != null && kiraGroup.alpha != 0f) kiraGroup.alpha = 0f;
                    continue;
                }
                if (c == kiraBubble)
                {
                    if (bubbleGroup != null && bubbleGroup.alpha != 0f) bubbleGroup.alpha = 0f;
                    continue;
                }
                if (c.name == "KiraSpeechBubble" || c.name == "KiraBookmark" || c.name == "KiraStamp")
                {
                    if (c.gameObject.activeSelf) c.gameObject.SetActive(false);
                    continue;
                }
                if (c.gameObject.activeSelf) c.gameObject.SetActive(false);
            }
            if (canvas != null)
            {
                Transform banner = canvas.transform.Find("DayBanner");
                if (banner != null && banner.gameObject.activeSelf) banner.gameObject.SetActive(false);
            }
            // legacy banner parented under a nested canvas; find the active object by name
            if (Time.frameCount - lastScanFrame > 12)
            {
                lastScanFrame = Time.frameCount;
                GameObject db = GameObject.Find("DayBanner");
                if (db != null) db.SetActive(false);
            }
        }
    }
}
