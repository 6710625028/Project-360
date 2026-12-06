using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.Utilities;
using UnityEngine.UI;
using UnityEngine.XR.OpenXR.Features.Interactions;

/// <summary>
/// Displays and tracks 3D PICO 4 controller models + laser pointer + Trigger click when physical controllers are active,
/// and automatically hides them when controllers are turned off (Hand Tracking mode).
/// </summary>
public class VRControllerVisualSync : MonoBehaviour
{
    [Header("References")]
    public XROrigin xrOrigin;
    public Camera headCamera;
    public Transform preferredCanvasRoot;
    public GameObject leftControllerVisual;
    public GameObject rightControllerVisual;

    [Header("Controller Ray & Trigger Settings")]
    public float minRayDistance = 0.25f;
    public float maxRayDistance = 20.0f;
    public float clickCooldown = 0.35f;
    public float triggerThreshold = 0.65f;
    public bool hideRayBelowScreen = true;
    public float downwardDirectionY = -0.22f;
    public float boardBottomMarginWorld = 0.25f;
    public float headDownwardThresholdY = -0.26f;

    [Header("Visual Colors")]
    public Color idleRayColor = new Color(0.85f, 0.94f, 1.0f, 0.72f);
    public Color hoverButtonColor = new Color(0.29f, 0.87f, 0.50f, 0.95f);
    public Color idleDotColor = new Color(1.0f, 1.0f, 1.0f, 0.95f);

    private class ControllerState
    {
        public readonly InternedString usage;
        public readonly string label;
        public GameObject visualRoot;
        public LineRenderer lineRenderer;
        public GameObject dotObject;
        public Material rayMaterial;
        public Material dotMaterial;
        public bool wasTriggerDown;
        public float lastClickTime = -10f;

        public ControllerState(InternedString usage, string label, GameObject visualRoot)
        {
            this.usage = usage;
            this.label = label;
            this.visualRoot = visualRoot;
        }
    }

    private Transform trackingSpace;
    private ControllerState leftState;
    private ControllerState rightState;
    private bool isAppFocused = true;

    private void Awake()
    {
        isAppFocused = Application.isFocused;

        if (xrOrigin == null)
            xrOrigin = GetComponent<XROrigin>();
        if (xrOrigin == null)
            xrOrigin = FindFirstObjectByType<XROrigin>();

        if (headCamera == null)
            headCamera = xrOrigin != null && xrOrigin.Camera != null ? xrOrigin.Camera : Camera.main;

        if (preferredCanvasRoot == null)
        {
            GameObject dash = GameObject.Find("DashboardWindow/Canvas") ?? GameObject.Find("Canvas");
            if (dash != null) preferredCanvasRoot = dash.transform;
        }

        trackingSpace = xrOrigin != null && xrOrigin.CameraFloorOffsetObject != null
            ? xrOrigin.CameraFloorOffsetObject.transform
            : transform;

        leftState = CreateRayVisuals(CommonUsages.LeftHand, "Left", leftControllerVisual);
        rightState = CreateRayVisuals(CommonUsages.RightHand, "Right", rightControllerVisual);

        SetVisualActive(leftState.visualRoot, false);
        SetVisualActive(rightState.visualRoot, false);
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        isAppFocused = hasFocus;
        if (!hasFocus)
        {
            HideAll(leftState);
            HideAll(rightState);
        }
    }

    private void OnApplicationPause(bool pauseStatus)
    {
        if (pauseStatus)
        {
            isAppFocused = false;
            HideAll(leftState);
            HideAll(rightState);
        }
    }

    private void OnDestroy()
    {
        Cleanup(leftState);
        Cleanup(rightState);
    }

    private void Update()
    {
        if (!isAppFocused || !Application.isFocused)
        {
            HideAll(leftState);
            HideAll(rightState);
            return;
        }

        if (trackingSpace == null && xrOrigin != null && xrOrigin.CameraFloorOffsetObject != null)
            trackingSpace = xrOrigin.CameraFloorOffsetObject.transform;

        UpdateController(leftState);
        UpdateController(rightState);
    }

    private void UpdateController(ControllerState state)
    {
        UnityEngine.InputSystem.XR.XRController ctrl = FindPhysicalController(state.usage);
        if (ctrl == null || ctrl.isTracked == null || !ctrl.isTracked.isPressed)
        {
            HideAll(state);
            state.wasTriggerDown = false;
            return;
        }

        Vector3 localPos = ctrl.devicePosition != null ? ctrl.devicePosition.ReadValue() : Vector3.zero;
        Quaternion localRot = ctrl.deviceRotation != null ? ctrl.deviceRotation.ReadValue() : Quaternion.identity;

        // Show and position 3D PICO 4 controller mesh under Camera Offset
        if (state.visualRoot != null)
        {
            SetVisualActive(state.visualRoot, true);
            state.visualRoot.transform.localPosition = localPos;
            state.visualRoot.transform.localRotation = localRot;
        }

        // Prefer OpenXR pointer/aim pose when exposed, otherwise derive from device grip pose
        Vector3 aimLocalPos = localPos;
        Quaternion aimLocalRot = localRot;
        var ptrPosCtrl = ctrl.TryGetChildControl<Vector3Control>("pointerPosition");
        var ptrRotCtrl = ctrl.TryGetChildControl<QuaternionControl>("pointerRotation");
        if (ptrPosCtrl != null && ptrRotCtrl != null)
        {
            Vector3 p = ptrPosCtrl.ReadValue();
            Quaternion r = ptrRotCtrl.ReadValue();
            if (p.sqrMagnitude > 0.00001f && (r * Vector3.forward).sqrMagnitude > 0.01f)
            {
                aimLocalPos = p;
                aimLocalRot = r;
            }
        }

        Transform space = trackingSpace != null ? trackingSpace : transform;
        Vector3 worldOrigin = space.TransformPoint(aimLocalPos);
        Vector3 worldDir = space.TransformDirection(aimLocalRot * Vector3.forward).normalized;
        Ray ray = new Ray(worldOrigin, worldDir);

        bool triggerDown = ReadTriggerPressed(ctrl);
        bool triggerJustPressed = triggerDown && !state.wasTriggerDown;
        state.wasTriggerDown = triggerDown;

        Transform ignoredHud = headCamera != null ? headCamera.transform : null;
        bool hitBtnFound = VRButtonRaycaster.TryRaycastButton(
            ray,
            minRayDistance,
            maxRayDistance,
            null,
            ignoredHud,
            out Button hitBtn,
            out Vector3 btnHitPoint,
            out float btnDist);

        if (hitBtnFound && hitBtn != null)
        {
            ShowRayAndDot(state, worldOrigin, btnHitPoint, btnDist, true);
            if (triggerJustPressed && (Time.unscaledTime - state.lastClickTime >= clickCooldown))
            {
                state.lastClickTime = Time.unscaledTime;
                Debug.Log($"<color=lime>[Controller {state.label} Trigger Clicked!]</color> {hitBtn.name}");
                hitBtn.onClick.Invoke();
            }
            return;
        }

        bool headLookingDown = hideRayBelowScreen && headCamera != null && VRButtonRaycaster.IsRayBelowBoardArea(
            new Ray(headCamera.transform.position, headCamera.transform.forward),
            preferredCanvasRoot,
            boardBottomMarginWorld,
            headDownwardThresholdY);
        bool pointingDown = hideRayBelowScreen && worldDir.y < downwardDirectionY;

        if (!headLookingDown && !pointingDown &&
            VRButtonRaycaster.TryRaycastSurface(ray, minRayDistance, maxRayDistance, preferredCanvasRoot, out Vector3 surfPoint, out float surfDist))
        {
            ShowRayAndDot(state, worldOrigin, surfPoint, surfDist, false);
        }
        else if (!headLookingDown && !pointingDown)
        {
            ShowShortIdleRay(state, ray);
        }
        else
        {
            HideRayOnly(state);
        }
    }

    private bool ReadTriggerPressed(UnityEngine.InputSystem.XR.XRController ctrl)
    {
        var trigBtn = ctrl.TryGetChildControl<ButtonControl>("triggerPressed");
        if (trigBtn != null && trigBtn.isPressed) return true;

        var trigAxis = ctrl.TryGetChildControl<AxisControl>("trigger");
        if (trigAxis != null && trigAxis.ReadValue() >= triggerThreshold) return true;

        var primaryBtn = ctrl.TryGetChildControl<ButtonControl>("primaryButton");
        if (primaryBtn != null && primaryBtn.isPressed) return true;

        return false;
    }

    private static UnityEngine.InputSystem.XR.XRController FindPhysicalController(InternedString usage)
    {
        var devices = InputSystem.devices;
        for (int i = 0; i < devices.Count; i++)
        {
            InputDevice dev = devices[i];
            if (dev is HandInteractionProfile.HandInteraction)
                continue;
            if (dev is UnityEngine.InputSystem.XR.XRController controller && controller.usages.Contains(usage))
                return controller;
        }
        return null;
    }

    private ControllerState CreateRayVisuals(InternedString usage, string label, GameObject visualRoot)
    {
        var state = new ControllerState(usage, label, visualRoot);

        GameObject rayGo = new GameObject($"ControllerRay_{label}");
        rayGo.transform.SetParent(transform, false);

        LineRenderer lr = rayGo.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.positionCount = 2;
        lr.startWidth = 0.008f;
        lr.endWidth = 0.004f;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.enabled = false;

        Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
        if (unlitShader != null)
        {
            state.rayMaterial = new Material(unlitShader);
            state.rayMaterial.color = idleRayColor;
            lr.sharedMaterial = state.rayMaterial;
        }
        lr.startColor = idleRayColor;
        lr.endColor = idleRayColor;

        GameObject dotGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        dotGo.name = $"ControllerDot_{label}";
        dotGo.transform.SetParent(transform, false);
        Collider col = dotGo.GetComponent<Collider>();
        if (col != null) Destroy(col);

        Renderer dotRenderer = dotGo.GetComponent<Renderer>();
        if (dotRenderer != null && unlitShader != null)
        {
            dotRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            dotRenderer.receiveShadows = false;
            state.dotMaterial = new Material(unlitShader);
            state.dotMaterial.color = idleDotColor;
            dotRenderer.sharedMaterial = state.dotMaterial;
        }
        dotGo.SetActive(false);

        state.lineRenderer = lr;
        state.dotObject = dotGo;
        return state;
    }

    private void ShowRayAndDot(ControllerState state, Vector3 start, Vector3 hitPoint, float hitDist, bool hoveringButton)
    {
        Color rayCol = hoveringButton ? hoverButtonColor : idleRayColor;
        Color dotCol = hoveringButton ? hoverButtonColor : idleDotColor;

        if (state.lineRenderer != null)
        {
            state.lineRenderer.enabled = true;
            state.lineRenderer.SetPosition(0, start);
            state.lineRenderer.SetPosition(1, hitPoint);
            state.lineRenderer.startColor = rayCol;
            state.lineRenderer.endColor = rayCol;
            if (state.rayMaterial != null) state.rayMaterial.color = rayCol;
        }

        if (state.dotObject != null)
        {
            state.dotObject.SetActive(true);
            Vector3 dir = (hitPoint - start).normalized;
            state.dotObject.transform.position = hitPoint - dir * 0.02f;
            float parentScale = state.dotObject.transform.parent != null
                ? Mathf.Max(0.01f, state.dotObject.transform.parent.lossyScale.x)
                : 1f;
            float worldDiameter = Mathf.Clamp(hitDist * 0.012f, 0.018f, 0.085f);
            state.dotObject.transform.localScale = Vector3.one * (worldDiameter / parentScale);
            if (state.dotMaterial != null) state.dotMaterial.color = dotCol;
        }
    }

    private void ShowShortIdleRay(ControllerState state, Ray ray)
    {
        if (state.lineRenderer != null)
        {
            state.lineRenderer.enabled = true;
            state.lineRenderer.SetPosition(0, ray.origin);
            state.lineRenderer.SetPosition(1, ray.GetPoint(1.2f));
            Color soft = new Color(idleRayColor.r, idleRayColor.g, idleRayColor.b, 0.35f);
            state.lineRenderer.startColor = soft;
            state.lineRenderer.endColor = new Color(soft.r, soft.g, soft.b, 0f);
            if (state.rayMaterial != null) state.rayMaterial.color = soft;
        }

        if (state.dotObject != null)
            state.dotObject.SetActive(false);
    }

    private static void HideRayOnly(ControllerState state)
    {
        if (state == null) return;
        if (state.lineRenderer != null) state.lineRenderer.enabled = false;
        if (state.dotObject != null) state.dotObject.SetActive(false);
    }

    private static void HideAll(ControllerState state)
    {
        if (state == null) return;
        SetVisualActive(state.visualRoot, false);
        HideRayOnly(state);
    }

    private static void SetVisualActive(GameObject go, bool active)
    {
        if (go != null && go.activeSelf != active)
            go.SetActive(active);
    }

    private static void Cleanup(ControllerState state)
    {
        if (state == null) return;
        if (state.rayMaterial != null) Destroy(state.rayMaterial);
        if (state.dotMaterial != null) Destroy(state.dotMaterial);
    }
}
