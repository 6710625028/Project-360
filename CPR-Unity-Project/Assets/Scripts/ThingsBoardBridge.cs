using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

public class ThingsBoardBridge : MonoBehaviour
{
    public static ThingsBoardBridge Instance { get; private set; }

    [Header("ThingsBoard Configuration")]
    [Tooltip("ปล่อยว่างไว้เพื่ออ่านจาก .env นอกโฟลเดอร์ Assets (หรือ fallback ไป Assets/Resources/thingsboard_config.json ตอน Build APK)")]
    [SerializeField] private string serverUrl = "";
    [SerializeField] private float uploadInterval = 0.25f; // ส่งรวบชุดทุก 0.25 วินาที (~4 HTTP calls/s แต่ได้ความถี่คลื่นเต็ม ~30 จุด/วิ)

    private const string CONFIG_RESOURCE_NAME = "thingsboard_config";
    private const string TOKEN_PLACEHOLDER = "YOUR_THINGSBOARD_DEVICE_TOKEN";
    private const string DEFAULT_THINGSBOARD_HOST = "https://eu.thingsboard.cloud";
    private const int MaxBufferedSamples = 200;
    // ThingsBoard Cloud answers HTTP 500 to a request over 100 values (25 samples x 4 keys; measured 2026-12-06).
    // 20 leaves headroom: a 25-sample request also failed once in play.
    public const int MaxSamplesPerRequest = 20;

    [System.Serializable]
    private class ThingsBoardConfig
    {
        public string serverUrl;
    }

    public struct TelemetrySample
    {
        public long ts;
        public float depth;
        public int bpm;
        public int score;
        public float ccf;
    }

    [Header("Live CPR Telemetry")]
    public float currentDepth = 0f;
    public int currentBpm = 0;
    public int currentScore = 100;
    public float currentCcf = 0f;

    private readonly List<TelemetrySample> sampleBuffer = new List<TelemetrySample>();
    private long lastQueuedTsMs = 0;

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
        serverUrl = ResolveServerUrl();
        if (string.IsNullOrEmpty(serverUrl))
        {
            Debug.LogWarning("[ThingsBoard] ยังไม่ได้ตั้งค่า serverUrl (กรอกในไฟล์ .env นอกโฟลเดอร์ Assets หรือ Assets/Resources/thingsboard_config.json) — ข้ามการส่งขึ้นเว็บ");
            return;
        }

        StartCoroutine(SendTelemetryRoutine());
    }

    private string ResolveServerUrl()
    {
        if (!string.IsNullOrWhiteSpace(serverUrl) && !serverUrl.Contains(TOKEN_PLACEHOLDER))
        {
            return serverUrl.Trim();
        }

        string envUrl = TryLoadUrlFromEnv();
        if (!string.IsNullOrEmpty(envUrl))
        {
            return envUrl;
        }

        TextAsset configAsset = Resources.Load<TextAsset>(CONFIG_RESOURCE_NAME);
        if (configAsset != null)
        {
            ThingsBoardConfig config = JsonUtility.FromJson<ThingsBoardConfig>(configAsset.text);
            if (config != null && !string.IsNullOrWhiteSpace(config.serverUrl) && !config.serverUrl.Contains(TOKEN_PLACEHOLDER))
            {
                return config.serverUrl.Trim();
            }
        }

        // Also support friend's Assets/Resources/ThingsBoardToken.txt (either bare token or full telemetry URL)
        TextAsset tokenAsset = Resources.Load<TextAsset>("ThingsBoardToken");
        if (tokenAsset != null)
        {
            string raw = tokenAsset.text.Trim();
            if (!string.IsNullOrWhiteSpace(raw) && !raw.Contains(TOKEN_PLACEHOLDER))
            {
                return raw.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                    ? raw
                    : $"{DEFAULT_THINGSBOARD_HOST}/api/v1/{raw}/telemetry";
            }
        }

        return string.Empty;
    }

    private static string TryLoadUrlFromEnv()
    {
        string projectOrAppRoot = Directory.GetParent(Application.dataPath)?.FullName;
        if (!string.IsNullOrEmpty(projectOrAppRoot))
        {
            string url = ResolveServerUrlFromEnvFile(Path.Combine(projectOrAppRoot, ".env"));
            if (!string.IsNullOrEmpty(url)) return url;
        }

        return string.Empty;
    }

    public static Dictionary<string, string> ParseEnvFile(string envFilePath)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrEmpty(envFilePath) || !File.Exists(envFilePath))
        {
            return values;
        }

        foreach (string rawLine in File.ReadAllLines(envFilePath))
        {
            string line = rawLine.Trim();
            if (string.IsNullOrEmpty(line) || line.StartsWith("#")) continue;

            if (line.StartsWith("export ", StringComparison.OrdinalIgnoreCase))
                line = line.Substring(7).Trim();

            int eq = line.IndexOf('=');
            if (eq <= 0) continue;

            string key = line.Substring(0, eq).Trim();
            string val = line.Substring(eq + 1).Trim().Trim('"', '\'');
            values[key] = val;
        }

        return values;
    }

    public static string ResolveServerUrlFromEnvFile(string envFilePath)
    {
        return ResolveServerUrlFromEnv(ParseEnvFile(envFilePath));
    }

    public static string ResolveServerUrlFromEnv(Dictionary<string, string> values)
    {
        if (values == null || values.Count == 0)
        {
            return string.Empty;
        }

        if (values.TryGetValue("THINGSBOARD_SERVER_URL", out string fullUrl)
            && !string.IsNullOrWhiteSpace(fullUrl)
            && !fullUrl.Contains(TOKEN_PLACEHOLDER))
        {
            return fullUrl.Trim();
        }

        if (values.TryGetValue("THINGSBOARD_DEVICE_TOKEN", out string token)
            && !string.IsNullOrWhiteSpace(token)
            && !token.Contains(TOKEN_PLACEHOLDER))
        {
            string host = values.TryGetValue("THINGSBOARD_HOST", out string customHost) && !string.IsNullOrWhiteSpace(customHost)
                ? customHost.Trim().TrimEnd('/')
                : DEFAULT_THINGSBOARD_HOST;
            return $"{host}/api/v1/{token.Trim()}/telemetry";
        }

        return string.Empty;
    }

    private IEnumerator SendTelemetryRoutine()
    {
        WaitForSeconds waitTime = new WaitForSeconds(uploadInterval);
        WaitForSeconds backOff = new WaitForSeconds(1f);
        bool retrying = false;

        while (true)
        {
            // A backlog bigger than one request is sent straight away in several requests, not one per interval.
            if (sampleBuffer.Count < MaxSamplesPerRequest) yield return waitTime;

            if (sampleBuffer.Count == 0) continue;

            // ดึงชุดข้อมูลที่มี timestamp จริงออกมาก่อนส่ง HTTP เพื่อไม่ให้การรอ round-trip ไปเซิร์ฟเวอร์ EU บังการเก็บจุดคลื่นถัดไป
            List<TelemetrySample> batch = TakeBatch(sampleBuffer, MaxSamplesPerRequest);

            string jsonString = BuildTelemetryBatchJson(batch);
            byte[] bodyRaw = Encoding.UTF8.GetBytes(jsonString);

            Debug.Log($"[ThingsBoard] กำลังส่ง {batch.Count} จุด ({jsonString.Length} bytes)");

            using (UnityWebRequest request = new UnityWebRequest(serverUrl, "POST"))
            {
                request.uploadHandler = new UploadHandlerRaw(bodyRaw);
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("Content-Type", "application/json");
                request.timeout = 5; // เพิ่มจาก 2 เป็น 5 วินาที กันตัดการเชื่อมต่อก่อนถึงเซิร์ฟเวอร์ EU

                yield return request.SendWebRequest();

                if (request.result == UnityWebRequest.Result.Success)
                {
                    Debug.Log($"[ThingsBoard] เว็บรับข้อมูลสำเร็จ! (HTTP {request.responseCode}, {batch.Count} pts)");
                    retrying = false;
                    continue;
                }

                // ThingsBoard Cloud's free plan answers 500 to bursts of back-to-back requests:
                // put the batch back, wait 1 s and send it once more, so a burst does not lose data.
                if (!retrying && (request.responseCode == 500 || request.responseCode == 429))
                {
                    retrying = true;
                    sampleBuffer.InsertRange(0, batch);
                    if (sampleBuffer.Count > MaxBufferedSamples)
                        sampleBuffer.RemoveRange(0, sampleBuffer.Count - MaxBufferedSamples);
                    Debug.LogWarning($"[ThingsBoard] เว็บไม่รับชั่วคราว (HTTP {request.responseCode}) — รอ 1 วินาทีแล้วส่ง {batch.Count} จุดนี้ใหม่");
                }
                else
                {
                    retrying = false;
                    Debug.LogError($"[ThingsBoard] ส่งไม่เข้า/เว็บไม่รับ! | ประเภท: {request.result} | HTTP: {request.responseCode} | สาเหตุ: {request.error} | ข้อความจากเว็บ: {request.downloadHandler.text}");
                }
            }
            yield return backOff;
        }
    }

    public static List<TelemetrySample> TakeBatch(List<TelemetrySample> buffer, int max)
    {
        int n = Mathf.Min(buffer.Count, max);
        var batch = buffer.GetRange(0, n);
        buffer.RemoveRange(0, n);
        return batch;
    }

    public static string BuildTelemetryBatchJson(IReadOnlyList<TelemetrySample> samples)
    {
        var sb = new StringBuilder(samples.Count * 80);
        sb.Append('[');
        for (int i = 0; i < samples.Count; i++)
        {
            if (i > 0) sb.Append(',');
            TelemetrySample s = samples[i];
            float depthRounded = Mathf.Round(s.depth * 100f) / 100f;
            float ccfRounded = Mathf.Round(s.ccf * 10f) / 10f;
            sb.Append("{\"ts\":");
            sb.Append(s.ts.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"values\":{\"depth\":");
            sb.Append(depthRounded.ToString("0.##", CultureInfo.InvariantCulture));
            sb.Append(",\"bpm\":");
            sb.Append(s.bpm.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"score\":");
            sb.Append(s.score.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"ccf\":");
            sb.Append(ccfRounded.ToString("0.#", CultureInfo.InvariantCulture));
            sb.Append("}}");
        }
        sb.Append(']');
        return sb.ToString();
    }

    public void UpdateCPRMetrics(float depth, int bpm, int score = 100, float ccf = 0f)
    {
        currentDepth = depth;
        currentBpm = bpm;
        currentScore = score;
        currentCcf = ccf;

        long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        long ts = nowMs > lastQueuedTsMs ? nowMs : lastQueuedTsMs + 1;
        lastQueuedTsMs = ts;

        if (sampleBuffer.Count >= MaxBufferedSamples)
        {
            sampleBuffer.RemoveAt(0);
        }

        sampleBuffer.Add(new TelemetrySample
        {
            ts = ts,
            depth = depth,
            bpm = bpm,
            score = score,
            ccf = ccf
        });
    }

    public int PendingSampleCount => sampleBuffer.Count;

    public void ResetMetrics()
    {
        currentDepth = 0f;
        currentBpm = 0;
        currentScore = 100;
        currentCcf = 0f;
        sampleBuffer.Clear();
    }
}