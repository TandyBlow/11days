using System.Collections;
using System.Collections.Generic;
using System.Linq;
using FlashbackR6;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public class FlashbackR6PlayTests
{
    private FlashbackR6Options Inject(int shot, bool fx = true, bool reduceMotion = false)
    {
        return new FlashbackR6Options
        {
            injectInput = true,
            startShot = shot,
            fxZoom = fx,
            fxLight = fx,
            fxParticles = fx,
            fxDissolve = fx,
            reduceMotion = reduceMotion
        };
    }

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        FlashbackR6Player.BackgroundPauseEnabled = false;
        Time.timeScale = 1f;
        FlashbackR6Data.ResetCache();
        yield return null;
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        FlashbackR6Runtime.Abort();
        float until = Time.realtimeSinceStartup + 2f;
        while (FlashbackR6Runtime.IsShowing && Time.realtimeSinceStartup < until) yield return null;
        Time.timeScale = 1f;
        yield return null;
    }

    private static bool ArtLoadedAny()
    {
        foreach (Texture2D t in Resources.FindObjectsOfTypeAll<Texture2D>())
        {
            if (t == null) continue;
            string n = t.name ?? "";
            if (n.StartsWith("D04_") || n.StartsWith("D06_") || n.StartsWith("D08_")) return true;
        }
        return false;
    }

    [UnityTest]
    public IEnumerator Day4_DialogueLines_CompletesAndReleases()
    {
        int finishesBefore = FlashbackR6Runtime.ShowFinishes;
        var options = Inject(2);
        int callbacks = 0;
        FlashbackFinishReason doneReason = FlashbackFinishReason.None;
        bool started = FlashbackR6Runtime.DebugStartShowcase(4, options, r => { callbacks++; doneReason = r; });
        Assert.IsTrue(started);
        var player = FlashbackR6Runtime.Player;
        Assert.IsNotNull(player);
        Assert.IsTrue(player.Showing);
        Assert.AreEqual(0f, Time.timeScale, 0.0001f);

        bool sawLine1 = false, sawGap = false, sawLine2 = false;
        float until = Time.realtimeSinceStartup + 12f;
        while (FlashbackR6Runtime.IsShowing && Time.realtimeSinceStartup < until)
        {
            if (player.Showing && player.Plan != null)
            {
                var line = player.Session.ActiveLine();
                float local = player.Session.shotLocal;
                if (local > 0.7f && local < 1.9f && line != null && line.text == "不许偷看！") sawLine1 = true;
                if (local > 2.1f && local < 2.5f && line == null) sawGap = true;
                if (local > 2.7f && local < 6.5f && line != null && line.text == "等到那一天……我再告诉你。") sawLine2 = true;
            }
            yield return null;
        }
        Assert.IsFalse(FlashbackR6Runtime.IsShowing);
        Assert.IsTrue(sawLine1, "line1");
        Assert.IsTrue(sawGap, "gap between lines");
        Assert.IsTrue(sawLine2, "line2");
        Assert.AreEqual(1, callbacks);
        Assert.AreEqual(FlashbackFinishReason.Completed, doneReason);
        Assert.AreEqual(1, player.Session.finishCount);
        Assert.AreEqual(finishesBefore + 1, FlashbackR6Runtime.ShowFinishes);
        Assert.AreEqual(1f, Time.timeScale, 0.0001f);
        Assert.AreEqual(0, player.LiveTextureCount);
        Assert.AreEqual(1, player.TotalFinished);
        Assert.IsFalse(player.View.Cam.gameObject.activeSelf);
        yield return null;
        yield return null;
        Assert.IsFalse(ArtLoadedAny(), "art textures released");
    }

    [UnityTest]
    public IEnumerator SkipHold_FinishesOnce_AndRestores()
    {
        var options = Inject(0);
        int callbacks = 0;
        FlashbackFinishReason reason = FlashbackFinishReason.None;
        Assert.IsTrue(FlashbackR6Runtime.DebugStartShowcase(4, options, r => { callbacks++; reason = r; }));
        var player = FlashbackR6Runtime.Player;
        float until = Time.realtimeSinceStartup + 3f;
        while (player.Session.elapsed < 0.35f && Time.realtimeSinceStartup < until) yield return null;
        Vector2 skip = player.DebugSkipCenter();
        Assert.Greater(skip.x, 0f);
        player.DebugPointerDown(5, skip);
        yield return new WaitForSecondsRealtime(0.35f);
        Assert.IsTrue(FlashbackR6Runtime.IsShowing, "still holding");
        Assert.IsTrue(player.Session.skipHolding);
        until = Time.realtimeSinceStartup + 2f;
        while (FlashbackR6Runtime.IsShowing && Time.realtimeSinceStartup < until) yield return null;
        Assert.IsFalse(FlashbackR6Runtime.IsShowing);
        Assert.AreEqual(1, callbacks);
        Assert.AreEqual(FlashbackFinishReason.Skipped, reason);
        Assert.AreEqual(1, player.Session.finishCount);
        player.DebugPointerUp(5, skip, false);
        yield return new WaitForSecondsRealtime(0.3f);
        Assert.AreEqual(1, callbacks);
        Assert.AreEqual(1f, Time.timeScale, 0.0001f);
        Assert.AreEqual(0, player.LiveTextureCount);
    }

    [UnityTest]
    public IEnumerator SkipRelease_CancelsWithoutFinishing()
    {
        var options = Inject(0);
        int callbacks = 0;
        Assert.IsTrue(FlashbackR6Runtime.DebugStartShowcase(4, options, r => callbacks++));
        var player = FlashbackR6Runtime.Player;
        while (player.Session.elapsed < 0.25f) yield return null;
        Vector2 skip = player.DebugSkipCenter();
        player.DebugPointerDown(5, skip);
        yield return new WaitForSecondsRealtime(0.4f);
        Assert.IsTrue(player.Session.skipHolding);
        player.DebugPointerUp(5, skip, false);
        yield return new WaitForSecondsRealtime(0.6f);
        Assert.IsTrue(FlashbackR6Runtime.IsShowing);
        Assert.AreEqual(0, callbacks);
        Assert.IsFalse(player.Session.skipHolding);
        Assert.AreEqual(0f, player.Session.skipProgress, 0.0001f);
        player.DebugRequestSkip();
        float until = Time.realtimeSinceStartup + 2f;
        while (FlashbackR6Runtime.IsShowing && Time.realtimeSinceStartup < until) yield return null;
        Assert.AreEqual(1, callbacks);
    }

    [UnityTest]
    public IEnumerator TapPause_Background_AndResume()
    {
        var options = Inject(1);
        Assert.IsTrue(FlashbackR6Runtime.DebugStartShowcase(4, options, null));
        var player = FlashbackR6Runtime.Player;
        while (player.Session.elapsed < 0.3f) yield return null;
        Vector2 center = new Vector2(Screen.width * 0.5f, Screen.height * 0.4f);
        player.DebugPointerDown(1, center);
        yield return new WaitForSecondsRealtime(0.08f);
        player.DebugPointerUp(1, center, false);
        Assert.IsTrue(player.Session.paused);
        float e0 = player.Session.elapsed;
        yield return new WaitForSecondsRealtime(0.4f);
        Assert.AreEqual(e0, player.Session.elapsed, 0.01f);
        Assert.IsTrue(player.Showing);

        player.DebugBackground(true);
        yield return new WaitForSecondsRealtime(0.1f);
        Assert.IsTrue(player.Session.paused);
        player.DebugBackground(false);
        yield return new WaitForSecondsRealtime(0.2f);
        Assert.IsTrue(player.Session.paused, "still paused after foreground");
        Assert.AreEqual(e0, player.Session.elapsed, 0.02f);

        player.DebugPointerDown(1, center);
        yield return new WaitForSecondsRealtime(0.08f);
        player.DebugPointerUp(1, center, false);
        Assert.IsFalse(player.Session.paused);
        yield return new WaitForSecondsRealtime(0.35f);
        Assert.Greater(player.Session.elapsed, e0 + 0.2f);
        player.DebugRequestSkip();
        float until = Time.realtimeSinceStartup + 2f;
        while (FlashbackR6Runtime.IsShowing && Time.realtimeSinceStartup < until) yield return null;
    }

    [UnityTest]
    public IEnumerator MissingArt_AtStart_DoesNotStart()
    {
        var options = Inject(0);
        options.simMissingArt = "D04_01";
        bool called = false;
        bool started = FlashbackR6Runtime.DebugStartShowcase(4, options, r => called = true);
        Assert.IsFalse(started);
        Assert.IsTrue(FlashbackR6Runtime.LastFellBack);
        Assert.IsFalse(called);
        Assert.IsFalse(FlashbackR6Runtime.IsShowing);
        yield return null;
    }

    [UnityTest]
    public IEnumerator MissingArt_MidShow_FallsBack()
    {
        var options = Inject(0);
        options.simMissingArt = "D04_02";
        int callbacks = 0;
        FlashbackFinishReason reason = FlashbackFinishReason.None;
        Assert.IsTrue(FlashbackR6Runtime.DebugStartShowcase(4, options, r => { callbacks++; reason = r; }));
        var player = FlashbackR6Runtime.Player;
        float until = Time.realtimeSinceStartup + 8f;
        while (FlashbackR6Runtime.IsShowing && Time.realtimeSinceStartup < until) yield return null;
        Assert.IsFalse(FlashbackR6Runtime.IsShowing);
        Assert.AreEqual(1, callbacks);
        Assert.AreEqual(FlashbackFinishReason.Fallback, reason);
        Assert.IsTrue(FlashbackR6Runtime.LastFellBack);
        Assert.AreEqual("D04_02", player.LastMissingArt);
        Assert.AreEqual(1f, Time.timeScale, 0.0001f);
        Assert.AreEqual(0, player.LiveTextureCount);
    }

    [UnityTest]
    public IEnumerator MissingAudio_ContinuesSilently()
    {
        var options = Inject(2);
        options.simMissingAudio = "all";
        int callbacks = 0;
        FlashbackFinishReason reason = FlashbackFinishReason.None;
        Assert.IsTrue(FlashbackR6Runtime.DebugStartShowcase(4, options, r => { callbacks++; reason = r; }));
        var player = FlashbackR6Runtime.Player;
        float until = Time.realtimeSinceStartup + 12f;
        while (FlashbackR6Runtime.IsShowing && Time.realtimeSinceStartup < until) yield return null;
        Assert.AreEqual(1, callbacks);
        Assert.AreEqual(FlashbackFinishReason.Completed, reason);
        Assert.Greater(player.AudioEngine.MissingClips.Count, 0);
    }

    [UnityTest]
    public IEnumerator DuplicateTrigger_Ignored_AndFxOffPlays()
    {
        int dupBefore = FlashbackR6Runtime.DuplicateIgnored;
        var options = Inject(2, fx: false);
        Assert.IsTrue(FlashbackR6Runtime.DebugStartShowcase(4, options, null));
        var player = FlashbackR6Runtime.Player;
        yield return null;
        bool second = FlashbackR6Runtime.DebugStartShowcase(4, Inject(0), null);
        Assert.IsFalse(second);
        Assert.AreEqual(dupBefore + 1, FlashbackR6Runtime.DuplicateIgnored);
        Assert.IsTrue(player.Showing);
        Assert.AreEqual(0, player.Session.finishCount);
        yield return new WaitForSecondsRealtime(0.25f);
        player.DebugRequestSkip();
        float until = Time.realtimeSinceStartup + 2f;
        while (FlashbackR6Runtime.IsShowing && Time.realtimeSinceStartup < until) yield return null;
        Assert.AreEqual(1, player.Session.finishCount);
        Assert.AreEqual(1f, Time.timeScale, 0.0001f);
    }

    [UnityTest]
    public IEnumerator ReduceMotion_And_Loop_Restart()
    {
        var options = Inject(0, fx: true, reduceMotion: true);
        options.loop = true;
        Assert.IsTrue(FlashbackR6Runtime.DebugStartShowcase(4, options, null));
        var player = FlashbackR6Runtime.Player;
        Assert.IsNotNull(player);
        int startLoop = player.Session.loops;
        player.DebugRequestSkip();
        float until = Time.realtimeSinceStartup + 2f;
        while (FlashbackR6Runtime.IsShowing && Time.realtimeSinceStartup < until) yield return null;
        Assert.IsFalse(FlashbackR6Runtime.IsShowing);
        Assert.GreaterOrEqual(player.Session.loops, startLoop);
    }
}
