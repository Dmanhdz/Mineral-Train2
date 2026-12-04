using UnityEngine;

[CreateAssetMenu(fileName = "LevelBuilderSettings", menuName = "Mineral Train/Level Builder Settings")]
public class LevelBuilderSettings : ScriptableObject
{
    public float railHeightOffset = 0.25f;
    public float unloadStationOffset = 0.05f; // Ð? cao H?p xám
    public float dockHeightOffset = -0.1f;    // Ð? cao C?u g?
}
