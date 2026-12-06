using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Shared helper for configuring non-stereo 2D capture cameras used by VR screenshot and MP4 video recorders.
/// </summary>
public static class VRCaptureUtility
{
    public static Camera EnsureCaptureCamera(Camera sourceCamera, ref Camera captureCamera, string cameraObjectName)
    {
        if (captureCamera != null)
            return captureCamera;

        if (sourceCamera == null)
            return null;

        GameObject camGo = new GameObject(cameraObjectName);
        camGo.transform.SetParent(sourceCamera.transform, false);
        camGo.transform.localPosition = Vector3.zero;
        camGo.transform.localRotation = Quaternion.identity;
        camGo.transform.localScale = Vector3.one;

        captureCamera = camGo.AddComponent<Camera>();
        captureCamera.enabled = false;
        captureCamera.stereoTargetEye = StereoTargetEyeMask.None;
        return captureCamera;
    }

    public static void ConfigureCaptureCamera(Camera sourceCamera, Camera captureCamera, int width, int height)
    {
        if (sourceCamera == null || captureCamera == null)
            return;

        captureCamera.CopyFrom(sourceCamera);
        captureCamera.enabled = false;
        captureCamera.stereoTargetEye = StereoTargetEyeMask.None;
        captureCamera.aspect = (float)width / Mathf.Max(1, height);
        captureCamera.rect = new Rect(0f, 0f, 1f, 1f);

        float projM11 = sourceCamera.projectionMatrix[1, 1];
        if (projM11 > 0.05f)
        {
            float effectiveFov = 2f * Mathf.Atan(1f / projM11) * Mathf.Rad2Deg;
            captureCamera.fieldOfView = Mathf.Clamp(effectiveFov, 55f, 100f);
        }

        UniversalAdditionalCameraData urpData = captureCamera.GetUniversalAdditionalCameraData();
        if (urpData != null)
        {
            urpData.allowXRRendering = false;
            urpData.renderPostProcessing = true;
        }
    }
}
