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
        }

        if (preferredCanvasRoot == null)
        {
            GameObject mainCanvas = GameObject.Find("Canvas");
            if (mainCanvas != null)
                preferredCanvasRoot = mainCanvas.transform;
        }

        int addedCount = VRButtonRaycaster.SetupButtonColliders(transform);
        Debug.Log($"<color=cyan>[VRGazeClicker]</color> Auto-configured Colliders for UI buttons (Added: {addedCount})");
    }

    void Update()
    {
        if (targetCam == null) return;

        Ray ray = new Ray(targetCam.transform.position, targetCam.transform.forward);
        VRButtonRaycaster.TryRaycastButton(
            ray,
            minGazeDistance,
            maxGazeDistance,
            targetCam,
            transform,
            out Button hitBtn,
            out _,
            out _);

        if (hitBtn != null)
        {
            SetReticleVisible(true);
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

            SetReticleVisible(!lookingBelowBoard);
            if (!lookingBelowBoard)
                SetReticleColor(normalColor);
        }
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
