using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// CPR Logic, International Metrics & Assessment Engine
/// Combines AHA-aligned scoring audit fixes (0 initial score, continuous-compression CCF,
/// single-deduction pause tracking, deterministic Tick() for unit tests) with hardware baseline
/// calibration and practice graph timing for VR HUDs.
/// </summary>
public class CPRLogicManager : MonoBehaviour
{
    // ---------------------------------------------------------------
    // SCENARIO STATE MACHINE
    // ---------------------------------------------------------------
    public enum ScenarioState
    {
        FindScene,        // 1. พบเหตุ
        CheckBreathing,   // 2. ตรวจการหายใจ
        Call1669,         // 3. โทร 1669
        Compressions,     // 4. กดหน้าอก
        Summary           // 5. สรุปผล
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

    // CCF: Chest Compression Fraction (% of time actively compressing without pauses >= pauseThresholdSeconds)
    public float CurrentCCF => (TotalSessionTime > 0.1f)
        ? Mathf.Clamp((ActiveCompressionTime / TotalSessionTime) * 100f, 0f, 100f)
        : 0f;

    // ---------------------------------------------------------------
    // COMPRESSION DETECTION (Peak & Recoil)
    // ---------------------------------------------------------------
    [Header("Compression Detection")]
    public float peakThreshold = 0.15f;   // ~1 cm: anything deeper counts as a press (shallow presses score as bad depth)
    public float recoilThreshold = 0.08f;

    private float baseline = 0f;
    private float rawBaseline = 0f;
    private float lastRawNormalizedDepth = 0f;
    private float currentPeakDepth = 0f;
    private float currentSampleDepth = 0f;
    private bool practiceHasStarted = false;

    public float HardwareBaseline => rawBaseline;

    public float ApplyHardwareBaseline(float rawNormalized)
    {
        float clamped = Mathf.Clamp01(rawNormalized);
        lastRawNormalizedDepth = clamped;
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

    private readonly List<float> compressionTimestamps = new List<float>();
    private float lastCompressionTime = -999f;
    private bool pauseOpen = false;
    public float CurrentBpm { get; private set; } = 0f;

    // Read-only views for dashboard UI (normalized 0..1, 1 = 7 cm)
    public float CurrentDepth => currentSampleDepth;
    public float LastPeakDepth { get; private set; } = 0f;
    public float LastCompressionTime => lastCompressionTime;

    // ---------------------------------------------------------------
    // SCORING & METRICS (Standard 5.0 - 6.0 cm)
    // ---------------------------------------------------------------
    [Header("Scoring")]
    public float score = 0f;
    private int totalCompressions = 0;
    private int goodDepthCompressions = 0;
    private int tooShallowCompressions = 0;
    private int tooDeepCompressions = 0;
    private int goodRateCompressions = 0;
    private int ratedCompressions = 0; // presses with an interval before them; only these can be judged for rate
    private int fullRecoilCount = 0;
    private int pauseCount = 0;
    private float totalDepthCmSum = 0f;
    private float measuredBpmSum = 0f;
    private int measuredBpmCount = 0;

    public float goodDepthMin = 5f / 7f; // 5.0 cm / 7.0 cm
    public float goodDepthMax = 6f / 7f; // 6.0 cm / 7.0 cm

    [Header("ThingsBoard IoT Sync")]
    public bool enableThingsBoard = true;
    private float lastTbSampleTime = -1f;
    private float tbTimer = 0f;
    private const float TB_SEND_RATE = 0.03f;
    private const float TB_IDLE_SYNC_RATE = 0.25f;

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
            Tick(Time.time, Time.deltaTime);
        }
        else if (practiceHasStarted)
        {
            PracticeElapsedTime += Time.deltaTime;
        }
    }

    /// <summary>One frame of Compressions step: timers, CCF, pause check, ThingsBoard. Separate from Update so tests drive time deterministically.</summary>
    public void Tick(float now, float deltaTime)
    {
        TotalSessionTime += deltaTime;
        TimeRemaining = Mathf.Max(0f, cprCycleDuration - TotalSessionTime);

        // CCF: every moment that is not a pause, so a silent sensor mid-press stops counting
        bool compressing = lastCompressionTime > 0f && (now - lastCompressionTime) < pauseThresholdSeconds;
        if (compressing)
            ActiveCompressionTime += deltaTime;

        CheckForPause(now);
        SyncToThingsBoard(now, deltaTime);

        if (TimeRemaining <= 0f)
            AdvanceState();
    }

    private enum CompressionCyclePhase { Idle, Pressing, Releasing }
    private CompressionCyclePhase cyclePhase = CompressionCyclePhase.Idle;
    private float lowestRecoilDepth = 999f;

    public void ProcessSensorSample(float normalizedPressure, float timestamp)
    {
        currentSampleDepth = normalizedPressure; // 3D chest & live gauge still react on every step
        if (currentState != ScenarioState.Compressions)
        {
            if (!practiceHasStarted && normalizedPressure > 0.02f)
                practiceHasStarted = true;
            return;
        }

        float delta = normalizedPressure - baseline;

        if (lastTbSampleTime < 0f || (timestamp - lastTbSampleTime) >= TB_SEND_RATE)
        {
            PushCurrentMetricsToThingsBoard(timestamp);
        }

        switch (cyclePhase)
        {
            case CompressionCyclePhase.Idle:
                if (delta >= peakThreshold)
                {
                    cyclePhase = CompressionCyclePhase.Pressing;
                    currentPeakDepth = delta;
                }
                break;

            case CompressionCyclePhase.Pressing:
                if (delta > currentPeakDepth)
                {
                    currentPeakDepth = delta;
                }
                else if (delta < currentPeakDepth - 0.04f)
                {
                    cyclePhase = CompressionCyclePhase.Releasing;
                    lowestRecoilDepth = delta;
                }
                break;

            case CompressionCyclePhase.Releasing:
                if (delta < lowestRecoilDepth)
                {
                    lowestRecoilDepth = delta;
                }

                // Case 1: Full recoil back to baseline
                if (delta <= recoilThreshold)
                {
                    fullRecoilCount++;
                    RegisterCompression(currentPeakDepth, timestamp);
                    cyclePhase = CompressionCyclePhase.Idle;
                    currentPeakDepth = 0f;
                }
                // Case 2: Leaning / incomplete recoil then pressing again
                else if (delta - lowestRecoilDepth > 0.10f && currentPeakDepth >= peakThreshold)
                {
                    RegisterCompression(currentPeakDepth, timestamp);
                    cyclePhase = CompressionCyclePhase.Pressing;
                    currentPeakDepth = delta;
                }
                break;
        }
    }

    private void RegisterCompression(float depth, float timestamp)
    {
        totalCompressions++;
        LastPeakDepth = depth;
        compressionTimestamps.Add(timestamp);
        lastCompressionTime = timestamp;
        pauseOpen = false;

        if (compressionTimestamps.Count > 6)
            compressionTimestamps.RemoveAt(0);

        UpdateBpm();

        if (compressionTimestamps.Count >= 2 && CurrentBpm > 0f)
        {
            measuredBpmSum += CurrentBpm;
            measuredBpmCount++;
        }

        totalDepthCmSum += depth * 7.0f;
        bool goodDepth = depth >= goodDepthMin && depth <= goodDepthMax;
        if (goodDepth) goodDepthCompressions++;
        else if (depth < goodDepthMin) tooShallowCompressions++;
        else tooDeepCompressions++;

        // No interval yet (first press, or first after a pause): rate cannot be judged, so the press is left out of rate %.
        if (compressionTimestamps.Count >= 2)
        {
            ratedCompressions++;
            if (CurrentBpm >= targetBpmMin && CurrentBpm <= targetBpmMax) goodRateCompressions++;
        }

        OnCompressionDetected?.Invoke(totalCompressions);
        RecalculateScore();
    }

    private void UpdateBpm()
    {
        if (compressionTimestamps.Count < 2)
        {
            CurrentBpm = 0f; // one press has no interval to measure
            return;
        }

        float span = compressionTimestamps[compressionTimestamps.Count - 1] - compressionTimestamps[0];
        int intervals = compressionTimestamps.Count - 1;
        if (span <= 0f) return;

        float avgIntervalSeconds = span / intervals;
        CurrentBpm = 60f / avgIntervalSeconds;
    }

    private void CheckForPause(float now)
    {
        float sinceLast = now - lastCompressionTime;
        if (pauseOpen || lastCompressionTime <= 0f || sinceLast < pauseThresholdSeconds) return;

        pauseOpen = true;
        pauseCount++;
        compressionTimestamps.Clear(); // the pause is penalised here, not again as a slow rate
        CurrentBpm = 0f;
        score = Mathf.Max(0f, score - pausePenalty);
        OnPauseDetected?.Invoke(sinceLast);
        OnScoreUpdated?.Invoke(score);
    }

    private void RecalculateScore()
    {
        if (totalCompressions == 0) return;

        float depthRatio = (float)goodDepthCompressions / totalCompressions;
        float rateRatio = ratedCompressions > 0 ? (float)goodRateCompressions / ratedCompressions : 0f;
        float recoilRatio = (float)fullRecoilCount / totalCompressions;

        // AHA-aligned weighting: Depth 40%, Rate 40%, Recoil 20%
        float qualityScore = ((depthRatio * 0.4f) + (rateRatio * 0.4f) + (recoilRatio * 0.2f)) * 100f;
        score = Mathf.Clamp(qualityScore - (pauseCount * pausePenalty), 0f, 100f);

        OnScoreUpdated?.Invoke(score);
    }

    public void AdvanceState()
    {
        if (currentState == ScenarioState.Summary) return;

        bool leavingCompressions = currentState == ScenarioState.Compressions;
        currentState++;

        if (currentState == ScenarioState.Compressions)
        {
            ResetCompressionStats();
        }
        else if (leavingCompressions && currentState == ScenarioState.Summary)
        {
            if (enableThingsBoard && ThingsBoardBridge.Instance != null)
            {
                ThingsBoardBridge.Instance.UpdateCPRMetrics(
                    0f,
                    Mathf.RoundToInt(GetSummary().averageBpm), // CurrentBpm is 0 if the trainee ended mid-pause
                    Mathf.RoundToInt(score),
                    Mathf.Round(CurrentCCF * 10f) / 10f
                );
            }
        }

        OnStateChanged?.Invoke(currentState);
    }

    public void ResetCompressionStats()
    {
        totalCompressions = 0;
        goodDepthCompressions = 0;
        tooShallowCompressions = 0;
        tooDeepCompressions = 0;
        goodRateCompressions = 0;
        ratedCompressions = 0;
        fullRecoilCount = 0;
        pauseCount = 0;
        totalDepthCmSum = 0f;
        measuredBpmSum = 0f;
        measuredBpmCount = 0;

        TotalSessionTime = 0f;
        ActiveCompressionTime = 0f;
        PracticeElapsedTime = 0f;
        practiceHasStarted = false;
        TimeRemaining = cprCycleDuration;

        compressionTimestamps.Clear();
        lastCompressionTime = -999f;
        CurrentBpm = 0f;
        LastPeakDepth = 0f;
        score = 0f;
        pauseOpen = false;
        currentPeakDepth = 0f;
        currentSampleDepth = 0f;
        lastTbSampleTime = -1f;
        tbTimer = 0f;

        cyclePhase = CompressionCyclePhase.Idle;
        lowestRecoilDepth = 999f;

        if (ThingsBoardBridge.Instance != null)
            ThingsBoardBridge.Instance.ResetMetrics();

        OnStatsReset?.Invoke();
        OnScoreUpdated?.Invoke(score);
    }

    public ScoreSummary GetSummary()
    {
        float depthPct = totalCompressions > 0 ? ((float)goodDepthCompressions / totalCompressions) * 100f : 0f;
        float ratePct = ratedCompressions > 0 ? ((float)goodRateCompressions / ratedCompressions) * 100f : 0f;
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

    private void SyncToThingsBoard(float now, float deltaTime)
    {
        if (!enableThingsBoard || ThingsBoardBridge.Instance == null) return;

        tbTimer += deltaTime;
        if (tbTimer >= TB_IDLE_SYNC_RATE)
        {
            PushCurrentMetricsToThingsBoard(now);
        }
    }

    private void PushCurrentMetricsToThingsBoard(float sampleTimestamp)
    {
        if (!enableThingsBoard || ThingsBoardBridge.Instance == null) return;

        lastTbSampleTime = sampleTimestamp;
        tbTimer = 0f;

        ThingsBoardBridge.Instance.UpdateCPRMetrics(
            currentSampleDepth * 7.0f,
            Mathf.RoundToInt(CurrentBpm),
            Mathf.RoundToInt(score),
            Mathf.Round(CurrentCCF * 10f) / 10f
        );
    }
}
