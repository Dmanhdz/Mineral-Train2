using UnityEngine;

[ExecuteAlways]
public class CameraSafeZoneGizmo : MonoBehaviour
{
    void OnDrawGizmos()
    {
        var cam = Camera.main;
        if (cam == null || !cam.orthographic) return;

        Plane groundPlane = new Plane(Vector3.up, new Vector3(0, 1.05f, 0));
        float h = cam.orthographicSize;
        float w = h * cam.aspect;
        
        Vector3[] localCorners = new Vector3[] {
            new Vector3(-w, -h, 0),
            new Vector3(-w, h, 0),
            new Vector3(w, h, 0),
            new Vector3(w, -h, 0)
        };
        
        Vector3[] worldCorners = new Vector3[4];
        for(int i = 0; i < 4; i++)
        {
            Vector3 worldPos = cam.transform.TransformPoint(localCorners[i]);
            Ray ray = new Ray(worldPos, cam.transform.forward);
            
            if (groundPlane.Raycast(ray, out float enter))
            {
                worldCorners[i] = ray.GetPoint(enter);
            }
            else
            {
                return; // Can't draw if not looking at ground
            }
        }
        
        Gizmos.color = new Color(0, 1, 0, 0.8f);
        Gizmos.DrawLine(worldCorners[0], worldCorners[1]);
        Gizmos.DrawLine(worldCorners[1], worldCorners[2]);
        Gizmos.DrawLine(worldCorners[2], worldCorners[3]);
        Gizmos.DrawLine(worldCorners[3], worldCorners[0]);

        // Draw diagonal lines to make it very obvious
        Gizmos.color = new Color(0, 1, 0, 0.3f);
        Gizmos.DrawLine(worldCorners[0], worldCorners[2]);
        Gizmos.DrawLine(worldCorners[1], worldCorners[3]);
    }
}
