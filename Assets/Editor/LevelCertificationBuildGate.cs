using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using System.Collections.Generic;

public class LevelCertificationBuildGate : IPreprocessBuildWithReport
{
    public int callbackOrder => 0;

    public void OnPreprocessBuild(BuildReport report)
    {
        Debug.Log("=== LEVEL CERTIFICATION BUILD GATE ===");
        
        string[] catalogGuids = AssetDatabase.FindAssets("t:LevelCatalog");
        if (catalogGuids.Length == 0)
        {
            throw new BuildFailedException("Build aborted! LevelCatalog not found.");
        }
        
        string catalogPath = AssetDatabase.GUIDToAssetPath(catalogGuids[0]);
        LevelCatalog catalog = AssetDatabase.LoadAssetAtPath<LevelCatalog>(catalogPath);
        
        int invalidCount = 0;
        var levelNumbers = new HashSet<int>();

        for (int i = 0; i < catalog.levels.Count; i++)
        {
            LevelData data = catalog.levels[i];
            
            // 1. Null entry
            if (data == null)
            {
                Debug.LogError($"[Build Gate] LevelCatalog contains a NULL entry at index {i}.");
                invalidCount++;
                continue;
            }

            // 2. Duplicate levelNumber
            if (!levelNumbers.Add(data.levelNumber))
            {
                Debug.LogError($"[Build Gate] Duplicate levelNumber {data.levelNumber} found in LevelCatalog.");
                invalidCount++;
            }
            
            // 3. Legacy level in campaign
            if (data.isLegacyRandomMode)
            {
                Debug.LogError($"[Build Gate] Level {data.levelNumber} is using Legacy Random Mode! Campaign levels must use Fixed Puzzle Data.");
                invalidCount++;
            }

            // 4. Ready but certificate missing/stale, or replay fails
            if (data.status == LevelStatus.Ready)
            {
                if (!data.IsCertifiedReady)
                {
                    Debug.LogError($"[Build Gate] Level {data.levelNumber} is marked Ready but lacks valid/up-to-date certification.");
                    invalidCount++;
                }
                else
                {
                    // Verify solution replay
                    var result = LevelCertificationService.VerifyExistingCertification(data);
                    if (result.status != LevelCertificationService.CertificationStatus.Valid || !result.replaySuccess)
                    {
                        Debug.LogError($"[Build Gate] Level {data.levelNumber} certified solution FAILED replay verification during build!");
                        invalidCount++;
                    }
                }
            }
        }

        if (invalidCount > 0)
        {
            throw new BuildFailedException($"Build aborted! {invalidCount} error(s) found in LevelCatalog.");
        }
        
        Debug.Log($"Build Gate Passed: {catalog.levels.Count} levels validated.");
    }
}

