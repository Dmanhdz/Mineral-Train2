using UnityEditor;
using UnityEngine;

public static class ValidateAllLevels
{
    [MenuItem("Tools/Mineral Train/Level Design/6. Certify All Levels (1-15)")]
    public static void Run()
    {
        int passed = 0;
        int failed = 0;
        for (int i = 1; i <= 15; i++)
        {
            string path = $"Assets/LevelData/Level_{i:D2}.asset";
            LevelData data = AssetDatabase.LoadAssetAtPath<LevelData>(path);
            if (data != null)
            {
                var result = LevelCertificationService.Certify(data);
                if (result.status == LevelCertificationService.CertificationStatus.Valid)
                {
                    Undo.RecordObject(data, "Certify All");
                    LevelStatus oldStatus = data.status; LevelCertificationService.WriteCertification(data, result); data.status = oldStatus; EditorUtility.SetDirty(data);
                    // Do not promote Draft to Ready automatically
                    // EditorUtility.SetDirty is called inside WriteCertification
                    Debug.Log($"<color=green>Level_{i:D2}: CERTIFIED</color> ({result.solution.Count} moves, {result.visitedStates} states)");
                    passed++;
                }
                else
                {
                    Debug.Log($"<color=red>Level_{i:D2}: FAILED</color> - {result.message}");
                    failed++;
                }
            }
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"=== CERTIFICATION COMPLETE ===\nPassed: {passed}, Failed: {failed}");
    }

    [MenuItem("Tools/Mineral Train/Level Design/7. Promote Certified Drafts to Ready")]
    public static void Promote()
    {
        int promoted = 0;
        for (int i = 1; i <= 15; i++)
        {
            string path = $"Assets/LevelData/Level_{i:D2}.asset";
            LevelData data = AssetDatabase.LoadAssetAtPath<LevelData>(path);
            if (data != null && data.status == LevelStatus.Draft && data.HasValidCertification && LevelCertificationService.VerifyExistingCertification(data).status == LevelCertificationService.CertificationStatus.Valid)
            {
                Undo.RecordObject(data, "Promote Level");
                data.status = LevelStatus.Ready;
                EditorUtility.SetDirty(data);
                Debug.Log($"<color=green>Level_{i:D2}: PROMOTED to Ready</color>");
                promoted++;
            }
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"=== PROMOTE COMPLETE ===\nPromoted: {promoted}");
    }
}



