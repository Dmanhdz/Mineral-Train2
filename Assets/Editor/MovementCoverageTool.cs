using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;

public class MovementCoverageTool
{
    private class CoverageResult
    {
        public bool cancelled;
        public string markdownLine;
    }

    [MenuItem("AntiGravity/Run Movement Coverage")]
    public static void Run()
    {
        if (EditorApplication.isPlaying || EditorApplication.isCompiling)
        {
            Debug.LogWarning("Cannot run coverage while playing or compiling.");
            return;
        }

        LevelCatalog catalog = AssetDatabase.LoadAssetAtPath<LevelCatalog>("Assets/Settings/LevelCatalog.asset");
        if (catalog == null)
        {
            string[] catalogGuids = AssetDatabase.FindAssets("t:LevelCatalog");
            if (catalogGuids.Length > 0)
                catalog = AssetDatabase.LoadAssetAtPath<LevelCatalog>(AssetDatabase.GUIDToAssetPath(catalogGuids[0]));
        }

        if (catalog == null)
        {
            Debug.LogWarning("Could not find LevelCatalog.");
            return;
        }

        bool cancelled = false;
        StringBuilder report = new StringBuilder();
        report.AppendLine("# Movement Coverage Report\n");
        report.AppendLine($"Catalog: {catalog.name}");
        report.AppendLine($"Date: {System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")}\n");
        report.AppendLine("| Level | Scope | Config | Status | Details |");
        report.AppendLine("|---|---|---|---|---|");

        for (int i = 0; i < catalog.levels.Count; i++)
        {
            LevelData data = catalog.levels[i];
            if (data == null) continue;

            if (cancelled)
            {
                report.AppendLine($"| {data.levelNumber} | Movement | - | NOT RUN | Skipped due to previous cancellation |");
                continue;
            }

            CoverageResult res = RunLevel(data, i, catalog.levels.Count);
            report.AppendLine(res.markdownLine);
            if (res.cancelled) cancelled = true;
        }

        string dir = "Artifacts/AllLevelsReview_2026-10-06_ClockReceipt";
        if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
        if (cancelled)
        {
            report.AppendLine("\n**TEST CANCELLED BY USER**\n");
        }
        File.WriteAllText(dir + "/MovementResults.md", report.ToString());
        EditorUtility.ClearProgressBar();
        Debug.Log(cancelled ? "Movement coverage cancelled." : "Movement coverage complete.");
    }

    private static CoverageResult RunLevel(LevelData data, int levelIndex, int totalLevels)
    {
        if (data.certifiedCoreSolution == null || data.certifiedCoreSolution.Count == 0)
            return new CoverageResult { markdownLine = $"| {data.levelNumber} | Movement | - | NOT RUN | No certifiedCoreSolution found |" };

        LevelRuntimeReferences refs = AssetDatabase.LoadAssetAtPath<LevelRuntimeReferences>("Assets/Scripts/LevelRuntimeReferences.asset");
        if (refs == null || refs.trainPrefab == null || refs.wagonPrefab == null)
            return new CoverageResult { markdownLine = $"| {data.levelNumber} | Movement | - | SETUP FAIL | Missing LevelRuntimeReferences or prefabs |" };

        Scene oldActive = SceneManager.GetActiveScene();
        Scene previewScene = EditorSceneManager.NewPreviewScene();
        GameObject root = null;
        
        try
        {
            SceneManager.SetActiveScene(previewScene);
            root = new GameObject("TestRoot_Coverage");
            
            SimulationClock.isSimulating = true;

            RuntimeLevelGrid grid = root.AddComponent<RuntimeLevelGrid>();
            grid.Initialize(data, 1f);

            GameObject trainObj = PrefabUtility.InstantiatePrefab(refs.trainPrefab) as GameObject;
            trainObj.transform.SetParent(root.transform);
            TrainController3D train = trainObj.GetComponent<TrainController3D>();
            train.bodySegmentPrefab = refs.wagonPrefab;

            Vector2Int startCell = Vector2Int.zero;
            int startCount = 0;
            string mazeStr = data.mazeDataString.Replace("\r", "");
            string[] rows = mazeStr.Split('\n');
            for (int i = 0; i < rows.Length; i++) {
                for (int j = 0; j < rows[i].Length; j++) {
                    if (rows[i][j] == '8') {
                        startCell = new Vector2Int(j, i);
                        startCount++;
                    }
                }
            }
            if (startCount != 1) return new CoverageResult { markdownLine = $"| {data.levelNumber} | Movement | - | SETUP FAIL | Expected exactly 1 start cell '8', found {startCount} |" };

            Vector3 railPos = grid.CellToWorld(startCell);
            train.pathTrainY = railPos.y + 0.13f;
            train.bridgeTrainY = railPos.y + 0.52f;
            train.transform.position = railPos + new Vector3(0, 0.13f, 0);
            train.transform.rotation = Quaternion.Euler(0, data.trainStartYRotation, 0);

            train.ConfigureGrid(grid);
            
            var startMethod = typeof(TrainController3D).GetMethod("Start", BindingFlags.NonPublic | BindingFlags.Instance);
            if (startMethod == null) return new CoverageResult { markdownLine = $"| {data.levelNumber} | Movement | - | SETUP FAIL | Cannot find Start method |" };
            startMethod.Invoke(train, null);

                        var isMovingField = typeof(TrainController3D).GetField("isMoving", BindingFlags.NonPublic | BindingFlags.Instance);
            var gridTrailField = typeof(TrainController3D).GetField("_gridTrail", BindingFlags.NonPublic | BindingFlags.Instance);

            if (isMovingField == null || gridTrailField == null)
            {
                return new CoverageResult { markdownLine = $"| {data.levelNumber} | Movement | - | SETUP FAIL | Reflection contract mismatch |" };
            }

            int maxFrames = 30000;
            int currentFrame = 0;
            int solutionIndex = 0;
            float dt = 0.016f;
            int targetWagons = Mathf.Min(3, data.levelNumber >= 4 ? 3 : 1);
            int spawnedWagons = 0;
            Vector3 lastPos = train.transform.position;
            
            string configStr = $"dt={dt}, targetWagons={targetWagons}";
            
            StringBuilder trace = new StringBuilder();

            while (currentFrame < maxFrames)
            {
                if (currentFrame % 500 == 0)
                {
                    if (EditorUtility.DisplayCancelableProgressBar("Movement Coverage", $"Testing Level {data.levelNumber}... Frame {currentFrame}", (float)levelIndex / totalLevels))
                    {
                        return new CoverageResult { cancelled = true, markdownLine = $"| {data.levelNumber} | Movement | {configStr} | CANCELLED | Cancelled by user at frame {currentFrame} |" };
                    }
                }

                SimulationClock.simulatedDeltaTime = dt;
                SimulationClock.simulatedFrameCount = currentFrame;

                if (spawnedWagons < targetWagons)
                {
                    Transform w = train.AddBodySegment(Color.white, MineralType.Gold);
                    if (w != null) spawnedWagons++;
                }

                if (solutionIndex < data.certifiedCoreSolution.Count)
                {
                    List<Vector3> gTrail = (List<Vector3>)gridTrailField.GetValue(train);
                    bool atWpt = gTrail != null && gTrail.Count > 0 && Vector3.Distance(train.transform.position, gTrail[0]) < 0.001f;
                    bool isMv = (bool)isMovingField.GetValue(train);
                    
                    if (!isMv && atWpt)
                    {
                        PureGridDirection pDir = data.certifiedCoreSolution[solutionIndex];
                        Vector3 d = Vector3.forward;
                        if (pDir == PureGridDirection.South) d = Vector3.back;
                        else if (pDir == PureGridDirection.East) d = Vector3.right;
                        else if (pDir == PureGridDirection.West) d = Vector3.left;
                        
                        CommandReceipt receipt = train.SubmitTestCommand(d);
                        if (receipt.status == CommandReceiptStatus.Consumed_AtWaypoint)
                        {
                            trace.Append($"{d} (wagons:{spawnedWagons}) -> ");
                            solutionIndex++;
                        }
                        else if (receipt.status != CommandReceiptStatus.Buffered)
                        {
                            return new CoverageResult { markdownLine = $"| {data.levelNumber} | Movement | {configStr} | FAIL | Command {d} rejected: {receipt.reason} at step {solutionIndex} |" };
                        }
                    }
                }

                train.TickMovementPhases(dt);
                
                TrainSimulationOutcome outcome = train.currentOutcome;
                if (outcome == TrainSimulationOutcome.GeometryBlocked || 
                    outcome == TrainSimulationOutcome.SelfCollision || 
                    outcome == TrainSimulationOutcome.DeadEnd || 
                    outcome == TrainSimulationOutcome.SetupFailed)
                {
                    return new CoverageResult { markdownLine = $"| {data.levelNumber} | Movement | {configStr} | FAIL | {outcome} at frame {currentFrame}, step {solutionIndex}/{data.certifiedCoreSolution.Count}. Pos: {train.transform.position} (Wagons: {spawnedWagons}) |" };
                }

                List<Vector3> gridTrail = (List<Vector3>)gridTrailField.GetValue(train);
                bool atWaypoint = gridTrail != null && gridTrail.Count > 0 && Vector3.Distance(train.transform.position, gridTrail[0]) < 0.001f;
                bool isMoving = (bool)isMovingField.GetValue(train);

                if (solutionIndex == data.certifiedCoreSolution.Count && atWaypoint && !isMoving)
                {
                    outcome = train.currentOutcome;
                    if (outcome == TrainSimulationOutcome.SelfCollision || outcome == TrainSimulationOutcome.DeadEnd || outcome == TrainSimulationOutcome.SetupFailed)
                    {
                        return new CoverageResult { markdownLine = $"| {data.levelNumber} | Movement | {configStr} | FAIL | Terminal {outcome} at final waypoint. Pos: {train.transform.position} |" };
                    }
                    
                    lastPos = train.transform.position;
                    break;
                }
                
                currentFrame++;
            }

            if (spawnedWagons < targetWagons)
            {
                return new CoverageResult { markdownLine = $"| {data.levelNumber} | Movement | {configStr} | SETUP FAIL | Reached end before spawning target wagons. Spawned: {spawnedWagons} |" };
            }
            
            if (currentFrame >= maxFrames) 
                return new CoverageResult { markdownLine = $"| {data.levelNumber} | Movement | {configStr} | INCONCLUSIVE | Timed out ({maxFrames} frames). Step: {solutionIndex}/{data.certifiedCoreSolution.Count} |" };
            
            return new CoverageResult { markdownLine = $"| {data.levelNumber} | Movement | {configStr} | PASS | Final pos: {lastPos}. Trace: {trace.ToString()} |" };
        }
        catch (System.Exception e)
        {
            return new CoverageResult { markdownLine = $"| {data.levelNumber} | Movement | - | FAIL | Exception: {e.Message} |" };
        }
        finally
        {
            SimulationClock.isSimulating = false;
            SceneManager.SetActiveScene(oldActive);
            if (root != null) Object.DestroyImmediate(root);
            EditorSceneManager.ClosePreviewScene(previewScene);
        }
    }
}
