using UnityEngine;

public class MineGate : MonoBehaviour
{
    public struct RuntimeState
    {
        public Quaternion rotation;
    }

    public bool IsAllowedDirection(Vector3 movingDir)
    {
        float dotProduct = Vector3.Dot(movingDir.normalized, transform.forward);
        return dotProduct > 0.5f; 
    }

    public void NotifyTrainEntered()
    {
        MineGateVisual3D visual = GetComponent<MineGateVisual3D>();
        if (visual != null)
            visual.PlayPassFeedback();
    }

    public RuntimeState CaptureRuntimeState()
    {
        return new RuntimeState
        {
            rotation = transform.rotation
        };
    }

    public void RestoreRuntimeState(RuntimeState state)
    {
        transform.rotation = state.rotation;
    }

    void OnDrawGizmos()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawRay(transform.position, transform.forward * 1.5f);
    }
}
