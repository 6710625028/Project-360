using System;
using System.Collections;
using System.IO;
using TMPro;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

/// <summary>
/// Records VR headset gameplay into H.264 MP4 video on PICO 4 (via VrMp4Recorder.java MediaCodec + MediaMuxer)
/// using non-blocking AsyncGPUReadback so VR framerate stays smooth, and saves to Movies/VR_CPR.
/// </summary>
public class VRVideoRecorder : MonoBehaviour
{
    public static VRVideoRecorder Instance { get; private set; }

    [Header("Recording Settings")]
    public Camera sourceCamera;
    public int recordWidth = 1280;
    public int recordHeight = 720;
    public int targetFps = 24;
    public int videoBitRate = 4000000;
    public float maxDurationSeconds = 300f;
    public string gallerySubfolder = "VR_CPR";

    public bool IsRecording { get; private set; }
    public float RecordedSeconds => IsRecording ? (Time.unscaledTime - recordingStartTime) : 0f;

    public event Action<bool> OnRecordingStateChanged;
    public event Action<string> OnRecordingSaved;

    private Camera recordCamera;
    private RenderTexture recordRt;
    private Coroutine captureLoopCoroutine;
    private float recordingStartTime;
    private int pendingReadbacks = 0;

    private byte[] managedRgbaBuffer;
    private sbyte[] signedRgbaBuffer;

    private GameObject recIndicatorGo;
    private TextMeshProUGUI recIndicatorText;

#if UNITY_ANDROID && !UNITY_EDITOR
    private AndroidJavaObject javaRecorder;
#else
    private string editorSessionDir;
    private int editorFrameCounter;
#endif
    private string activeSessionName;
    private string activeFallbackPath;

    private void Awake()
    {
        if (Instance == null)
            Instance = this;
        else if (Instance != this)
        {
            Destroy(this);
            return;
        }

        if (sourceCamera == null)
            sourceCamera = GetComponent<Camera>();
        if (sourceCamera == null)
            sourceCamera = Camera.main;

        EnsureRecIndicator();
    }

    private void OnApplicationPause(bool pauseStatus)
    {
        if (pauseStatus && IsRecording)
            StopRecording();
    }

    private void OnDestroy()
    {
        if (IsRecording)
            StopRecording();

        if (Instance == this)
            Instance = null;

        ReleaseRenderTexture();
    }

    public bool ToggleRecording()
    {
        return IsRecording ? StopRecording() : StartRecording();
    }

    public bool StartRecording()
    {
        if (IsRecording) return true;

        if (sourceCamera == null)
            sourceCamera = Camera.main;
        if (sourceCamera == null)
        {
            Debug.LogWarning("[VRVideoRecorder] No source camera found.");
            return false;
        }

        recordWidth &= ~1;
        recordHeight &= ~1;
        activeSessionName = $"CPR_Video_{DateTime.Now:yyyyMMdd_HHmmss}.mp4";
        string recordingsDir = Path.Combine(Application.persistentDataPath, "Recordings");
        Directory.CreateDirectory(recordingsDir);
        activeFallbackPath = Path.Combine(recordingsDir, activeSessionName);

#if UNITY_ANDROID && !UNITY_EDITOR
        string tempMp4Path = Path.Combine(Application.temporaryCachePath, "temp_" + activeSessionName);
        try
        {
            javaRecorder = new AndroidJavaObject("com.tu.vrcpr.VrMp4Recorder");
            bool started = javaRecorder.Call<bool>("start", tempMp4Path, recordWidth, recordHeight, targetFps, videoBitRate);
            if (!started)
            {
                javaRecorder.Dispose();
                javaRecorder = null;
                VRScreenshotCapture.Instance?.ShowHudStatus("<color=#F87171>Video Init Failed</color>", 2.2f);
                return false;
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[VRVideoRecorder] Failed to start Android recorder: {ex.Message}");
            javaRecorder?.Dispose();
            javaRecorder = null;
            VRScreenshotCapture.Instance?.ShowHudStatus("<color=#F87171>Video Encoder Error</color>", 2.2f);
            return false;
        }
#else
        editorSessionDir = Path.Combine(recordingsDir, Path.GetFileNameWithoutExtension(activeSessionName));
        Directory.CreateDirectory(editorSessionDir);
        editorFrameCounter = 0;
#endif

        EnsureRenderTexture();
        int byteCount = recordWidth * recordHeight * 4;
        if (managedRgbaBuffer == null || managedRgbaBuffer.Length != byteCount)
            managedRgbaBuffer = new byte[byteCount];
        if (signedRgbaBuffer == null || signedRgbaBuffer.Length != byteCount)
            signedRgbaBuffer = new sbyte[byteCount];

        IsRecording = true;
        recordingStartTime = Time.unscaledTime;
        pendingReadbacks = 0;

        UpdateRecIndicator(0f, true);
        OnRecordingStateChanged?.Invoke(true);
        captureLoopCoroutine = StartCoroutine(CaptureFramesRoutine());

        Debug.Log($"<color=cyan>[VRVideoRecorder]</color> Recording started -> {activeSessionName}");
        return true;
    }

    public bool StopRecording()
    {
        if (!IsRecording) return false;

        IsRecording = false;
        if (captureLoopCoroutine != null)
        {
            StopCoroutine(captureLoopCoroutine);
            captureLoopCoroutine = null;
        }

        UpdateRecIndicator(0f, false);
        OnRecordingStateChanged?.Invoke(false);

        string savedPath = null;
#if UNITY_ANDROID && !UNITY_EDITOR
        if (javaRecorder != null)
        {
            try
            {
                using (AndroidJavaClass unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (AndroidJavaObject activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
                {
                    savedPath = javaRecorder.Call<string>("stopAndSave", activity, activeSessionName, gallerySubfolder, activeFallbackPath);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[VRVideoRecorder] Error stopping recorder: {ex.Message}");
            }
            finally
            {
                javaRecorder.Dispose();
                javaRecorder = null;
            }
        }
#else
        savedPath = editorSessionDir;
#endif

        if (!string.IsNullOrEmpty(savedPath))
        {
            VRScreenshotCapture.Instance?.ShowHudStatus($"<color=#4ADE80><b>Video Saved!</b></color>\n<size=80%>{savedPath}</size>", 2.8f);
            Debug.Log($"<color=lime>[VRVideoRecorder]</color> Saved video -> {savedPath}");
            OnRecordingSaved?.Invoke(savedPath);
        }
        else
        {
            VRScreenshotCapture.Instance?.ShowHudStatus("<color=#F87171>Video Save Failed</color>", 2.0f);
        }

        return true;
    }

    private IEnumerator CaptureFramesRoutine()
    {
        float interval = 1f / Mathf.Max(5, targetFps);
        float nextFrameTime = Time.unscaledTime;

        while (IsRecording)
        {
            yield return new WaitForEndOfFrame();
            if (!IsRecording) yield break;

            float elapsed = Time.unscaledTime - recordingStartTime;
            UpdateRecIndicator(elapsed, true);

            if (elapsed >= maxDurationSeconds)
            {
                StopRecording();
                yield break;
            }

            if (Time.unscaledTime < nextFrameTime || pendingReadbacks >= 2)
                continue;

            nextFrameTime += interval;
            if (nextFrameTime < Time.unscaledTime)
                nextFrameTime = Time.unscaledTime + interval;

            CaptureSingleFrame(elapsed);
        }
    }

    private void CaptureSingleFrame(float elapsedSeconds)
    {
        VRCaptureUtility.EnsureCaptureCamera(sourceCamera, ref recordCamera, "VRVideoRecordCamera");
        VRCaptureUtility.ConfigureCaptureCamera(sourceCamera, recordCamera, recordWidth, recordHeight);
        EnsureRenderTexture();

        recordCamera.targetTexture = recordRt;
        recordCamera.Render();
        recordCamera.targetTexture = null;

        long ptsUs = (long)(elapsedSeconds * 1_000_000.0);
        pendingReadbacks++;

        AsyncGPUReadback.Request(recordRt, 0, TextureFormat.RGBA32, request =>
        {
            pendingReadbacks = Mathf.Max(0, pendingReadbacks - 1);
            if (!IsRecording || request.hasError)
                return;

            NativeArray<byte> data = request.GetData<byte>();
            int expectedBytes = recordWidth * recordHeight * 4;
            if (!data.IsCreated || data.Length < expectedBytes)
                return;

#if UNITY_ANDROID && !UNITY_EDITOR
            if (javaRecorder == null) return;
            data.CopyTo(managedRgbaBuffer);
            Buffer.BlockCopy(managedRgbaBuffer, 0, signedRgbaBuffer, 0, expectedBytes);
            // Camera.Render() into a RenderTexture + AsyncGPUReadback yields bottom-up rows across GLES and Vulkan;
            // MP4 YUV420 expects top-down rows, so always flip vertically.
            const bool flipVertical = true;
            javaRecorder.Call<bool>("submitRgbaFrame", signedRgbaBuffer, ptsUs, flipVertical);
#else
            // In Editor simulation, save 1 preview frame per second into persistentDataPath/Recordings/
            if (editorFrameCounter % Mathf.Max(1, targetFps) == 0 && !string.IsNullOrEmpty(editorSessionDir))
            {
                Texture2D preview = new Texture2D(recordWidth, recordHeight, TextureFormat.RGBA32, false, linear: false);
                preview.LoadRawTextureData(data);
                preview.Apply();
                byte[] png = preview.EncodeToPNG();
                Destroy(preview);
                File.WriteAllBytes(Path.Combine(editorSessionDir, $"frame_{editorFrameCounter:0000}.png"), png);
            }
            editorFrameCounter++;
#endif
        });
    }

    private void EnsureRenderTexture()
    {
        if (recordRt != null && (recordRt.width != recordWidth || recordRt.height != recordHeight))
            ReleaseRenderTexture();

        if (recordRt == null)
        {
            recordRt = new RenderTexture(recordWidth, recordHeight, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            recordRt.Create();
        }
    }

    private void ReleaseRenderTexture()
    {
        if (recordRt != null)
        {
            recordRt.Release();
            Destroy(recordRt);
            recordRt = null;
        }
    }

    private void EnsureRecIndicator()
    {
        if (recIndicatorGo != null) return;

        GameObject hudCanvas = GameObject.Find("Camera_HUD_Canvas");
        if (hudCanvas == null) return;

        recIndicatorGo = new GameObject("RecordingBadge", typeof(RectTransform), typeof(Image));
        recIndicatorGo.transform.SetParent(hudCanvas.transform, false);

        RectTransform rt = recIndicatorGo.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.localScale = new Vector3(0.2f, 0.2f, 0.2f);
        rt.anchoredPosition = new Vector2(-28f, 17f);
        rt.sizeDelta = new Vector2(156f, 30f);

        Image bg = recIndicatorGo.GetComponent<Image>();
        bg.color = new Color(0.55f, 0.08f, 0.08f, 0.92f);
        bg.raycastTarget = false;

        GameObject textGo = new GameObject("RecLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
        textGo.transform.SetParent(recIndicatorGo.transform, false);
        RectTransform textRt = textGo.GetComponent<RectTransform>();
        textRt.anchorMin = Vector2.zero;
        textRt.anchorMax = Vector2.one;
        textRt.offsetMin = new Vector2(6f, 2f);
        textRt.offsetMax = new Vector2(-6f, -2f);

        recIndicatorText = textGo.GetComponent<TextMeshProUGUI>();
        recIndicatorText.alignment = TextAlignmentOptions.Center;
        recIndicatorText.fontSize = 15f;
        recIndicatorText.fontStyle = FontStyles.Bold;
        recIndicatorText.color = Color.white;
        recIndicatorText.raycastTarget = false;

        recIndicatorGo.SetActive(false);
    }

    private void UpdateRecIndicator(float elapsedSeconds, bool active)
    {
        EnsureRecIndicator();
        if (recIndicatorGo == null || recIndicatorText == null) return;

        recIndicatorGo.SetActive(active);
        if (active)
        {
            int mins = Mathf.FloorToInt(elapsedSeconds / 60f);
            int secs = Mathf.FloorToInt(elapsedSeconds % 60f);
            recIndicatorText.text = $"REC {mins:00}:{secs:00}";
        }
    }
}
