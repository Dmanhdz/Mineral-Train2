using UnityEngine;

public class LevelNodePulse : MonoBehaviour
{
    public Transform target;
    private void Update()
    {
        if (target != null)
        {
            target.localScale = Vector3.one * (1f + 0.05f * Mathf.Sin(Time.unscaledTime * 5f));
        }
    }
}
