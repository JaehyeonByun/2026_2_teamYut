using UnityEngine;

// 12/10: keeps a 2D item sprite turned toward the camera (around the vertical axis only), so the same
// prefab reads well on the shop counter and on the table tray.
[DisallowMultipleComponent]
public sealed class YutBillboard : MonoBehaviour
{
    [Tooltip("12/11: off = always faces the camera head-on; on = turns only around the vertical axis.")]
    public bool yawOnly;
    void LateUpdate()
    {
        var cam = Camera.main;
        if (!cam) return;
        // 12/11: face the camera fully (same orientation as the camera), not only around the vertical axis.
        if (yawOnly)
        {
            var f = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
            if (f.sqrMagnitude > 1e-6f) transform.rotation = Quaternion.LookRotation(f.normalized, Vector3.up);
        }
        else transform.rotation = cam.transform.rotation;
    }
}
