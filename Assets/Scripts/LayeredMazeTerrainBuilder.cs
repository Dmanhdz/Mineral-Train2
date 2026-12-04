using UnityEngine;
using System.Collections.Generic;

public static class LayeredMazeTerrainBuilder
{
    public static GameObject Build(string[] grid, LayeredTerrainSettings settings, float tileSize = 1f)
    {
        if (grid == null || grid.Length != 21) 
        {
            Debug.LogError("Grid must have exactly 21 rows.");
            return null;
        }

        foreach (var row in grid)
        {
            if (row == null || row.Length != 13)
            {
                Debug.LogError("Each row in grid must have exactly 13 columns.");
                return null;
            }
            foreach (char c in row)
            {
                if (c != '0' && c != '1' && c != '2' && c != '3' && c != '4' && c != '5' && c != '8')
                {
                    Debug.LogError("Invalid cell character: " + c);
                    return null;
                }
            }
        }

        int length = 21;
        int width = 13;

        GameObject root = new GameObject("LayeredMazeTerrain");
        
        GameObject baseObj = new GameObject("BaseFloor");
        baseObj.transform.SetParent(root.transform, false);
        
        GameObject raisedObj = new GameObject("RaisedGround");
        raisedObj.transform.SetParent(root.transform, false);

        int padding = 20; // 20 units padding to cover full screen

        System.Func<int, int, char> getCell = (x, z) => {
            if (x < 0 || x >= width || z < 0 || z >= length) return '1'; // Out-of-bounds is '1' (grass background)
            return grid[z][x];
        };

                System.Func<int, int, bool> isPath = (x, z) =>
            LevelGridCellRules.IsTrack(getCell(x, z));

        System.Func<int, int, bool> isRaised = (x, z) => {
            char c = getCell(x, z);
            return c == '1'; // Cell '2' is a Hole, not Raised
        };

        BuildLayer(baseObj, width, length, tileSize, padding,
            isPath, settings.pathTopY, settings.baseBottomY, 
            settings.baseTopMaterial, settings.baseSideMaterial, settings.generateCollider);

        BuildLayer(raisedObj, width, length, tileSize, padding,
            isRaised, settings.raisedTopY, settings.pathTopY, 
            settings.raisedTopMaterial, settings.raisedSideMaterial, settings.generateCollider);

        return root;
    }

    private static void BuildLayer(GameObject obj, int width, int length, float tileSize, int padding,
        System.Func<int, int, bool> includeCell, float topY, float bottomY,
        Material topMat, Material sideMat, bool generateCollider)
    {
        List<Vector3> verts = new List<Vector3>();
        List<int> topTris = new List<int>();
        List<int> sideTris = new List<int>();
        List<Vector2> uvs = new List<Vector2>();

        float half = tileSize * 0.5f;

        for (int z = -padding; z < length + padding; z++)
        {
            for (int x = -padding; x < width + padding; x++)
            {
                if (!includeCell(x, z)) continue;

                
                

                Vector3 pTL = LevelGridUtility.GetWorldPosition(x - 0.5f, z - 0.5f, topY, width, length, tileSize);
                Vector3 pTR = LevelGridUtility.GetWorldPosition(x + 0.5f, z - 0.5f, topY, width, length, tileSize);
                Vector3 pBR = LevelGridUtility.GetWorldPosition(x + 0.5f, z + 0.5f, topY, width, length, tileSize);
                Vector3 pBL = LevelGridUtility.GetWorldPosition(x - 0.5f, z + 0.5f, topY, width, length, tileSize);

                // Top Face
                AddFace(pTL, pTR, pBR, pBL, verts, topTris, uvs);

                // North neighbor: grid[z-1][x]
                if (!includeCell(x, z - 1))
                {
                    AddFace(pTR, pTL,
                        new Vector3(pTL.x, bottomY, pTL.z),
                        new Vector3(pTR.x, bottomY, pTR.z),
                        verts, sideTris, uvs);
                }
                // South neighbor: grid[z+1][x]
                if (!includeCell(x, z + 1))
                {
                    AddFace(pBL, pBR,
                        new Vector3(pBR.x, bottomY, pBR.z),
                        new Vector3(pBL.x, bottomY, pBL.z),
                        verts, sideTris, uvs);
                }
                // East neighbor: grid[z][x+1]
                if (!includeCell(x + 1, z))
                {
                    AddFace(pBR, pTR,
                        new Vector3(pTR.x, bottomY, pTR.z),
                        new Vector3(pBR.x, bottomY, pBR.z),
                        verts, sideTris, uvs);
                }
                // West neighbor: grid[z][x-1]
                if (!includeCell(x - 1, z))
                {
                    AddFace(pTL, pBL,
                        new Vector3(pBL.x, bottomY, pBL.z),
                        new Vector3(pTL.x, bottomY, pTL.z),
                        verts, sideTris, uvs);
                }
            }
        }

        if (verts.Count > 0)
        {
            Mesh mesh = new Mesh();
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = verts.ToArray();
            mesh.uv = uvs.ToArray();
            
            mesh.subMeshCount = 2;
            mesh.SetTriangles(topTris, 0);
            mesh.SetTriangles(sideTris, 1);
            
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            MeshFilter mf = obj.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;

            MeshRenderer mr = obj.AddComponent<MeshRenderer>();
            mr.sharedMaterials = new Material[] { topMat, sideMat };

            if (generateCollider)
            {
                MeshCollider mc = obj.AddComponent<MeshCollider>();
                mc.sharedMesh = mesh;
            }
        }
    }

    private static void AddFace(Vector3 tl, Vector3 tr, Vector3 br, Vector3 bl, List<Vector3> verts, List<int> tris, List<Vector2> uvs)
    {
        int startIndex = verts.Count;
        verts.Add(tl);
        verts.Add(tr);
        verts.Add(br);
        verts.Add(bl);

        uvs.Add(new Vector2(0, 1));
        uvs.Add(new Vector2(1, 1));
        uvs.Add(new Vector2(1, 0));
        uvs.Add(new Vector2(0, 0));

        tris.Add(startIndex);
        tris.Add(startIndex + 1);
        tris.Add(startIndex + 2);

        tris.Add(startIndex);
        tris.Add(startIndex + 2);
        tris.Add(startIndex + 3);
    }
}
