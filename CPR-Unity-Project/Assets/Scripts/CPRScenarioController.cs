using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class CPRScenarioController : MonoBehaviour
{
    // A half-height blank line between items on the criteria page (full blank lines made the text shrink).
    const string Gap = "<size=45%> </size>\n";

    [Header("Core References")]
    public CPRLogicManager cprManager;

    [Header("Instruction UI")]
    public TextMeshProUGUI instructionText;
    public Button nextButton;
    public TextMeshProUGUI nextButtonLabel;

    [Header("Scenario Illustration UI")]
    public Image scenarioImage;             // ลาก GameObject Image มาใส่
    public Sprite findSceneSprite;           // รูปที่ 1: มาถึงที่เกิดเหตุ
    public Sprite checkBreathingSprite;      // รูปที่ 2: ตรวจการตอบสนอง
    public Sprite call1669Sprite;            // รูปที่ 3: โทร 1669

    [Header("Hand Tracking Setup UI")]
    public GameObject handTrackingPanel;
    public TextMeshProUGUI handTrackingText;

    [Header("Summary UI")]
    public GameObject summaryPanel;
    public TextMeshProUGUI summaryText;

    [Header("Assessment Info Modal (i)")]
    public Button infoButton;
    public GameObject infoModalPanel;
    public Button closeInfoButton;
    public TextMeshProUGUI infoText;

    [Header("Hardware Calibration (UDP 'b')")]
    public ESP32Receiver espReceiver;
    public Button calibrateButton;
    public TextMeshProUGUI calibrateButtonLabel;

    [Header("VR Screenshot Capture")]
    public VRScreenshotCapture screenshotCapture;
    public Button captureButton;
    public Image captureIconImage;
    public TextMeshProUGUI captureButtonLabel;

    [Header("VR Video Recording")]
    public VRVideoRecorder videoRecorder;
    public Button recordButton;
    public Image recordButtonBackground;
    public Image recordIconImage;
    public Sprite recordIdleSprite;
    public Sprite recordActiveSprite;

    private CPRDashboardView dashboardView;
    private string defaultCalibrateLabel = "Calibrate";
    private Coroutine calibrateFeedbackCoroutine;
    private Coroutine captureFeedbackCoroutine;
    private static readonly Color CaptureIdleIconColor = new Color(0.961f, 0.961f, 0.961f, 1f);
    private static readonly Color CaptureSuccessColor = new Color(0.29f, 0.87f, 0.50f, 1f);
    private static readonly Color RecordIdleBgColor = new Color32(0x1E, 0x4A, 0x75, 0xFF); // dashboard button colour
    private static readonly Color RecordActiveBgColor = new Color(0.80f, 0.14f, 0.14f, 1f);

    void Start()
    {
        if (cprManager == null)
        {
            Debug.LogWarning("CPRScenarioController: no CPRLogicManager assigned.");
            return;
        }

        if (espReceiver == null)
            espReceiver = FindFirstObjectByType<ESP32Receiver>();

        if (screenshotCapture == null)
            screenshotCapture = FindFirstObjectByType<VRScreenshotCapture>();

        if (videoRecorder == null)
            videoRecorder = FindFirstObjectByType<VRVideoRecorder>();

        dashboardView = FindFirstObjectByType<CPRDashboardView>();
        if (calibrateButtonLabel != null && !string.IsNullOrWhiteSpace(calibrateButtonLabel.text))
            defaultCalibrateLabel = calibrateButtonLabel.text;

        cprManager.currentState = CPRLogicManager.ScenarioState.FindScene;
        cprManager.OnStateChanged += HandleStateChanged;

        if (nextButton != null)
            nextButton.onClick.AddListener(OnNextPressed);

        if (infoButton != null)
            infoButton.onClick.AddListener(OpenInfoModal);

        if (closeInfoButton != null)
            closeInfoButton.onClick.AddListener(CloseInfoModal);

        if (calibrateButton != null)
            calibrateButton.onClick.AddListener(OnCalibratePressed);

        if (captureButton != null)
            captureButton.onClick.AddListener(OnCapturePressed);

        if (recordButton != null)
            recordButton.onClick.AddListener(OnRecordPressed);

        if (screenshotCapture != null)
            screenshotCapture.OnScreenshotCaptured += HandleScreenshotCaptured;

        if (videoRecorder != null)
        {
            videoRecorder.OnRecordingStateChanged += HandleRecordingStateChanged;
            HandleRecordingStateChanged(videoRecorder.IsRecording);
        }

        if (summaryPanel != null)
            summaryPanel.SetActive(false);

        if (infoModalPanel != null)
            infoModalPanel.SetActive(false);

        RefreshUI(cprManager.currentState);
    }

    void OnDestroy()
    {
        if (cprManager != null)
            cprManager.OnStateChanged -= HandleStateChanged;

        if (nextButton != null)
            nextButton.onClick.RemoveListener(OnNextPressed);

        if (infoButton != null)
            infoButton.onClick.RemoveListener(OpenInfoModal);

        if (closeInfoButton != null)
            closeInfoButton.onClick.RemoveListener(CloseInfoModal);

        if (calibrateButton != null)
            calibrateButton.onClick.RemoveListener(OnCalibratePressed);

        if (captureButton != null)
            captureButton.onClick.RemoveListener(OnCapturePressed);

        if (recordButton != null)
            recordButton.onClick.RemoveListener(OnRecordPressed);

        if (screenshotCapture != null)
            screenshotCapture.OnScreenshotCaptured -= HandleScreenshotCaptured;

        if (videoRecorder != null)
            videoRecorder.OnRecordingStateChanged -= HandleRecordingStateChanged;
    }

    private void OnNextPressed()
    {
        if (cprManager.currentState == CPRLogicManager.ScenarioState.Summary)
        {
            cprManager.ResetCompressionStats();
            cprManager.currentState = CPRLogicManager.ScenarioState.FindScene;
            RefreshUI(cprManager.currentState);
            return;
        }

        cprManager.AdvanceState();
    }

    private void HandleStateChanged(CPRLogicManager.ScenarioState newState)
    {
        // Nobody is pressing yet: zero out whatever the chest sags at rest.
        if (newState == CPRLogicManager.ScenarioState.Compressions)
        {
            if (espReceiver == null)
                espReceiver = FindFirstObjectByType<ESP32Receiver>();
            if (espReceiver != null)
                espReceiver.CalibrateBaseline();
        }

        RefreshUI(newState);
    }

    private void RefreshUI(CPRLogicManager.ScenarioState state)
    {
        bool hasModernDashboard = dashboardView != null;
        bool modalOpen = infoModalPanel != null && infoModalPanel.activeSelf;

        if (summaryPanel != null)
            summaryPanel.SetActive(state == CPRLogicManager.ScenarioState.Summary);

        if (handTrackingPanel != null)
            handTrackingPanel.SetActive(false);

        if (calibrateButton != null && !modalOpen)
            calibrateButton.gameObject.SetActive(hasModernDashboard ? true : state != CPRLogicManager.ScenarioState.Summary);

        if (captureButton != null && !modalOpen)
            captureButton.gameObject.SetActive(true);

        if (recordButton != null && !modalOpen)
            recordButton.gameObject.SetActive(true);

        if (infoButton != null && !modalOpen)
            infoButton.gameObject.SetActive(hasModernDashboard || state == CPRLogicManager.ScenarioState.Summary);

        if (instructionText != null)
            instructionText.text = GetInstructionFor(state);

        if (nextButtonLabel != null)
            nextButtonLabel.text = (state == CPRLogicManager.ScenarioState.Summary) ? "Restart" : "Next";

        // ควบคุมการแสดงผลรูปภาพประกอบตามแต่ละ State
        UpdateIllustration(state);

        if (state == CPRLogicManager.ScenarioState.Summary)
        {
            ShowSummary();
            if (infoModalPanel != null)
                infoModalPanel.SetActive(false);
            if (infoButton != null)
                infoButton.gameObject.SetActive(true);
            if (nextButton != null)
                nextButton.gameObject.SetActive(true);
        }
    }

    private void UpdateIllustration(CPRLogicManager.ScenarioState state)
    {
        if (scenarioImage == null) return;

        switch (state)
        {
            case CPRLogicManager.ScenarioState.FindScene:
                scenarioImage.gameObject.SetActive(true);
                scenarioImage.sprite = findSceneSprite;
                break;

            case CPRLogicManager.ScenarioState.CheckBreathing:
                scenarioImage.gameObject.SetActive(true);
                scenarioImage.sprite = checkBreathingSprite;
                break;

            case CPRLogicManager.ScenarioState.Call1669:
                scenarioImage.gameObject.SetActive(true);
                scenarioImage.sprite = call1669Sprite;
                break;

            case CPRLogicManager.ScenarioState.Compressions:
            case CPRLogicManager.ScenarioState.Summary:
            default:
                scenarioImage.gameObject.SetActive(false);
                break;
        }
    }

    private string GetInstructionFor(CPRLogicManager.ScenarioState state)
    {
        switch (state)
        {
            case CPRLogicManager.ScenarioState.FindScene:
                return "You arrive at the scene. A person is lying unresponsive on the floor.";
            case CPRLogicManager.ScenarioState.CheckBreathing:
                return "Check for breathing and responsiveness. Tap/approach the person to check.";
            case CPRLogicManager.ScenarioState.Call1669:
                return "Call 1669 for emergency help before starting compressions.";
            case CPRLogicManager.ScenarioState.Compressions:
                return "Begin chest compressions. Aim for 100-120 BPM at 5-6 cm depth.";
            case CPRLogicManager.ScenarioState.Summary:
                return "Scenario complete. High-Quality CPR Performance Summary:";
            default:
                return "";
        }
    }

    private string GetStatusColor(float value, float goodThreshold, float warnThreshold)
    {
        if (value >= goodThreshold) return "#4ADE80";
        if (value >= warnThreshold) return "#FACC15";
        return "#F87171";
    }

    private void ShowSummary()
    {
        if (summaryText == null) return;

        var summary = cprManager.GetSummary();
        int totalMinutes = Mathf.FloorToInt(summary.totalTimeSeconds / 60f);
        int totalSeconds = Mathf.FloorToInt(summary.totalTimeSeconds % 60f);

        bool hasCompressions = summary.totalCompressions > 0;
        float displayedScore = hasCompressions ? summary.finalScore : 0f;

        string depthColor = GetStatusColor(summary.depthPercentage, 80f, 50f);
        string rateColor = GetStatusColor(summary.ratePercentage, 80f, 50f);
        string recoilColor = GetStatusColor(summary.recoilPercentage, 80f, 50f);
        string ccfColor = summary.ccfPercentage >= 80f ? "#4ADE80" : "#FACC15";
        string pauseColor = summary.pauseCount == 0 ? "#4ADE80" : "#F87171";
        string scoreColor = GetStatusColor(displayedScore, 80f, 60f);
        string verdict = !hasCompressions ? "NO DATA" : (displayedScore >= 80f ? "PASS" : "NEEDS PRACTICE");

        string avgDepthText = hasCompressions
            ? $"  <color=#A3A3A3>| Avg: {summary.averageDepthCm:F1} cm</color>"
            : "";
        string depthBreakdown = (summary.tooShallowCompressions > 0 || summary.tooDeepCompressions > 0)
            ? $"  <color=#FACC15>(Shallow: {summary.tooShallowCompressions}, Deep: {summary.tooDeepCompressions})</color>"
            : "";
        string avgBpmText = summary.averageBpm > 0f
            ? $"  <color=#A3A3A3>| Avg: {summary.averageBpm:F0} BPM</color>"
            : "";

        summaryText.text =
            $"<size=115%><b><color=#FFFFFF>CPR ASSESSMENT REPORT</color></b></size>\n" +
            $"<color=#D4D4D4>Duration: <b>{totalMinutes:00}:{totalSeconds:00}</b> min   |   Compressions: <b>{summary.totalCompressions}</b></color>\n\n" +
            $"• <b>Depth (5–6 cm):</b> <color={depthColor}><b>{summary.depthPercentage:F1}%</b></color> ({summary.goodDepthCompressions}/{summary.totalCompressions}){avgDepthText}{depthBreakdown}\n" +
            $"• <b>Rate (100–120):</b> <color={rateColor}><b>{summary.ratePercentage:F1}%</b></color> ({summary.goodRateCompressions}/{summary.totalCompressions}){avgBpmText}\n" +
            $"• <b>Full Recoil:</b> <color={recoilColor}><b>{summary.recoilPercentage:F1}%</b></color> ({summary.fullRecoilCount}/{summary.totalCompressions})\n" +
            $"• <b>CCF (Target >= 80%):</b> <color={ccfColor}><b>{summary.ccfPercentage:F1}%</b></color>\n" +
            $"• <b>Pauses (> 2s):</b> <color={pauseColor}><b>{summary.pauseCount}</b></color>\n\n" +
            $"<size=120%><b>OVERALL SCORE: <color={scoreColor}>{displayedScore:F1} / 100</color></b></size>  <color={scoreColor}>({verdict})</color>";
    }

    public void OpenInfoModal()
    {
        if (infoModalPanel == null) return;

        infoModalPanel.SetActive(true);
        if (infoButton != null)
            infoButton.gameObject.SetActive(false);
        if (calibrateButton != null)
            calibrateButton.gameObject.SetActive(false);
        if (captureButton != null)
            captureButton.gameObject.SetActive(false);
        if (recordButton != null)
            recordButton.gameObject.SetActive(false);
        if (nextButton != null)
            nextButton.gameObject.SetActive(false);

        if (infoText != null)
        {
            if (dashboardView != null)
            {
                // Short lines on purpose: this page is read in the headset, so the text must stay large.
                infoText.text =
                    "<size=130%><b>เกณฑ์การให้คะแนน</b></size>   <color=#8A949E>มาตรฐาน AHA</color>\n" + Gap +
                    "<b>1  ความลึก</b>  <color=#3DD6A3>5–6 ซม.</color>   <color=#8A949E>น้ำหนัก 40%</color>\n" +
                    "<color=#B8C0C8>ตื้นหรือลึกเกินช่วงนี้ ไม่ได้คะแนนข้อนี้</color>\n" + Gap +
                    "<b>2  จังหวะ</b>  <color=#3DD6A3>100–120 ครั้ง/นาที</color>   <color=#8A949E>น้ำหนัก 40%</color>\n" +
                    "<color=#B8C0C8>กดให้สม่ำเสมอ ไม่ช้าหรือเร็วเกินไป</color>\n" + Gap +
                    "<b>3  ปล่อยคืนสุด</b>  <color=#3DD6A3>ทุกครั้ง</color>   <color=#8A949E>น้ำหนัก 20%</color>\n" +
                    "<color=#B8C0C8>ยกมือให้หน้าอกคืนตัวกลับเต็มที่ก่อนกดครั้งต่อไป</color>\n" + Gap +
                    "<b>4  กดต่อเนื่อง (CCF)</b>  <color=#3DD6A3>80% ขึ้นไป</color>\n" +
                    "<color=#B8C0C8>สัดส่วนเวลาที่กดตลอดรอบฝึก 2 นาที</color>\n" + Gap +
                    "<b>5  หยุดกดเกิน 2 วินาที</b>  <color=#F5B547>หัก 5 คะแนน</color>\n" +
                    "<color=#B8C0C8>หักครั้งเดียวต่อการหยุดหนึ่งครั้ง</color>\n" + Gap +
                    "<color=#8A949E>กดปุ่ม: มองค้าง 1 วินาที หรือชี้มือแล้วจีบนิ้ว</color>";
            }
            else
            {
                infoText.text =
                    "<size=115%><b><color=#FFFFFF>AHA CPR QUALITY CRITERIA GUIDE</color></b></size>\n\n" +
                    "<b><color=#FAFAFA>1. Depth Accuracy (Target: 5.0 - 6.0 cm)</color></b>\n" +
                    "<color=#D4D4D4>Percentage of compressions meeting AHA adult depth guidelines.\n" +
                    "Formula: (Good Depth Compressions / Total) x 100%</color>\n\n" +
                    "<b><color=#FAFAFA>2. Rate Accuracy (Target: 100 - 120 BPM)</color></b>\n" +
                    "<color=#D4D4D4>Percentage of compressions delivered at the optimal speed.\n" +
                    "Formula: (Good Pace Compressions / Total) x 100%</color>\n\n" +
                    "<b><color=#FAFAFA>3. Full Recoil (<= 0.56 cm residual)</color></b>\n" +
                    "<color=#D4D4D4>Ensures the chest returns completely to baseline between pumps\n" +
                    "for full cardiac refilling.</color>\n\n" +
                    "<b><color=#FAFAFA>4. CCF - Chest Compression Fraction (Target >= 80%)</color></b>\n" +
                    "<color=#D4D4D4>Proportion of total session time hands are actively compressing.\n" +
                    "Formula: (Active Compressing Time / Total Time) x 100%</color>\n\n" +
                    "<b><color=#FAFAFA>5. Pauses & Overall Score</color></b>\n" +
                    "<color=#D4D4D4>Interruptions exceeding 2.0s deduct 5.0 points per pause.\n" +
                    "Weights: Depth 40% + Rate 40% + Recoil 20%.</color>";
            }
        }
    }

    public void CloseInfoModal()
    {
        bool hasModernDashboard = dashboardView != null;
        if (infoModalPanel != null)
            infoModalPanel.SetActive(false);
        if (infoButton != null)
            infoButton.gameObject.SetActive(hasModernDashboard || (cprManager != null && cprManager.currentState == CPRLogicManager.ScenarioState.Summary));
        if (calibrateButton != null)
            calibrateButton.gameObject.SetActive(hasModernDashboard || (cprManager != null && cprManager.currentState != CPRLogicManager.ScenarioState.Summary));
        if (captureButton != null)
            captureButton.gameObject.SetActive(true);
        if (recordButton != null)
            recordButton.gameObject.SetActive(true);
        if (nextButton != null)
            nextButton.gameObject.SetActive(true);
    }

    private void OnRecordPressed()
    {
        if (videoRecorder == null)
            videoRecorder = FindFirstObjectByType<VRVideoRecorder>();

        if (videoRecorder != null)
            videoRecorder.ToggleRecording();
    }

    private void HandleRecordingStateChanged(bool isRecording)
    {
        if (recordButtonBackground != null)
            recordButtonBackground.color = isRecording ? RecordActiveBgColor : RecordIdleBgColor;

        if (recordIconImage != null)
        {
            if (isRecording && recordActiveSprite != null)
                recordIconImage.sprite = recordActiveSprite;
            else if (!isRecording && recordIdleSprite != null)
                recordIconImage.sprite = recordIdleSprite;
        }
    }

    private void OnCapturePressed()
    {
        if (screenshotCapture == null)
            screenshotCapture = FindFirstObjectByType<VRScreenshotCapture>();

        if (screenshotCapture != null)
            screenshotCapture.CaptureScreenshot();
        else
            VRScreenshotCapture.TriggerCapture();
    }

    private void HandleScreenshotCaptured(string savedPath)
    {
        if (captureIconImage == null && captureButtonLabel == null) return;

        if (captureFeedbackCoroutine != null)
            StopCoroutine(captureFeedbackCoroutine);
        captureFeedbackCoroutine = StartCoroutine(ShowCaptureFeedback());
    }

    private System.Collections.IEnumerator ShowCaptureFeedback()
    {
        if (captureIconImage != null)
            captureIconImage.color = CaptureSuccessColor;
        if (captureButtonLabel != null)
            captureButtonLabel.text = "<color=#4ADE80>Captured!</color>";

        yield return new WaitForSeconds(1.5f);

        if (captureIconImage != null)
            captureIconImage.color = CaptureIdleIconColor;
        if (captureButtonLabel != null)
            captureButtonLabel.text = "Capture";
        captureFeedbackCoroutine = null;
    }

    private void OnCalibratePressed()
    {
        if (espReceiver == null)
            espReceiver = FindFirstObjectByType<ESP32Receiver>();

        if (espReceiver != null)
            espReceiver.CalibrateBaseline();

        if (calibrateButtonLabel != null)
        {
            if (calibrateFeedbackCoroutine != null)
                StopCoroutine(calibrateFeedbackCoroutine);
            calibrateFeedbackCoroutine = StartCoroutine(ShowCalibrateFeedback());
        }
    }

    private System.Collections.IEnumerator ShowCalibrateFeedback()
    {
        bool isThai = dashboardView != null || (!string.IsNullOrEmpty(defaultCalibrateLabel) && defaultCalibrateLabel != "Calibrate");
        calibrateButtonLabel.text = isThai ? "<color=#4ADE80>ตั้งศูนย์แล้ว</color>" : "<color=#4ADE80>Zeroed!</color>";
        yield return new WaitForSeconds(1.2f);
        if (calibrateButtonLabel != null)
            calibrateButtonLabel.text = defaultCalibrateLabel;
        calibrateFeedbackCoroutine = null;
    }
}