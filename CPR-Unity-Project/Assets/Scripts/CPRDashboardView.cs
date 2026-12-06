using UnityEngine;
using UnityEngine.UI;
using TMPro;

// Drives the redesigned Thai dashboard + mini HUD in CPR_Office.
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

    [Header("Intro")]
    public TextMeshProUGUI instructionText;

    [Header("Compression tiles")]
    public Tile depthTile, rateTile, recoilTile, ccfTile;
    public TextMeshProUGUI feedbackText;
    public Image feedbackStripe;
    public TextMeshProUGUI scoreText;

    [Header("Footer")]
    public TextMeshProUGUI nextLabel;

    [Header("Mini HUD")]
    public TextMeshProUGUI hudDepthValue, hudDepthStatus, hudRateValue, hudRateStatus;
    public RectTransform hudGaugeFill;

    [Header("Summary")]
    public TextMeshProUGUI sumScore, sumVerdict, sumDepth, sumRate, sumRecoil, sumCcf, sumCount, sumPauses, sumTime;

    static readonly Color Good = new Color32(0x3D, 0xD6, 0xA3, 0xFF);
    static readonly Color Warn = new Color32(0xF5, 0xB5, 0x47, 0xFF);
    static readonly Color Muted = new Color32(0xC4, 0xCB, 0xD2, 0xFF);
    static readonly Color Ink = new Color32(0xF2, 0xF4, 0xF5, 0xFF);
    static readonly Color ChipText = new Color32(0x9A, 0xA3, 0xAD, 0xFF);
    static readonly Color ChipActiveText = new Color32(0x12, 0x16, 0x1C, 0xFF);
    static readonly Color Card = new Color32(0x19, 0x20, 0x2A, 0xFF);
    static readonly Color SegDone = new Color32(0x3D, 0xD6, 0xA3, 0xFF);
    static readonly Color SegTodo = new Color32(0x2A, 0x33, 0x3E, 0xFF);
    static readonly string[] StepNames = { "พบเหตุ", "ตรวจการหายใจ", "โทร 1669", "กดหน้าอก", "สรุปผล" };

    const float CmFullScale = 7f;
    static readonly string[] Instructions =
    {
        // Line breaks are written in: TMP breaks Thai mid-word when it wraps on its own.
        "คุณพบคนล้มหมดสติ\nอยู่ที่พื้นในออฟฟิศ\nดูความปลอดภัยรอบตัว\nก่อนเข้าไปช่วย",
        "ตบไหล่และเรียกเสียงดัง\nดูว่าหน้าอกขยับหรือไม่\nภายใน 10 วินาที",
        "ผู้ป่วยไม่หายใจ\nโทร 1669 ทันที\nและขอให้คนช่วยหาเครื่อง AED",
    };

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

        for (int i = 0; i < stepChips.Length; i++)
            stepChips[i].color = i < step ? SegDone : i == step ? Ink : SegTodo;
        SetText(stepTitle, $"<size=64%><color=#8A949E>ขั้นที่ {step + 1}/5</color></size>  {StepNames[step]}");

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

        var s = cpr.GetSummary();
        bool started = s.totalCompressions > 0;
        float depthCm = cpr.LastPeakDepth * CmFullScale;
        float bpm = cpr.CurrentBpm;

        int depthState = !started ? 0 : depthCm < 5f ? -1 : depthCm > 6f ? 1 : 2;  // 2 = good
        int rateState = !started || s.totalCompressions < 2 ? 0 : bpm < cpr.targetBpmMin ? -1 : bpm > cpr.targetBpmMax ? 1 : 2;

        SetTile(depthTile, started ? depthCm.ToString("0.0") : "–", depthState,
            depthState == 2 ? "พอดี (5–6)" : depthState == -1 ? "! ตื้นไป กดลึกขึ้น" : depthState == 1 ? "! ลึกไป เบาลง" : "เป้าหมาย 5–6");
        SetTile(rateTile, rateState == 0 ? "–" : bpm.ToString("0"), rateState,
            rateState == 2 ? "พอดี (100–120)" : rateState == -1 ? "! ช้าไป เร็วขึ้น" : rateState == 1 ? "! เร็วไป ช้าลง" : "เป้าหมาย 100–120");
        int recoilState = !started ? 0 : s.recoilPercentage >= 80f ? 2 : -1;
        SetTile(recoilTile, started ? s.recoilPercentage.ToString("0") : "–", recoilState,
            recoilState == 2 ? "ครบดี" : recoilState == -1 ? "! ยกมือให้สุด" : "เป้าหมาย 80% ขึ้นไป");
        int ccfState = !started ? 0 : cpr.CurrentCCF >= 80f ? 2 : -1;
        SetTile(ccfTile, cpr.CurrentCCF.ToString("0"), ccfState,
            ccfState == 2 ? "ต่อเนื่องดี" : ccfState == -1 ? "! พยายามกดต่อเนื่อง" : "เป้าหมาย 80% ขึ้นไป");

        scoreText.text = cpr.score.ToString("0");
        feedbackText.text = Feedback(started, depthState, rateState, recoilState);
        if (feedbackStripe != null)
        {
            bool allGood = started && depthState == 2 && (rateState == 2 || rateState == 0) && recoilState == 2
                && Time.time - cpr.LastCompressionTime <= cpr.pauseThresholdSeconds;
            feedbackStripe.color = !started ? Muted : allGood ? Good : Warn;
        }
    }

    string Feedback(bool started, int depthState, int rateState, int recoilState)
    {
        if (!started) return "วางมือกลางหน้าอก แล้วเริ่มกดได้เลย";
        if (Time.time - cpr.LastCompressionTime > cpr.pauseThresholdSeconds) return "อย่าหยุดกด กดต่อเนื่อง";
        if (depthState == -1) return "กดลึกขึ้นอีกนิด ให้ถึง 5 ซม.";
        if (depthState == 1) return "กดเบาลงหน่อย ไม่เกิน 6 ซม.";
        if (rateState == -1) return "กดเร็วขึ้นอีกนิด";
        if (rateState == 1) return "กดช้าลงหน่อย";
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
        bool rateOk = cpr.CurrentBpm >= cpr.targetBpmMin && cpr.CurrentBpm <= cpr.targetBpmMax;
        SetText(hudDepthValue, WithUnit(showDepth ? depthCm.ToString("0.0") : "–", "ซม."));
        SetStatus(hudDepthStatus, showDepth, depthOk, depthCm < 5f ? "! ตื้นไป" : "! ลึกไป");
        SetText(hudRateValue, WithUnit(started ? cpr.CurrentBpm.ToString("0") : "–", "/นาที"));
        SetStatus(hudRateStatus, started, rateOk, cpr.CurrentBpm < cpr.targetBpmMin ? "! ช้าไป" : "! เร็วไป");
    }

    void UpdateSummary()
    {
        var s = cpr.GetSummary();
        sumScore.text = s.finalScore.ToString("0");
        sumVerdict.text = s.finalScore >= 80f ? "ผ่าน ทำได้ดีมาก" : s.finalScore >= 60f ? "ผ่าน แต่ยังปรับได้อีก" : "ยังไม่ผ่าน ลองอีกครั้ง";
        sumVerdict.color = s.finalScore >= 60f ? Good : Warn;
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
        tile.background.color = state == 0 ? Card : Color.Lerp(Card, c, 0.18f);
    }

    static void SetStatus(TextMeshProUGUI t, bool started, bool ok, string bad)
    {
        if (t == null) return;
        t.text = !started ? "" : ok ? "พอดี" : bad;
        t.color = ok ? Good : Warn;
    }

    // Number big, unit small and grey, in one label so the unit always sits right after the number.
    static string WithUnit(string value, string unit) =>
        string.IsNullOrEmpty(unit) || value == "–" ? value : $"{value}<size=45%><color=#B8C0C8> {unit}</color></size>";

    static void SetText(TextMeshProUGUI t, string s) { if (t != null) t.text = s; }
    static void SetActive(GameObject go, bool on) { if (go != null && go.activeSelf != on) go.SetActive(on); }
}
