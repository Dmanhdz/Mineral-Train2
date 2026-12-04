using UnityEngine;

public class BridgeTag : MonoBehaviour
{
    // Xác định xem một hướng di chuyển có phải là hướng trèo lên cầu không
    public bool IsOverpassDirection(Vector3 moveDir)
    {
        // Trèo lên cầu nếu hướng di chuyển trùng với trục Z địa phương (transform.forward) của cầu
        float dotProduct = Vector3.Dot(transform.forward, moveDir.normalized);
        return Mathf.Abs(dotProduct) > 0.5f;
    }
}
