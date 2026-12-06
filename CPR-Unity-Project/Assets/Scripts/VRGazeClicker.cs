using UnityEngine;
using UnityEngine.UI;

public class VRGazeClicker : MonoBehaviour
{
    [Header("Dwell Settings")]
    public float dwellTime = 1.0f;
    public float minGazeDistance = 0.5f;
    public float maxGazeDistance = 30.0f;

    [Header("Reticle Feedback")]
    public Renderer reticleRenderer;
    public Color normalColor = Color.white;
    public Color focusColor = Color.green;
    [Tooltip("Fallback distance when not hitting the UI board (matches board depth to prevent stereo eye parallax).")]
    public float defaultReticleDistance = 3.6f;

    [Header("Auto-Hide Below Screen")]
    public bool hideReticleBelowBoard = true;
    public Transform preferredCanvasRoot;
    public float boardBottomMarginWorld = 0.25f;
    public float downwardPitchThresholdY = -0.26f;

    private Button currentButton = null;
    private float gazeTimer = 0f;
    private Material reticleMat;
    private Camera targetCam;

    void Start()
    {
        targetCam = GetComponent<Camera>();
        if (targetCam == null) targetCam = Camera.main;

        if (reticleRenderer == null)
            reticleRenderer = transform.Find("GazeReticle")?.GetComponent<Renderer>();

        if (reticleRenderer != null)
        {
            reticleMat = reticleRenderer.material;
            reticleMat.color = normalColor;
            reticleRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            reticleRenderer.receiveShadows = false;
        }

        if (preferredCanvasRoot == null)
        {
            GameObject mainCanvas = GameObject.Find("DashboardWindow/Canvas") ?? GameObject.Find("Canvas");
            if (mainCanvas != null)
                preferredCanvasRoot = mainCanvas.transform;
        }

        int addedCount = VRButtonRaycaster.SetupButtonColliders(transform);
        Debug.Log($"<color=cyan>[VRGazeClicker]</color> Auto-configured Colliders for UI buttons (Added: {addedCount})");
    }

    void Update()
    {
        if (targetCam == null) return;

        // Pure 3D head-center raycast (avoid stereo ViewportToScreenPoint eye-offset discrepancy)
        Ray ray = new Ray(targetCam.transform.position, targetCam.transform.forward);
        VRButtonRaycaster.TryRaycastButton(
            ray,
            minGazeDistance,
            maxGazeDistance,
            null,
            transform,
            out Button hitBtn,
            out Vector3 btnHitPoint,
            out float btnHitDist);

        if (hitBtn != null)
        {
            SetReticleVisible(true);
            PositionReticleAtSurface(ray, btnHitPoint, btnHitDist, hoveringButton: true);
            SetReticleColor(focusColor);

            if (currentButton == hitBtn)
            {
                gazeTimer += Time.deltaTime;
                if (gazeTimer >= dwellTime)
                {
                    Debug.Log($"<color=lime>[Gaze Clicked!]</color> {hitBtn.name}");
                    hitBtn.onClick.Invoke();
                    ResetGaze();
                }
            }
            else
            {
                currentButton = hitBtn;
                gazeTimer = 0f;
            }
        }
        else
        {
            if (currentButton != null) ResetGaze();

            bool lookingBelowBoard = hideReticleBelowBoard
                && VRButtonRaycaster.IsRayBelowBoardArea(ray, preferredCanvasRoot, boardBottomMarginWorld, downwardPitchThresholdY);

            if (lookingBelowBoard)
            {
                SetReticleVisible(false);
                return;
            }

            SetReticleVisible(true);
            SetReticleColor(normalColor);

            if (VRButtonRaycaster.TryRaycastSurface(ray, minGazeDistance, maxGazeDistance, preferredCanvasRoot, out Vector3 surfPoint, out float surfDist))
            {
                PositionReticleAtSurface(ray, surfPoint, surfDist, hoveringButton: false);
            }
            else
            {
                Vector3 fallbackPoint = ray.GetPoint(defaultReticleDistance);
                PositionReticleAtSurface(ray, fallbackPoint, defaultReticleDistance, hoveringButton: false);
            }
        }
    }

    /// <summary>
    /// Places the GazeReticle physically on the 3D surface at the exact ray depth so binocular stereo VR eyes
    /// converge directly on the button with zero horizontal parallax offset.
    /// </summary>
    private void PositionReticleAtSurface(Ray ray, Vector3 surfacePoint, float distance, bool hoveringButton)
    {
        if (reticleRenderer == null) return;

        Transform rt = reticleRenderer.transform;
        rt.position = surfacePoint - ray.direction * 0.02f;

        float parentScale = rt.parent != null ? Mathf.Max(0.01f, rt.parent.lossyScale.x) : 1f;
        float progress = hoveringButton ? Mathf.Clamp01(gazeTimer / Mathf.Max(0.1f, dwellTime)) : 0f;
        float baseWorldDiameter = Mathf.Clamp(distance * 0.010f, 0.014f, 0.065f);
        float worldDiameter = baseWorldDiameter * Mathf.Lerp(1.0f, 1.45f, progress);
        rt.localScale = Vector3.one * (worldDiameter / parentScale);
    }

    private void SetReticleVisible(bool visible)
    {
        if (reticleRenderer != null && reticleRenderer.enabled != visible)
            reticleRenderer.enabled = visible;
    }

    private void SetReticleColor(Color col)
    {
        if (reticleMat != null)
            reticleMat.color = col;
    }

    private void ResetGaze()
    {
        currentButton = null;
        gazeTimer = 0f;
        SetReticleColor(normalColor);
    }
}
