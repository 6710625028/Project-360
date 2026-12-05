using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// A floating window the player moves by pinching its grab bar.
// While held it turns to face the player (yaw only) so it never ends up tilted or edge-on.
[RequireComponent(typeof(XRGrabInteractable))]
public class GrabbableWindow : MonoBehaviour
{
    XRGrabInteractable grab;

    void Awake() => grab = GetComponent<XRGrabInteractable>();

    void LateUpdate()
    {
        var cam = Camera.main;
        if (!grab.isSelected || cam == null) return;
        Vector3 away = transform.position - cam.transform.position;
        away.y = 0f;
        if (away.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(away);
    }
}
