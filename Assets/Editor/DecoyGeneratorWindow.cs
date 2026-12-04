using UnityEditor;
using UnityEngine;
using System.Collections.Generic;
using System.Linq;

public class DecoyGeneratorWindow : EditorWindow
{
    private LevelData targetLevel;
    private LevelData previewClone;
    private int decoysPerWave = 2;
    private int seed = 42;
    private int searchBudget = 50000;
    private PureFalseLeadMetrics baselineMetrics;
    private PureFalseLeadMetrics previewMetrics;

    private void CheckTargetChange()
    {
        if (targetLevel != lastTarget || seed != lastSeed || searchBudget != lastSearchBudget || decoysPerWave != lastDecoys)
        {
            lastTarget = targetLevel;
            lastSeed = seed;
            lastSearchBudget = searchBudget;
            lastDecoys = decoysPerWave;
            baselineMetrics = null;
            previewMetrics = null;
            if (previewClone != null)
            {
                DestroyImmediate(previewClone);
                previewClone = null;
            }
        }
    }

    private LevelData lastTarget;
    private int lastSeed;
    private int lastSearchBudget;
    private int lastDecoys;


    [MenuItem("Tools/Mineral Train/Level Design/5. Decoy Generator")]
    public static void ShowWindow()
    {
        GetWindow<DecoyGeneratorWindow>("Decoy Generator");
    }

    private void OnDisable()
    {
        if (previewClone != null)
        {
            DestroyImmediate(previewClone);
            previewClone = null;
        }
    }

    private void OnGUI()
    {
        GUILayout.Label("Add Surplus Minerals (Decoys)", EditorStyles.boldLabel);
        targetLevel = (LevelData)EditorGUILayout.ObjectField("Target Level", targetLevel, typeof(LevelData), false);
        decoysPerWave = EditorGUILayout.IntSlider("Decoys per Wave", decoysPerWave, 1, 5);
        seed = EditorGUILayout.IntField("Seed", seed);
        searchBudget = EditorGUILayout.IntField("Search Budget", searchBudget);
        CheckTargetChange();

        if (GUILayout.Button("Measure Baseline"))
        {
            if (targetLevel != null)
                baselineMetrics = PureGameplaySolver.MeasureFalseLeads(targetLevel, searchBudget, 256);
        }

        if (baselineMetrics != null)
        {
            var m = baselineMetrics;
            GUILayout.Label($"Baseline: {m.visitedStates} states, {m.solutionCount} solutions");
        }

        if (GUILayout.Button("Preview Decoys"))
        {
            if (targetLevel != null) GenerateDecoysPreview(targetLevel);
        }
        
        if (previewClone != null && previewMetrics != null)
        {
            GUILayout.Space(10);
            GUILayout.Label("Preview Generated", EditorStyles.boldLabel);
            var m = previewMetrics;
            GUILayout.Label($"Candidate: {m.visitedStates} states, {m.solutionCount} solutions");
            GUILayout.Label($"Failed branches: {m.failedBranchCount}, Max cargo: {m.maxFailureCargo}");
            
            if (GUILayout.Button("Apply & Certify"))
            {
                ApplyAndCertify();
            }
        }
    }

    private void GenerateDecoysPreview(LevelData data)
    {
        if (data.fixedWaves == null || data.fixedWaves.Length == 0) return;

        if (previewClone != null) DestroyImmediate(previewClone);
        previewClone = Instantiate(data);
        
        if (baselineMetrics == null)
            baselineMetrics = PureGameplaySolver.MeasureFalseLeads(targetLevel, searchBudget, 256);

        System.Random rng = new System.Random(seed);

        try
        {
            for (int w = 0; w < previewClone.fixedWaves.Length; w++)
            {
                var wave = previewClone.fixedWaves[w];
                List<FixedMineralPlacement> currentPlacements = wave.placements != null ? wave.placements.ToList() : new List<FixedMineralPlacement>();
                
                for (int d = 0; d < decoysPerWave; d++)
                {
                    List<PureGridCell> emptyCells = GetEmptyTrackCells(previewClone, currentPlacements);
                    if (emptyCells.Count == 0) break;

                    int n = emptyCells.Count;
                    while (n > 1) {
                        n--; int k = rng.Next(n + 1);
                        var value = emptyCells[k]; emptyCells[k] = emptyCells[n]; emptyCells[n] = value;
                    }

                    FixedMineralPlacement bestCandidate = null;
                    PureFalseLeadMetrics bestMetrics = null;

                    foreach (var cell in emptyCells)
                    {
                        var newDecoy = new FixedMineralPlacement { x = cell.x, z = cell.z, type = MineralType.Gold }; // Typically surplus is lower value but let's use Gold
                        currentPlacements.Add(newDecoy);
                        previewClone.fixedWaves[w].placements = currentPlacements.ToArray();

                        // Measure Candidate with same budget
                        var metrics = PureGameplaySolver.MeasureFalseLeads(previewClone, searchBudget, 256);
                        
                        // We do NOT pick just because it's solvable. 
                        // We pick the one that maximizes branch failures or states without reaching limit too early, while remaining solvable.
                                                if (metrics.status == PureSolverStatus.Solvable && !metrics.searchLimitReached && !metrics.solutionLimitReached)
                        {
                            // Must improve over baseline
                            int deltaFail = metrics.failedBranchCount - baselineMetrics.failedBranchCount;
                            int deltaStates = metrics.visitedStates - baselineMetrics.visitedStates;
                            
                            if (deltaFail > 0 || (deltaFail == 0 && deltaStates > 0))
                            {
                                bool isBetterThanBest = false;
                                if (bestMetrics == null)
                                {
                                    isBetterThanBest = true;
                                }
                                else
                                {
                                    int bestDeltaFail = bestMetrics.failedBranchCount - baselineMetrics.failedBranchCount;
                                    if (deltaFail > bestDeltaFail) isBetterThanBest = true;
                                    else if (deltaFail == bestDeltaFail && metrics.visitedStates > bestMetrics.visitedStates) isBetterThanBest = true;
                                }
                                
                                if (isBetterThanBest)
                                {
                                    bestMetrics = metrics;
                                    bestCandidate = newDecoy;
                                }
                            }
                        }
                        currentPlacements.RemoveAt(currentPlacements.Count - 1);
                    }
                    
                    if (bestCandidate != null)
                    {
                        currentPlacements.Add(bestCandidate);
                        previewClone.fixedWaves[w].placements = currentPlacements.ToArray();
                        previewMetrics = bestMetrics;
                        Debug.Log($"Selected decoy at {bestCandidate.x},{bestCandidate.z}. States: {bestMetrics.visitedStates}");
                    }
                    else
                    {
                        Debug.LogWarning("Could not place another decoy without making the level unsolvable.");
                        break;
                    }
                }
            }
        }
        catch (System.Exception ex)
        {
            Debug.LogError("Error generating decoys: " + ex);
            DestroyImmediate(previewClone);
            previewClone = null;
        }
    }
    
        private void ApplyAndCertify()
    {
        if (previewClone == null || targetLevel == null) return;
        
        try
        {
            // The user rule says: "Apply phải final Certify + replay, sau đó mới chép dữ liệu."
            // So we certify the clone. If it passes, we copy to target and write certification.
            var result = LevelCertificationService.Certify(previewClone);
            if (result.status == LevelCertificationService.CertificationStatus.Valid)
            {
                Undo.RecordObject(targetLevel, "Apply Decoys");
                targetLevel.fixedWaves = previewClone.fixedWaves;
                LevelCertificationService.WriteCertification(targetLevel, result);
                EditorUtility.SetDirty(targetLevel);
                AssetDatabase.SaveAssets();
                Debug.Log("Decoys applied and level certified!");
                
                DestroyImmediate(previewClone);
                previewClone = null;
                baselineMetrics = null;
                previewMetrics = null;
            }
            else
            {
                Debug.LogError("Final validation/certification failed: " + result.message);
            }
        }
        finally
        {
            if (previewClone != null) DestroyImmediate(previewClone);
            previewClone = null;
        }
    }

    private List<PureGridCell> GetEmptyTrackCells(LevelData data, List<FixedMineralPlacement> existing)
    {
        List<PureGridCell> list = new List<PureGridCell>();
        string[] rows = data.mazeDataString.Split(new[] { '\r', '\n' }, System.StringSplitOptions.RemoveEmptyEntries);
        
        for (int z = 0; z < data.gridLength; z++)
        {
            for (int x = 0; x < data.gridWidth; x++)
            {
                if (rows[z][x] == '0' || rows[z][x] == '3' || rows[z][x] == '5')
                {
                    if (!existing.Any(p => p.x == x && p.z == z))
                    {
                        list.Add(new PureGridCell(x, z));
                    }
                }
            }
        }
        return list;
    }
}
