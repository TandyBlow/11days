// WaterlineAudio.cs
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

// 水线主菜单交互音效：悬停聚合、破裂、弹窗、滑块、下潜；全部走 AudioManager 音效通道。
public class WaterlineAudio : MonoBehaviour
{
    public const float HoverDwell = 0.07f;
    public const float HoverGap = 0.14f;
    public const float ReleaseDwell = 0.45f;
    public const float SliderIdle = 0.30f;
    public const float PopLock = 0.25f;
    public const float HoverGain = 0.35f;
    public const float PopGain = 0.65f;
    public const float ReleaseGain = 0.20f;
    public const float SliderGain = 0.45f;
    public const float OpenGain = 0.60f;
    public const float CloseGain = 0.60f;
    public const float DiveGain = 0.75f;

    public bool ReleaseCueEnabled = true;

    private readonly List<WaterlineButton> activeOrder = new List<WaterlineButton>();
    private readonly List<string> events = new List<string>();
    private readonly Dictionary<string, int> playedCounts = new Dictionary<string, int>();

    private WaterlineButton audioFocus;
    private float focusAt;
    private bool focusHoverPlayed;
    private bool focusClicked;
    private bool focusProgrammatic;
    private int suppressDepth;
    private int lastHoverIdx = -1;
    private float lastHoverAt = -10f;
    private int lastPopIdx = -1;
    private float lastPopAt = -10f;
    private bool popLocked;
    private bool sliderPending;
    private float sliderDirtyAt;
    private bool openCueActive;
    private bool diveLocked;
    private bool panelOpen;

    public bool PanelCueActive => openCueActive;
    public bool DiveLocked => diveLocked;
    public bool PanelOpen => panelOpen;
    public WaterlineButton CurrentFocus => audioFocus;

    private void Awake()
    {
        AudioManager.SfxPlayed += OnSfxPlayed;
    }

    private void OnDestroy()
    {
        AudioManager.SfxPlayed -= OnSfxPlayed;
        AudioManager.SetWaterlinePanelDuck(false);
    }

    private void OnDisable()
    {
        AudioManager.SetWaterlinePanelDuck(false);
    }

    private static float Now => Time.unscaledTime;

    private void OnSfxPlayed(string clip, float effective, float realtime)
    {
        if (string.IsNullOrEmpty(clip) || !clip.StartsWith("wl_")) return;
        playedCounts.TryGetValue(clip, out int n);
        playedCounts[clip] = n + 1;
        string line = Stamp($"played {clip} eff={effective:F3} real={realtime:F3}");
        events.Add(line);
        Debug.Log("[WaterlineAudio] " + line);
    }

    private static string Stamp(string text)
    {
        return $"{DateTime.Now:HH:mm:ss.fff} u={Time.unscaledTime:F3} {text}";
    }

    private void Record(string text)
    {
        string line = Stamp(text);
        events.Add(line);
        Debug.Log("[WaterlineAudio] " + line);
    }

    private void Play(string clip, float gain, string note)
    {
        Record($"cue {clip} gain={gain:F2} {note}");
        AudioManager.PlaySfx(clip, gain);
    }

    private void Skip(string kind, string reason)
    {
        events.Add(Stamp($"skip {kind} {reason}"));
    }

    // ------------------------------------------------------------------ focus

    public void Suppress(Action action)
    {
        suppressDepth++;
        try { action?.Invoke(); }
        finally { suppressDepth--; }
    }

    public void Focus(WaterlineButton button, string source)
    {
        if (button == null) return;
        if (activeOrder.Contains(button)) return;
        activeOrder.Add(button);
        if (suppressDepth > 0)
        {
            audioFocus = button;
            focusAt = Now;
            focusHoverPlayed = true;
            focusClicked = false;
            focusProgrammatic = true;
            Skip("hover", "programmatic");
            return;
        }
        if (panelOpen || audioFocus == button) return;
        audioFocus = button;
        focusAt = Now;
        focusHoverPlayed = false;
        focusClicked = false;
        focusProgrammatic = false;
        events.Add(Stamp($"focus {source} #{button.SlotIndex}"));
    }

    public void Blur(WaterlineButton button, string reason)
    {
        if (button == null) return;
        if (!activeOrder.Remove(button)) return;
        if (audioFocus != button) return;
        float dwell = Now - focusAt;
        bool blocked = suppressDepth > 0 || !ReleaseCueEnabled || focusClicked || focusProgrammatic ||
                       reason == "panel" || reason == "exit" || reason == "disabled" || reason == "programmatic";
        if (!blocked && dwell >= ReleaseDwell)
            Play("wl_release", ReleaseGain, $"dwell={dwell:F2} {reason}");
        else
            Skip("release", $"dwell={dwell:F2} {reason}" + (focusClicked ? " clicked" : ""));
        if (activeOrder.Count > 0)
        {
            audioFocus = activeOrder[activeOrder.Count - 1];
            focusAt = Now;
            focusHoverPlayed = true;
            focusClicked = false;
            focusProgrammatic = true;
        }
        else
        {
            audioFocus = null;
        }
    }

    public void MarkClick(WaterlineButton button)
    {
        if (button != null && button == audioFocus) focusClicked = true;
    }

    public void ClearFocus(string reason)
    {
        activeOrder.Clear();
        audioFocus = null;
        focusHoverPlayed = true;
        focusClicked = false;
        events.Add(Stamp($"clear-focus {reason}"));
    }

    public void Tick(float dt)
    {
        float now = Now;
        if (audioFocus != null && !focusHoverPlayed && suppressDepth == 0 && !panelOpen)
        {
            if (now - focusAt >= HoverDwell)
            {
                focusHoverPlayed = true;
                if (now - lastHoverAt < HoverGap)
                {
                    Skip("hover", $"gap {(now - lastHoverAt):F2}");
                }
                else
                {
                    int idx = lastHoverIdx < 0 ? UnityEngine.Random.Range(0, 3) : (lastHoverIdx + 1 + UnityEngine.Random.Range(0, 2)) % 3;
                    lastHoverIdx = idx;
                    lastHoverAt = now;
                    Play("wl_hover_" + (idx + 1), HoverGain, $"#{audioFocus.SlotIndex}");
                }
            }
        }
        if (sliderPending && now - sliderDirtyAt >= SliderIdle)
        {
            sliderPending = false;
            Play("wl_slider", SliderGain, "idle-end");
        }
    }

    // ------------------------------------------------------------------ cues

    public void OnSliderChanged()
    {
        sliderDirtyAt = Now;
        sliderPending = true;
    }

    public void OnPanelOpened()
    {
        panelOpen = true;
        ClearFocus("panel");
        if (openCueActive) return;
        openCueActive = true;
        AudioManager.SetWaterlinePanelDuck(true);
        Play("wl_open", OpenGain, "panel-open");
    }

    public void OnPanelClosed(string reason)
    {
        panelOpen = false;
        if (!openCueActive)
        {
            Skip("close", "no-open-cue " + reason);
            return;
        }
        openCueActive = false;
        AudioManager.SetWaterlinePanelDuck(false);
        Play("wl_close", CloseGain, reason);
    }

    public void OnPanelClosedForEnter()
    {
        panelOpen = false;
        openCueActive = false;
        AudioManager.SetWaterlinePanelDuck(false);
        events.Add(Stamp("panel-close-for-enter (no close cue)"));
    }

    public void OnPanelDismissedSilently(string reason)
    {
        panelOpen = false;
        openCueActive = false;
        AudioManager.SetWaterlinePanelDuck(false);
        events.Add(Stamp($"panel-dismissed-silent {reason}"));
    }

    public void CuePop(string reason)
    {
        float now = Now;
        if (popLocked && now - lastPopAt < PopLock)
        {
            Skip("pop", $"locked {(now - lastPopAt):F2} {reason}");
            return;
        }
        popLocked = true;
        lastPopAt = now;
        int idx = lastPopIdx < 0 ? UnityEngine.Random.Range(0, 2) : 1 - lastPopIdx;
        lastPopIdx = idx;
        Play("wl_pop_" + (idx + 1), PopGain, reason);
    }

    public void CueDive(string reason)
    {
        if (diveLocked)
        {
            Skip("dive", "locked " + reason);
            return;
        }
        diveLocked = true;
        Play("wl_dive", DiveGain, reason);
    }

    public void OnEnterFailed()
    {
        diveLocked = false;
        sliderPending = false;
        activeOrder.Clear();
        audioFocus = null;
        focusHoverPlayed = true;
        focusClicked = false;
        AudioManager.SetWaterlinePanelDuck(false);
        Record("enter-failed-reset");
    }

    public void ResetFocusForRetry()
    {
        activeOrder.Clear();
        audioFocus = null;
        focusHoverPlayed = true;
        focusClicked = false;
    }

    // ------------------------------------------------------------------ debug

    public int PlayedCount(string clip)
    {
        return playedCounts.TryGetValue(clip, out int n) ? n : 0;
    }

    public int TotalPlayedWaterline
    {
        get
        {
            int total = 0;
            foreach (var kv in playedCounts) total += kv.Value;
            return total;
        }
    }

    public string DumpEvents()
    {
        var sb = new StringBuilder();
        for (int i = 0; i < events.Count; i++) sb.AppendLine(events[i]);
        return sb.ToString();
    }

    public string DebugSummary()
    {
        var sb = new StringBuilder();
        sb.Append("played:");
        foreach (var kv in playedCounts) sb.Append($" {kv.Key}={kv.Value}");
        sb.Append($" focus={(audioFocus != null ? audioFocus.SlotIndex.ToString() : "-")}");
        sb.Append($" panelOpen={panelOpen} diveLocked={diveLocked} openCue={openCueActive}");
        if (AudioManager.Instance != null)
            sb.Append($" duckK={AudioManager.Instance.WaterlinePanelDuckK:F2} lowpass={AudioManager.Instance.MusicLowPassActive} cutoff={AudioManager.Instance.MusicLowPassCutoff:F0}");
        return sb.ToString();
    }
}
