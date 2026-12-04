using UnityEngine;

[CreateAssetMenu(fileName = "RoundedLayeredTerrainSettings", menuName = "Mineral Train/Rounded Layered Terrain Settings")]
public class RoundedLayeredTerrainSettings : ScriptableObject
{
    public Material baseTopMaterial;
    public Material baseSideMaterial;
    public Material raisedTopMaterial;
    public Material raisedSideMaterial;

    public float pathTopY = 0.00f;
    public float raisedTopY = 0.20f;
    public float baseBottomY = -0.14f;

    [Range(0f, 0.45f)]
    public float cornerRadius = 0.40f;
    [Range(2, 6)]
    public int arcSegments = 3;
    public bool generateCollider = false;

    public bool Validate()
    {
        if (baseTopMaterial == null || baseSideMaterial == null || raisedTopMaterial == null || raisedSideMaterial == null)
            return false;
        if (raisedTopY <= pathTopY) return false;
        if (pathTopY <= baseBottomY) return false;
        if (cornerRadius < 0 || cornerRadius > 0.45f) return false;
        if (arcSegments < 2 || arcSegments > 6) return false;
        return true;
    }
}
