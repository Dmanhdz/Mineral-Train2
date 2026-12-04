using UnityEngine;
using UnityEditor;
using System.Collections.Generic;

public class MineralPlacementEditor : EditorWindow
{
    private LevelData levelData;
    private Vector2 scrollPos;
    private MineralType selectedType = MineralType.Gold;
    private float cellSize = 28f;
    private bool showStats = true;
    private int currentWaveIndex = 0;

    private static readonly Dictionary<MineralType, Color> mineralColors = new Dictionary<MineralType, Color>
    {
        { MineralType.Gold,     Color.yellow },
        { MineralType.Diamond,  Color.cyan },
        { MineralType.Emerald,  Color.green },
        { MineralType.Ruby,     Color.red },
        { MineralType.Sapphire, new Color(0.6f, 0.2f, 0.8f) },
        { MineralType.Mystery,  Color.white }
    };

    private static readonly Dictionary<char, Color> cellColors = new Dictionary<char, Color>
    {
        { '1', new Color(0.25f, 0.55f, 0.20f) },  // Grass
        { '0', new Color(0.85f, 0.78f, 0.60f) },  // Path
        { '8', new Color(0.85f, 0.78f, 0.60f) },  // Train start
        { '2', new Color(0.60f, 0.50f, 0.35f) },  // Station area
        { '3', new Color(0.90f, 0.55f, 0.15f) },  // Station
    };

    [MenuItem("Tools/Mineral Train/Level Design/2. Mineral Waves")]
    public static void ShowWindow()
    {
        GetWindow<MineralPlacementEditor>("Mineral Placement");
    }

    private void OnGUI()
    {
        EditorGUILayout.Space(5);
        EditorGUILayout.LabelField("MINERAL PLACEMENT EDITOR (SCRIPTED WAVES)", EditorStyles.boldLabel);
        EditorGUILayout.Space(5);

        levelData = (LevelData)EditorGUILayout.ObjectField("Level Data", levelData, typeof(LevelData), false);

        if (levelData == null)
        {
            EditorGUILayout.HelpBox("Kéo thả một LevelData asset vào đây để bắt đầu.", MessageType.Info);
            return;
        }

        if (string.IsNullOrEmpty(levelData.mazeDataString))
        {
            EditorGUILayout.HelpBox("LevelData này chưa có mazeDataString!", MessageType.Warning);
            return;
        }

        if (levelData.fixedWaves == null) levelData.fixedWaves = new MineralWavePlacement[0];

        // Wave Controls
        EditorGUILayout.Space(10);
        EditorGUILayout.BeginVertical(GUI.skin.box);
        EditorGUILayout.LabelField("WAVE CONTROLS", EditorStyles.boldLabel);
        
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("◀", GUILayout.Width(40))) {
            currentWaveIndex = Mathf.Max(0, currentWaveIndex - 1);
        }
        
        int totalWaves = levelData.fixedWaves.Length;
        string waveText = totalWaves == 0 ? "Chưa có Wave nào" : $"Đang chỉnh sửa: Wave {currentWaveIndex + 1} / {totalWaves}";
        EditorGUILayout.LabelField(waveText, new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleCenter });
        
        if (GUILayout.Button("▶", GUILayout.Width(40))) {
            if (totalWaves > 0) currentWaveIndex = Mathf.Min(totalWaves - 1, currentWaveIndex + 1);
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Thêm Wave Mới (Add)"))
        {
            Undo.RecordObject(levelData, "Add Wave");
            var list = new List<MineralWavePlacement>(levelData.fixedWaves);
            list.Add(new MineralWavePlacement { placements = new FixedMineralPlacement[0] });
            levelData.fixedWaves = list.ToArray();
            currentWaveIndex = levelData.fixedWaves.Length - 1;
            EditorUtility.SetDirty(levelData);
        }
        if (totalWaves > 0 && GUILayout.Button("Xóa Wave Hiện Tại (Delete)"))
        {
            if (EditorUtility.DisplayDialog("Xóa Wave", $"Bạn có chắc muốn xóa Wave {currentWaveIndex + 1}?", "Xóa", "Hủy"))
            {
                Undo.RecordObject(levelData, "Delete Wave");
                var list = new List<MineralWavePlacement>(levelData.fixedWaves);
                list.RemoveAt(currentWaveIndex);
                levelData.fixedWaves = list.ToArray();
                currentWaveIndex = Mathf.Max(0, currentWaveIndex - 1);
                EditorUtility.SetDirty(levelData);
            }
        }
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.EndVertical();
        
        if (levelData.fixedWaves.Length == 0) return;

        FixedMineralPlacement[] currentWavePlacements = levelData.fixedWaves[currentWaveIndex].placements;
        if (currentWavePlacements == null) currentWavePlacements = new FixedMineralPlacement[0];

        EditorGUILayout.Space(5);

        // Tool selector
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField("Khoáng sản:", GUILayout.Width(75));
        selectedType = (MineralType)EditorGUILayout.EnumPopup(selectedType, GUILayout.Width(120));

        Color oldBg = GUI.backgroundColor;
        GUI.backgroundColor = mineralColors.ContainsKey(selectedType) ? mineralColors[selectedType] : Color.white;
        GUILayout.Box("", GUILayout.Width(24), GUILayout.Height(18));
        GUI.backgroundColor = oldBg;

        GUILayout.FlexibleSpace();

        if (GUILayout.Button("Clear Wave", GUILayout.Width(80)))
        {
            if (EditorUtility.DisplayDialog("Xóa", "Xóa toàn bộ khoáng sản trong Wave này?", "Xóa", "Hủy"))
            {
                Undo.RecordObject(levelData, "Clear Wave Minerals");
                levelData.fixedWaves[currentWaveIndex].placements = new FixedMineralPlacement[0];
                EditorUtility.SetDirty(levelData);
            }
        }
        EditorGUILayout.EndHorizontal();

        cellSize = EditorGUILayout.Slider("Kích thước ô", cellSize, 14f, 40f);

        EditorGUILayout.Space(5);

        // Parse maze
        string[] rows = levelData.mazeDataString.Split('\n');
        int gridLength = rows.Length;
        int gridWidth = levelData.gridWidth;

        // Build lookup
        var mineralLookup = new Dictionary<Vector2Int, FixedMineralPlacement>();
        if (currentWavePlacements != null)
        {
            foreach (var m in currentWavePlacements)
            {
                var key = new Vector2Int(m.x, m.z);
                mineralLookup[key] = m;
            }
        }

        // Draw grid
        scrollPos = EditorGUILayout.BeginScrollView(scrollPos);

        for (int z = 0; z < gridLength; z++)
        {
            if (z >= rows.Length) break;
            string row = rows[z].Trim();
            if (string.IsNullOrEmpty(row)) continue;

            EditorGUILayout.BeginHorizontal();

            for (int x = 0; x < row.Length && x < gridWidth; x++)
            {
                char cell = row[x];
                bool isPath = cell == '0' || cell == '8' || cell == '3';
                bool isStation = cell == '3' || cell == '2';
                var key = new Vector2Int(x, z);
                bool hasMineral = mineralLookup.ContainsKey(key);

                Color bgColor;
                if (hasMineral) bgColor = mineralColors.ContainsKey(mineralLookup[key].type) ? mineralColors[mineralLookup[key].type] : Color.white;
                else if (cellColors.ContainsKey(cell)) bgColor = cellColors[cell];
                else bgColor = new Color(0.3f, 0.3f, 0.3f);

                GUI.backgroundColor = bgColor;

                string label = "";
                if (hasMineral) label = mineralLookup[key].type.ToString().Substring(0, 1);
                else if (cell == '8') label = "T";
                else if (isStation) label = "S";

                GUIStyle style = new GUIStyle(GUI.skin.button);
                style.fontSize = Mathf.Max(8, (int)(cellSize * 0.4f));
                style.fontStyle = FontStyle.Bold;
                style.normal.textColor = hasMineral ? Color.black : new Color(0.4f, 0.4f, 0.4f);
                style.padding = new RectOffset(0, 0, 0, 0);

                if (GUILayout.Button(label, style, GUILayout.Width(cellSize), GUILayout.Height(cellSize)))
                {
                    if (isPath && !isStation)
                    {
                        Undo.RecordObject(levelData, "Toggle Mineral");

                        if (hasMineral) mineralLookup.Remove(key);
                        else mineralLookup[key] = new FixedMineralPlacement { x = x, z = z, type = selectedType };

                        levelData.fixedWaves[currentWaveIndex].placements = new FixedMineralPlacement[mineralLookup.Count];
                        int idx = 0;
                        foreach (var kvp in mineralLookup) levelData.fixedWaves[currentWaveIndex].placements[idx++] = kvp.Value;

                        EditorUtility.SetDirty(levelData);
                    }
                }
            }

            GUI.backgroundColor = oldBg;
            EditorGUILayout.EndHorizontal();
        }

        EditorGUILayout.EndScrollView();

        EditorGUILayout.Space(10);
        showStats = EditorGUILayout.Foldout(showStats, "Thống Kê (Toàn Bộ Level)");
        if (showStats) DrawStats();
    }

    private void DrawStats()
    {
        var counts = new Dictionary<MineralType, int>();
        int totalMinerals = 0;
        foreach (var wave in levelData.fixedWaves)
        {
            if (wave.placements == null) continue;
            foreach (var m in wave.placements)
            {
                if (!counts.ContainsKey(m.type)) counts[m.type] = 0;
                counts[m.type]++;
                totalMinerals++;
            }
        }

        EditorGUILayout.LabelField($"Tổng khoáng sản (Tất cả các Wave): {totalMinerals}", EditorStyles.boldLabel);

        foreach (var kvp in counts)
        {
            Color c = mineralColors.ContainsKey(kvp.Key) ? mineralColors[kvp.Key] : Color.white;
            EditorGUILayout.BeginHorizontal();
            Color oldBg = GUI.backgroundColor;
            GUI.backgroundColor = c;
            GUILayout.Box("", GUILayout.Width(16), GUILayout.Height(16));
            GUI.backgroundColor = oldBg;
            EditorGUILayout.LabelField($"  {kvp.Key}: {kvp.Value}");
            EditorGUILayout.EndHorizontal();
        }

        if (levelData.boatQueues != null && levelData.boatQueues.Length > 0)
        {
            EditorGUILayout.Space(5);
            EditorGUILayout.LabelField("Yêu cầu từ Thuyền:", EditorStyles.boldLabel);

            var boatNeeds = new Dictionary<MineralType, int>();
            foreach (var bq in levelData.boatQueues)
            {
                if (bq.boatSequence == null) continue;
                foreach (var type in bq.boatSequence)
                {
                    if (!boatNeeds.ContainsKey(type)) boatNeeds[type] = 0;
                    boatNeeds[type] += 10;
                }
            }

            foreach (var kvp in boatNeeds)
            {
                int placed = counts.ContainsKey(kvp.Key) ? counts[kvp.Key] : 0;
                string status = placed >= kvp.Value ? "✓" : "✗ THIẾU";
                Color statusColor = placed >= kvp.Value ? Color.green : Color.red;

                EditorGUILayout.BeginHorizontal();
                var oldStyle = new GUIStyle(EditorStyles.label);
                oldStyle.normal.textColor = statusColor;
                EditorGUILayout.LabelField($"  {kvp.Key}: cần {kvp.Value}, đã đặt {placed} {status}", oldStyle);
                EditorGUILayout.EndHorizontal();
            }
        }
    }
}
