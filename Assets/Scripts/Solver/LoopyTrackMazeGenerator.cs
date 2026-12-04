using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Runtime & Editor procedural generator for multi-loop 13x21 rail mazes.
/// Guarantees zero dead-ends, optional 2.5D bridges, one-way gates, and A* verified solvability.
/// </summary>
public static class LoopyTrackMazeGenerator
{
    private static readonly MineralType[] Palette =
    {
        MineralType.Gold,
        MineralType.Diamond,
        MineralType.Emerald,
        MineralType.Ruby
    };

    public static bool TryGenerate(
        int seed,
        int boatCount,
        int colorCount,
        bool allowBridges,
        bool allowGates,
        out LevelData level,
        out PureSolverResult aStarSolution)
    {
        level = null;
        aStarSolution = null;

        boatCount = Mathf.Clamp(boatCount, 1, 3);
        colorCount = Mathf.Clamp(colorCount, 1, Math.Min(4, boatCount));

        for (int attempt = 0; attempt < 40; attempt++)
        {
            int subSeed = unchecked(seed + attempt * 7919);
            LevelData candidate = BuildCandidate(subSeed, boatCount, colorCount, allowBridges, allowGates);
            if (candidate == null)
                continue;

            List<string> errors = LevelDataValidation.ValidateReady(candidate);
            if (errors.Count > 0)
            {
                UnityEngine.Object.DestroyImmediate(candidate);
                continue;
            }

            PureSolverResult solved = PureGameplaySolver.Solve(candidate, PureSearchAlgorithm.AStar, 30000);
            if (solved.status == PureSolverStatus.Solvable && solved.solution.Count >= 1)
            {
                candidate.certifiedGameplayFingerprint = LevelGameplayFingerprint.Compute(candidate);
                candidate.certifiedRulesVersion = LevelGameplayFingerprint.CurrentRulesVersion;
                candidate.certifiedCoreSolution = new List<PureGridDirection>(solved.solution);
                candidate.status = LevelStatus.Ready;
                level = candidate;
                aStarSolution = solved;
                return true;
            }

            UnityEngine.Object.DestroyImmediate(candidate);
        }

        return false;
    }

    private static LevelData BuildCandidate(
        int seed,
        int boatCount,
        int colorCount,
        bool allowBridges,
        bool allowGates)
    {
        var rng = new System.Random(seed);
        const int width = 13;
        const int length = 21;

        int[] xs = { rng.Next(1, 3), rng.Next(5, 8), rng.Next(10, 12) };
        int[] zs = { rng.Next(1, 3), rng.Next(6, 9), rng.Next(12, 15), rng.Next(18, 20) };

        // 2x3 elementary rectangles on the coarse lattice (always connected union)
        bool[,] rectActive = new bool[2, 3];
        int rx = rng.Next(0, 2);
        int rz = rng.Next(0, 3);
        rectActive[rx, rz] = true;
        var activeList = new List<(int x, int z)> { (rx, rz) };
        int targetRects = rng.Next(3, 6);

        int[] dxs = { 1, -1, 0, 0 };
        int[] dzs = { 0, 0, 1, -1 };
        while (activeList.Count < targetRects)
        {
            var baseRect = activeList[rng.Next(activeList.Count)];
            int dir = rng.Next(4);
            int nx = baseRect.x + dxs[dir];
            int nz = baseRect.z + dzs[dir];
            if (nx >= 0 && nx < 2 && nz >= 0 && nz < 3 && !rectActive[nx, nz])
            {
                rectActive[nx, nz] = true;
                activeList.Add((nx, nz));
            }
        }

        char[,] grid = new char[length, width];
        for (int z = 0; z < length; z++)
            for (int x = 0; x < width; x++)
                grid[z, x] = '1';

        for (int ix = 0; ix < 2; ix++)
        {
            for (int iz = 0; iz < 3; iz++)
            {
                if (!rectActive[ix, iz]) continue;
                int x0 = xs[ix];
                int x1 = xs[ix + 1];
                int z0 = zs[iz];
                int z1 = zs[iz + 1];
                for (int x = x0; x <= x1; x++)
                {
                    grid[z0, x] = '0';
                    grid[z1, x] = '0';
                }
                for (int z = z0; z <= z1; z++)
                {
                    grid[z, x0] = '0';
                    grid[z, x1] = '0';
                }
            }
        }

        // Collect track cells & candidate special cells
        var degree4Cells = new List<(int x, int z)>();
        var degree2StraightCells = new List<(int x, int z, int rotY)>();
        var trackCells = new List<(int x, int z)>();

        for (int z = 1; z < length - 1; z++)
        {
            for (int x = 1; x < width - 1; x++)
            {
                if (grid[z, x] != '0') continue;
                trackCells.Add((x, z));

                bool n = grid[z - 1, x] == '0';
                bool s = grid[z + 1, x] == '0';
                bool w = grid[z, x - 1] == '0';
                bool e = grid[z, x + 1] == '0';
                int deg = (n ? 1 : 0) + (s ? 1 : 0) + (w ? 1 : 0) + (e ? 1 : 0);

                if (deg == 4)
                    degree4Cells.Add((x, z));
                else if (deg == 2 && n && s)
                    degree2StraightCells.Add((x, z, rng.Next(2) == 0 ? 0 : 180));
                else if (deg == 2 && w && e)
                    degree2StraightCells.Add((x, z, rng.Next(2) == 0 ? 90 : 270));
            }
        }

        if (trackCells.Count < 16) return null;

        var bridges = new List<BridgeConfig>();
        if (allowBridges && degree4Cells.Count > 0)
        {
            var b = degree4Cells[rng.Next(degree4Cells.Count)];
            grid[b.z, b.x] = '3';
            bridges.Add(new BridgeConfig { x = b.x, z = b.z, rotationY = rng.Next(2) == 0 ? 0 : 90 });
        }

        var gates = new List<GateConfig>();
        if (allowGates && degree2StraightCells.Count > 0)
        {
            var g = degree2StraightCells[rng.Next(degree2StraightCells.Count)];
            if (grid[g.z, g.x] == '0')
            {
                grid[g.z, g.x] = '5';
                gates.Add(new GateConfig { x = g.x, z = g.z, rotationY = g.rotY });
            }
        }

        // Choose station ('4') and train start ('8') from remaining plain '0' cells
        var plainCells = new List<(int x, int z)>();
        foreach (var c in trackCells)
        {
            if (grid[c.z, c.x] == '0')
                plainCells.Add(c);
        }
        Shuffle(plainCells, rng);
        if (plainCells.Count < 12) return null;

        var stationCell = plainCells[0];
        grid[stationCell.z, stationCell.x] = '4';

        var startCell = plainCells[1];
        grid[startCell.z, startCell.x] = '8';

        // Pick a valid initial facing direction for the locomotive
        int startRotY = 0;
        if (grid[startCell.z - 1, startCell.x] != '1') startRotY = 0;
        else if (grid[startCell.z, startCell.x + 1] != '1') startRotY = 90;
        else if (grid[startCell.z + 1, startCell.x] != '1') startRotY = 180;
        else if (grid[startCell.z, startCell.x - 1] != '1') startRotY = 270;

        // Build boat sequence using selected colors
        var usedTypes = new List<MineralType>();
        var paletteCopy = new List<MineralType>(Palette);
        Shuffle(paletteCopy, rng);
        for (int i = 0; i < colorCount; i++)
            usedTypes.Add(paletteCopy[i]);

        var boatSeq = new List<MineralType>(boatCount);
        for (int i = 0; i < boatCount; i++)
            boatSeq.Add(usedTypes[i % usedTypes.Count]);

        // Collect all required minerals + small decoy surplus on remaining plain '0' cells
        var mineralSpots = new List<(int x, int z)>();
        for (int i = 2; i < plainCells.Count; i++)
            mineralSpots.Add(plainCells[i]);

        int totalRequired = boatCount * GameConstants.BoatCapacity;
        if (mineralSpots.Count < totalRequired)
            return null;

        var placements = new List<FixedMineralPlacement>(mineralSpots.Count);
        int spotIndex = 0;
        for (int b = 0; b < boatCount; b++)
        {
            MineralType type = boatSeq[b];
            for (int k = 0; k < GameConstants.BoatCapacity; k++)
            {
                var cell = mineralSpots[spotIndex++];
                placements.Add(new FixedMineralPlacement { x = cell.x, z = cell.z, type = type });
            }
        }

        int decoys = Math.Min(3, mineralSpots.Count - spotIndex);
        for (int d = 0; d < decoys; d++)
        {
            var cell = mineralSpots[spotIndex++];
            placements.Add(new FixedMineralPlacement { x = cell.x, z = cell.z, type = usedTypes[rng.Next(usedTypes.Count)] });
        }

        string[] rows = new string[length];
        for (int z = 0; z < length; z++)
        {
            char[] rowChars = new char[width];
            for (int x = 0; x < width; x++)
                rowChars[x] = grid[z, x];
            rows[z] = new string(rowChars);
        }

        LevelData level = ScriptableObject.CreateInstance<LevelData>();
        level.schemaVersion = 1;
        level.generatorVersion = 2;
        level.generatorSeed = seed;
        level.isLegacyRandomMode = false;
        level.levelNumber = 99;
        level.levelName = $"Proc_{seed}";
        level.gridWidth = width;
        level.gridLength = length;
        level.trainStartYRotation = startRotY;
        level.magnetDurationMoves = 3;
        level.magnetRadiusTiles = 2.5f;
        level.mazeDataString = string.Join("\n", rows);
        level.bridges = bridges.ToArray();
        level.gates = gates.ToArray();
        level.boatQueues = new[]
        {
            new BoatQueueConfig { x = stationCell.x, z = stationCell.z, boatSequence = boatSeq }
        };
        level.fixedWaves = new[]
        {
            new MineralWavePlacement { placements = placements.ToArray() }
        };
        level.name = $"ProceduralMaze_{seed}";
        return level;
    }

    private static void Shuffle<T>(List<T> list, System.Random rng)
    {
        int n = list.Count;
        while (n > 1)
        {
            n--;
            int k = rng.Next(n + 1);
            T tmp = list[k];
            list[k] = list[n];
            list[n] = tmp;
        }
    }
}

