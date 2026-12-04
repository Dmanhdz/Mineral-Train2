using UnityEngine;
using System.Collections.Generic;

[CreateAssetMenu(fileName = "LevelCatalog", menuName = "Mineral Train/Level Catalog")]
public class LevelCatalog : ScriptableObject
{
    public List<LevelData> levels = new List<LevelData>();

    public LevelData GetLevel(int levelNumber)
    {
        return levels.Find(l => l.levelNumber == levelNumber);
    }

    public bool HasLevel(int levelNumber)
    {
        return GetLevel(levelNumber) != null;
    }
}
