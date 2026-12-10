using UnityEngine;

// 12/10: keeps a 2D item sprite turned toward the camera (around the vertical axis only), so the same
// prefab reads well on the shop counter and on the table tray.
[DisallowMultipleComponent]
public sealed class YutBillboard : MonoBehaviour
{
    void LateUpdate()
    {
        var cam = Camera.main;
        if (!cam) return;
        var f = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
        if (f.sqrMagnitude > 1e-6f) transform.rotation = Quaternion.LookRotation(f.normalized, Vector3.up);
    }
}
