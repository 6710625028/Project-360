using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

public class ThingsBoardBridge : MonoBehaviour
{
    public static ThingsBoardBridge Instance { get; private set; }

    [Header("ThingsBoard Configuration")]
    [SerializeField] private string serverUrl = "https://eu.thingsboard.cloud/api/v1/j9dc08fokbnjanhcuojm/telemetry";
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

    private void Start()
    {
        StartCoroutine(SendTelemetryRoutine());
    }

    private IEnumerator SendTelemetryRoutine()
    {
        WaitForSeconds waitTime = new WaitForSeconds(uploadInterval);

        while (true)
        {
            yield return waitTime;

            TelemetryPayload payload = new TelemetryPayload
            {
                depth = Mathf.Round(currentDepth * 100f) / 100f,
                bpm = currentBpm,
                score = currentScore,
                ccf = Mathf.Round(currentCcf * 10f) / 10f
            };

            string jsonString = JsonUtility.ToJson(payload);
            byte[] bodyRaw = Encoding.UTF8.GetBytes(jsonString);

            // 1. แสดง Log ยืนยันว่ากำลังส่งจริง และส่งค่าอะไรออกไป
            Debug.Log($"[ThingsBoard] กำลังส่ง: {jsonString}");

            using (UnityWebRequest request = new UnityWebRequest(serverUrl, "POST"))
            {
                request.uploadHandler = new UploadHandlerRaw(bodyRaw);
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("Content-Type", "application/json");
                request.timeout = 5; // เพิ่มจาก 2 เป็น 5 วินาที กันตัดการเชื่อมต่อก่อนถึงเซิร์ฟเวอร์ EU

                yield return request.SendWebRequest();

                // 2. ตรวจสอบว่าเว็บรับสำเร็จ (200 OK) หรือปฏิเสธ
                if (request.result == UnityWebRequest.Result.Success)
                {
                    Debug.Log($"[ThingsBoard] เว็บรับข้อมูลสำเร็จ! (HTTP {request.responseCode})");
                }
                else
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
    }
}