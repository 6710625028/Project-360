using UnityEngine;
using UnityEngine.UI;
using TMPro;

// Drives the Thai dashboard + mini HUD in CPR_Office (pool-deck look: pace-clock dial for rate, depth marker for depth).
// Reads CPRLogicManager only; the original CPRUIDisplay labels are not used in this scene.
public class CPRDashboardView : MonoBehaviour
{
    [System.Serializable]
    public class Tile
    {
        public Image background;
        public TextMeshProUGUI value;
        public TextMeshProUGUI status;
        public string unit;
    }

    public CPRLogicManager cpr;

    [Header("Groups shown per step")]
    public GameObject introGroup;        // steps 1-3
    public GameObject compressionGroup;  // step 4
    public GameObject summaryGroup;      // step 5
    public GameObject timerGroup;

    [Header("Header")]
    public TextMeshProUGUI stepTitle;
    public Image[] stepChips;              // progress segments, one per step
    public TextMeshProUGUI[] stepLabels;   // unused since the redesign; kept so older scenes still load
    public TextMeshProUGUI timerText;
    public Image timerRing;                // dial rim: fills with the time left in the 2-minute cycle

    [Header("Intro")]
    public TextMeshProUGUI instructionText;

    [Header("Compression readouts")]
    public Tile depthTile, rateTile, recoilTile, ccfTile;   // depth/rate have no background: they live in the marker and the dial
    public RectTransform rateNeedle;       // rotates over the dial: 60 /min far left, 160 /min far right
    public RectTransform depthWater;       // live depth, rises from 0 cm
    public RectTransform depthPeakMark;    // last compression's depth, held until the next press
    public TextMeshProUGUI feedbackText;
    public Image cueBar;                   // yellow = what to do now; red while the trainee has stopped pressing
    public TextMeshProUGUI scoreText;
    public GameObject testerTools;         // simulator buttons + slider strip: step 4 only

    [Header("Footer")]
    public TextMeshProUGUI nextLabel;
    public Image nextButton;

    [Header("Mini HUD")]
    public TextMeshProUGUI hudDepthValue, hudDepthStatus, hudRateValue, hudRateStatus;
    public RectTransform hudGaugeFill;

    [Header("Summary")]
    public TextMeshProUGUI sumScore, sumVerdict, sumDepth, sumRate, sumRecoil, sumCcf, sumCount, sumPauses, sumTime;
    public Image sumScoreRing;             // dial rim filled to the score
    public Image[] sumBars;                // depth, rate, recoil, CCF: filled to their %

    // Same values as CPROfficeBuilder's palette.
    static readonly Color Good = new Color32(0x3D, 0xD6, 0xA3, 0xFF);
    static readonly Color Warn = new Color32(0xFF, 0x6B, 0x5E, 0xFF);   // off-target: light lifeguard red, readable on navy
    static readonly Color Muted = new Color32(0x9F, 0xC0, 0xDD, 0xFF);
    static readonly Color Ink = new Color32(0xF4, 0xF7, 0xFA, 0xFF);
    static readonly Color Well = new Color32(0x07, 0x1C, 0x33, 0xFF);
    static readonly Color Rescue = new Color32(0xFF, 0xD2, 0x3F, 0xFF);
    static readonly Color Lifeguard = new Color32(0xE0, 0x3A, 0x2F, 0xFF);
    static readonly Color Navy = new Color32(0x0B, 0x2A, 0x4A, 0xFF);
    static readonly Color SegTodo = new Color32(0x1E, 0x4A, 0x75, 0xFF);
    public const float BpmMin = 60f, BpmMax = 160f, DialSweep = 120f; // needle range: ±120° from the top
    static readonly string[] StepNames = { "พบเหตุ", "ตรวจการหายใจ", "โทร 1669", "กดหน้าอก", "สรุปผล" };

    const float CmFullScale = 7f;
    int shownStep = -1;
    readonly float[] pct = new float[4];
    static readonly string[] Instructions =
    {
        // One headline, then one whole phrase per line: TMP breaks Thai mid-word when it wraps on its own.
        Steps("พบคนหมดสติ", "ดูว่ารอบตัวปลอดภัย", "เดินเข้าไปหาผู้ป่วย"),
        Steps("ตรวจการตอบสนอง", "ตบไหล่ เรียกเสียงดัง", "ดูว่าหน้าอกขยับไหม", "ใช้เวลาไม่เกิน 10 วินาที"),
        Steps("ผู้ป่วยไม่หายใจ", "โทร 1669 ทันที", "ขอให้คนช่วยหา AED"),
    };

    static string Steps(string headline, params string[] actions)
    {
        var sb = new System.Text.StringBuilder($"<size=130%><b>{headline}</b></size>\n<size=35%> </size>");
        for (int i = 0; i < actions.Length; i++)
            sb.Append($"\n<color=#9FC0DD>{i + 1}</color>  {actions[i]}");
        return sb.ToString();
    }

    void Awake()
    {
        // Break Thai lines only between words, for every text on the dashboard and the mini HUD.
        AttachThaiBreaks(transform);
        if (hudDepthValue != null) AttachThaiBreaks(hudDepthValue.canvas.transform);
    }

    static void AttachThaiBreaks(Transform root)
    {
        foreach (var t in root.GetComponentsInChildren<TMP_Text>(true))
        {
            t.textPreprocessor = ThaiLineBreaker.Instance;
            t.SetAllDirty();
        }
    }

    void Update()
    {
        if (cpr == null) return;
        var state = cpr.currentState;
        int step = (int)state;

        SetActive(introGroup, step <= 2);
        SetActive(compressionGroup, state == CPRLogicManager.ScenarioState.Compressions);
        SetActive(summaryGroup, state == CPRLogicManager.ScenarioState.Summary);
        SetActive(timerGroup, state == CPRLogicManager.ScenarioState.Compressions);
        SetActive(testerTools, state == CPRLogicManager.ScenarioState.Compressions);

        // Step segments: done green, current yellow, still to come navy.
        for (int i = 0; i < stepChips.Length; i++)
            stepChips[i].color = i < step ? Good : i == step ? Rescue : SegTodo;
        if (step != shownStep) // rebuild the title string only when the step changes, not every frame
        {
            shownStep = step;
            SetText(stepTitle, $"<size=64%><color=#9FC0DD>ขั้นที่ {step + 1}/5</color></size>  {StepNames[step]}");
        }

        if (nextButton != null) nextButton.color = step <= 2 ? Rescue : Ink; // yellow only while moving on is the thing to do
        if (nextLabel != null)
            nextLabel.text = state == CPRLogicManager.ScenarioState.Summary ? "เริ่มใหม่"
                : state == CPRLogicManager.ScenarioState.Compressions ? "จบการฝึก" : "ถัดไป";

        if (step <= 2 && instructionText != null) instructionText.text = Instructions[step];
        if (state == CPRLogicManager.ScenarioState.Compressions) UpdateCompressions();
        if (state == CPRLogicManager.ScenarioState.Summary) UpdateSummary();
        UpdateHud(state == CPRLogicManager.ScenarioState.Compressions);
    }

    void UpdateCompressions()
    {
        float t = cpr.TimeRemaining;
        timerText.text = $"{Mathf.FloorToInt(t / 60f):00}:{Mathf.FloorToInt(t % 60f):00}";
        if (timerRing != null) timerRing.fillAmount = cpr.cprCycleDuration > 0f ? t / cpr.cprCycleDuration : 0f;

        var s = cpr.GetSummary();
        bool started = s.totalCompressions > 0;
        float depthCm = cpr.LastPeakDepth * CmFullScale;
        float bpm = cpr.CurrentBpm;

        int depthState = !started ? 0 : depthCm < 5f ? -1 : depthCm > 6f ? 1 : 2;  // 2 = good
        bool stopped = started && Time.time - cpr.LastCompressionTime > cpr.pauseThresholdSeconds;
        int rateState = !started || bpm <= 0f || stopped ? 0 : bpm < cpr.targetBpmMin ? -1 : bpm > cpr.targetBpmMax ? 1 : 2;

        SetTile(depthTile, started ? depthCm.ToString("0.0") : "–", depthState,
            depthState == 2 ? "พอดี" : depthState == -1 ? "ตื้นไป" : depthState == 1 ? "ลึกไป" : "เป้า 5–6 ซม.");
        SetTile(rateTile, rateState == 0 ? "–" : bpm.ToString("0"), stopped ? -1 : rateState,
            stopped ? "หยุดกด" : rateState == 2 ? "พอดี" : rateState == -1 ? "ช้าไป" : rateState == 1 ? "เร็วไป" : "เป้า 100–120");

        if (rateNeedle != null)
        {
            float target = -DialAngle(rateState != 0 ? bpm : BpmMin); // rests at the left stop when there is no live rate
            float now = rateNeedle.localEulerAngles.z;
            rateNeedle.localRotation = Quaternion.Euler(0f, 0f, Mathf.LerpAngle(now, target, 1f - Mathf.Exp(-10f * Time.deltaTime)));
        }
        if (depthPeakMark != null)
        {
            depthPeakMark.gameObject.SetActive(started);
            var h = ((RectTransform)depthPeakMark.parent).rect.height;
            depthPeakMark.anchoredPosition = new Vector2(depthPeakMark.anchoredPosition.x, h * Mathf.Clamp01(cpr.LastPeakDepth));
        }
        if (depthWater != null)
            depthWater.sizeDelta = new Vector2(depthWater.sizeDelta.x, ((RectTransform)depthWater.parent).rect.height * Mathf.Clamp01(cpr.CurrentDepth));
        int recoilState = !started ? 0 : s.recoilPercentage >= 80f ? 2 : -1;
        SetTile(recoilTile, started ? s.recoilPercentage.ToString("0") : "–", recoilState,
            recoilState == 2 ? "ครบดี" : recoilState == -1 ? "ยกมือให้สุด" : "เป้าหมาย 80% ขึ้นไป");
        int ccfState = !started ? 0 : cpr.CurrentCCF >= 80f ? 2 : -1;
        SetTile(ccfTile, cpr.CurrentCCF.ToString("0"), ccfState,
            ccfState == 2 ? "ต่อเนื่องดี" : ccfState == -1 ? "กดให้ต่อเนื่อง" : "เป้าหมาย 80% ขึ้นไป");

        scoreText.text = cpr.score.ToString("0");
        feedbackText.text = Feedback(started, depthState, rateState, recoilState, depthCm, bpm);
        if (cueBar != null)
        {
            cueBar.color = stopped ? Lifeguard : Rescue;
            feedbackText.color = stopped ? Ink : Navy;
        }
    }

    // Clockwise degrees from the top of the dial; 110 /min points straight up.
    public static float DialAngle(float bpm) =>
        (Mathf.Clamp(bpm, BpmMin, BpmMax) - (BpmMin + BpmMax) / 2f) / ((BpmMax - BpmMin) / 2f) * DialSweep;

    // The figure to fix goes in the instruction itself, so the loudest thing on screen is what to change.
    string Feedback(bool started, int depthState, int rateState, int recoilState, float depthCm, float bpm)
    {
        if (!started) return "วางมือกลางหน้าอก แล้วเริ่มกดได้เลย";
        if (Time.time - cpr.LastCompressionTime > cpr.pauseThresholdSeconds) return "อย่าหยุดกด กดต่อเนื่อง";
        if (depthState == -1) return $"กดลึกขึ้น  {depthCm:0.0} → 5 ซม.";
        if (depthState == 1) return $"กดเบาลง  {depthCm:0.0} → 6 ซม.";
        if (rateState == -1) return $"กดเร็วขึ้น  {bpm:0} → 100 /นาที";
        if (rateState == 1) return $"กดช้าลง  {bpm:0} → 120 /นาที";
        if (recoilState == -1) return "ยกมือให้หน้าอกคืนตัวสุดทุกครั้ง";
        return "ดีมาก รักษาจังหวะนี้ไว้";
    }

    void UpdateHud(bool active)
    {
        float live = cpr.CurrentDepth;
        if (hudGaugeFill != null)
        {
            var parent = (RectTransform)hudGaugeFill.parent;
            hudGaugeFill.sizeDelta = new Vector2(hudGaugeFill.sizeDelta.x, parent.rect.height * Mathf.Clamp01(live));
        }
        bool started = active && cpr.GetSummary().totalCompressions > 0;
        float depthCm = started ? (cpr.LastPeakDepth * CmFullScale) : (live * CmFullScale);
        bool showDepth = started || live > 0.03f;
        bool depthOk = depthCm >= 5f && depthCm <= 6f;
        bool hasRate = started && cpr.CurrentBpm > 0f;
        bool rateOk = cpr.CurrentBpm >= cpr.targetBpmMin && cpr.CurrentBpm <= cpr.targetBpmMax;
        SetText(hudDepthValue, WithUnit(showDepth ? depthCm.ToString("0.0") : "–", "ซม."));
        SetStatus(hudDepthStatus, showDepth, depthOk, depthCm < 5f ? "ตื้นไป" : "ลึกไป");
        SetText(hudRateValue, WithUnit(hasRate ? cpr.CurrentBpm.ToString("0") : "–", "/นาที"));
        SetStatus(hudRateStatus, hasRate, rateOk, cpr.CurrentBpm < cpr.targetBpmMin ? "ช้าไป" : "เร็วไป");
    }

    void UpdateSummary()
    {
        var s = cpr.GetSummary();
        sumScore.text = s.finalScore.ToString("0");
        sumVerdict.text = s.finalScore >= 80f ? "ผ่าน ทำได้ดีมาก" : s.finalScore >= 60f ? "ผ่าน แต่ยังปรับได้อีก" : "ยังไม่ผ่าน ลองอีกครั้ง";
        sumVerdict.color = s.finalScore >= 60f ? Good : Warn;
        if (sumScoreRing != null) { sumScoreRing.fillAmount = s.finalScore / 100f; sumScoreRing.color = s.finalScore >= 60f ? Good : Warn; }
        if (sumBars != null && sumBars.Length == 4)
        {
            pct[0] = s.depthPercentage; pct[1] = s.ratePercentage; pct[2] = s.recoilPercentage; pct[3] = s.ccfPercentage;
            for (int i = 0; i < 4; i++) { sumBars[i].fillAmount = pct[i] / 100f; sumBars[i].color = pct[i] >= 80f ? Good : Warn; }
        }
        sumDepth.text = $"{s.depthPercentage:0}%";
        sumRate.text = $"{s.ratePercentage:0}%";
        sumRecoil.text = $"{s.recoilPercentage:0}%";
        sumCcf.text = $"{s.ccfPercentage:0}%";
        sumCount.text = WithUnit(s.totalCompressions.ToString(), "ครั้ง");
        sumPauses.text = WithUnit(s.pauseCount.ToString(), "ครั้ง");
        sumTime.text = $"{Mathf.FloorToInt(s.totalTimeSeconds / 60f):00}:{Mathf.FloorToInt(s.totalTimeSeconds % 60f):00}";
    }

    static void SetTile(Tile tile, string value, int state, string status)
    {
        tile.value.text = WithUnit(value, tile.unit);
        tile.status.text = status;
        Color c = state == 2 ? Good : state == 0 ? Muted : Warn;
        tile.status.color = c;
        if (tile.background != null) tile.background.color = state == 0 ? Well : Color.Lerp(Well, c, 0.16f);
    }

    static void SetStatus(TextMeshProUGUI t, bool started, bool ok, string bad)
    {
        if (t == null) return;
        t.text = !started ? "" : ok ? "พอดี" : bad;
        t.color = ok ? Good : Warn;
    }

    // Number big, unit small and grey, in one label so the unit always sits right after the number.
    static string WithUnit(string value, string unit) =>
        string.IsNullOrEmpty(unit) || value == "–" ? value : $"{value}<size=45%><color=#9FC0DD> {unit}</color></size>";

    static void SetText(TextMeshProUGUI t, string s) { if (t != null) t.text = s; }
    static void SetActive(GameObject go, bool on) { if (go != null && go.activeSelf != on) go.SetActive(on); }
}
