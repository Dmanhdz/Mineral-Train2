using UnityEngine;
using UnityEditor;
using System.Collections.Generic;
using System.Linq;

public static class LevelDataValidator
{
    public static void ValidateAll()
    {
        bool allGood = true;
        for (int i = 1; i <= 10; i++)
        {
            string path = "Assets/LevelData/Level_" + i.ToString("D2") + ".asset";
            LevelData data = AssetDatabase.LoadAssetAtPath<LevelData>(path);
            if (data == null) continue;

            string[] rows = data.mazeDataString.Split(new char[] { '\n', '\r' }, System.StringSplitOptions.RemoveEmptyEntries);
            int cell4Count = 0;
            HashSet<Vector2Int> cell4Coords = new HashSet<Vector2Int>();
            for (int z = 0; z < rows.Length; z++)
            {
                string r = rows[z].Trim();
                for (int x = 0; x < r.Length; x++)
                {
                    if (r[x] == '4')
                    {
                        cell4Count++;
                        cell4Coords.Add(new Vector2Int(x, z));
                    }
                }
            }

            if (data.boatQueues == null)
            {
                if (cell4Count > 0)
                {
                    Debug.LogError($"[Level {i}] Has {cell4Count} stations in matrix but boatQueues is null.");
                    allGood = false;
                }
                continue;
            }

            if (data.boatQueues.Length != cell4Count)
            {
                Debug.LogError($"[Level {i}] matrix has {cell4Count} stations but boatQueues array has {data.boatQueues.Length}.");
                allGood = false;
            }

            HashSet<Vector2Int> configCoords = new HashSet<Vector2Int>();
            foreach (var b in data.boatQueues)
            {
                Vector2Int pos = new Vector2Int(b.x, b.z);
                if (!configCoords.Add(pos))
                {
                    Debug.LogError($"[Level {i}] Duplicate BoatQueueConfig at ({b.x}, {b.z}).");
                    allGood = false;
                }
                if (!cell4Coords.Contains(pos))
                {
                    Debug.LogError($"[Level {i}] BoatQueueConfig at ({b.x}, {b.z}) does not point to a '4' cell.");
                    allGood = false;
                }
            }
        }
        if (allGood) Debug.Log("All LevelData assets validated successfully!");
    }
}
