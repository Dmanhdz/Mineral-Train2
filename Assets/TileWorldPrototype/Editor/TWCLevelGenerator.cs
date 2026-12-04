using UnityEditor;
using UnityEngine;
using GiantGrey.TileWorldCreator;
using System.Collections.Generic;
using System.Linq;
using System.IO;

public class TWCLevelGenerator
{
    [MenuItem("Tools/Mineral Train/Legacy/Prototype/TileWorld/3. Export Rails to Selected LevelData")]
    public static void GenerateFromTWC()
    {
        var managerObj = GameObject.Find("TileWorldCreatorManager");
        if (managerObj == null) { EditorUtility.DisplayDialog("Lỗi", "Không tìm thấy TileWorldCreatorManager", "OK"); return; }
        var manager = managerObj.GetComponent<TileWorldCreatorManager>();

        string configPath = "Assets/TileWorldPrototype/Config/Level1TileWorldConfiguration.asset";
        var config = AssetDatabase.LoadAssetAtPath<Configuration>(configPath);
        if (config == null) return;
        
        BlueprintLayer rails = manager.GetBlueprintLayer("Rails");
        if (rails == null) return;

        config.width = 13;
        config.height = 21;
        managerObj.transform.position = Vector3.zero;

        LevelData data = Selection.activeObject as LevelData;
        if (data == null)
        {
            data = AssetDatabase.LoadAssetAtPath<LevelData>("Assets/LevelData/Level_01.asset");
        }
        if (data == null) { EditorUtility.DisplayDialog("Lỗi", "Hãy chọn một LevelData asset trước khi Export", "OK"); return; }

        string dataPath = AssetDatabase.GetAssetPath(data);
        if (!EditorUtility.DisplayDialog("Xác nhận", "Export Rails từ TWC vào:\n" + dataPath, "Export", "Huỷ")) return;

        // Backup
        string backupPath = dataPath.Replace(".asset", "_Backup.asset");
        AssetDatabase.CopyAsset(dataPath, backupPath);

        Undo.RecordObject(data, "TWC Export Rails");

        string[] oldRows = data.mazeDataString.Split(new char[] { '\n', '\r' }, System.StringSplitOptions.RemoveEmptyEntries);
        if (oldRows.Length != 21) { EditorUtility.DisplayDialog("Lỗi", "LevelData cũ không đúng 21 rows", "OK"); return; }

        string newMaze = "";
        for (int z = 0; z < 21; z++)
        {
            for (int x = 0; x < 13; x++)
            {
                Vector2 pos = new Vector2(x, 20 - z);
                bool hasRail = rails.allPositions != null && rails.allPositions.Contains(pos);
                char oldChar = oldRows[z][x];
                char newChar = '1';

                if (hasRail)
                {
                    if (oldChar == '3' || oldChar == '4' || oldChar == '5' || oldChar == '8') newChar = oldChar;
                    else newChar = '0';
                }
                else
                {
                    if (oldChar == '2') newChar = '2';
                    else if (oldChar == '4' || oldChar == '8') 
                    {
                        Debug.LogWarning($"TWC xoá cell {oldChar} tại {x},{z} thành Cỏ!");
                        newChar = '1'; // Lost the station/train!
                    }
                    else newChar = '1';
                }
                newMaze += newChar;
            }
            if (z < 20) newMaze += "\n";
        }

        string originalMaze = data.mazeDataString;
        data.mazeDataString = newMaze;
        
        var errors = LevelDataValidation.ValidateReady(data);
        if (errors.Count > 0)
        {
            data.mazeDataString = originalMaze;
            EditorUtility.DisplayDialog("Validation Failed", "Bản vẽ mới gây lỗi:\n" + string.Join("\n", errors) + "\n\nĐã hoàn tác.", "OK");
            return;
        }

        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssets();

        var oldRoot = GameObject.Find("TWC_Generated_Rails");
        if (oldRoot != null) GameObject.DestroyImmediate(oldRoot);
        
        var managerRenderers = managerObj.GetComponentsInChildren<MeshRenderer>();
        foreach(var r in managerRenderers) r.enabled = false;

        Debug.Log($"[TWP] Exported TWC Rails to {data.name} successfully! Backup at {backupPath}");
        EditorUtility.DisplayDialog("Thành công", $"Đã export sang {data.name}!\nHãy dùng 'Build Preview From Data' để xem.", "OK");
    }
}
