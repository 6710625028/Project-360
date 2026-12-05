using System;
using System.Collections;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Captures crisp 1080p screenshots from the VR headset camera view (workable with Controllers Off / Hand Tracking / Gaze)
/// and saves to PICO 4 Gallery (MediaStore Pictures/VR_CPR) plus persistentDataPath/Screenshots.
/// </summary>
public class VRScreenshotCapture : MonoBehaviour
{
    public static VRScreenshotCapture Instance { get; private set; }

    [Header("Capture Settings")]
    public Camera sourceCamera;
    public int captureWidth = 1920;
    public int captureHeight = 1080;
    public float captureCooldown = 1.0f;

    [Header("Feedback UI")]
    public string gallerySubfolder = "VR_CPR";
    public float toastDuration = 2.4f;

    public event Action<string> OnScreenshotCaptured;

    private Camera captureCamera;
    private AudioSource audioSource;
    private AudioClip shutterClip;
    private GameObject toastObject;
    private TextMeshProUGUI toastText;
    private Image flashOverlay;
    private Coroutine toastCoroutine;
    private Coroutine flashCoroutine;
    private bool isCapturing = false;
    private float lastCaptureTime = -10f;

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

        EnsureAudio();
        EnsureHudToast();
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;

        if (shutterClip != null)
            Destroy(shutterClip);
    }

    public static bool TriggerCapture()
    {
        VRScreenshotCapture inst = Instance != null ? Instance : FindFirstObjectByType<VRScreenshotCapture>();
        if (inst == null) return false;
        return inst.CaptureScreenshot();
    }

    public bool CaptureScreenshot()
    {
        if (isCapturing || Time.unscaledTime - lastCaptureTime < captureCooldown)
            return false;

        if (sourceCamera == null)
            sourceCamera = Camera.main;
        if (sourceCamera == null)
        {
            Debug.LogWarning("[VRScreenshotCapture] No source camera found for screenshot.");
            return false;
        }

        StartCoroutine(CaptureRoutine());
        return true;
    }

    public void ShowHudStatus(string message, float durationSeconds = 0.6f)
    {
        EnsureHudToast();
        if (toastObject == null || toastText == null) return;

        toastText.text = message;
        toastObject.SetActive(true);

        if (toastCoroutine != null)
            StopCoroutine(toastCoroutine);
        toastCoroutine = StartCoroutine(HideToastAfter(durationSeconds));
    }

    private IEnumerator CaptureRoutine()
    {
        isCapturing = true;
        lastCaptureTime = Time.unscaledTime;

        if (toastObject != null && toastObject.activeSelf)
            toastObject.SetActive(false);

        yield return new WaitForEndOfFrame();

        byte[] pngBytes = RenderCameraToPng();
        string fileName = $"CPR_Capture_{DateTime.Now:yyyyMMdd_HHmmss}.png";
        string savedDisplayPath = SavePngBytes(pngBytes, fileName);

        PlayShutterSound();
        TriggerFlash();

        if (!string.IsNullOrEmpty(savedDisplayPath))
        {
            ShowHudStatus($"<color=#4ADE80><b>Captured!</b></color>\n<size=82%>{savedDisplayPath}</size>", toastDuration);
            Debug.Log($"<color=lime>[VRScreenshotCapture]</color> Saved screenshot -> {savedDisplayPath}");
            OnScreenshotCaptured?.Invoke(savedDisplayPath);
        }
        else
        {
            ShowHudStatus("<color=#F87171>Capture Failed</color>", 2.0f);
        }

        isCapturing = false;
    }

    private byte[] RenderCameraToPng()
    {
        VRCaptureUtility.EnsureCaptureCamera(sourceCamera, ref captureCamera, "VRCaptureCamera");
        VRCaptureUtility.ConfigureCaptureCamera(sourceCamera, captureCamera, captureWidth, captureHeight);

        RenderTexture rt = RenderTexture.GetTemporary(
            captureWidth,
            captureHeight,
            24,
            RenderTextureFormat.ARGB32,
            RenderTextureReadWrite.sRGB);

        RenderTexture previousActive = RenderTexture.active;
        Texture2D tex = null;

        try
        {
            captureCamera.targetTexture = rt;
            captureCamera.Render();

            RenderTexture.active = rt;
            tex = new Texture2D(captureWidth, captureHeight, TextureFormat.RGB24, false, linear: false);
            tex.ReadPixels(new Rect(0, 0, captureWidth, captureHeight), 0, 0);
            tex.Apply();

            return tex.EncodeToPNG();
        }
        finally
        {
            captureCamera.targetTexture = null;
            RenderTexture.active = previousActive;
            RenderTexture.ReleaseTemporary(rt);
            if (tex != null) Destroy(tex);
        }
    }

    private string SavePngBytes(byte[] pngBytes, string fileName)
    {
        if (pngBytes == null || pngBytes.Length == 0)
            return null;

        string fallbackPath = SaveToLocalFolder(pngBytes, fileName);

#if UNITY_ANDROID && !UNITY_EDITOR
        string galleryPath = SaveToAndroidMediaStore(pngBytes, fileName);
        if (!string.IsNullOrEmpty(galleryPath))
            return galleryPath;
#endif

        return fallbackPath;
    }

    private string SaveToLocalFolder(byte[] pngBytes, string fileName)
    {
        try
        {
            string dir = Path.Combine(Application.persistentDataPath, "Screenshots");
            Directory.CreateDirectory(dir);
            string fullPath = Path.Combine(dir, fileName);
            File.WriteAllBytes(fullPath, pngBytes);
            return fullPath;
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[VRScreenshotCapture] Failed local screenshot write: {ex.Message}");
            return null;
        }
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    private string SaveToAndroidMediaStore(byte[] pngBytes, string fileName)
    {
        try
        {
            using (AndroidJavaClass unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (AndroidJavaObject activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
            using (AndroidJavaObject resolver = activity.Call<AndroidJavaObject>("getContentResolver"))
            using (AndroidJavaClass mediaColumns = new AndroidJavaClass("android.provider.MediaStore$MediaColumns"))
            using (AndroidJavaClass mediaImages = new AndroidJavaClass("android.provider.MediaStore$Images$Media"))
            using (AndroidJavaClass environment = new AndroidJavaClass("android.os.Environment"))
            using (AndroidJavaObject values = new AndroidJavaObject("android.content.ContentValues"))
            {
                string picturesDir = environment.GetStatic<string>("DIRECTORY_PICTURES");
                string relativePath = picturesDir + "/" + gallerySubfolder;

                values.Call("put", mediaColumns.GetStatic<string>("DISPLAY_NAME"), fileName);
                values.Call("put", mediaColumns.GetStatic<string>("MIME_TYPE"), "image/png");
                values.Call("put", mediaColumns.GetStatic<string>("RELATIVE_PATH"), relativePath);
                values.Call("put", mediaColumns.GetStatic<string>("IS_PENDING"), 1);

                using (AndroidJavaObject externalUri = mediaImages.GetStatic<AndroidJavaObject>("EXTERNAL_CONTENT_URI"))
                using (AndroidJavaObject itemUri = resolver.Call<AndroidJavaObject>("insert", externalUri, values))
                {
                    if (itemUri == null)
                        return null;

                    using (AndroidJavaObject outStream = resolver.Call<AndroidJavaObject>("openOutputStream", itemUri))
                    {
                        if (outStream == null)
                            return null;

                        sbyte[] signedBytes = new sbyte[pngBytes.Length];
                        Buffer.BlockCopy(pngBytes, 0, signedBytes, 0, pngBytes.Length);
                        outStream.Call("write", signedBytes);
                        outStream.Call("flush");
                        outStream.Call("close");
                    }

                    using (AndroidJavaObject doneValues = new AndroidJavaObject("android.content.ContentValues"))
                    {
                        doneValues.Call("put", mediaColumns.GetStatic<string>("IS_PENDING"), 0);
                        resolver.Call<int>("update", itemUri, doneValues, null, null);
                    }
                }

                return $"{relativePath}/{fileName}";
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[VRScreenshotCapture] MediaStore save failed, using fallback path: {ex.Message}");
            return null;
        }
    }
#endif

    private void EnsureHudToast()
    {
        if (toastObject != null) return;

        GameObject hudCanvas = GameObject.Find("Camera_HUD_Canvas");
        if (hudCanvas == null) return;

        toastObject = new GameObject("ScreenshotToast", typeof(RectTransform), typeof(Image));
        toastObject.transform.SetParent(hudCanvas.transform, false);

        RectTransform rt = toastObject.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.localScale = new Vector3(0.2f, 0.2f, 0.2f);
        rt.anchoredPosition = new Vector2(0f, -19.5f);
        rt.sizeDelta = new Vector2(436f, 44f);

        Image bg = toastObject.GetComponent<Image>();
        bg.color = new Color(0.06f, 0.08f, 0.11f, 0.90f);
        bg.raycastTarget = false;

        GameObject textGo = new GameObject("ToastLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
        textGo.transform.SetParent(toastObject.transform, false);
        RectTransform textRt = textGo.GetComponent<RectTransform>();
        textRt.anchorMin = Vector2.zero;
        textRt.anchorMax = Vector2.one;
        textRt.offsetMin = new Vector2(12f, 4f);
        textRt.offsetMax = new Vector2(-12f, -4f);

        toastText = textGo.GetComponent<TextMeshProUGUI>();
        toastText.alignment = TextAlignmentOptions.Center;
        toastText.fontSize = 15f;
        toastText.color = Color.white;
        toastText.textWrappingMode = TextWrappingModes.Normal;
        toastText.raycastTarget = false;

        toastObject.SetActive(false);

        GameObject flashGo = new GameObject("CaptureFlash", typeof(RectTransform), typeof(Image));
        flashGo.transform.SetParent(hudCanvas.transform, false);
        RectTransform flashRt = flashGo.GetComponent<RectTransform>();
        flashRt.anchorMin = new Vector2(0.5f, 0.5f);
        flashRt.anchorMax = new Vector2(0.5f, 0.5f);
        flashRt.anchoredPosition = new Vector2(-79f, -65f);
        flashRt.sizeDelta = new Vector2(600f, 400f);

        flashOverlay = flashGo.GetComponent<Image>();
        flashOverlay.color = new Color(1f, 1f, 1f, 0f);
        flashOverlay.raycastTarget = false;
        flashGo.SetActive(false);
    }

    private void TriggerFlash()
    {
        if (flashOverlay == null) return;
        if (flashCoroutine != null)
            StopCoroutine(flashCoroutine);
        flashCoroutine = StartCoroutine(FlashRoutine());
    }

    private IEnumerator FlashRoutine()
    {
        flashOverlay.gameObject.SetActive(true);
        flashOverlay.color = new Color(1f, 1f, 1f, 0.35f);

        float elapsed = 0f;
        const float duration = 0.18f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float alpha = Mathf.Lerp(0.35f, 0f, elapsed / duration);
            flashOverlay.color = new Color(1f, 1f, 1f, alpha);
            yield return null;
        }

        flashOverlay.color = new Color(1f, 1f, 1f, 0f);
        flashOverlay.gameObject.SetActive(false);
        flashCoroutine = null;
    }

    private IEnumerator HideToastAfter(float seconds)
    {
        yield return new WaitForSecondsRealtime(seconds);
        if (toastObject != null)
            toastObject.SetActive(false);
        toastCoroutine = null;
    }

    private void EnsureAudio()
    {
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
            audioSource = gameObject.AddComponent<AudioSource>();

        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;
        audioSource.volume = 0.35f;

        const int sampleRate = 22050;
        int sampleCount = Mathf.RoundToInt(sampleRate * 0.065f);
        float[] samples = new float[sampleCount];
        for (int i = 0; i < sampleCount; i++)
        {
            float t = (float)i / sampleCount;
            float env = Mathf.Exp(-t * 14f);
            float tone = Mathf.Sin(2f * Mathf.PI * 1450f * i / sampleRate) * 0.6f
                       + Mathf.Sin(2f * Mathf.PI * 2400f * i / sampleRate) * 0.4f;
            samples[i] = tone * env;
        }

        shutterClip = AudioClip.Create("VRShutterClick", sampleCount, 1, sampleRate, false);
        shutterClip.SetData(samples, 0);
    }

    private void PlayShutterSound()
    {
        if (audioSource != null && shutterClip != null)
            audioSource.PlayOneShot(shutterClip);
    }
}
