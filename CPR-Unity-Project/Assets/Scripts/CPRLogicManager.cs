using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// CPR Logic, International Metrics & Assessment Engine
/// Tracks: Peak/Recoil, BPM, 2-Minute Cycle Timer, CCF (Chest Compression Fraction),
/// Pause Penalties, and Percentage-based Performance Summary.
/// </summary>
public class CPRLogicManager : MonoBehaviour
{
    // ---------------------------------------------------------------
    // SCENARIO STATE MACHINE
    // ---------------------------------------------------------------
    public enum ScenarioState
    {
        FindScene,         // 1. พบเหตุ
        CheckBreathing,    // 2. ตรวจการหายใจ
        Call1669,          // 3. เรียก 1669
        HandTrackingSetup, // 4. แจ้งปิด Controller PICO 4 เพื่อใช้งาน Hand Tracking
        Compressions,      // 5. เริ่มกดหน้าอก (ทดสอบและคิดคะแนน)
        Summary            // 6. สรุปคะแนน
    }

    [Header("State")]
    public ScenarioState currentState = ScenarioState.FindScene;

    // ---------------------------------------------------------------
    // 2-MINUTE CYCLE & CCF (International Standard)
    // ---------------------------------------------------------------
    [Header("CPR Cycle & CCF Standards")]
    [Tooltip("Standard CPR cycle duration in seconds (Default 120s = 2 minutes).")]
    public float cprCycleDuration = 120f;
    public float TimeRemaining { get; private set; } = 120f;
    public float TotalSessionTime { get; private set; } = 0f;
    public float ActiveCompressionTime { get; private set; } = 0f;
    public float PracticeElapsedTime { get; private set; } = 0f;
    public float ActiveGraphElapsedTime => (currentState == ScenarioState.Compressions) ? TotalSessionTime : PracticeElapsedTime;

    // CCF: Chest Compression Fraction (% of time compressions are actively performed)
    public float CurrentCCF => (TotalSessionTime > 0.1f) 
        ? Mathf.Clamp((ActiveCompressionTime / TotalSessionTime) * 100f, 0f, 100f) 
        : 0f;

    // ---------------------------------------------------------------
    // COMPRESSION DETECTION (Peak & Recoil)
    // ---------------------------------------------------------------
    [Header("Compression Detection")]
    public float peakThreshold = 0.12f;
    public float recoilThreshold = 0.08f;

    private float baseline = 0f;
    private float rawBaseline = 0f;
    private float lastRawNormalizedDepth = 0f;
    private float currentSampleDepth = 0f;
    private float lastSampleTimestamp = 0f;

    public float HardwareBaseline => rawBaseline;

    public float ApplyHardwareBaseline(float rawNormalized)
    {
        float clamped = Mathf.Clamp01(rawNormalized);
        lastRawNormalizedDepth = clamped;
        // หากบอร์ด ESP32 รีเซ็ต baseline บนตัวมันเองจนค่าที่ส่งกลับมาต่ำกว่าค่าชดเชยเดิม ให้ปรับลงตามอัตโนมัติ
        if (clamped < rawBaseline)
            rawBaseline = clamped;
        return Mathf.Clamp01(clamped - rawBaseline);
    }

    public void CalibrateHardwareBaseline(float? currentRawNormalized = null)
    {
        rawBaseline = Mathf.Clamp01(currentRawNormalized ?? lastRawNormalizedDepth);
        currentSampleDepth = 0f;
    }

    // ---------------------------------------------------------------
    // RATE (BPM) & PAUSE DETECTION
    // ---------------------------------------------------------------
    [Header("Rate & Pause")]
    public float targetBpmMin = 100f;
    public float targetBpmMax = 120f;
    public float pauseThresholdSeconds = 2f;
    public float pausePenalty = 5f;

    public float CurrentBpm { get; private set; } = 0f;

    // สถานะย่อยของวงรอบการกด: พัก (Idle) -> กำลังกดลง (Pressing) -> กำลังผ่อนมือขึ้น (Releasing)
    private enum CompressionCyclePhase { Idle, Pressing, Releasing }

    private sealed class StrokeTracker
    {
        public CompressionCyclePhase phase = CompressionCyclePhase.Idle;
        public float peakDepth = 0f;
        public float lowestRecoilDepth = 999f;
        public float strokeStartTime = -999f;
        public float lastCompressionTime = -999f;
        public bool appliedProvisionalShallowPenalty = false;
        public readonly List<float> compressionTimestamps = new List<float>();

        public void Reset()
        {
            phase = CompressionCyclePhase.Idle;
            peakDepth = 0f;
            lowestRecoilDepth = 999f;
            strokeStartTime = -999f;
            lastCompressionTime = -999f;
            appliedProvisionalShallowPenalty = false;
            compressionTimestamps.Clear();
        }
    }

    private readonly StrokeTracker testTracker = new StrokeTracker();
    private readonly StrokeTracker practiceTracker = new StrokeTracker();
    private bool practiceHasStarted = false;

    // ---------------------------------------------------------------
    // SCORING & METRICS (Standard 5.0 - 6.0 cm)
    // ---------------------------------------------------------------
    [Header("Scoring")]
    public float score = 100f;
    private int totalCompressions = 0;
    private int goodDepthCompressions = 0;
    private int tooShallowCompressions = 0;
    private int tooDeepCompressions = 0;
    private int goodRateCompressions = 0;
    private int fullRecoilCount = 0;
    private int pauseCount = 0;
    private float totalDepthCmSum = 0f;
    private float measuredBpmSum = 0f;
    private int measuredBpmCount = 0;

    public float goodDepthMin = 0.71f; // 5.0 cm / 7.0 cm
    public float goodDepthMax = 0.86f; // 6.0 cm / 7.0 cm


    [Header("ThingsBoard IoT Sync")]
    public bool enableThingsBoard = true;
    private float tbTimer = 0f;
    private float lastTbSampleTime = -1f;
    private const float TB_SEND_RATE = 0.03f;       // เก็บ sample คลื่นทุก ~30 ms (~33 Hz) ให้ละเอียดตรงกับกราฟ Unity
    private const float TB_IDLE_SYNC_RATE = 0.25f; // ส่งค่าคงตัว/pause ต่อเนื่องทุก 0.25 วินาทีเมื่อหยุดกด


    // ---------------------------------------------------------------
    // EVENTS
    // ---------------------------------------------------------------
    public System.Action<int> OnCompressionDetected;
    public System.Action<float> OnPauseDetected;
    public System.Action<float> OnScoreUpdated;
    public System.Action<ScenarioState> OnStateChanged;
    public System.Action OnStatsReset;

    void Update()
    {
        if (currentState == ScenarioState.Compressions)
        {
            UpdateCycleTimers();
            CheckForTestPause();
            SyncToThingsBoard();
        }
        else
        {
            if (practiceHasStarted)
                PracticeElapsedTime += Time.deltaTime;

            CheckForPracticePause();
        }
    }

    private void UpdateCycleTimers()
    {
        TotalSessionTime += Time.deltaTime;
        TimeRemaining = Mathf.Max(0f, cprCycleDuration - TotalSessionTime);

        // If sensor is depressed beyond recoil threshold, count as active compression time
        if (currentSampleDepth > recoilThreshold || testTracker.phase != CompressionCyclePhase.Idle)
        {
            ActiveCompressionTime += Time.deltaTime;
        }

        // Auto-advance to Summary when the 2-minute cycle completes
        if (TimeRemaining <= 0f)
        {
            AdvanceState();
        }
    }

    public void ProcessSensorSample(float normalizedPressure, float timestamp)
    {
        bool isTestPhase = currentState == ScenarioState.Compressions;
        if (!isTestPhase && !practiceHasStarted)
            practiceHasStarted = true;

        StrokeTracker tracker = isTestPhase ? testTracker : practiceTracker;
        ProcessStrokeSample(tracker, normalizedPressure, timestamp, isTestPhase);
    }

    private void ProcessStrokeSample(StrokeTracker tracker, float normalizedPressure, float timestamp, bool countTowardScore)
    {
        currentSampleDepth = normalizedPressure;
        lastSampleTimestamp = timestamp;
        float delta = normalizedPressure - baseline;

        if (countTowardScore && (lastTbSampleTime < 0f || (timestamp - lastTbSampleTime) >= TB_SEND_RATE))
        {
            PushCurrentMetricsToThingsBoard(timestamp);
        }

        switch (tracker.phase)
        {
            case CompressionCyclePhase.Idle:
                // ตรวจจับทันทีเมื่อกราฟเริ่มยกตัวข้ามระดับ baseline + threshold
                if (delta >= peakThreshold)
                {
                    StartPressingStroke(tracker, delta, timestamp, countTowardScore);
                }
                break;

            case CompressionCyclePhase.Pressing:
                // ติดตามหาจุดกดที่ลึกที่สุด (Peak) และอัปเดตคะแนน/BPM โดยไม่กระตุกระหว่างไต่ขึ้นเกณฑ์ปกติ
                if (delta > tracker.peakDepth)
                {
                    tracker.peakDepth = delta;
                    if (countTowardScore && tracker.peakDepth >= goodDepthMin)
                    {
                        UpdateLiveScorePreview();
                    }
                }
                // เมื่อความลึกเริ่มลดลงจากจุดยอดเกิน 0.04 (เริ่มเข้าสู่ช่วงผ่อนมือ/คืนตัว)
                else if (delta < tracker.peakDepth - 0.04f)
                {
                    tracker.phase = CompressionCyclePhase.Releasing;
                    tracker.lowestRecoilDepth = delta;
                    if (countTowardScore && tracker.peakDepth < goodDepthMin && !tracker.appliedProvisionalShallowPenalty)
                    {
                        tracker.appliedProvisionalShallowPenalty = true;
                        UpdateLiveScorePreview();
                    }
                }
                else if (countTowardScore
                         && tracker.peakDepth < goodDepthMin
                         && !tracker.appliedProvisionalShallowPenalty
                         && (timestamp - tracker.strokeStartTime) >= 0.25f)
                {
                    // ถ้ากดค้างอยู่ระดับตื้นเกินจังหวะไต่ขึ้นปกติ ให้อัปเดตคะแนนตื้นทันที
                    tracker.appliedProvisionalShallowPenalty = true;
                    UpdateLiveScorePreview();
                }
                break;

            case CompressionCyclePhase.Releasing:
                // ติดตามหาจุดที่ผ่อนมือคืนตัวขึ้นมาได้ต่ำที่สุด
                if (delta < tracker.lowestRecoilDepth)
                {
                    tracker.lowestRecoilDepth = delta;
                }

                // กรณีที่ 1: ปล่อยมือคืนตัวสุดตามเกณฑ์ (Full Recoil สมบูรณ์)
                if (delta <= recoilThreshold)
                {
                    CompleteStroke(tracker, tracker.peakDepth, tracker.strokeStartTime, timestamp, fullRecoil: true, countTowardScore: countTowardScore);
                    tracker.phase = CompressionCyclePhase.Idle;
                    tracker.peakDepth = 0f;
                }
                // กรณีที่ 2: คืนตัวไม่สุดแล้วออกแรงกดซ้ำ (Rebound >= 0.05) อัปเดตต่อเนื่องทันที
                else if (delta - tracker.lowestRecoilDepth > 0.05f && tracker.peakDepth >= peakThreshold)
                {
                    CompleteStroke(tracker, tracker.peakDepth, tracker.strokeStartTime, timestamp, fullRecoil: false, countTowardScore: countTowardScore);
                    StartPressingStroke(tracker, delta, timestamp, countTowardScore);
                }
                break;
        }
    }

    private void StartPressingStroke(StrokeTracker tracker, float delta, float timestamp, bool countTowardScore)
    {
        tracker.phase = CompressionCyclePhase.Pressing;
        tracker.peakDepth = delta;
        tracker.strokeStartTime = timestamp;
        tracker.appliedProvisionalShallowPenalty = false;
        UpdateLiveBpmPreview(tracker, timestamp);
        if (countTowardScore && delta >= goodDepthMin)
        {
            UpdateLiveScorePreview();
        }
    }

    private void CompleteStroke(StrokeTracker tracker, float depth, float strokeTimestamp, float releaseTimestamp, bool fullRecoil, bool countTowardScore)
    {
        tracker.compressionTimestamps.Add(strokeTimestamp);
        tracker.lastCompressionTime = releaseTimestamp;

        if (tracker.compressionTimestamps.Count > 6)
            tracker.compressionTimestamps.RemoveAt(0);

        CurrentBpm = CalculateBpmFromTimestamps(tracker.compressionTimestamps);
        if (!countTowardScore) return;

        totalCompressions++;
        if (fullRecoil) fullRecoilCount++;

        if (CurrentBpm > 0f)
        {
            measuredBpmSum += CurrentBpm;
            measuredBpmCount++;
        }

        totalDepthCmSum += depth * 7.0f;
        bool goodDepth = depth >= goodDepthMin && depth <= goodDepthMax;
        if (goodDepth) goodDepthCompressions++;
        else if (depth < goodDepthMin) tooShallowCompressions++;
        else tooDeepCompressions++;

        bool goodRate = (tracker.compressionTimestamps.Count < 2) || (CurrentBpm >= targetBpmMin && CurrentBpm <= targetBpmMax);
        if (goodRate) goodRateCompressions++;

        OnCompressionDetected?.Invoke(totalCompressions);
        RecalculateScore();
    }

    private void UpdateLiveBpmPreview(StrokeTracker tracker, float activeTimestamp)
    {
        if (tracker.compressionTimestamps.Count < 1)
        {
            CurrentBpm = 0f;
            return;
        }

        // คำนวณจังหวะจากรอบก่อนหน้า + รอบที่กำลังกดขึ้นอยู่ตอนนี้แบบทันที
        int startIdx = tracker.compressionTimestamps.Count >= 6 ? 1 : 0;
        float first = tracker.compressionTimestamps[startIdx];
        int intervals = tracker.compressionTimestamps.Count - startIdx;
        float span = activeTimestamp - first;
        if (span <= 0f || intervals <= 0) return;

        CurrentBpm = 60f / (span / intervals);
    }

    private static float CalculateBpmFromTimestamps(List<float> timestamps)
    {
        if (timestamps.Count < 2) return 0f;

        float span = timestamps[timestamps.Count - 1] - timestamps[0];
        int intervals = timestamps.Count - 1;
        if (span <= 0f) return 0f;

        return 60f / (span / intervals);
    }

    private void CheckForTestPause()
    {
        float sinceLast = Time.time - testTracker.lastCompressionTime;
        if (testTracker.lastCompressionTime > 0 && sinceLast >= pauseThresholdSeconds)
        {
            pauseCount++;
            score = Mathf.Max(0f, score - pausePenalty);
            testTracker.compressionTimestamps.Clear();
            OnPauseDetected?.Invoke(sinceLast);
            OnScoreUpdated?.Invoke(score);

            testTracker.lastCompressionTime = Time.time;
        }
    }

    private void CheckForPracticePause()
    {
        float sinceLast = Time.time - practiceTracker.lastCompressionTime;
        if (practiceTracker.lastCompressionTime > 0 && sinceLast >= pauseThresholdSeconds)
        {
            practiceTracker.compressionTimestamps.Clear();
            practiceTracker.lastCompressionTime = -999f;
            CurrentBpm = 0f;
        }
    }

    private void RecalculateScore()
    {
        if (totalCompressions == 0) return;

        float depthRatio = (float)goodDepthCompressions / totalCompressions;
        float rateRatio = (float)goodRateCompressions / totalCompressions;
        float recoilRatio = (float)fullRecoilCount / totalCompressions;

        // AHA-aligned score weighting: Depth 40%, Rate 40%, Recoil 20%
        float qualityScore = ((depthRatio * 0.4f) + (rateRatio * 0.4f) + (recoilRatio * 0.2f)) * 100f;
        score = Mathf.Clamp(qualityScore - (pauseCount * pausePenalty), 0f, 100f);

        OnScoreUpdated?.Invoke(score);
    }

    private void UpdateLiveScorePreview()
    {
        int provisionalTotal = totalCompressions + 1;
        bool activeGoodDepth = testTracker.peakDepth >= goodDepthMin && testTracker.peakDepth <= goodDepthMax;
        bool activeGoodRate = (CurrentBpm <= 0f) || (CurrentBpm >= targetBpmMin && CurrentBpm <= targetBpmMax);
        float provisionalRecoilRatio = totalCompressions == 0
            ? 1f
            : (float)(fullRecoilCount + 1) / provisionalTotal;

        float depthRatio = (float)(goodDepthCompressions + (activeGoodDepth ? 1 : 0)) / provisionalTotal;
        float rateRatio = (float)(goodRateCompressions + (activeGoodRate ? 1 : 0)) / provisionalTotal;
        float qualityScore = ((depthRatio * 0.4f) + (rateRatio * 0.4f) + (provisionalRecoilRatio * 0.2f)) * 100f;
        score = Mathf.Clamp(qualityScore - (pauseCount * pausePenalty), 0f, 100f);

        OnScoreUpdated?.Invoke(score);
    }

    public void AdvanceState()
    {
        if (currentState == ScenarioState.Summary) return;

        bool leavingCompressions = currentState == ScenarioState.Compressions;
        if (leavingCompressions && testTracker.phase != CompressionCyclePhase.Idle && testTracker.peakDepth >= peakThreshold)
        {
            bool fullRecoil = (currentSampleDepth - baseline) <= recoilThreshold;
            CompleteStroke(testTracker, testTracker.peakDepth, testTracker.strokeStartTime, lastSampleTimestamp, fullRecoil: fullRecoil, countTowardScore: true);
            testTracker.phase = CompressionCyclePhase.Idle;
            testTracker.peakDepth = 0f;
        }

        currentState++;
        if (currentState == ScenarioState.Compressions)
        {
            ResetCompressionStats();
        }
        else if (leavingCompressions)
        {
            if (currentState == ScenarioState.Summary && enableThingsBoard && ThingsBoardBridge.Instance != null)
            {
                ThingsBoardBridge.Instance.UpdateCPRMetrics(
                    0f,
                    Mathf.RoundToInt(CurrentBpm),
                    Mathf.RoundToInt(score),
                    Mathf.Round(CurrentCCF * 10f) / 10f
                );
            }
            ResetPracticeState();
        }
        OnStateChanged?.Invoke(currentState);
    }

    private void ResetPracticeState()
    {
        practiceTracker.Reset();
        PracticeElapsedTime = 0f;
        practiceHasStarted = false;
        CurrentBpm = 0f;
        currentSampleDepth = 0f;
        lastSampleTimestamp = 0f;
        lastTbSampleTime = -1f;
        tbTimer = 0f;
    }

    public void ResetCompressionStats()
    {
        totalCompressions = 0;
        goodDepthCompressions = 0;
        tooShallowCompressions = 0;
        tooDeepCompressions = 0;
        goodRateCompressions = 0;
        fullRecoilCount = 0;
        pauseCount = 0;
        totalDepthCmSum = 0f;
        measuredBpmSum = 0f;
        measuredBpmCount = 0;
        TotalSessionTime = 0f;
        ActiveCompressionTime = 0f;
        TimeRemaining = cprCycleDuration;
        score = 100f;

        testTracker.Reset();
        ResetPracticeState();

        if (ThingsBoardBridge.Instance != null)
            ThingsBoardBridge.Instance.ResetMetrics();

        OnStatsReset?.Invoke();
        OnScoreUpdated?.Invoke(score);
    }

    public ScoreSummary GetSummary()
    {
        float depthPct = totalCompressions > 0 ? ((float)goodDepthCompressions / totalCompressions) * 100f : 0f;
        float ratePct = totalCompressions > 0 ? ((float)goodRateCompressions / totalCompressions) * 100f : 0f;
        float recoilPct = totalCompressions > 0 ? ((float)fullRecoilCount / totalCompressions) * 100f : 0f;
        float avgDepthCm = totalCompressions > 0 ? (totalDepthCmSum / totalCompressions) : 0f;
        float avgBpm = measuredBpmCount > 0 ? (measuredBpmSum / measuredBpmCount) : 0f;

        return new ScoreSummary
        {
            totalCompressions = totalCompressions,
            goodDepthCompressions = goodDepthCompressions,
            tooShallowCompressions = tooShallowCompressions,
            tooDeepCompressions = tooDeepCompressions,
            goodRateCompressions = goodRateCompressions,
            fullRecoilCount = fullRecoilCount,
            pauseCount = pauseCount,
            depthPercentage = depthPct,
            ratePercentage = ratePct,
            recoilPercentage = recoilPct,
            ccfPercentage = CurrentCCF,
            averageDepthCm = avgDepthCm,
            averageBpm = avgBpm,
            totalTimeSeconds = TotalSessionTime,
            finalScore = score
        };
    }

    [System.Serializable]
    public struct ScoreSummary
    {
        public int totalCompressions;
        public int goodDepthCompressions;
        public int tooShallowCompressions;
        public int tooDeepCompressions;
        public int goodRateCompressions;
        public int fullRecoilCount;
        public int pauseCount;
        public float depthPercentage;
        public float ratePercentage;
        public float recoilPercentage;
        public float ccfPercentage;
        public float averageDepthCm;
        public float averageBpm;
        public float totalTimeSeconds;
        public float finalScore;
    }


    private void SyncToThingsBoard()
    {
        if (!enableThingsBoard || ThingsBoardBridge.Instance == null) return;

        tbTimer += Time.deltaTime;
        if (tbTimer >= TB_IDLE_SYNC_RATE)
        {
            PushCurrentMetricsToThingsBoard(Time.time);
        }
    }

    private void PushCurrentMetricsToThingsBoard(float sampleTimestamp)
    {
        if (!enableThingsBoard || ThingsBoardBridge.Instance == null) return;

        lastTbSampleTime = sampleTimestamp;
        tbTimer = 0f;

        // แปลง normalized (0-1) เป็นความลึกจริง (0-7 cm) ตามสเกลหน้าจอ
        float depthCm = currentSampleDepth * 7.0f;

        ThingsBoardBridge.Instance.UpdateCPRMetrics(
            depthCm,
            Mathf.RoundToInt(CurrentBpm),
            Mathf.RoundToInt(score),
            Mathf.Round(CurrentCCF * 10f) / 10f
        );
    } 
/*
    // ---------------------------------------------------------------
    // MOCK DATA TESTING
    // ---------------------------------------------------------------
    [Header("Mock Data Testing")]
    public bool useMockData = false;
    public float mockTargetBpm = 110f;
    [Range(0f, 1f)] public float mockPeakDepth = 0.785f; // 5.5 cm / 7.0 cm

    private float mockCycleTimer = 0f;
    private float mockCycleDuration => 60f / Mathf.Max(1f, mockTargetBpm);

    void LateUpdate()
    {
        if (!useMockData || currentState != ScenarioState.Compressions) return;

        mockCycleTimer += Time.deltaTime;
        float phase = (mockCycleTimer % mockCycleDuration) / mockCycleDuration;
        float simulatedValue = Mathf.Sin(phase * Mathf.PI) * mockPeakDepth;
        ProcessSensorSample(simulatedValue, Time.time);
    }
    */

} 