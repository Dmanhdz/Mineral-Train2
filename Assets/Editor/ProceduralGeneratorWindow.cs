using UnityEditor;
using UnityEngine;

/// <summary>
/// Constraint-based multi-loop procedural level generator window verified by A* solver.
/// </summary>
public class ProceduralGeneratorWindow : EditorWindow
{
    private int boatCount = 2;
    private int colorCount = 2;
    private bool allowBridges = true;
    private bool allowGates = true;
    private int seed = 12345;
    private LevelData generatedLevel;
    private PureSolverResult lastSolution;

    [MenuItem("Tools/Mineral Train/Level Design/7. Procedural Generator (Loopy Maze + A*)")]
    public static void ShowWindow()
    {
        GetWindow<ProceduralGeneratorWindow>("Procedural Gen");
    }

    private void OnGUI()
    {
        GUILayout.Label("Constraint-Based Loopy Track Maze Generator", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Generates 13x21 multi-loop track graphs with optional 2.5D bridges, one-way gates, and A*-verified solutions.", MessageType.Info);

        boatCount = EditorGUILayout.IntSlider("Boat Count", boatCount, 1, 3);
        colorCount = EditorGUILayout.IntSlider("Mineral Colors", colorCount, 1, Mathf.Min(4, boatCount));
        allowBridges = EditorGUILayout.Toggle("Include 2.5D Bridge", allowBridges);
        allowGates = EditorGUILayout.Toggle("Include One-Way Gate", allowGates);
        seed = EditorGUILayout.IntField("Seed", seed);

        if (GUILayout.Button("Generate & Verify with A*"))
        {
            if (generatedLevel != null)
            {
                DestroyImmediate(generatedLevel);
                generatedLevel = null;
            }

            if (LoopyTrackMazeGenerator.TryGenerate(seed, boatCount, colorCount, allowBridges, allowGates, out LevelData level, out PureSolverResult solved))
            {
                level.status = LevelStatus.Draft;
                generatedLevel = level;
                lastSolution = solved;
                Debug.Log($"[ProceduralGen] Generated solvable maze (Seed {seed}): Turns={solved.solution.Count}, Cells={solved.traversedSteps}, Expanded={solved.expandedNodes}");
            }
            else
            {
                lastSolution = null;
                Debug.LogError("[ProceduralGen] Could not generate solvable candidate within attempt budget.");
            }
        }

        if (generatedLevel != null)
        {
            EditorGUILayout.Space();
            EditorGUILayout.ObjectField("Generated Asset", generatedLevel, typeof(LevelData), false);
            if (lastSolution != null)
            {
                EditorGUILayout.LabelField("A* Turns / Cells", $"{lastSolution.solution.Count} turns / {lastSolution.traversedSteps} cells");
                EditorGUILayout.LabelField("Expanded / Time", $"{lastSolution.expandedNodes} nodes / {lastSolution.elapsedMs} ms");
            }

            if (GUILayout.Button("Save to Disk as Draft"))
            {
                string path = AssetDatabase.GenerateUniqueAssetPath("Assets/LevelData/ProcLevel.asset");
                AssetDatabase.CreateAsset(generatedLevel, path);
                AssetDatabase.SaveAssets();
                Debug.Log($"Saved procedural level to {path}");
                generatedLevel = null;
            }
        }
    }
}
