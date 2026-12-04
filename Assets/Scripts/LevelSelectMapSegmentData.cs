using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class MapObjectData
{
    public string objectName;
    public Sprite sprite;
    public Vector2 normalizedPosition;
    public float scale = 1f;
}

[CreateAssetMenu(fileName = "LevelSelectMapSegmentData", menuName = "LevelSelect/MapSegmentData")]
public class LevelSelectMapSegmentData : ScriptableObject
{
    public string segmentId;
    public Sprite background;
    public int firstLevel;
    public int lastLevel;
    public Vector2[] normalizedNodePositions;
    public List<MapObjectData> mapObjects = new List<MapObjectData>();
}
