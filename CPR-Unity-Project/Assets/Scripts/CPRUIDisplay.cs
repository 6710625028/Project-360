using UnityEngine;
using TMPro;

public class CPRUIDisplay : MonoBehaviour
{
    [Header("References")]
    public CPRLogicManager cprManager;

    [Header("Real-Time Labels")]
    public TextMeshProUGUI scoreText;
    public TextMeshProUGUI bpmText;
    [Tooltip("ลาก Text แสดงเวลานับถอยหลังมาใส่ที่นี่ (ถ้ามี)")]
    public TextMeshProUGUI timerText;
    [Tooltip("ลาก Text แสดงสัดส่วนเวลาการกด CCF มาใส่ที่นี่ (ถ้ามี)")]
    public TextMeshProUGUI ccfText;

    void OnEnable()
    {
        if (cprManager == null) return;

        cprManager.OnScoreUpdated += HandleScoreUpdated;
        cprManager.OnCompressionDetected += HandleCompressionDetected;
    }

    void OnDisable()
    {
        if (cprManager == null) return;

        cprManager.OnScoreUpdated -= HandleScoreUpdated;
        cprManager.OnCompressionDetected -= HandleCompressionDetected;
    }

    void Update()
    {
        if (cprManager == null) return;

        bool showInCompressions = cprManager.currentState == CPRLogicManager.ScenarioState.Compressions;

        if (scoreText != null)
        {
            scoreText.gameObject.SetActive(showInCompressions);
            if (showInCompressions)
                scoreText.text = $"<color=#A3A3A3>Score:</color>  <b>{cprManager.score:F1}</b>";
        }

        if (bpmText != null)
        {
            bpmText.gameObject.SetActive(showInCompressions);
            if (showInCompressions)
                bpmText.text = FormatBpmLabel(cprManager.CurrentBpm);
        }

        // Live Timer (MM:SS)
        if (timerText != null)
        {
            timerText.gameObject.SetActive(showInCompressions);
            if (showInCompressions)
            {
                int minutes = Mathf.FloorToInt(cprManager.TimeRemaining / 60f);
                int seconds = Mathf.FloorToInt(cprManager.TimeRemaining % 60f);
                timerText.text = $"<color=#A3A3A3>TIME</color>  <b><color=#FFFFFF>{minutes:00}:{seconds:00}</color></b>";
            }
        }

        // Live CCF %
        if (ccfText != null)
        {
            ccfText.gameObject.SetActive(showInCompressions);
            if (showInCompressions)
            {
                string ccfColor = cprManager.CurrentCCF >= 80f ? "#4ADE80" : "#FAFAFA";
                ccfText.text = $"<color=#A3A3A3>CCF:</color>  <b><color={ccfColor}>{cprManager.CurrentCCF:F0}%</color></b>";
            }
        }
    }

    private void HandleScoreUpdated(float newScore)
    {
        if (scoreText != null)
            scoreText.text = $"<color=#A3A3A3>Score:</color>  <b>{newScore:F1}</b>";
    }

    private void HandleCompressionDetected(int totalCompressions)
    {
        if (bpmText != null)
            bpmText.text = FormatBpmLabel(cprManager.CurrentBpm);
    }

    private string FormatBpmLabel(float bpm)
    {
        float minBpm = cprManager != null ? cprManager.targetBpmMin : 100f;
        float maxBpm = cprManager != null ? cprManager.targetBpmMax : 120f;
        return FormatBpmLabel(bpm, minBpm, maxBpm);
    }

    public static string FormatBpmLabel(float bpm, float targetMin = 100f, float targetMax = 120f, bool wideSpacing = true)
    {
        string gap = wideSpacing ? "  " : " ";
        if (bpm <= 0f) return $"<color=#A3A3A3>จังหวะ:</color>{gap}--";
        string color = (bpm >= targetMin && bpm <= targetMax) ? "#4ADE80" : "#FACC15";
        return $"<color=#A3A3A3>จังหวะ:</color>{gap}<b><color={color}>{bpm:F0}</color></b> <size=78%><color=#A3A3A3>/นาที</color></size>";
    }

    public static string FormatDepthLabel(float normalizedDepth, float maxDepthCm = 7.0f, bool multiline = false)
    {
        float clamped = Mathf.Clamp01(normalizedDepth);
        float depthCm = clamped * maxDepthCm;
        (string status, string color) = GetDepthStatus(clamped, depthCm);
        return multiline
            ? $"<color=#A3A3A3>ความลึก:</color> <b>{depthCm:F1} ซม.</b>\n<size=80%><color={color}>{status}</color></size>"
            : $"<color=#A3A3A3>ความลึก:</color>  <b>{depthCm:F1} ซม.</b>  <size=82%><color={color}>{status}</color></size>";
    }

    private static (string status, string color) GetDepthStatus(float normalizedDepth, float depthCm)
    {
        if (normalizedDepth < 0.08f) return ("(ปล่อยมือ)", "#A3A3A3");
        if (depthCm < 5.0f) return ("(ตื้นไป)", "#FACC15");
        if (depthCm <= 6.0f) return ("(พอดี)", "#4ADE80");
        return ("(ลึกไป)", "#F87171");
    }
}