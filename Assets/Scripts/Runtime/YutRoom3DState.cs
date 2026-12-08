using System.Collections.Generic;
using UnityEngine;

// Remembers what Tools > Yut Duel > Look 3D > Room 3D hid (2D background layers, jade backdrop),
// so removing the 3D room shows them again. Editor bookkeeping only; does nothing at runtime.
public sealed class YutRoom3DState : MonoBehaviour
{
    public List<GameObject> hidden = new List<GameObject>();
}
