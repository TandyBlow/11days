using EconomyR3;
using UnityEngine;

namespace MobileUIR5
{
    // R12.3.6 直接点击建筑：手动经营下按状态执行主操作；长按/空闲农田走详情。
    public static class R1236DirectInteract
    {
        private const float DebounceSec = 0.35f;
        private static int lastUid = -1;
        private static float lastAt = -99f;

        public static void Reset()
        {
            lastUid = -1;
            lastAt = -99f;
        }

        public static bool TryHandleBuildingTap(R5MobileUI ui, BuildingInstance hit)
        {
            if (ui == null || hit == null) return false;
            EconomyR3Runtime rt = EconomyR3Runtime.Instance;
            if (!R5Data.R3 || !EconomyR3Mode.Enabled || rt == null || rt.engine == null || !rt.engine.manual) return false;
            int uid = rt.UidFor(hit);
            if (uid < 0 || !rt.engine.by_uid.ContainsKey(uid)) return false;
            if (EconomyR3Runtime.PlanFreeze) return false;
            GameManager gm = GameManager.Instance;
            if (gm != null && gm.CurrentState != GameState.Normal) return false;
            // 暂停/开场/换日时只开详情，与隐藏的图标行为一致
            if (ui.PausedNow || ui.dayIntro.Visible || !ui.HudVisible) return false;
            var ms = rt.engine.ManualStateOf(uid);
            if (ms == null) return false;
            string act = J.Str(ms, "action", "none");
            if (act == "plant")
            {
                ui.OpenDetailFor(hit);
                if (ui.detail != null) ui.detail.ShowCrops(uid);
                return true;
            }
            if (act != "advance" && act != "collect" && act != "restock" && act != "harvest") return false;
            float now = Time.unscaledTime;
            // 施工连点每下推进一段，其余动作防双击
            if (act != "advance")
            {
                if (uid == lastUid && now - lastAt < DebounceSec) return true;
                lastUid = uid;
                lastAt = now;
            }
            var res = rt.DoBuildingAction(uid, act);
            bool ok = res != null && J.Bool(res, "ok");
            string label = res != null ? J.Str(res, "label", "") : "";
            string reason = res != null ? J.Str(res, "reason", "") : "";
            if (ok)
            {
                if (act != "advance")
                    ui.Toast(string.IsNullOrEmpty(label) ? "完成" : label, 2.2f);
            }
            else
            {
                bool muted = act == "advance" && reason.Contains("施工");
                if (!muted)
                {
                    AudioManager.PlaySfx("error", 0.4f);
                    ui.Toast(string.IsNullOrEmpty(reason) ? "当前无法操作" : reason, 2.0f);
                }
            }
            // 点选同时显示两行标注，动作本下完成
            ui.OpenLabelFor(hit);
            return true;
        }

        public static bool OnLongPress(R5MobileUI ui, Vector2 pos)
        {
            if (ui == null || ui.bm == null) return false;
            if (ui.catalog != null && ui.catalog.IsOpen) return false;
            if (ui.planUi != null && ui.planUi.Active) return false;
            if (ui.comboBook != null && ui.comboBook.IsOpen) return false;
            if (ui.placement != null && (ui.placement.CurrentMode != R5PlacementUi.Mode.None || ui.placement.ModalOpen)) return false;
            BuildingInstance hit = ui.bm.PickBuildingAtScreen(pos);
            if (hit == null) return false;
            ui.OpenDetailFor(hit);
            return true;
        }
    }
}
