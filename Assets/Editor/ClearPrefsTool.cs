using UnityEngine;
using UnityEditor;

public class ClearPrefsTool
{
    public static void ClearPrefs()
    {
        PlayerPrefs.DeleteAll();
        PlayerPrefs.Save();
        Debug.Log("<color=orange>Đã xóa toàn bộ dữ liệu lưu. Game đã quay về Level 1!</color>");
    }
}
