using System.Collections.Generic;
using FlashbackR6;
using NUnit.Framework;
using UnityEngine;

public class FlashbackR6EditTests
{
    private static FlashbackR6DayPlan Plan(int day)
    {
        FlashbackR6Data.ResetCache();
        FlashbackR6DayPlan p;
        Assert.IsTrue(FlashbackR6Data.TryLoadDay(day, out p), "plan day " + day);
        return p;
    }

    [Test]
    public void Timeline_DurationsAndCounts()
    {
        var d4 = Plan(4);
        var d6 = Plan(6);
        var d8 = Plan(8);
        Assert.AreEqual(3, d4.shots.Length);
        Assert.AreEqual(4, d6.shots.Length);
        Assert.AreEqual(5, d8.shots.Length);
        Assert.AreEqual(15f, d4.total, 0.001f);
        Assert.AreEqual(22f, d6.total, 0.001f);
        Assert.AreEqual(28f, d8.total, 0.001f);
        Assert.IsTrue(FlashbackR6Data.Validate(FlashbackR6Data.LoadTimeline(), out string _), "timeline validate");
        Assert.IsFalse(FlashbackR6Data.TryLoadDay(5, out _));
        Assert.IsFalse(FlashbackR6Data.TryLoadDay(10, out _));
    }

    [Test]
    public void AllArt_AndAudioPresent()
    {
        string[] stems =
        {
            "D04_01", "D04_02", "D04_03", "D06_01", "D06_02", "D06_03", "D06_04",
            "D08_01", "D08_02", "D08_03", "D08_04", "D08_05"
        };
        foreach (string stem in stems)
        {
            Texture2D tex = Resources.Load<Texture2D>("FlashbackR6/Art/" + stem);
            Assert.IsNotNull(tex, "art " + stem);
            Assert.Greater(tex.width, 1000, stem);
            Assert.AreEqual(1846f / 852f, tex.width / (float)tex.height, 0.02f, stem);
        }
        string[] audio =
        {
            "amb_cicada", "amb_grass_wind", "foley_pen_wood", "foley_cloth", "foley_window_knock",
            "foley_pen_scratch", "foley_pen_stop", "foley_door_hinge", "foley_curtain", "foley_dry_leaves", "foley_fire_soft"
        };
        foreach (string clip in audio)
            Assert.IsNotNull(Resources.Load<AudioClip>("FlashbackR6/Audio/" + clip), "audio " + clip);
        Assert.IsNotNull(Resources.Load<Texture2D>("Prologue/UI/Paper"), "prologue paper");
        Assert.IsNotNull(Resources.Load<Texture2D>("Prologue/UI/White"), "prologue white");
    }

    [Test]
    public void ZoomCurve_MonotonicAndReduceMotion()
    {
        var p = Plan(4);
        var shot = p.shots[0];
        Assert.AreEqual(1f, FlashbackR6Data.ZoomAt(shot, 0f, false), 0.0001f);
        Assert.AreEqual(shot.zoom, FlashbackR6Data.ZoomAt(shot, shot.seconds, false), 0.0001f);
        float prev = 0f;
        for (int i = 1; i <= 10; i++)
        {
            float z = FlashbackR6Data.ZoomAt(shot, shot.seconds * i / 10f, false);
            Assert.Greater(z, prev);
            prev = z;
        }
        Assert.AreEqual(1f, FlashbackR6Data.ZoomAt(shot, shot.seconds * 0.5f, true), 0.0001f);
        Assert.AreEqual(1f, FlashbackR6Data.ZoomAt(p.shots[2], 3.5f, true), 0.0001f);
        Assert.AreEqual(p.shots[2].zoom, FlashbackR6Data.ZoomAt(p.shots[2], 7f, false), 0.0001f);
    }

    [Test]
    public void FadeCurve_EdgesAndSymmetry()
    {
        Assert.AreEqual(0f, FlashbackR6Data.FadeAlphaAt(0f, 15f), 0.0001f);
        Assert.AreEqual(0f, FlashbackR6Data.FadeAlphaAt(15f, 15f), 0.0001f);
        Assert.AreEqual(1f, FlashbackR6Data.FadeAlphaAt(0.35f, 15f), 0.0001f);
        Assert.AreEqual(1f, FlashbackR6Data.FadeAlphaAt(7.5f, 15f), 0.0001f);
        Assert.AreEqual(1f, FlashbackR6Data.FadeAlphaAt(14.65f, 15f), 0.0001f);
        Assert.AreEqual(0.5f, FlashbackR6Data.FadeAlphaAt(0.175f, 15f), 0.01f);
        Assert.AreEqual(FlashbackR6Data.FadeAlphaAt(0.2f, 15f), FlashbackR6Data.FadeAlphaAt(14.8f, 15f), 0.0001f);
    }

    [Test]
    public void Day6_LinesKeepOnePointOneSecondPause()
    {
        var p = Plan(6);
        Assert.IsNull(p.LineAt(3, 0.79f));
        Assert.AreEqual("不许偷……", p.LineAt(3, 0.8f).text);
        Assert.AreEqual("不许偷……", p.LineAt(3, 2.59f).text);
        Assert.IsNull(p.LineAt(3, 2.6f));
        Assert.IsNull(p.LineAt(3, 3.69f));
        Assert.AreEqual("……你回来啦。", p.LineAt(3, 3.7f).text);
        Assert.AreEqual("……你回来啦。", p.LineAt(3, 6.59f).text);
        Assert.IsNull(p.LineAt(3, 6.6f));
        Assert.AreEqual(1.1f, 3.7f - 2.6f, 0.0001f);
    }

    [Test]
    public void Day4_Day8_LinesRanges()
    {
        var d4 = Plan(4);
        Assert.IsNull(d4.LineAt(0, 1f));
        Assert.IsNull(d4.LineAt(1, 1f));
        Assert.IsNull(d4.LineAt(2, 0.49f));
        Assert.AreEqual("不许偷看！", d4.LineAt(2, 0.5f).text);
        Assert.AreEqual("不许偷看！", d4.LineAt(2, 1.99f).text);
        Assert.IsNull(d4.LineAt(2, 2.0f));
        Assert.IsNull(d4.LineAt(2, 2.59f));
        Assert.AreEqual("等到那一天……我再告诉你。", d4.LineAt(2, 2.6f).text);
        Assert.IsNull(d4.LineAt(2, 6.6f));

        var d8 = Plan(8);
        Assert.IsNull(d8.LineAt(3, 0.49f));
        Assert.AreEqual("……原来，真的可以啊。", d8.LineAt(3, 0.5f).text);
        Assert.IsNull(d8.LineAt(3, 3.3f));
        Assert.IsNull(d8.LineAt(3, 4.59f));
        Assert.AreEqual("那就好。", d8.LineAt(3, 4.6f).text);
        Assert.IsNull(d8.LineAt(3, 6.6f));
    }

    [Test]
    public void DialogueShots_AndDissolve()
    {
        Assert.IsTrue(FlashbackR6Data.IsDialogueShot("Art/D04_03.png"));
        Assert.IsTrue(FlashbackR6Data.IsDialogueShot("Art/D06_04.png"));
        Assert.IsTrue(FlashbackR6Data.IsDialogueShot("Art/D08_04.png"));
        Assert.IsFalse(FlashbackR6Data.IsDialogueShot("Art/D04_01.png"));
        Assert.IsTrue(FlashbackR6Data.IsDissolveInto(8, 2));
        Assert.IsFalse(FlashbackR6Data.IsDissolveInto(8, 3));
        Assert.IsFalse(FlashbackR6Data.IsDissolveInto(4, 2));
        Assert.IsTrue(FlashbackR6Data.LookFor("Art/D08_03.png").glow.on);
        Assert.IsFalse(FlashbackR6Data.LookFor("Art/D08_02.png").glow.on);
    }

    private static void AssertCues(FlashbackR6DayPlan p, float[] expected)
    {
        var s = new FlashbackR6Session();
        var cues = new List<float>();
        var shots = new List<int>();
        int finishes = 0;
        FlashbackFinishReason finishReason = FlashbackFinishReason.None;
        s.Begin(p, new FlashbackR6Options());
        s.OnCue += i => cues.Add(s.elapsed);
        s.OnShotChanged += (a, b) => shots.Add(b);
        s.OnFinish += r => { finishes++; finishReason = r; };
        const float dt = 1f / 240f;
        int guard = 0;
        while (!s.finished && guard++ < 20000) s.Tick(dt);
        Assert.IsTrue(s.finished, "finished");
        Assert.AreEqual(FlashbackFinishReason.Completed, s.finishReason);
        Assert.AreEqual(FlashbackFinishReason.Completed, finishReason);
        Assert.AreEqual(1, finishes);
        Assert.AreEqual(1, s.finishCount);
        Assert.AreEqual(p.total, s.elapsed, 0.001f);
        Assert.AreEqual(expected.Length, cues.Count, "cue count");
        for (int i = 0; i < expected.Length; i++)
            Assert.Less(Mathf.Abs(cues[i] - expected[i]), dt + 0.0005f, "cue " + i);
        Assert.AreEqual(p.shots.Length - 1, shots.Count);
        for (int i = 0; i < shots.Count; i++) Assert.AreEqual(i + 1, shots[i]);
    }

    [Test]
    public void Session_Day4_CuesAndCompletion()
    {
        AssertCues(Plan(4), new[] { 0.40f, 4.12f, 8.05f });
    }

    [Test]
    public void Session_Day6_CuesAndCompletion()
    {
        AssertCues(Plan(6), new[] { 0.60f, 5.45f, 11.20f, 15.25f });
    }

    [Test]
    public void Session_Day8_CuesAndCompletion()
    {
        AssertCues(Plan(8), new[] { 0.40f, 6.60f, 11.40f, 16.10f, 23.15f });
    }

    [Test]
    public void Session_SkipHold_FinishesOnce()
    {
        var p = Plan(4);
        var s = new FlashbackR6Session();
        s.Begin(p, new FlashbackR6Options());
        s.skipRect = new Rect(800f, 900f, 250f, 130f);
        var pos = new Vector2(900f, 960f);
        int finishes = 0;
        s.OnFinish += r => finishes++;
        s.PointerDown(7, pos);
        s.Tick(0.5f);
        Assert.IsTrue(s.skipHolding);
        Assert.IsFalse(s.finished);
        Assert.AreEqual(0.5f / 0.8f, s.skipProgress, 0.001f);
        s.Tick(0.29f);
        Assert.IsFalse(s.finished);
        s.Tick(0.02f);
        Assert.IsTrue(s.finished);
        Assert.AreEqual(FlashbackFinishReason.Skipped, s.finishReason);
        Assert.AreEqual(1, finishes);
        s.PointerUp(7, pos, false);
        s.Tick(1f);
        Assert.AreEqual(1, s.finishCount);
        Assert.AreEqual(1, finishes);
    }

    [Test]
    public void Session_SkipCancel_ReleaseAndSlideOut()
    {
        var p = Plan(4);
        var s = new FlashbackR6Session();
        s.Begin(p, new FlashbackR6Options());
        s.skipRect = new Rect(800f, 900f, 250f, 130f);
        var pos = new Vector2(900f, 960f);
        s.PointerDown(1, pos);
        s.Tick(0.4f);
        s.PointerUp(1, pos, false);
        Assert.IsFalse(s.finished);
        Assert.IsFalse(s.skipHolding);
        Assert.AreEqual(0f, s.skipProgress);
        s.Tick(0.2f);
        Assert.Less(s.skipProgress, 0.001f);

        s.PointerDown(2, pos);
        s.Tick(0.3f);
        s.PointerMove(2, new Vector2(50f, 50f));
        Assert.IsTrue(s.skipCanceled);
        Assert.IsFalse(s.skipHolding);
        s.Tick(0.05f);
        s.PointerMove(2, pos);
        s.Tick(0.6f);
        Assert.IsFalse(s.finished);
        Assert.AreEqual(0f, s.skipProgress);
    }

    [Test]
    public void Session_TapPausesAndResumes()
    {
        var p = Plan(4);
        var s = new FlashbackR6Session();
        s.Begin(p, new FlashbackR6Options());
        s.skipRect = new Rect(800f, 900f, 250f, 130f);
        var center = new Vector2(900f, 400f);
        s.PointerDown(1, center);
        s.Tick(0.1f);
        s.PointerUp(1, center, false);
        Assert.IsTrue(s.paused);
        Assert.AreEqual(1, s.tapToggles);
        float e0 = s.elapsed;
        s.Tick(2f);
        Assert.AreEqual(e0, s.elapsed, 0.0001f);
        s.PointerDown(1, center);
        s.Tick(0.05f);
        s.PointerUp(1, center, false);
        Assert.IsFalse(s.paused);
        s.Tick(0.5f);
        Assert.AreEqual(e0 + 0.5f, s.elapsed, 0.001f);
    }

    [Test]
    public void Session_DragDoesNotTogglePause()
    {
        var p = Plan(4);
        var s = new FlashbackR6Session();
        s.Begin(p, new FlashbackR6Options());
        s.skipRect = new Rect(800f, 900f, 250f, 130f);
        s.PointerDown(1, new Vector2(900f, 400f));
        s.Tick(0.1f);
        s.PointerMove(1, new Vector2(980f, 400f));
        s.PointerUp(1, new Vector2(980f, 400f), false);
        Assert.IsFalse(s.paused);
        Assert.AreEqual(0, s.tapToggles);
    }

    [Test]
    public void Session_RapidTaps_ToggleWithoutFinish()
    {
        var p = Plan(4);
        var s = new FlashbackR6Session();
        s.Begin(p, new FlashbackR6Options());
        s.skipRect = new Rect(800f, 900f, 250f, 130f);
        var center = new Vector2(900f, 400f);
        for (int i = 0; i < 5; i++)
        {
            s.PointerDown(1, center);
            s.Tick(0.04f);
            s.PointerUp(1, center, false);
        }
        Assert.AreEqual(5, s.tapToggles);
        Assert.IsTrue(s.paused);
        Assert.IsFalse(s.finished);
        Assert.AreEqual(0, s.finishCount);
    }

    [Test]
    public void Session_BackgroundPause_NeedsTapToResume()
    {
        var p = Plan(4);
        var s = new FlashbackR6Session();
        s.Begin(p, new FlashbackR6Options());
        s.OnBackground(true);
        Assert.IsTrue(s.paused);
        Assert.IsTrue(s.pausedByBackground);
        s.Tick(1f);
        float e0 = s.elapsed;
        s.OnForeground();
        s.Tick(1f);
        Assert.IsTrue(s.paused);
        Assert.AreEqual(e0, s.elapsed, 0.0001f);
        Assert.AreEqual(2, s.backgroundEvents);
        var center = new Vector2(900f, 400f);
        s.PointerDown(1, center);
        s.Tick(0.05f);
        s.PointerUp(1, center, false);
        Assert.IsFalse(s.paused);
        Assert.IsFalse(s.pausedByBackground);
        s.Tick(0.5f);
        Assert.Greater(s.elapsed, e0 + 0.4f);
    }

    [Test]
    public void Session_DuplicateFinish_CountsOnce()
    {
        var p = Plan(4);
        var s = new FlashbackR6Session();
        s.Begin(p, new FlashbackR6Options());
        int events = 0;
        s.OnFinish += r => events++;
        s.RequestSkip();
        s.RequestSkip();
        s.RequestFinish(FlashbackFinishReason.Completed);
        s.Tick(1f);
        Assert.AreEqual(1, events);
        Assert.AreEqual(1, s.finishCount);
        Assert.AreEqual(FlashbackFinishReason.Skipped, s.finishReason);
    }

    [Test]
    public void Session_Loop_WrapsAndFiresCuesAgain()
    {
        var p = Plan(4);
        var s = new FlashbackR6Session();
        var opts = new FlashbackR6Options { loop = true };
        var cues = new List<int>();
        int loops = 0;
        s.Begin(p, opts);
        s.OnCue += i => cues.Add(i);
        s.OnLoop += () => loops++;
        s.Tick(4.2f);
        CollectionAssert.AreEqual(new[] { 0, 1 }, cues);
        s.Tick(15f);
        Assert.AreEqual(1, s.loops);
        Assert.AreEqual(1, loops);
        Assert.IsFalse(s.finished);
        Assert.AreEqual(1, s.shotIndex);
        Assert.AreEqual(4.2f, s.elapsed, 0.001f);
        CollectionAssert.AreEqual(new[] { 0, 1, 0, 1 }, cues);
    }

    [Test]
    public void Session_StartShot_SkipsEarlierCues()
    {
        var p = Plan(4);
        var s = new FlashbackR6Session();
        var opts = new FlashbackR6Options { startShot = 2 };
        var cues = new List<int>();
        s.Begin(p, opts);
        s.OnCue += i => cues.Add(i);
        Assert.AreEqual(2, s.shotIndex);
        Assert.AreEqual(8f, s.elapsed, 0.001f);
        s.Tick(0.5f);
        CollectionAssert.AreEqual(new[] { 2 }, cues);
        Assert.AreEqual("不许偷看！", s.ActiveLine().text);
    }

    [Test]
    public void Session_SkipProgressWorksWhilePaused()
    {
        var p = Plan(4);
        var s = new FlashbackR6Session();
        s.Begin(p, new FlashbackR6Options());
        s.skipRect = new Rect(800f, 900f, 250f, 130f);
        s.OnBackground(true);
        s.PointerDown(1, new Vector2(900f, 960f));
        s.Tick(0.85f);
        Assert.IsTrue(s.finished);
        Assert.AreEqual(FlashbackFinishReason.Skipped, s.finishReason);
    }

    [Test]
    public void Options_MissingMatchers()
    {
        var o = new FlashbackR6Options { simMissingArt = "D06_03", simMissingAudio = "D04_03,foley_pen_stop" };
        Assert.IsTrue(o.ArtMissing("D06_03"));
        Assert.IsTrue(o.ArtMissing("Art/D06_03"));
        Assert.IsFalse(o.ArtMissing("D06_04"));
        Assert.IsTrue(o.AudioMissing("", "foley_pen_stop"));
        Assert.IsTrue(o.AudioMissing("D04_03", "x"));
        Assert.IsFalse(o.AudioMissing("D04_01", "foley_cloth"));
        var all = new FlashbackR6Options { simMissingArt = "all", simMissingAudio = "all" };
        Assert.IsTrue(all.ArtMissing("D08_05"));
        Assert.IsTrue(all.AudioMissing("", "amb_cicada"));
        Assert.IsTrue(new FlashbackR6Options().fxZoom && new FlashbackR6Options().fxLight
            && new FlashbackR6Options().fxParticles && new FlashbackR6Options().fxDissolve);
    }

    [Test]
    public void Layout_DialogueSubtitle_AvoidsProtectedAreas()
    {
        const float aspect = 1846f / 852f;
        float[][] screens =
        {
            new[] { 1920f, 1080f }, new[] { 2340f, 1080f }, new[] { 2400f, 1080f },
            new[] { 2560f, 1080f }, new[] { 1440f, 1080f }
        };
        string[] files = { "Art/D04_03.png", "Art/D06_04.png", "Art/D08_04.png" };
        foreach (float[] sc in screens)
        {
            float W = sc[0], H = sc[1];
            float u = Mathf.Min(H / 1080f, W / 1920f);
            float fitW, fitH;
            if (W / H > aspect) { fitH = H; fitW = H * aspect; }
            else { fitW = W; fitH = W / aspect; }
            float vx0 = (W - fitW) * 0.5f;
            float vy0 = (H - fitH) * 0.5f;
            foreach (string file in files)
            {
                FlashbackSubtitleSlot slot = FlashbackR6Data.LookFor(file).slot;
                Rect visual;
                if (slot == FlashbackSubtitleSlot.Left)
                {
                    float s = 0.92f * u;
                    float yTop = H - (18f * u + 202f * s);
                    float x = 20f * u;
                    visual = Rect.MinMaxRect(x, yTop - 38.4f * s, x + 800f * s, yTop + 215f * s);
                }
                else
                {
                    float s = 0.86f * u;
                    float yTop = H - (18f * u + 253f * s);
                    float x = slot == FlashbackSubtitleSlot.Right ? W - 20f * u - 1000f * s : (W - 1000f * s) * 0.5f;
                    visual = Rect.MinMaxRect(x, yTop - 48f * s, x + 1000f * s, yTop + 269f * s);
                }
                Assert.GreaterOrEqual(visual.xMin, 0f, file + " " + W + "x" + H);
                Assert.LessOrEqual(visual.xMax, W, file + " " + W + "x" + H);
                Assert.GreaterOrEqual(visual.yMin, 0f, file + " " + W + "x" + H);
                Assert.LessOrEqual(visual.yMax, H, file + " " + W + "x" + H);
                Rect[] protectedRects = FlashbackR6Data.ProtectedRects(file);
                Assert.Greater(protectedRects.Length, 0, "protected " + file);
                foreach (Rect pr in protectedRects)
                {
                    Rect img = Rect.MinMaxRect(vx0 + pr.xMin * fitW, vy0 + pr.yMin * fitH,
                        vx0 + pr.xMax * fitW, vy0 + pr.yMax * fitH);
                    Assert.IsFalse(visual.Overlaps(img),
                        file + " " + W + "x" + H + " subtitle " + visual + " overlaps " + img);
                }
            }
        }
    }
}
