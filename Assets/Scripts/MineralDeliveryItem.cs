using System;
using UnityEngine;

[Serializable]
public struct MineralDeliveryItem
{
    public MineralType type;
    public Color color;
    public Vector3 worldPosition;
    public Quaternion worldRotation;

    public MineralDeliveryItem(MineralType mineralType, Color mineralColor)
    {
        type = mineralType;
        color = mineralColor;
        worldPosition = Vector3.zero;
        worldRotation = Quaternion.identity;
    }

    public MineralDeliveryItem(
        MineralType mineralType,
        Color mineralColor,
        Vector3 position,
        Quaternion rotation)
    {
        type = mineralType;
        color = mineralColor;
        worldPosition = position;
        worldRotation = rotation;
    }
}
