using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

public class ThingsBoardBridge : MonoBehaviour
{
    public static ThingsBoardBridge Instance { get; private set; }

    [Header("ThingsBoard Configuration")]
    // The device access token lives in Assets/Resources/ThingsBoardToken.txt (gitignored, so it never reaches git).
    // That file holds either the token alone, or a full telemetry URL for a server other than serverHost.
    [SerializeField] private string serverHost = "https://eu.thingsboard.cloud";
    private string serverUrl;
    [SerializeField] private float uploadInterval = 0.25f; // ส่งข้อมูลทุก 0.25 วินาที (4 ครั้ง/วิ)

    [Header("Live CPR Telemetry")]
    public float currentDepth = 0f;
    public int currentBpm = 0;
    public int currentScore = 95;
    public float currentCcf = 88.5f;

    [System.Serializable]
    private class TelemetryPayload
    {
        public float depth;
        public int bpm;
        public int score;
        public float ccf;
    }

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private bool hasNewData = false;

    private void Start()
    {
        var file = Resources.Load<TextAsset>("ThingsBoardToken");
        string token = file != null ? file.text.Trim() : "";
        if (token.Length == 0 || token.StartsWith("PASTE_"))
        {
            Debug.LogWarning("[ThingsBoard] ยังไม่ได้ใส่ token ใน Assets/Resources/ThingsBoardToken.txt จึงไม่ส่งข้อมูลขึ้นเว็บ");
            return;
        }
        serverUrl = token.StartsWith("http") ? token : $"{serverHost}/api/v1/{token}/telemetry";
        StartCoroutine(SendTelemetryRoutine());
    }

    private IEnumerator SendTelemetryRoutine()
    {
        WaitForSeconds waitTime = new WaitForSeconds(uploadInterval);

        while (true)
        {
            yield return waitTime;
            if (!hasNewData) continue; // only send while CPRLogicManager feeds live values (step 4)
            hasNewData = false;

            TelemetryPayload payload = new TelemetryPayload
            {
                depth = Mathf.Round(currentDepth * 100f) / 100f,
                bpm = currentBpm,
                score = currentScore,
                ccf = Mathf.Round(currentCcf * 10f) / 10f
            };

            string jsonString = JsonUtility.ToJson(payload);
            byte[] bodyRaw = Encoding.UTF8.GetBytes(jsonString);

            using (UnityWebRequest request = new UnityWebRequest(serverUrl, "POST"))
            {
                request.uploadHandler = new UploadHandlerRaw(bodyRaw);
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("Content-Type", "application/json");
                request.timeout = 5; // เพิ่มจาก 2 เป็น 5 วินาที กันตัดการเชื่อมต่อก่อนถึงเซิร์ฟเวอร์ EU

                yield return request.SendWebRequest();

                // 2. ตรวจสอบว่าเว็บรับสำเร็จ (200 OK) หรือปฏิเสธ
                if (request.responseCode == 401 || request.responseCode == 404)
                {
                    Debug.LogError($"[ThingsBoard] token ใช้ไม่ได้ (HTTP {request.responseCode}) หยุดส่งข้อมูล: เช็ก token ใน ThingsBoardToken.txt และเซิร์ฟเวอร์ {serverHost}");
                    yield break;
                }
                if (request.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogError($"[ThingsBoard] ส่งไม่เข้า/เว็บไม่รับ! | ประเภท: {request.result} | HTTP: {request.responseCode} | สาเหตุ: {request.error} | ข้อความจากเว็บ: {request.downloadHandler.text}");
                }
            }
        }
    }

    public void UpdateCPRMetrics(float depth, int bpm, int score = 95, float ccf = 88.5f)
    {
        currentDepth = depth;
        currentBpm = bpm;
        currentScore = score;
        currentCcf = ccf;
        hasNewData = true;
    }
}