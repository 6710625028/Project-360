using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// A floating window the player moves by pinching its grab bar (when enabled).
// While held it turns to face the player (yaw only) and clamps height so it never sinks into the floor.
[RequireComponent(typeof(XRGrabInteractable))]
public class GrabbableWindow : MonoBehaviour
{
    public float minHeightY = 1.2f;
    public float maxHeightY = 4.5f;

    XRGrabInteractable grab;

    void Awake() => grab = GetComponent<XRGrabInteractable>();

    void LateUpdate()
    {
        Vector3 pos = transform.position;
        if (pos.y < minHeightY || pos.y > maxHeightY)
        {
            pos.y = Mathf.Clamp(pos.y, minHeightY, maxHeightY);
            transform.position = pos;
        }

        var cam = Camera.main;
        if (grab == null || !grab.isSelected || cam == null) return;
        Vector3 away = transform.position - cam.transform.position;
        away.y = 0f;
        if (away.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(away);
    }
}
