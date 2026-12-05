using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;
using UnityEngine.UI;
using UnityEngine.XR.Hands;
using UnityEngine.XR.OpenXR.Features.Interactions;

/// <summary>
/// Enables PICO 4 OpenXR Hand Tracking UI interaction (laser pointer ray + dot cursor with both Pinch and 1s Dwell click).
/// </summary>
public class VRHandTrackingController : MonoBehaviour
{
    [Header("References")]
    public XROrigin xrOrigin;
    public Camera headCamera;
    public Transform preferredCanvasRoot;

    [Header("Hand Ray & Click Settings")]
    public float minRayDistance = 0.25f;
    public float maxRayDistance = 20.0f;
    public float dwellTime = 1.0f;
    public float clickCooldown = 0.4f;
    public float pinchDistanceThresholdMeters = 0.026f;
    public float raySmoothing = 18.0f;

    [Header("Auto-Hide Below Screen / CPR")]
    public bool hideRayBelowScreen = true;
    public float downwardHandDirectionY = -0.22f;
    public float boardBottomMarginWorld = 0.25f;
    public float headDownwardThresholdY = -0.26f;

    [Header("Visual Feedback Colors")]
    public Color idleRayColor = new Color(0.75f, 0.90f, 1.0f, 0.55f);
    public Color hoverButtonColor = new Color(0.29f, 0.87f, 0.50f, 0.95f);
    public Color idleDotColor = new Color(1.0f, 1.0f, 1.0f, 0.92f);

    private class HandPointerState
    {
        public readonly Handedness handedness;
        public LineRenderer lineRenderer;
        public GameObject dotObject;
        public Renderer dotRenderer;
        public Material rayMaterial;
        public Material dotMaterial;

        public Vector3 smoothedOrigin;
        public Vector3 smoothedDirection = Vector3.forward;
        public bool hasSmoothedPose;

        public Button currentButton;
        public float dwellTimer;
        public float lastClickTime = -10f;
        public bool wasPinching;

        public bool hasLastAimSample;
        public Vector3 lastAimPos;
        public Quaternion lastAimRot = Quaternion.identity;
        public Vector3 lastPalmPosForAimCheck;
        public int staleAimFrames;

        public HandPointerState(Handedness handedness)
        {
            this.handedness = handedness;
        }

        public void ResetAimCheck()
        {
            hasLastAimSample = false;
            staleAimFrames = 0;
        }
    }

    private static readonly List<XRHandSubsystem> SubsystemsReuse = new List<XRHandSubsystem>();

    private XRHandSubsystem handSubsystem;
    private Transform trackingSpace;
    private HandPointerState leftState;
    private HandPointerState rightState;
    private bool collidersInitialized;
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
            GameObject mainCanvas = GameObject.Find("Canvas");
            if (mainCanvas != null)
                preferredCanvasRoot = mainCanvas.transform;
        }

        trackingSpace = xrOrigin != null && xrOrigin.CameraFloorOffsetObject != null
            ? xrOrigin.CameraFloorOffsetObject.transform
            : transform;

        leftState = CreateVisuals(Handedness.Left);
        rightState = CreateVisuals(Handedness.Right);
    }

    private void Start()
    {
        Transform ignoredHud = headCamera != null ? headCamera.transform : null;
        VRButtonRaycaster.SetupButtonColliders(ignoredHud);
        collidersInitialized = true;
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        isAppFocused = hasFocus;
        ResetTrackingAfterFocusChange();
    }

    private void OnApplicationPause(bool pauseStatus)
    {
        if (pauseStatus)
            isAppFocused = false;
        ResetTrackingAfterFocusChange();
    }

    private void ResetTrackingAfterFocusChange()
    {
        handSubsystem = null;
        if (leftState != null)
        {
            HidePointer(leftState);
            leftState.wasPinching = false;
        }
        if (rightState != null)
        {
            HidePointer(rightState);
            rightState.wasPinching = false;
        }
    }

    private void OnDestroy()
    {
        CleanupVisuals(leftState);
        CleanupVisuals(rightState);
    }

    private void Update()
    {
        if (!isAppFocused || !Application.isFocused)
        {
            if (leftState != null) HidePointer(leftState);
            if (rightState != null) HidePointer(rightState);
            return;
        }

        if (!collidersInitialized)
        {
            VRButtonRaycaster.SetupButtonColliders(headCamera != null ? headCamera.transform : null);
            collidersInitialized = true;
        }

        if (trackingSpace == null && xrOrigin != null && xrOrigin.CameraFloorOffsetObject != null)
            trackingSpace = xrOrigin.CameraFloorOffsetObject.transform;

        RefreshHandSubsystem();
        UpdateHand(leftState);
        UpdateHand(rightState);
    }

    private void RefreshHandSubsystem()
    {
        if (handSubsystem != null && handSubsystem.running)
            return;

        handSubsystem = null;
        SubsystemManager.GetSubsystems(SubsystemsReuse);
        for (int i = 0; i < SubsystemsReuse.Count; i++)
        {
            if (SubsystemsReuse[i] != null && SubsystemsReuse[i].running)
            {
                handSubsystem = SubsystemsReuse[i];
                break;
            }
        }
    }

    private void UpdateHand(HandPointerState state)
    {
        if (IsPhysicalControllerTracked(state.handedness))
        {
            HidePointer(state);
            state.wasPinching = false;
            return;
        }

        XRHand xrHand = GetXRHand(state.handedness);
        HandInteractionProfile.HandInteraction handDevice = FindOpenXRHandDevice(state.handedness);

        bool hasHandRay = TryGetHandRay(state, xrHand, handDevice, out Vector3 worldOrigin, out Vector3 worldDirection, out bool isIndexPinching);
        if (!hasHandRay)
        {
            HidePointer(state);
            state.wasPinching = false;
            return;
        }

        if (!state.hasSmoothedPose)
        {
            state.smoothedOrigin = worldOrigin;
            state.smoothedDirection = worldDirection;
            state.hasSmoothedPose = true;
        }
        else
        {
            float t = 1f - Mathf.Exp(-raySmoothing * Time.unscaledDeltaTime);
            state.smoothedOrigin = Vector3.Lerp(state.smoothedOrigin, worldOrigin, t);
            state.smoothedDirection = Vector3.Slerp(state.smoothedDirection, worldDirection, t).normalized;
        }

        Ray pointerRay = new Ray(state.smoothedOrigin, state.smoothedDirection);
        Transform ignoredHud = headCamera != null ? headCamera.transform : null;

        bool hitBtnFound = VRButtonRaycaster.TryRaycastButton(
            pointerRay,
            minRayDistance,
            maxRayDistance,
            null,
            ignoredHud,
            out Button hitBtn,
            out Vector3 btnHitPoint,
            out float btnDist);

        if (hitBtnFound && hitBtn != null)
        {
            ShowRayAndDot(state, pointerRay.origin, btnHitPoint, btnDist, true);
            HandleButtonInteraction(state, hitBtn, isIndexPinching);
        }
        else
        {
            ResetButtonHover(state);

            bool headLookingDown = hideRayBelowScreen && headCamera != null && VRButtonRaycaster.IsRayBelowBoardArea(
                new Ray(headCamera.transform.position, headCamera.transform.forward),
                preferredCanvasRoot,
                boardBottomMarginWorld,
                headDownwardThresholdY);

            bool handPointingDown = hideRayBelowScreen && pointerRay.direction.y < downwardHandDirectionY;

            if (!headLookingDown && !handPointingDown &&
                VRButtonRaycaster.TryRaycastSurface(pointerRay, minRayDistance, maxRayDistance, preferredCanvasRoot, out Vector3 surfacePoint, out float surfaceDist))
            {
                ShowRayAndDot(state, pointerRay.origin, surfacePoint, surfaceDist, false);
            }
            else if (hideRayBelowScreen)
            {
                // Hide both laser ray and dot completely when looking down or moving hands down to press the chest.
                HidePointerVisualsOnly(state);
            }
            else
            {
                ShowSubtleShortRay(state, pointerRay);
            }
        }

        state.wasPinching = isIndexPinching;
    }

    private void HandleButtonInteraction(HandPointerState state, Button hitBtn, bool isIndexPinching)
    {
        bool pinchTriggered = isIndexPinching && !state.wasPinching;
        bool cooldownClear = Time.unscaledTime - state.lastClickTime >= clickCooldown;

        if (pinchTriggered && cooldownClear)
        {
            InvokeButton(state, hitBtn, "Pinch");
            return;
        }

        if (state.currentButton == hitBtn)
        {
            state.dwellTimer += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(state.dwellTimer / Mathf.Max(0.1f, dwellTime));
            if (state.dotObject != null)
            {
                float scaleBoost = Mathf.Lerp(1.0f, 1.55f, progress);
                state.dotObject.transform.localScale *= scaleBoost;
            }

            if (state.dwellTimer >= dwellTime && cooldownClear)
            {
                InvokeButton(state, hitBtn, "Dwell 1s");
            }
        }
        else
        {
            state.currentButton = hitBtn;
            state.dwellTimer = 0f;
        }
    }

    private void InvokeButton(HandPointerState state, Button btn, string mode)
    {
        state.lastClickTime = Time.unscaledTime;
        state.dwellTimer = 0f;
        state.currentButton = null;
        Debug.Log($"<color=lime>[Hand {state.handedness} {mode} Clicked!]</color> {btn.name}");
        btn.onClick.Invoke();
    }

    private bool TryGetHandRay(
        HandPointerState state,
        XRHand xrHand,
        HandInteractionProfile.HandInteraction handDevice,
        out Vector3 worldOrigin,
        out Vector3 worldDirection,
        out bool isIndexPinching)
    {
        worldOrigin = Vector3.zero;
        worldDirection = Vector3.forward;
        isIndexPinching = false;

        // If OpenXR XRHandSubsystem is active and reports this hand is not tracked, ignore stale InputDevice rays.
        if (handSubsystem != null && handSubsystem.running && !xrHand.isTracked)
            return false;

        Transform space = trackingSpace != null ? trackingSpace : transform;

        // 1. Prefer OpenXR HandInteraction aim pose + pinch activation when tracked, valid, and not frozen on focus regain.
        if (handDevice != null && handDevice.added && handDevice.isTracked.isPressed)
        {
            int trackingFlags = handDevice.trackingState != null ? handDevice.trackingState.ReadValue() : 3;
            bool hasPosAndRot = (trackingFlags & 3) == 3;

            Vector3 localAimPos = handDevice.pointerPosition.ReadValue();
            Quaternion localAimRot = handDevice.pointerRotation.ReadValue();
            Vector3 localAimDir = localAimRot * Vector3.forward;

            if (hasPosAndRot && localAimDir.sqrMagnitude > 0.01f && localAimPos.sqrMagnitude > 0.0001f
                && !IsHandAimPoseStale(state, localAimPos, localAimRot, xrHand))
            {
                worldOrigin = space.TransformPoint(localAimPos);
                worldDirection = space.TransformDirection(localAimDir).normalized;

                float pinchVal = handDevice.pinchValue != null ? handDevice.pinchValue.ReadValue() : 0f;
                float activateVal = handDevice.pointerActivateValue != null ? handDevice.pointerActivateValue.ReadValue() : 0f;
                bool activatedBtn = handDevice.pointerActivated != null && handDevice.pointerActivated.isPressed;
                bool pinchTouched = handDevice.pinchTouched != null && handDevice.pinchTouched.isPressed;

                isIndexPinching = activatedBtn || pinchTouched || pinchVal >= 0.72f || activateVal >= 0.72f
                                  || CheckJointIndexPinch(xrHand);
                return true;
            }
        }

        // 2. Fallback: Compute stabilized ergonomic ray directly from live XRHandSubsystem joints.
        if (!xrHand.isTracked)
            return false;

        if (!xrHand.GetJoint(XRHandJointID.Palm).TryGetPose(out Pose palmPose))
            return false;

        Vector3 localOrigin = palmPose.position;
        if (xrHand.GetJoint(XRHandJointID.IndexProximal).TryGetPose(out Pose indexProxPose))
            localOrigin = Vector3.Lerp(palmPose.position, indexProxPose.position, 0.5f);

        Vector3 palmForward = (palmPose.rotation * Vector3.forward).normalized;
        Vector3 localDir = palmForward;

        if (headCamera != null)
        {
            Vector3 camLocalPos = space.InverseTransformPoint(headCamera.transform.position);
            float sideOffset = xrHand.handedness == Handedness.Left ? -0.18f : 0.18f;
            Vector3 approxShoulder = camLocalPos + space.InverseTransformDirection(headCamera.transform.right) * sideOffset
                                     + Vector3.down * 0.22f;
            Vector3 shoulderToHand = (localOrigin - approxShoulder);
            if (shoulderToHand.sqrMagnitude > 0.01f)
                localDir = Vector3.Slerp(shoulderToHand.normalized, palmForward, 0.35f).normalized;
        }

        worldOrigin = space.TransformPoint(localOrigin);
        worldDirection = space.TransformDirection(localDir).normalized;
        isIndexPinching = CheckJointIndexPinch(xrHand);
        return true;
    }

    private static bool IsHandAimPoseStale(HandPointerState state, Vector3 localAimPos, Quaternion localAimRot, XRHand xrHand)
    {
        if (!xrHand.isTracked || !xrHand.GetJoint(XRHandJointID.Palm).TryGetPose(out Pose palmPose))
            return false;

        if (Quaternion.Angle(localAimRot, Quaternion.identity) < 0.05f)
        {
            Vector3 palmFwd = (palmPose.rotation * Vector3.forward).normalized;
            if (Vector3.Angle(palmFwd, Vector3.forward) > 20f)
                return true;
        }

        if (!state.hasLastAimSample)
        {
            state.hasLastAimSample = true;
            state.lastAimPos = localAimPos;
            state.lastAimRot = localAimRot;
            state.lastPalmPosForAimCheck = palmPose.position;
            state.staleAimFrames = 0;
            return false;
        }

        bool aimUnchanged = Vector3.SqrMagnitude(localAimPos - state.lastAimPos) < 1e-7f
                            && Quaternion.Angle(localAimRot, state.lastAimRot) < 0.02f;
        bool palmMoved = Vector3.SqrMagnitude(palmPose.position - state.lastPalmPosForAimCheck) > (0.015f * 0.015f);

        if (aimUnchanged && palmMoved)
        {
            state.staleAimFrames++;
            if (state.staleAimFrames >= 3)
                return true;
        }
        else
        {
            state.lastAimPos = localAimPos;
            state.lastAimRot = localAimRot;
            state.lastPalmPosForAimCheck = palmPose.position;
            state.staleAimFrames = 0;
        }

        return false;
    }

    private bool CheckJointIndexPinch(XRHand hand)
    {
        if (!hand.isTracked)
            return false;

        if (!hand.GetJoint(XRHandJointID.ThumbTip).TryGetPose(out Pose thumbPose) ||
            !hand.GetJoint(XRHandJointID.IndexTip).TryGetPose(out Pose indexPose))
            return false;

        return Vector3.Distance(thumbPose.position, indexPose.position) <= pinchDistanceThresholdMeters;
    }

    private XRHand GetXRHand(Handedness handedness)
    {
        if (handSubsystem == null || !handSubsystem.running)
            return default;

        return handedness == Handedness.Left ? handSubsystem.leftHand : handSubsystem.rightHand;
    }

    private static HandInteractionProfile.HandInteraction FindOpenXRHandDevice(Handedness handedness)
    {
        InternedString usage = handedness == Handedness.Left
            ? CommonUsages.LeftHand
            : CommonUsages.RightHand;

        var devices = UnityEngine.InputSystem.InputSystem.devices;
        for (int i = 0; i < devices.Count; i++)
        {
            if (devices[i] is HandInteractionProfile.HandInteraction handDev && handDev.usages.Contains(usage))
                return handDev;
        }

        return null;
    }

    private static bool IsPhysicalControllerTracked(Handedness handedness)
    {
        InternedString usage = handedness == Handedness.Left
            ? CommonUsages.LeftHand
            : CommonUsages.RightHand;

        var devices = UnityEngine.InputSystem.InputSystem.devices;
        for (int i = 0; i < devices.Count; i++)
        {
            InputDevice dev = devices[i];
            if (dev is HandInteractionProfile.HandInteraction)
                continue;

            if (dev is UnityEngine.InputSystem.XR.XRController controller && controller.usages.Contains(usage))
            {
                if (controller.isTracked != null && controller.isTracked.isPressed)
                    return true;
            }
        }

        return false;
    }

    private HandPointerState CreateVisuals(Handedness handedness)
    {
        HandPointerState state = new HandPointerState(handedness);

        GameObject rayGo = new GameObject($"HandRay_{handedness}");
        rayGo.transform.SetParent(transform, false);

        LineRenderer lr = rayGo.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.positionCount = 2;
        lr.startWidth = 0.008f;
        lr.endWidth = 0.004f;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.enabled = false;

        Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
        if (unlitShader == null) unlitShader = Shader.Find("Sprites/Default");
        if (unlitShader != null)
        {
            state.rayMaterial = new Material(unlitShader);
            state.rayMaterial.color = idleRayColor;
            lr.sharedMaterial = state.rayMaterial;
        }
        lr.startColor = idleRayColor;
        lr.endColor = new Color(idleRayColor.r, idleRayColor.g, idleRayColor.b, 0.15f);

        GameObject dotGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        dotGo.name = $"HandDotReticle_{handedness}";
        dotGo.transform.SetParent(transform, false);
        Collider sphereCol = dotGo.GetComponent<Collider>();
        if (sphereCol != null) Destroy(sphereCol);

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
        state.dotRenderer = dotRenderer;
        return state;
    }

    private void ShowRayAndDot(HandPointerState state, Vector3 start, Vector3 hitPoint, float hitDist, bool hoveringButton)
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
            if (state.rayMaterial != null)
                state.rayMaterial.color = rayCol;
        }

        if (state.dotObject != null)
        {
            state.dotObject.SetActive(true);
            Vector3 dir = (hitPoint - start).normalized;
            state.dotObject.transform.position = hitPoint - dir * 0.02f;
            float scaledDiameter = Mathf.Clamp(hitDist * 0.012f, 0.018f, 0.085f);
            state.dotObject.transform.localScale = Vector3.one * scaledDiameter;
            if (state.dotMaterial != null)
                state.dotMaterial.color = dotCol;
        }
    }

    private void ShowSubtleShortRay(HandPointerState state, Ray pointerRay)
    {
        if (state.lineRenderer != null)
        {
            state.lineRenderer.enabled = true;
            state.lineRenderer.SetPosition(0, pointerRay.origin);
            state.lineRenderer.SetPosition(1, pointerRay.GetPoint(0.28f));
            Color soft = new Color(idleRayColor.r, idleRayColor.g, idleRayColor.b, 0.22f);
            state.lineRenderer.startColor = soft;
            state.lineRenderer.endColor = new Color(soft.r, soft.g, soft.b, 0f);
            if (state.rayMaterial != null)
                state.rayMaterial.color = soft;
        }

        if (state.dotObject != null)
            state.dotObject.SetActive(false);
    }

    private void HidePointerVisualsOnly(HandPointerState state)
    {
        if (state.lineRenderer != null)
            state.lineRenderer.enabled = false;
        if (state.dotObject != null)
            state.dotObject.SetActive(false);
    }

    private void HidePointer(HandPointerState state)
    {
        HidePointerVisualsOnly(state);
        state.hasSmoothedPose = false;
        state.ResetAimCheck();
        ResetButtonHover(state);
    }

    private static void ResetButtonHover(HandPointerState state)
    {
        state.currentButton = null;
        state.dwellTimer = 0f;
    }

    private static void CleanupVisuals(HandPointerState state)
    {
        if (state == null) return;
        if (state.rayMaterial != null) Destroy(state.rayMaterial);
        if (state.dotMaterial != null) Destroy(state.dotMaterial);
    }
}
