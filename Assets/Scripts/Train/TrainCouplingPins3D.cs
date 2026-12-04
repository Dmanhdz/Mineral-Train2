using UnityEngine;

/// <summary>Authored chassis attachment points in the member root's local space.
/// No geometry/collider; never use OBB extents as a route-distance offset.</summary>
[DisallowMultipleComponent]
public sealed class TrainCouplingPins3D : MonoBehaviour
{
    public Vector3 front, rear;
    public void Evaluate(Vector3 committedPosition, Quaternion committedRotation, out Vector3 frontWorld, out Vector3 rearWorld)
    {
        Vector3 scale = transform.lossyScale;
        frontWorld = committedPosition + committedRotation * Vector3.Scale(front, scale);
        rearWorld = committedPosition + committedRotation * Vector3.Scale(rear, scale);
    }
}
