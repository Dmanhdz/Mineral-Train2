using UnityEngine;
using UnityEditor;

public static class MaterialGenerator
{
    public static void GenerateMaterials()
    {
        string dir = "Assets/Materials/MazeTerrain";
        if (!AssetDatabase.IsValidFolder("Assets/Materials"))
            AssetDatabase.CreateFolder("Assets", "Materials");
        if (!AssetDatabase.IsValidFolder(dir))
            AssetDatabase.CreateFolder("Assets/Materials", "MazeTerrain");

        CreateMat(dir + "/MazeBaseTop.mat", new Color(0.95f, 0.90f, 0.75f)); // Light sand
        CreateMat(dir + "/MazeBaseSide.mat", new Color(0.75f, 0.65f, 0.50f)); // Darker sand/dirt
        CreateMat(dir + "/MazeRaisedTop.mat", new Color(0.40f, 0.70f, 0.30f)); // Grass green
        CreateMat(dir + "/MazeRaisedSide.mat", new Color(0.25f, 0.45f, 0.20f)); // Dark grass/dirt

        AssetDatabase.SaveAssets();
        Debug.Log("Materials generated successfully.");
    }

    private static void CreateMat(string path, Color color)
    {
        if (AssetDatabase.LoadAssetAtPath<Material>(path) == null)
        {
            Material mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.color = color;
            mat.SetFloat("_Smoothness", 0.05f);
            mat.SetFloat("_Metallic", 0f);
            AssetDatabase.CreateAsset(mat, path);
        }
    }
}
