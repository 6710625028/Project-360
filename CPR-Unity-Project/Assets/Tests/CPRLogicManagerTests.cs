using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Unit tests for CPRLogicManager.
/// Covers: peak/recoil compression detection, BPM rate calculation,
/// pause detection/penalty, and overall score calculation —
/// all driven by fed-in mock sensor samples (no hardware needed).
/// </summary>
public class CPRLogicManagerTests
{
    private GameObject testObject;
    private CPRLogicManager manager;
    private const float GoodDepth = 5.5f / 7f;   // 5.5 cm on the 0..1 (= 0..7 cm) scale
    private const float ShallowDepth = 2f / 7f;  // 2 cm

    [SetUp]
    public void SetUp()
    {
        testObject = new GameObject("TestCPRManager");
        manager = testObject.AddComponent<CPRLogicManager>();
        manager.currentState = CPRLogicManager.ScenarioState.Compressions;
        manager.ResetCompressionStats();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(testObject);
    }

    // -----------------------------------------------------------
    // Helper: simulate one full compression cycle
    // (goes from baseline -> peak depth -> back to baseline)
    // -----------------------------------------------------------
    private void SimulateCompression(CPRLogicManager mgr, float peakDepth, float timestamp)
    {
        mgr.ProcessSensorSample(peakDepth, timestamp);
        mgr.ProcessSensorSample(0f, timestamp + 0.01f);   // starts the release
        mgr.ProcessSensorSample(0f, timestamp + 0.02f);   // full recoil -> counted
    }

    // -----------------------------------------------------------
    // PEAK & RECOIL DETECTION
    // -----------------------------------------------------------
    [Test]
    public void Compression_WithFullRecoil_IsCounted()
    {
        SimulateCompression(manager, GoodDepth, 1.0f);

        var summary = manager.GetSummary();
        Assert.AreEqual(1, summary.totalCompressions,
            "A single compression with full recoil should register exactly once.");
    }

    [Test]
    public void Compression_BelowPeakThreshold_IsNotCounted()
    {
        manager.ProcessSensorSample(0.1f, 1.0f);
        manager.ProcessSensorSample(0f, 1.1f);

        var summary = manager.GetSummary();
        Assert.AreEqual(0, summary.totalCompressions,
            "A press that never crosses peakThreshold should not count as a compression.");
    }

    [Test]
    public void Compression_WithoutFullRecoil_IsNotCountedUntilRecoil()
    {
        manager.ProcessSensorSample(GoodDepth, 1.0f);
        manager.ProcessSensorSample(0.5f, 1.1f);

        var summary = manager.GetSummary();
        Assert.AreEqual(0, summary.totalCompressions,
            "Compression should not be counted until it fully recoils to baseline.");

        manager.ProcessSensorSample(0f, 1.2f);
        manager.ProcessSensorSample(0f, 1.3f);
        summary = manager.GetSummary();
        Assert.AreEqual(1, summary.totalCompressions,
            "Compression should be counted once it recoils past the threshold.");
    }

    // -----------------------------------------------------------
    // RATE (BPM) CALCULATION
    // -----------------------------------------------------------
    [Test]
    public void Bpm_CalculatedFromEvenlySpacedCompressions_MatchesExpectedRate()
    {
        float interval = 60f / 110f;
        float t = 0f;

        for (int i = 0; i < 5; i++)
        {
            SimulateCompression(manager, GoodDepth, t);
            t += interval;
        }

        Assert.AreEqual(110f, manager.CurrentBpm, 1.0f,
            "Calculated BPM should closely match the simulated compression rate.");
    }

    [Test]
    public void Bpm_TooSlow_IsNotCountedAsGoodRate()
    {
        float t = 0f;
        for (int i = 0; i < 4; i++)
        {
            SimulateCompression(manager, GoodDepth, t);
            t += 1.0f;
        }

        Assert.Less(manager.CurrentBpm, manager.targetBpmMin,
            "A slow compression rate should fall below the minimum target BPM.");
    }

    [Test]
    public void Bpm_IsZeroUntilTwoPresses()
    {
        SimulateCompression(manager, GoodDepth, 1f);
        Assert.AreEqual(0f, manager.CurrentBpm, "One press has no interval to measure.");
    }

    [Test]
    public void Bpm_AfterPause_DoesNotCountThePauseAsAnInterval()
    {
        float interval = 60f / 110f, t = 0f;
        for (int i = 0; i < 6; i++) { SimulateCompression(manager, GoodDepth, t); t += interval; }
        manager.Tick(t + 10f, 0.1f); // 10 s stop -> pause
        t += 10f;
        for (int i = 0; i < 3; i++) { SimulateCompression(manager, GoodDepth, t); t += interval; }

        Assert.AreEqual(110f, manager.CurrentBpm, 1f);
        Assert.AreEqual(7, manager.GetSummary().goodRateCompressions,
            "The 7 presses with an interval before them are good rate; the first of each run has none to judge.");
        Assert.AreEqual(100f, manager.GetSummary().ratePercentage, 0.01f,
            "The pause is penalised once, as a pause, not again as bad rate.");
    }

    [Test]
    public void SlowPressesWithPausesBetween_AreNotShownAsGoodRate()
    {
        // one press every 3 s: every gap is a pause, so no press ever has a rate to judge
        for (int i = 0; i < 5; i++)
        {
            SimulateCompression(manager, GoodDepth, i * 3f);
            manager.Tick(i * 3f + 2.5f, 0.1f);
        }
        Assert.AreEqual(0f, manager.GetSummary().ratePercentage,
            "Pressing every 3 s is far too slow and must not show as 100% correct rate.");
    }

    // -----------------------------------------------------------
    // PAUSE DETECTION
    // -----------------------------------------------------------
    [Test]
    public void Pause_IsCountedOncePerStop()
    {
        SimulateCompression(manager, GoodDepth, 0f);
        manager.Tick(5f, 0.1f);
        manager.Tick(10f, 0.1f);
        Assert.AreEqual(1, manager.GetSummary().pauseCount, "One long stop is one pause.");

        SimulateCompression(manager, GoodDepth, 11f);
        manager.Tick(20f, 0.1f);
        Assert.AreEqual(2, manager.GetSummary().pauseCount, "Pressing again then stopping is a second pause.");
    }

    // -----------------------------------------------------------
    // SCORE CALCULATION
    // -----------------------------------------------------------
    [Test]
    public void Score_WithGoodDepthAndRate_StaysHigh()
    {
        float interval = 60f / 110f;
        float t = 0f;

        for (int i = 0; i < 6; i++)
        {
            SimulateCompression(manager, GoodDepth, t);
            t += interval;
        }

        Assert.GreaterOrEqual(manager.score, 90f,
            "Consistently good depth and rate should keep the score high.");
    }

    [Test]
    public void Score_WithBadDepth_IsLowerThanGoodDepth()
    {
        float interval = 60f / 110f;

        float t = 0f;
        for (int i = 0; i < 6; i++)
        {
            SimulateCompression(manager, GoodDepth, t);
            t += interval;
        }
        float goodDepthScore = manager.score;

        manager.ResetCompressionStats();
        t = 0f;
        for (int i = 0; i < 6; i++)
        {
            SimulateCompression(manager, ShallowDepth, t);
            t += interval;
        }

        Assert.LessOrEqual(manager.score, goodDepthScore,
            "Shallow (bad-depth) compressions should not score higher than good-depth compressions.");
    }

    [Test]
    public void Score_NeverGoesBelowZero()
    {
        float t = 0f;
        for (int i = 0; i < 30; i++)   // 30 stops x 5 points would be -150
        {
            SimulateCompression(manager, GoodDepth, t);
            t += 3f;
            manager.Tick(t, 0.1f);
        }
        Assert.GreaterOrEqual(manager.GetSummary().finalScore, 0f);
    }

    // -----------------------------------------------------------
    // AUDIT FIXES
    // -----------------------------------------------------------
    [Test]
    public void NoCompressions_ScoreIsZero()
    {
        manager.Tick(1f, 1f);
        Assert.AreEqual(0f, manager.GetSummary().finalScore);
    }

    [Test]
    public void ShallowPress_IsCountedAsBadDepth()
    {
        SimulateCompression(manager, ShallowDepth, 0f);
        var s = manager.GetSummary();
        Assert.AreEqual(1, s.totalCompressions, "A 2 cm press is a compression, just too shallow.");
        Assert.AreEqual(0f, s.depthPercentage);
    }

    [Test]
    public void HoldingBelowThreshold_IsNotACompression()
    {
        for (int i = 0; i < 50; i++) manager.ProcessSensorSample(0.1f, i * 0.02f);
        Assert.AreEqual(0, manager.GetSummary().totalCompressions);
    }

    [Test]
    public void SamplesOutsideCompressions_AreIgnored()
    {
        manager.AdvanceState(); // Compressions -> Summary
        SimulateCompression(manager, GoodDepth, 5f);
        Assert.AreEqual(0, manager.GetSummary().totalCompressions);
    }

    [Test]
    public void Ccf_IsFullDuringSteadyCompressions()
    {
        float t = 0f, step = 0.02f, interval = 60f / 110f;
        for (int i = 0; i < 20; i++)
        {
            SimulateCompression(manager, GoodDepth, t);
            for (float k = 0f; k < interval; k += step) manager.Tick(t + k, step);
            t += interval;
        }
        Assert.GreaterOrEqual(manager.CurrentCCF, 95f);
    }

    [Test]
    public void Ccf_StopsCountingWhenSamplesStopMidPress()
    {
        SimulateCompression(manager, GoodDepth, 0f);
        manager.ProcessSensorSample(GoodDepth, 0.5f);   // pressed, then the sensor goes silent
        for (float t = 0f; t < 10f; t += 0.1f) manager.Tick(t, 0.1f);
        Assert.Less(manager.CurrentCCF, 50f, "10 s with no new press is mostly pause, not compression time.");
    }

    [Test]
    public void CycleEnds_AfterDuration()
    {
        manager.Tick(1f, manager.cprCycleDuration + 0.1f);
        Assert.AreEqual(CPRLogicManager.ScenarioState.Summary, manager.currentState);
    }

    [Test]
    public void Restart_ResetsEverything()
    {
        SimulateCompression(manager, GoodDepth, 0f);
        manager.Tick(5f, 0.1f);
        manager.ResetCompressionStats();
        var s = manager.GetSummary();
        Assert.AreEqual(0, s.totalCompressions);
        Assert.AreEqual(0f, s.finalScore);
        Assert.AreEqual(0, s.pauseCount);
    }
}
