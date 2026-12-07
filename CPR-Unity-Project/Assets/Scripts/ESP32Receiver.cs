using System;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;
using TMPro;

public class ESP32Receiver : MonoBehaviour
{
    [Header("Core System References")]
    public CPRLogicManager cprManager;
    public CPRSensorSimulator simulator;

    [Header("3D Mannequin Visual")]
    public HumanChestCompressor chestCompressor;

    [Header("Main Board Display (Stationary)")]
    [Tooltip("ลาก GraphPanel บน Canvas บอร์ดใหญ่มาใส่")]
    public UIGraphRenderer mainGraphRenderer;

    [Header("Camera Mini-HUD (Player View)")]
    [Tooltip("ลาก GraphPanel บน Camera_HUD_Canvas มาใส่")]
    public UIGraphRenderer hudGraphRenderer;
    [Tooltip("ลาก DepthText บน Camera_HUD_Canvas มาใส่")]
    public TextMeshProUGUI hudDepthText;
    [Tooltip("ลาก BpmText บน Camera_HUD_Canvas มาใส่")]
    public TextMeshProUGUI hudBpmText;

    [Header("Network Settings")]
    public int listenPort = 8055;

    [Header("Hardware Depth Calibration")]
    [Tooltip("ตัวคูณความลึกจาก ESP32 (ส่งเป็น mm จริงอยู่แล้ว ใช้ 1) ถ้าหุ่นยุบได้ไม่ถึง 6 cm ให้ตั้งเป็น 6 ÷ ระยะที่ยุบได้สุด")]
    public float depthScaleMultiplier = 1f; // ESP32 already sends real mm

    [Header("Telemetry Monitoring")]
    public int latestPacketId = 0;
    public int rawPressure = 0;
    public long boardTimestampMs = 0;
    public int lostPacketCount = 0;

    private UdpClient udpClient;
    private Thread receiveThread;
    private bool isRunning = false;

    // Depth plus the board's own clock (seconds): Wi-Fi delivers packets in bursts, so arrival time is not press time.
    private readonly ConcurrentQueue<(float depth, double boardSec)> depthQueue = new ConcurrentQueue<(float, double)>();
    private double boardToUnitySec = double.NaN, lastBoardSec = double.NaN;
    private float latestNormalizedDepth = 0f;
    private int lastExpectedPacketId = -1;
    private string rawPayloadString = "";
    private bool hasNewPacket = false;
    private readonly object lockObject = new object();

    private float consoleLogTimer = 0f;
    private GameObject hudCanvasRoot;
    private bool wasCompressing = false;
    private float lastDisplayedHudBpm = -999f;

    void OnEnable()
    {
        if (cprManager != null)
        {
            cprManager.OnStatsReset -= HandleStatsReset;
            cprManager.OnStatsReset += HandleStatsReset;
        }
    }

    void Start()
    {
        if (hudGraphRenderer != null)
            hudCanvasRoot = hudGraphRenderer.GetComponentInParent<Canvas>(true)?.gameObject;
        else if (hudDepthText != null)
            hudCanvasRoot = hudDepthText.GetComponentInParent<Canvas>(true)?.gameObject;
        else if (hudBpmText != null)
            hudCanvasRoot = hudBpmText.GetComponentInParent<Canvas>(true)?.gameObject;

        wasCompressing = cprManager == null || cprManager.currentState == CPRLogicManager.ScenarioState.Compressions;
        if (hudCanvasRoot != null && !hudCanvasRoot.activeSelf)
            hudCanvasRoot.SetActive(true);

        ResetHudAndGraphs(clearMainGraph: false, isTestPhase: wasCompressing);
        StartListening();
    }

    private void StartListening()
    {
        try
        {
            CloseSocket();

            // เชื่อมต่อแบบ Raw Socket เพื่อป้องกัน Winsock Error 10013 บน Windows
            Socket socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            socket.Bind(new IPEndPoint(IPAddress.Any, listenPort));

            udpClient = new UdpClient { Client = socket, EnableBroadcast = true };

            isRunning = true;
            receiveThread = new Thread(ReceiveDataLoop)
            {
                IsBackground = true
            };
            receiveThread.Start();
            Debug.Log($"<color=cyan>[ESP32Receiver] UDP Socket opened on port {listenPort}</color>");
        }
        catch (Exception ex)
        {
            Debug.LogError($"[ESP32Receiver] Socket Error: {ex.Message}");
        }
    }

    private void ReceiveDataLoop()
    {
        IPEndPoint remoteEndPoint = new IPEndPoint(IPAddress.Any, 0);

        while (isRunning)
        {
            try
            {
                if (udpClient == null) break;

                byte[] data = udpClient.Receive(ref remoteEndPoint);
                string text = Encoding.UTF8.GetString(data).Trim();

                string[] tokens = text.Split(',');
                if (tokens.Length >= 3)
                {
                    if (int.TryParse(tokens[0], out int pId) &&
                        int.TryParse(tokens[1], out int pressVal) &&
                        long.TryParse(tokens[2], out long tMs))
                    {
                        bool isLocalMock = IPAddress.IsLoopback(remoteEndPoint.Address);
                        float scale = isLocalMock ? 1f : (depthScaleMultiplier > 0.1f ? depthScaleMultiplier : 0.1f);
                        float normalizedDepth = (pressVal / 4095f) * scale;
                        if (normalizedDepth < 0f) normalizedDepth = 0f;
                        else if (normalizedDepth > 1f) normalizedDepth = 1f;
                        depthQueue.Enqueue((normalizedDepth, tMs / 1000.0));

                        lock (lockObject)
                        {
                            if (lastExpectedPacketId != -1 && pId > lastExpectedPacketId + 1)
                            {
                                lostPacketCount += (pId - (lastExpectedPacketId + 1));
                            }
                            lastExpectedPacketId = pId;

                            latestPacketId = pId;
                            rawPressure = pressVal;
                            boardTimestampMs = tMs;
                            rawPayloadString = text;

                            latestNormalizedDepth = normalizedDepth;
                            hasNewPacket = true;
                        }
                    }
                }
            }
            catch (SocketException)
            {
                if (!isRunning) break;
            }
            catch (ObjectDisposedException)
            {
                if (!isRunning) break;
            }
            catch (Exception ex)
            {
                if (isRunning)
                {
                    Debug.LogWarning($"[ESP32Receiver] Receive error: {ex.Message}");
                }
            }
        }
    }

    void Update()
    {
        bool isCompressing = UpdateHudVisibilityAndResetIfNeeded();

        // ประมวลผลทุก packet ที่ค้างอยู่ในคิวตามลำดับ เพื่อไม่ให้ยอดคลื่น (Peak) หายเมื่อ Wi-Fi ส่งมาหลาย packet ต่อ 1 เฟรม
        while (depthQueue.TryDequeue(out var sample))
        {
            float queuedRawDepth = sample.depth;
            float sampleTime = ToUnityTime(sample.boardSec);
            float calibratedDepth = cprManager != null
                ? cprManager.ApplyHardwareBaseline(queuedRawDepth)
                : queuedRawDepth;

            if (cprManager != null)
                cprManager.ProcessSensorSample(calibratedDepth, sampleTime);

            if (hudGraphRenderer != null)
                hudGraphRenderer.AddPoint(calibratedDepth);

            if (isCompressing && mainGraphRenderer != null)
                mainGraphRenderer.AddPoint(calibratedDepth);
        }

        float rawDepth = 0f;
        int pId = 0;
        string rawText = "";
        bool newPacketThisFrame = false;

        lock (lockObject)
        {
            if (hasNewPacket)
            {
                hasNewPacket = false;
                newPacketThisFrame = true;

                rawDepth = latestNormalizedDepth;
                pId = latestPacketId;
                rawText = rawPayloadString;
            }
        }

        if (newPacketThisFrame)
        {
            float depth = cprManager != null
                ? Mathf.Clamp01(rawDepth - cprManager.HardwareBaseline)
                : rawDepth;

            // 1. สั่งโมเดล 3D ยุบหน้าอก (ใช้ค่าล่าสุดของเฟรม)
            if (chestCompressor != null)
                chestCompressor.SetDepth(depth);

            // 5. อัปเดตข้อมูลบนบอร์ดจำลองเดิมเฉพาะหน้าที่กำลังทดสอบ
            float depthCm = depth * 7.0f;

            if (isCompressing && simulator != null)
            {
                if (simulator.depthSlider != null)
                {
                    simulator.depthSlider.interactable = false;
                    simulator.depthSlider.SetValueWithoutNotify(depth);
                }

                if (simulator.depthValueText != null)
                    simulator.depthValueText.text = CPRUIDisplay.FormatDepthLabel(depth, 7.0f);
            }

            // 6. อัปเดตตัวเลข Depth บน Mini-HUD ของผู้เล่นตลอดเวลา (รวมถึงช่วงซ้อมมือก่อนทดสอบ)
            if (hudDepthText != null)
            {
                hudDepthText.text = CPRUIDisplay.FormatDepthLabel(depth, 7.0f, multiline: true);
            }

            // Debug Log ทุก 0.5 วินาที
            consoleLogTimer += Time.deltaTime;
            if (consoleLogTimer >= 0.5f)
            {
                consoleLogTimer = 0f;
                Debug.Log($"<color=lime>[ESP32 Live]</color> \"{rawText}\" | Depth: {depthCm:F1} cm | Packet: #{pId} | Loss: {lostPacketCount}");
            }
        }

        SyncHudBpmReadout();
    }

    // Board clock -> Unity clock. The offset is the smallest (arrival - board time) seen, i.e. the least-delayed packet.
    // It restarts only when the board clock runs backwards (reboot, or a switch to a source with an earlier clock):
    // a late burst after a Wi-Fi stall must keep its own spacing, not snap to the arrival time.
    private float ToUnityTime(double boardSec) => MapBoardTime(boardSec, Time.time, ref boardToUnitySec, ref lastBoardSec);

    public static float MapBoardTime(double boardSec, float now, ref double offset, ref double lastBoard)
    {
        double o = now - boardSec;
        if (double.IsNaN(offset) || boardSec < lastBoard || o < offset)
            offset = o;
        lastBoard = boardSec;
        return (float)(boardSec + offset);
    }

    /// <summary>
    /// ตั้งศูนย์ความลึกฝั่ง Unity ทันที (ESP32 ตั้งศูนย์เองตอนเปิดเครื่องและแก้ค่าเพี้ยนเองอยู่แล้ว)
    /// </summary>
    public void CalibrateBaseline()
    {
        float currentRawDepth;
        lock (lockObject) currentRawDepth = latestNormalizedDepth;

        if (cprManager != null)
            cprManager.CalibrateHardwareBaseline(currentRawDepth);

        if (chestCompressor != null)
            chestCompressor.SetDepth(0f);

        if (hudDepthText != null)
            hudDepthText.text = "<color=#A3A3A3>ความลึก:</color> <b>0.0 ซม.</b>\n<size=80%><color=#4ADE80>(ตั้งศูนย์แล้ว)</color></size>";

        Debug.Log("<color=cyan>[ESP32Receiver]</color> Local baseline calibrated.");
    }

    private void SyncHudBpmReadout()
    {
        if (hudBpmText == null || cprManager == null) return;

        float currentBpm = cprManager.CurrentBpm;
        if (Mathf.Abs(currentBpm - lastDisplayedHudBpm) < 0.5f && (currentBpm > 0f) == (lastDisplayedHudBpm > 0f))
            return;

        lastDisplayedHudBpm = currentBpm;
        hudBpmText.text = CPRUIDisplay.FormatBpmLabel(currentBpm, cprManager.targetBpmMin, cprManager.targetBpmMax, wideSpacing: false);
    }

    private bool UpdateHudVisibilityAndResetIfNeeded()
    {
        bool isCompressing = cprManager == null || cprManager.currentState == CPRLogicManager.ScenarioState.Compressions;
        if (isCompressing != wasCompressing)
        {
            ResetHudAndGraphs(clearMainGraph: isCompressing, isTestPhase: isCompressing);
            wasCompressing = isCompressing;
        }

        // เปิด Mini-HUD ติดกล้องตลอดเวลา เพื่อให้ดูค่าพื้นฐานและซ้อมมือก่อนเข้าสู่หน้าทดสอบได้
        if (hudCanvasRoot != null && !hudCanvasRoot.activeSelf)
        {
            hudCanvasRoot.SetActive(true);
        }

        return isCompressing;
    }

    private void HandleStatsReset()
    {
        bool isCompressing = cprManager == null || cprManager.currentState == CPRLogicManager.ScenarioState.Compressions;
        ResetHudAndGraphs(clearMainGraph: true, isTestPhase: isCompressing);
    }

    private void ResetHudAndGraphs(bool clearMainGraph, bool isTestPhase)
    {
        if (clearMainGraph && mainGraphRenderer != null)
            mainGraphRenderer.ClearGraph();
        if (hudGraphRenderer != null)
            hudGraphRenderer.ClearGraph();
        if (hudDepthText != null)
        {
            string readyTag = isTestPhase ? "(พร้อมกด)" : "(ซ้อมมือ)";
            hudDepthText.text = $"<color=#A3A3A3>ความลึก:</color> <b>0.0 ซม.</b>\n<size=80%><color=#E5E5E5>{readyTag}</color></size>";
        }
        if (hudBpmText != null)
        {
            hudBpmText.text = CPRUIDisplay.FormatBpmLabel(0f, wideSpacing: false);
            lastDisplayedHudBpm = 0f;
        }
    }

    private void CloseSocket()
    {
        isRunning = false;

        while (depthQueue.TryDequeue(out _)) { }

        if (udpClient != null)
        {
            try { udpClient.Close(); } catch { }
            udpClient = null;
        }

        if (receiveThread != null && receiveThread.IsAlive)
        {
            try { receiveThread.Abort(); } catch { }
            receiveThread = null;
        }
    }

    void OnDisable()
    {
        if (cprManager != null)
            cprManager.OnStatsReset -= HandleStatsReset;
        CloseSocket();
    }
    void OnDestroy()
    {
        if (cprManager != null)
            cprManager.OnStatsReset -= HandleStatsReset;
        CloseSocket();
    }
    void OnApplicationQuit() => CloseSocket();
}