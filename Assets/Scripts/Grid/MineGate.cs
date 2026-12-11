using UnityEngine;

public class MineGate : MonoBehaviour
{
    public struct RuntimeState
    {
        public Quaternion rotation;
        public bool isReversible;
        public int passCount;
        public int flipsAfterPasses;
        public bool isFlipped;
        public bool animateFlip;
        public float flipDelaySeconds;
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
        MineGateVisual3D visual = GetComponent<MineGateVisual3D>();
        if (visual != null)
        {
            visual.SetReversibleState(
                state.isReversible,
                state.passCount,
                state.flipsAfterPasses,
                state.isFlipped,
                state.animateFlip);
        }

        if (state.animateFlip && Application.isPlaying && !SimulationClock.isSimulating && visual != null)
            visual.AnimateTargetRotation(state.rotation, state.flipDelaySeconds);
        else
            transform.rotation = state.rotation;
    }

    void OnDrawGizmos()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawRay(transform.position, transform.forward * 1.5f);
    }
}
