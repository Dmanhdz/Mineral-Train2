using UnityEditor;
using UnityEngine;
using System.Collections.Generic;

[CustomEditor(typeof(LevelData))]
public class MineralTrainLevelEditor : Editor
{
    private LevelData currentLevel;
    private char currentBrush = '1'; 

    void OnEnable()
    {
        currentLevel = (LevelData)target;
        if (string.IsNullOrEmpty(currentLevel.mazeDataString)) ResetToDraft();
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        DrawDefaultInspector();

        EditorGUILayout.Space();
        GUILayout.Label("=== LEVEL DESIGN GRID ===", EditorStyles.boldLabel);
        
        DrawBrushSelector();
        DrawGrid();
        DrawActions();

        serializedObject.ApplyModifiedProperties();
    }

    void DrawBrushSelector()
    {
        GUILayout.BeginHorizontal();
        if (GUILayout.Toggle(currentBrush == '1', "1: Wall", "Button")) currentBrush = '1';
        if (GUILayout.Toggle(currentBrush == '2', "2: Deco", "Button")) currentBrush = '2';
        if (GUILayout.Toggle(currentBrush == '0', "0: Track", "Button")) currentBrush = '0';
        if (GUILayout.Toggle(currentBrush == '8', "8: Train Start", "Button")) currentBrush = '8';
        GUILayout.EndHorizontal();
        GUILayout.BeginHorizontal();
        if (GUILayout.Toggle(currentBrush == '4', "4: Station", "Button")) currentBrush = '4';
        if (GUILayout.Toggle(currentBrush == '3', "3: Bridge", "Button")) currentBrush = '3';
        if (GUILayout.Toggle(currentBrush == '5', "5: Gate", "Button")) currentBrush = '5';
        GUILayout.EndHorizontal();
    }

    private bool isDragging = false;
    private char dragBrush = '1';
    private Vector2 gridScrollPos;

    void DrawGrid()
    {
        if (string.IsNullOrEmpty(currentLevel.mazeDataString)) ResetToDraft();
        
        string[] rows = currentLevel.mazeDataString.Split(new[] { '\r', '\n' }, System.StringSplitOptions.RemoveEmptyEntries);
        if (rows.Length != 21) { EditorGUILayout.HelpBox("Row count is not 21. Please reset.", MessageType.Warning); return; }

        bool normalized = false;
        for (int r = 0; r < rows.Length; r++)
        {
            string normalizedRow = rows[r].Length > 13
                ? rows[r].Substring(0, 13)
                : rows[r].PadRight(13, '1');
            if (normalizedRow == rows[r]) continue;
            rows[r] = normalizedRow;
            normalized = true;
        }

        if (normalized)
        {
            Undo.RecordObject(currentLevel, "Normalize Grid Dimensions");
            currentLevel.mazeDataString = string.Join("\n", rows);
            EditorUtility.SetDirty(currentLevel);
        }
        
        bool changed = false;
        Event e = Event.current;

        if (e.type == EventType.MouseUp) isDragging = false;

        gridScrollPos = EditorGUILayout.BeginScrollView(gridScrollPos);
        EditorGUILayout.BeginVertical();
        for (int r = 0; r < 21; r++)
        {
            GUILayout.BeginHorizontal();
            char[] cols = rows[r].PadRight(13, '1').ToCharArray();
            for (int c = 0; c < 13; c++)
            {
                Color bg = Color.white;
                if (cols[c] == '1') bg = Color.yellow;
                else if (cols[c] == '2') bg = Color.cyan;
                else if (cols[c] == '0') bg = Color.gray;
                else if (cols[c] == '8') bg = Color.green;
                else if (cols[c] == '4') bg = Color.red;
                else if (cols[c] == '3') bg = new Color(0.8f, 0.5f, 0.2f);
                else if (cols[c] == '5') bg = Color.magenta;

                GUI.backgroundColor = bg;
                Rect cellRect = GUILayoutUtility.GetRect(new GUIContent(cols[c].ToString()), GUI.skin.box, GUILayout.Width(25), GUILayout.Height(25));
                GUI.Box(cellRect, cols[c].ToString());
                GUI.backgroundColor = Color.white;

                if (e.type == EventType.MouseDown && cellRect.Contains(e.mousePosition))
                {
                    isDragging = true;
                    dragBrush = currentBrush;
                    PaintCell(r, c, ref cols, ref rows, ref changed);
                    e.Use();
                }
                else if (e.type == EventType.MouseDrag && isDragging && cellRect.Contains(e.mousePosition))
                {
                    PaintCell(r, c, ref cols, ref rows, ref changed);
                    e.Use();
                }
            }
            GUILayout.EndHorizontal();
        }
        EditorGUILayout.EndVertical();
        EditorGUILayout.EndScrollView();

        if (changed)
        {
            currentLevel.mazeDataString = string.Join("\n", rows);
            EditorUtility.SetDirty(currentLevel);
        }
    }

    void PaintCell(int r, int c, ref char[] cols, ref string[] rows, ref bool changed)
    {
        if (cols[c] == dragBrush) return;
        
        Undo.RecordObject(currentLevel, "Paint Grid");
        if (dragBrush == '8') // Only one Start cell allowed
        {
            for (int rr = 0; rr < 21; rr++)
            {
                char[] cc = rows[rr].ToCharArray();
                bool rowChanged = false;
                for (int ccIdx = 0; ccIdx < cc.Length; ccIdx++)
                {
                    if (cc[ccIdx] == '8') { cc[ccIdx] = '1'; rowChanged = true; }
                }
                if (rowChanged) rows[rr] = new string(cc);
            }
            cols = rows[r].ToCharArray();
        }
        cols[c] = dragBrush;
        rows[r] = new string(cols);
        changed = true;
    }

    void DrawActions()
    {
        EditorGUILayout.Space();
        GUILayout.Label($"Status: {currentLevel.status}", EditorStyles.boldLabel);
        if (currentLevel.UsesFixedPuzzleData && !currentLevel.HasValidCertification && currentLevel.status == LevelStatus.Ready)
            EditorGUILayout.HelpBox("Certification is stale or missing. Data has changed since last certification.", MessageType.Warning);
        
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Save Draft"))
        {
            if (currentLevel.status == LevelStatus.Ready)
            {
                if (!EditorUtility.DisplayDialog("Save Draft", "Level đang Ready. Save Draft sẽ chuyển về Draft. Tiếp tục?", "Yes", "Cancel"))
                {
                    GUILayout.EndHorizontal();
                    return;
                }
            }
            Undo.RecordObject(currentLevel, "Save Draft");
            AutoSyncConfigs();
            var errors = LevelDataValidation.ValidateSchema(currentLevel);
            if (errors.Count > 0)
            {
                foreach(var e in errors) Debug.LogError(e);
                EditorUtility.DisplayDialog("Lỗi Schema", "Có lỗi Schema. Hãy kiểm tra console.", "OK");
                GUILayout.EndHorizontal();
                return;
            }
            currentLevel.status = LevelStatus.Draft;
            EditorUtility.SetDirty(currentLevel);
            AssetDatabase.SaveAssets();
            Debug.Log("Saved as Draft.");
        }
        if (GUILayout.Button("Validate"))
        {
            var certResult = LevelCertificationService.ValidateOnly(currentLevel);
            if (certResult.validationErrors.Count == 0)
            {
                Debug.Log("Validation PASS.");
                if (!currentLevel.HasValidCertification)
                    Debug.LogWarning("Certification is stale or missing. Use 'Mark Ready (Certify)' to recertify.");
            }
            else
                foreach (var e in certResult.validationErrors) Debug.LogError(e);
        }
        if (GUILayout.Button("Mark Ready (Certify)"))
        {
            AutoSyncConfigs();
            var certResult = LevelCertificationService.Certify(currentLevel);
            if (certResult.status == LevelCertificationService.CertificationStatus.Valid)
            {
                LevelCertificationService.WriteCertification(currentLevel, certResult);
                AssetDatabase.SaveAssets();
                Debug.Log($"Certified and marked Ready. {certResult.message}");
            }
            else
            {
                Debug.LogError($"Cannot certify: {certResult.message}");
                foreach (var e in certResult.validationErrors) Debug.LogError(e);
            }
        }
        GUILayout.EndHorizontal();

        if (GUILayout.Button("Reset Draft"))
        {
            if (currentLevel.status == LevelStatus.Ready)
            {
                if (!EditorUtility.DisplayDialog("Reset Draft", "Level đang Ready. Bạn có chắc muốn Reset không?", "Yes", "Cancel"))
                    return;
                if (!EditorUtility.DisplayDialog("Reset Draft", "CẢNH BÁO: Reset sẽ làm mất mọi thay đổi chưa lưu. Chắc chắn Reset?", "Yes", "Cancel"))
                    return;
            }
            else
            {
                if (!EditorUtility.DisplayDialog("Reset Draft", "Bạn có chắc muốn Reset Draft và mất các thay đổi chưa lưu?", "Yes", "Cancel"))
                    return;
            }
            
            string path = AssetDatabase.GetAssetPath(currentLevel);
            if (!string.IsNullOrEmpty(path))
            {
                string backupPath = path + ".bak_" + System.DateTime.Now.ToString("yyyyMMdd_HHmmss");
                AssetDatabase.CopyAsset(path, backupPath);
                Debug.Log("Backup created at: " + backupPath);
            }

            Undo.RecordObject(currentLevel, "Reset Draft");
            ResetToDraft();
        }
    }

    void ResetToDraft()
    {
        string[] rows = new string[21];
        for(int r=0; r<21; r++) rows[r] = new string('1', 13);
        currentLevel.mazeDataString = string.Join("\n", rows);
        currentLevel.gridWidth = 13;
        currentLevel.gridLength = 21;
        currentLevel.status = LevelStatus.Draft;
        currentLevel.minerals = new MineralSpawnConfig[0];
        currentLevel.boatQueues = new BoatQueueConfig[0];
        currentLevel.bridges = new BridgeConfig[0];
        currentLevel.gates = new GateConfig[0];
        currentLevel.teleports = new TeleportConfig[0];
        
        currentLevel.shovelUses = 1;
        currentLevel.shovelExits = new ShovelExitConfig[0];
        currentLevel.boomerangUses = 1;
        currentLevel.undoUses = 3;
        currentLevel.magnetDurationMoves = 3;
        currentLevel.magnetRadiusTiles = 2f;
        currentLevel.authoredCoreSolution = new System.Collections.Generic.List<PureGridDirection>();
        currentLevel.trainStartYRotation = 0;
        currentLevel.certifiedGameplayFingerprint = null;
        currentLevel.certifiedRulesVersion = 0;
        currentLevel.certifiedCoreSolution = new System.Collections.Generic.List<PureGridDirection>();
        EditorUtility.SetDirty(currentLevel);
        AssetDatabase.SaveAssets();
    }
    
    void AutoSyncConfigs()
    {
        if (currentLevel == null || string.IsNullOrEmpty(currentLevel.mazeDataString)) return;

        string[] rows = currentLevel.mazeDataString.Split(new[] { '\r', '\n' }, System.StringSplitOptions.RemoveEmptyEntries);
        System.Collections.Generic.List<BoatQueueConfig> newBoats = new System.Collections.Generic.List<BoatQueueConfig>();
        System.Collections.Generic.List<BridgeConfig> newBridges = new System.Collections.Generic.List<BridgeConfig>();
        System.Collections.Generic.List<GateConfig> newGates = new System.Collections.Generic.List<GateConfig>();

        for (int z = 0; z < currentLevel.gridLength && z < rows.Length; z++)
        {
            string rowStr = rows[z];
            for (int x = 0; x < currentLevel.gridWidth && x < rowStr.Length; x++)
            {
                char cell = rowStr[x];
                if (cell == '4')
                {
                    var existing = currentLevel.boatQueues != null ? System.Array.Find(currentLevel.boatQueues, b => b.x == x && b.z == z) : null;
                    if (existing != null) newBoats.Add(existing);
                    else newBoats.Add(new BoatQueueConfig { x = x, z = z, boatSequence = new System.Collections.Generic.List<MineralType>() });
                }
                else if (cell == '3')
                {
                    var existing = currentLevel.bridges != null ? System.Array.Find(currentLevel.bridges, b => b.x == x && b.z == z) : null;
                    if (existing != null) newBridges.Add(existing);
                    else newBridges.Add(new BridgeConfig { x = x, z = z });
                }
                else if (cell == '5')
                {
                    var existing = currentLevel.gates != null ? System.Array.Find(currentLevel.gates, b => b.x == x && b.z == z) : null;
                    if (existing != null) newGates.Add(existing);
                    else newGates.Add(new GateConfig { x = x, z = z });
                }
            }
        }
        currentLevel.boatQueues = newBoats.ToArray();
        currentLevel.bridges = newBridges.ToArray();
        currentLevel.gates = newGates.ToArray();
    }
}
