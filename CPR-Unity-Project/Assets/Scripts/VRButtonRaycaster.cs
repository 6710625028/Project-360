using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Shared helper for 3D raycast and modal-safe UI Button selection used by both Gaze and Hand Tracking pointers.
/// </summary>
public static class VRButtonRaycaster
{
    private const string BlockingModalName = "InfoModalPanel";
    private static readonly List<RaycastResult> UiRaycastResults = new List<RaycastResult>(16);

    /// <summary>
    /// Ensures every UI Button outside the ignored root (camera HUD) has a properly sized BoxCollider.
    /// </summary>
    public static int SetupButtonColliders(Transform ignoredRoot)
    {
        Canvas.ForceUpdateCanvases();
        Button[] allButtons = Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        int addedCount = 0;

        foreach (Button btn in allButtons)
        {
            if (ignoredRoot != null && btn.transform.IsChildOf(ignoredRoot))
                continue;

            BoxCollider col = btn.GetComponent<BoxCollider>();
            if (col == null)
            {
                col = btn.gameObject.AddComponent<BoxCollider>();
                addedCount++;
            }

            RectTransform rt = btn.GetComponent<RectTransform>();
            if (rt != null)
            {
                float width = rt.rect.width;
                float height = rt.rect.height;
                col.size = new Vector3(width, height, 5.0f);
                col.center = new Vector3((0.5f - rt.pivot.x) * width, (0.5f - rt.pivot.y) * height, 0f);
            }
        }

        return addedCount;
    }

    /// <summary>
    /// Casts a world-space ray against UI button colliders and optional center-viewport GraphicRaycaster fallback.
    /// </summary>
    public static bool TryRaycastButton(
        Ray ray,
        float minDistance,
        float maxDistance,
        Camera fallbackViewportCamera,
        Transform ignoredRoot,
        out Button hitButton,
        out Vector3 hitPoint,
        out float hitDistance)
    {
        hitButton = null;
        hitPoint = Vector3.zero;
        hitDistance = 0f;

        Transform activeModal = FindActiveModal();

        RaycastHit[] hits = Physics.RaycastAll(ray, maxDistance);
        if (hits != null && hits.Length > 0)
        {
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            foreach (RaycastHit hit in hits)
            {
                if (hit.distance < minDistance) continue;

                Button btn = hit.collider.GetComponentInParent<Button>();
                if (btn == null || !IsButtonClickable(btn, ignoredRoot, activeModal))
                    continue;

                hitButton = btn;
                hitPoint = hit.point;
                hitDistance = hit.distance;
                return true;
            }
        }

        if (fallbackViewportCamera != null && EventSystem.current != null)
        {
            Vector2 centerScreen = fallbackViewportCamera.ViewportToScreenPoint(new Vector3(0.5f, 0.5f, 0f));
            PointerEventData pointerData = new PointerEventData(EventSystem.current)
            {
                position = centerScreen
            };

            UiRaycastResults.Clear();
            EventSystem.current.RaycastAll(pointerData, UiRaycastResults);

            foreach (RaycastResult result in UiRaycastResults)
            {
                if (result.distance < minDistance || (result.distance > 0f && result.distance > maxDistance))
                    continue;

                Button btn = result.gameObject.GetComponentInParent<Button>();
                if (btn == null || !IsButtonClickable(btn, ignoredRoot, activeModal))
                    continue;

                hitButton = btn;
                hitPoint = result.worldPosition != Vector3.zero
                    ? result.worldPosition
                    : ray.GetPoint(Mathf.Max(minDistance, result.distance));
                hitDistance = Vector3.Distance(ray.origin, hitPoint);
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Casts a ray against any collider or Canvas plane so pointer dots can land smoothly on the UI board even between buttons.
    /// </summary>
    public static bool TryRaycastSurface(Ray ray, float minDistance, float maxDistance, Transform preferredCanvasRoot, out Vector3 hitPoint, out float hitDistance)
    {
        if (preferredCanvasRoot != null)
        {
            Plane boardPlane = new Plane(preferredCanvasRoot.forward, preferredCanvasRoot.position);
            if (boardPlane.Raycast(ray, out float enter) && enter >= minDistance && enter <= maxDistance)
            {
                Vector3 planePoint = ray.GetPoint(enter);
                if (preferredCanvasRoot is RectTransform rt)
                {
                    Vector3 local = rt.InverseTransformPoint(planePoint);
                    if (rt.rect.Contains(new Vector2(local.x, local.y)))
                    {
                        hitPoint = planePoint;
                        hitDistance = enter;
                        return true;
                    }
                }
            }
        }

        if (Physics.Raycast(ray, out RaycastHit hit, maxDistance) && hit.distance >= minDistance)
        {
            if (hit.collider.GetComponentInParent<Canvas>() != null)
            {
                hitPoint = hit.point;
                hitDistance = hit.distance;
                return true;
            }
        }

        hitPoint = Vector3.zero;
        hitDistance = 0f;
        return false;
    }

    private static readonly Vector3[] BoardCornersBuffer = new Vector3[4];

    /// <summary>
    /// Returns true when the ray passes below the bottom edge of the Canvas board
    /// (e.g. when looking down past the screen to perform CPR on the manikin chest).
    /// </summary>
    public static bool IsRayBelowBoardArea(
        Ray ray,
        Transform canvasRoot,
        float verticalMarginWorld = 0.25f,
        float downwardFallbackDirY = -0.26f)
    {
        if (canvasRoot is RectTransform rt)
        {
            rt.GetWorldCorners(BoardCornersBuffer);
            float boardBottomY = Mathf.Min(BoardCornersBuffer[0].y, BoardCornersBuffer[3].y) - verticalMarginWorld;

            Plane boardPlane = new Plane(rt.forward, rt.position);
            if (boardPlane.Raycast(ray, out float enter) && enter > 0.01f)
            {
                Vector3 hitOnPlane = ray.GetPoint(enter);
                if (hitOnPlane.y < boardBottomY)
                    return true;
            }
        }

        return ray.direction.y < downwardFallbackDirY;
    }

    private static bool IsButtonClickable(Button btn, Transform ignoredRoot, Transform activeModal)
    {
        if (btn == null || !btn.isActiveAndEnabled || !btn.interactable)
            return false;

        if (ignoredRoot != null && btn.transform.IsChildOf(ignoredRoot))
            return false;

        if (activeModal != null && !btn.transform.IsChildOf(activeModal))
            return false;

        return true;
    }

    private static Transform FindActiveModal()
    {
        Canvas[] canvases = Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        foreach (Canvas canvas in canvases)
        {
            Transform modal = FindDescendantByName(canvas.transform, BlockingModalName);
            if (modal != null && modal.gameObject.activeInHierarchy)
                return modal;
        }
        return null;
    }

    private static Transform FindDescendantByName(Transform root, string targetName)
    {
        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (child.name == targetName) return child;
            Transform nested = FindDescendantByName(child, targetName);
            if (nested != null) return nested;
        }
        return null;
    }
}
