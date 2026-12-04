using UnityEngine;

public class UnloadStation3D : MonoBehaviour
{
    // Cầu nối tới hàng đợi thuyền
    public BoatQueue3D boatQueue;

    private void Start()
    {
        // Legacy fallback: only tint the placeholder cube when enabled without DeliveryDockVisual.
        MeshRenderer mr = GetComponent<MeshRenderer>();
        if (mr != null && mr.enabled && GetComponentInParent<DeliveryDockVisual>() == null)
        {
            mr.material.color = new Color(1f, 0.5f, 0f);
            mr.material.SetColor("_BaseColor", new Color(1f, 0.5f, 0f));
        }
    }

    public MineralType? GetNextRequiredCargoType()
    {
        return boatQueue != null ? boatQueue.GetNextRequiredCargoType() : null;
    }

    public Boat3D GetCurrentBoat()
    {
        if (boatQueue != null)
            return boatQueue.GetCurrentBoat();
        return null;
    }

    public bool CanReceiveMineral(MineralType type)
    {
        Boat3D boat = GetCurrentBoat();
        return boat != null && !boat.isSailingAway && boat.CanAcceptCargo(type);
    }

    public bool TryReceiveMineral(MineralDeliveryItem item)
    {
        return TryReceiveMineral(item, out _, out _);
    }

    public bool TryReceiveMineral(MineralDeliveryItem item, out Boat3D deliveredBoat, out int landedSlotIndex)
    {
        deliveredBoat = null;
        landedSlotIndex = -1;
        Boat3D boat = GetCurrentBoat();
        if (boat == null || boat.isSailingAway || !boat.CanAcceptCargo(item.type))
            return false;

        landedSlotIndex = boat.CurrentLoad;
        deliveredBoat = boat;
        boat.ReceiveMineral(item.color, item.type);
        return true;
    }

    public Vector3 GetDeliveryTargetPosition()
    {
        return transform.position + Vector3.up * 0.45f;
    }

    public Vector3 GetNextSlotLandingWorldPosition()
    {
        Boat3D boat = GetCurrentBoat();
        if (boat != null && boat.HasCargoTrayVisual)
            return boat.GetSlotLandingWorldPosition(boat.CurrentLoad);
        return GetDeliveryTargetPosition();
    }
}
