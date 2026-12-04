using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class RuntimeLevelGridEditModeTests
{
    private readonly List<Object> cleanup = new List<Object>();

    [TearDown]
    public void TearDown()
    {
        for (int i = cleanup.Count - 1; i >= 0; i--)
        {
            if (cleanup[i] != null) Object.DestroyImmediate(cleanup[i]);
        }
        cleanup.Clear();
    }

    [Test]
    public void TopologyFindsFourDirectionsWithoutRailColliders()
    {
        int railCountBefore = Object.FindObjectsByType<RailTag>(FindObjectsSortMode.None).Length;
        RuntimeLevelGrid grid = CreateGrid(
            "11111\n" +
            "11011\n" +
            "10001\n" +
            "11011\n" +
            "11111");
        Vector3 center = grid.CellToWorld(new Vector2Int(2, 2), 0f);

        List<Vector3> directions = grid.GetValidDirections(center);

        Assert.That(directions, Has.Count.EqualTo(4));
        Assert.That(directions, Does.Contain(Vector3.forward));
        Assert.That(directions, Does.Contain(Vector3.back));
        Assert.That(directions, Does.Contain(Vector3.left));
        Assert.That(directions, Does.Contain(Vector3.right));
        Assert.That(
            Object.FindObjectsByType<RailTag>(FindObjectsSortMode.None).Length,
            Is.EqualTo(railCountBefore));
        Assert.That(grid.GetComponentsInChildren<Collider>(), Is.Empty);
    }

    [Test]
    public void BridgeHeightAndAxisComeFromDataWithoutBridgeObject()
    {
        int bridgeCountBefore = Object.FindObjectsByType<BridgeTag>(FindObjectsSortMode.None).Length;
        LevelData data = CreateData(
            "11111\n" +
            "10301\n" +
            "11011\n" +
            "11111\n" +
            "11111");
        data.bridges = new[]
        {
            new BridgeConfig { x = 2, z = 1, rotationY = 0 }
        };
        RuntimeLevelGrid grid = CreateGrid(data);
        TrainGridNavigator navigator = new TrainGridNavigator(grid);

        Vector3 fromBelow = grid.CellToWorld(new Vector2Int(2, 2), 0.13f);
        Vector3 fromLeft = grid.CellToWorld(new Vector2Int(1, 1), 0.13f);
        Vector3 overpass = navigator.CalculateNextTarget(fromBelow, Vector3.forward, 0.13f, 0.52f);
        Vector3 underpass = navigator.CalculateNextTarget(fromLeft, Vector3.right, 0.13f, 0.52f);

        Assert.That(overpass.y, Is.EqualTo(0.52f).Within(0.001f));
        Assert.That(underpass.y, Is.EqualTo(0.13f).Within(0.001f));
        Assert.That(
            Object.FindObjectsByType<BridgeTag>(FindObjectsSortMode.None).Length,
            Is.EqualTo(bridgeCountBefore));
    }

        [Test]
    public void AsymmetricRowsUseDirectTopToBottomCoordinatesAndSharedTrackRules()
    {
        RuntimeLevelGrid grid = CreateGrid(
            "02111\n" +
            "13111\n" +
            "11411\n" +
            "11151\n" +
            "11118");

        Assert.That(grid.GetCell(new Vector2Int(0, 0)), Is.EqualTo('0'));
        Assert.That(grid.GetCell(new Vector2Int(1, 0)), Is.EqualTo('2'));
        Assert.That(grid.GetCell(new Vector2Int(1, 1)), Is.EqualTo('3'));
        Assert.That(grid.GetCell(new Vector2Int(2, 2)), Is.EqualTo('4'));
        Assert.That(grid.GetCell(new Vector2Int(3, 3)), Is.EqualTo('5'));
        Assert.That(grid.GetCell(new Vector2Int(4, 4)), Is.EqualTo('8'));

        Assert.That(grid.IsTrack(new Vector2Int(0, 0)), Is.True);
        Assert.That(grid.IsTrack(new Vector2Int(1, 1)), Is.True);
        Assert.That(grid.IsTrack(new Vector2Int(2, 2)), Is.True);
        Assert.That(grid.IsTrack(new Vector2Int(3, 3)), Is.True);
        Assert.That(grid.IsTrack(new Vector2Int(4, 4)), Is.True);
        Assert.That(grid.IsTrack(new Vector2Int(1, 0)), Is.False, "Hole must not be track.");
        Assert.That(grid.IsTrack(new Vector2Int(4, 0)), Is.False, "Wall must not be track.");
    }

    [TestCase('0', true)]
    [TestCase('3', true)]
    [TestCase('4', true)]
    [TestCase('5', true)]
    [TestCase('8', true)]
    [TestCase('1', false)]
    [TestCase('2', false)]
    public void SharedTrackPredicateAcceptsOnlyGameplayTrackCells(char cell, bool expected)
    {
        Assert.That(LevelGridCellRules.IsTrack(cell), Is.EqualTo(expected));
    }

    [TestCase(0, PureGridDirection.North, 0, -1, 0f, 1f)]
    [TestCase(90, PureGridDirection.East, 1, 0, 1f, 0f)]
    [TestCase(180, PureGridDirection.South, 0, 1, 0f, -1f)]
    [TestCase(270, PureGridDirection.West, -1, 0, -1f, 0f)]
    public void CardinalDirectionsMatchGridAndWorldAxes(
        int rotationY,
        PureGridDirection pureDirection,
        int expectedDx,
        int expectedDz,
        float worldX,
        float worldZ)
    {
                Vector2Int expectedCellDelta = new Vector2Int(expectedDx, expectedDz);
        Vector3 expectedWorldDirection = new Vector3(worldX, 0f, worldZ);

        Assert.That(PureGridDirectionExtensions.FromRotation(rotationY), Is.EqualTo(pureDirection));
        Assert.That(pureDirection.DeltaX(), Is.EqualTo(expectedDx));
        Assert.That(pureDirection.DeltaZ(), Is.EqualTo(expectedDz));
        Assert.That(LevelGridDirectionRules.RotationToCellDelta(rotationY), Is.EqualTo(expectedCellDelta));
        Assert.That(LevelGridDirectionRules.RotationToWorldDirection(rotationY), Is.EqualTo(expectedWorldDirection));
        Assert.That(
            RuntimeLevelGrid.WorldDirectionToCellDelta(expectedWorldDirection),
            Is.EqualTo(expectedCellDelta));
    }

    [TestCase(0, 0, -1, 0f, 1f)]
    [TestCase(90, 1, 0, 1f, 0f)]
    [TestCase(180, 0, 1, 0f, -1f)]
    [TestCase(270, -1, 0, -1f, 0f)]
    public void GateRotationAllowsMatchingEntryAndBlocksOppositeEntry(
        int rotationY,
        int deltaX,
        int deltaZ,
        float worldX,
        float worldZ)
    {
        const int length = 5;
        Vector2Int gateCell = new Vector2Int(2, 2);
        Vector2Int delta = new Vector2Int(deltaX, deltaZ);
        Vector2Int allowedSource = gateCell - delta;
        Vector2Int blockedSource = gateCell + delta;
        char[][] rows = new char[length][];
        for (int z = 0; z < length; z++) rows[z] = "11111".ToCharArray();
        rows[gateCell.y][gateCell.x] = '5';
        rows[allowedSource.y][allowedSource.x] = '0';
        rows[blockedSource.y][blockedSource.x] = '0';

        LevelData data = CreateData(string.Join("\n", System.Array.ConvertAll(rows, row => new string(row))));
        data.gates = new[]
        {
            new GateConfig { x = gateCell.x, z = gateCell.y, rotationY = rotationY }
        };
        RuntimeLevelGrid grid = CreateGrid(data);
        Vector3 allowedWorldDirection = new Vector3(worldX, 0f, worldZ);

        Assert.That(
            grid.GetValidDirections(grid.CellToWorld(allowedSource)),
            Does.Contain(allowedWorldDirection),
            $"Rotation {rotationY} must allow its matching entry direction.");
                List<Vector3> blockedDirections =
            grid.GetValidDirections(grid.CellToWorld(blockedSource));
        Assert.That(
            blockedDirections.Contains(-allowedWorldDirection),
            Is.False,
            $"Rotation {rotationY} must block entry from the opposite direction.");
    }

    // ===================================================================
    // MAPPING TESTS: WorldToCell / CellToWorld round-trip & parity
    // ===================================================================

    [Test]
    public void WorldToCell_FourCorners_5x5Grid()
    {
        RuntimeLevelGrid grid = CreateGrid(
            "00000\n" +
            "00000\n" +
            "00000\n" +
            "00000\n" +
            "00000");

        // Top-left = cell (0,0), Top-right = cell (4,0)
        // Bottom-left = cell (0,4), Bottom-right = cell (4,4)
        Assert.That(grid.WorldToCell(grid.CellToWorld(new Vector2Int(0, 0))), Is.EqualTo(new Vector2Int(0, 0)), "Top-left");
        Assert.That(grid.WorldToCell(grid.CellToWorld(new Vector2Int(4, 0))), Is.EqualTo(new Vector2Int(4, 0)), "Top-right");
        Assert.That(grid.WorldToCell(grid.CellToWorld(new Vector2Int(0, 4))), Is.EqualTo(new Vector2Int(0, 4)), "Bottom-left");
        Assert.That(grid.WorldToCell(grid.CellToWorld(new Vector2Int(4, 4))), Is.EqualTo(new Vector2Int(4, 4)), "Bottom-right");
    }

    [Test]
    public void RoundTrip_CellToWorldToCell_AllCells_5x5Grid()
    {
        RuntimeLevelGrid grid = CreateGrid(
            "00000\n" +
            "00000\n" +
            "00000\n" +
            "00000\n" +
            "00000");

        for (int x = 0; x < 5; x++)
        {
            for (int z = 0; z < 5; z++)
            {
                Vector2Int original = new Vector2Int(x, z);
                Vector3 world = grid.CellToWorld(original);
                Vector2Int roundTripped = grid.WorldToCell(world);
                Assert.That(roundTripped, Is.EqualTo(original),
                    $"Round-trip failed for cell ({x},{z}). World={world}");
            }
        }
    }

    [Test]
    public void RoundTrip_CellToWorldToCell_EvenGrid_6x4()
    {
        string maze = "";
        for (int r = 0; r < 4; r++)
        {
            if (r > 0) maze += "\n";
            maze += "000000";
        }
        LevelData data = ScriptableObject.CreateInstance<LevelData>();
        cleanup.Add(data);
        data.gridWidth = 6;
        data.gridLength = 4;
        data.mazeDataString = maze;
        data.bridges = new BridgeConfig[0];
        data.gates = new GateConfig[0];
        data.boatQueues = new BoatQueueConfig[0];
        RuntimeLevelGrid grid = CreateGrid(data);

        for (int x = 0; x < 6; x++)
        {
            for (int z = 0; z < 4; z++)
            {
                Vector2Int original = new Vector2Int(x, z);
                Vector3 world = grid.CellToWorld(original);
                Vector2Int roundTripped = grid.WorldToCell(world);
                Assert.That(roundTripped, Is.EqualTo(original),
                    $"Even grid round-trip failed for cell ({x},{z}). World={world}");
            }
        }
        Object.DestroyImmediate(data);
    }

    [Test]
    public void RoundTrip_CellToWorldToCell_LargeGrid_13x21()
    {
        string maze = "";
        for (int r = 0; r < 21; r++)
        {
            if (r > 0) maze += "\n";
            maze += "0000000000000";
        }
        LevelData data = ScriptableObject.CreateInstance<LevelData>();
        cleanup.Add(data);
        data.gridWidth = 13;
        data.gridLength = 21;
        data.mazeDataString = maze;
        data.bridges = new BridgeConfig[0];
        data.gates = new GateConfig[0];
        data.boatQueues = new BoatQueueConfig[0];
        RuntimeLevelGrid grid = CreateGrid(data);

        for (int x = 0; x < 13; x++)
        {
            for (int z = 0; z < 21; z++)
            {
                Vector2Int original = new Vector2Int(x, z);
                Vector3 world = grid.CellToWorld(original);
                Vector2Int roundTripped = grid.WorldToCell(world);
                Assert.That(roundTripped, Is.EqualTo(original),
                    $"13x21 round-trip failed for cell ({x},{z}). World={world}");
            }
        }
    }

    [Test]
    public void RoundTrip_MultipleTileSizes()
    {
        float[] tileSizes = { 0.5f, 1f, 1.5f, 2f, 3.7f };

        foreach (float ts in tileSizes)
        {
            LevelData data = ScriptableObject.CreateInstance<LevelData>();
            cleanup.Add(data);
            data.gridWidth = 5;
            data.gridLength = 5;
            data.mazeDataString = "00000\n00000\n00000\n00000\n00000";
            data.bridges = new BridgeConfig[0];
            data.gates = new GateConfig[0];
            data.boatQueues = new BoatQueueConfig[0];

            GameObject gridObject = new GameObject($"GridTileSize_{ts}");
            cleanup.Add(gridObject);
            RuntimeLevelGrid grid = gridObject.AddComponent<RuntimeLevelGrid>();
            grid.Initialize(data, ts);

            for (int x = 0; x < 5; x++)
            {
                for (int z = 0; z < 5; z++)
                {
                    Vector2Int original = new Vector2Int(x, z);
                    Vector3 world = grid.CellToWorld(original);
                    Vector2Int roundTripped = grid.WorldToCell(world);
                    Assert.That(roundTripped, Is.EqualTo(original),
                        $"TileSize={ts} round-trip failed for cell ({x},{z}). World={world}");
                }
            }
        }
    }

    // ===================================================================
    // PARITY: LevelGridUtility.GetWorldPosition ↔ RuntimeLevelGrid
    // ===================================================================

    [Test]
    public void Parity_GetWorldPosition_MatchesRuntimeGrid_5x5()
    {
        VerifyGetWorldPositionParity(5, 5);
    }

    [Test]
    public void Parity_GetWorldPosition_MatchesRuntimeGrid_13x21()
    {
        VerifyGetWorldPositionParity(13, 21);
    }

    [Test]
    public void Parity_GetWorldPosition_MatchesRuntimeGrid_6x4_Even()
    {
        VerifyGetWorldPositionParity(6, 4);
    }

    /// <summary>
    /// For every cell in a grid of given size, verify that:
    ///   LevelGridUtility.GetWorldPosition(x, z) produces a world pos
    ///   that RuntimeLevelGrid.WorldToCell() maps back to (x, z).
    /// This is the regression barrier for the offset mapping bug.
    /// </summary>
    private void VerifyGetWorldPositionParity(int width, int length)
    {
        string maze = "";
        for (int r = 0; r < length; r++)
        {
            if (r > 0) maze += "\n";
            maze += new string('0', width);
        }
        LevelData data = ScriptableObject.CreateInstance<LevelData>();
        cleanup.Add(data);
        data.gridWidth = width;
        data.gridLength = length;
        data.mazeDataString = maze;
        data.bridges = new BridgeConfig[0];
        data.gates = new GateConfig[0];
        data.boatQueues = new BoatQueueConfig[0];
        RuntimeLevelGrid grid = CreateGrid(data);

        float tileSize = 1f;
        for (int x = 0; x < width; x++)
        {
            for (int z = 0; z < length; z++)
            {
                // GetWorldPosition produces the same world position that BuildLevel uses
                Vector3 worldFromUtility = LevelGridUtility.GetWorldPosition(x, z, 0f, width, length, tileSize);
                // RuntimeLevelGrid must map it back to the same cell
                Vector2Int cellFromGrid = grid.WorldToCell(worldFromUtility);
                Assert.That(cellFromGrid, Is.EqualTo(new Vector2Int(x, z)),
                    $"Parity mismatch at ({x},{z}): GetWorldPosition={worldFromUtility}, " +
                    $"WorldToCell returned ({cellFromGrid.x},{cellFromGrid.y})");

                // Also verify the reverse: CellToWorld must produce same position as GetWorldPosition
                Vector3 worldFromGrid = grid.CellToWorld(new Vector2Int(x, z));
                Assert.That(worldFromGrid.x, Is.EqualTo(worldFromUtility.x).Within(0.001f),
                    $"CellToWorld X mismatch at ({x},{z})");
                Assert.That(worldFromGrid.z, Is.EqualTo(worldFromUtility.z).Within(0.001f),
                    $"CellToWorld Z mismatch at ({x},{z})");
            }
        }
    }

    // ===================================================================
    // HELPERS
    // ===================================================================

    private RuntimeLevelGrid CreateGrid(string maze)
    {
        return CreateGrid(CreateData(maze));
    }

    private RuntimeLevelGrid CreateGrid(LevelData data)
    {
        GameObject gridObject = new GameObject("RuntimeLevelGridTest");
        cleanup.Add(gridObject);
        RuntimeLevelGrid grid = gridObject.AddComponent<RuntimeLevelGrid>();
        grid.Initialize(data, 1f);
        return grid;
    }

    private LevelData CreateData(string maze)
    {
        LevelData data = ScriptableObject.CreateInstance<LevelData>();
        cleanup.Add(data);
        data.gridWidth = 5;
        data.gridLength = 5;
        data.mazeDataString = maze;
        data.bridges = new BridgeConfig[0];
        data.gates = new GateConfig[0];
        data.boatQueues = new BoatQueueConfig[0];
        return data;
    }
}
