using UnityEngine;

[CreateAssetMenu(fileName = "LayeredTerrainSettings", menuName = "Mineral Train/Layered Terrain Settings")]
public class LayeredTerrainSettings : ScriptableObject
{
    public Material baseTopMaterial;
    public Material baseSideMaterial;
    public Material raisedTopMaterial;
    public Material raisedSideMaterial;

    public float pathTopY = 0.00f;
    public float baseBottomY = -0.14f;
    public float raisedTopY = 0.20f;

    public bool generateCollider = false;
}
