using System;
using System.Collections.Generic;
using UnityEngine;

public static class LevelDataValidation
{
    public static List<string> ValidateSchema(LevelData data)
    {
        var errors = new List<string>();
        if (data == null) { errors.Add("SCHEMA_NULL: LevelData is null"); return errors; }

        if (data.gridWidth != 13 || data.gridLength != 21)
            errors.Add($"SCHEMA_GRID_SIZE: Grid size must be 13x21. Got {data.gridWidth}x{data.gridLength}.");

        if (string.IsNullOrEmpty(data.mazeDataString))
        {
            errors.Add("SCHEMA_MAZE_EMPTY: mazeDataString is empty");
            return errors;
        }

        string[] rows = SplitRows(data.mazeDataString);

        if (data.schemaVersion != 1)
            errors.Add($"SCHEMA_UNSUPPORTED: Expected version 1, got {data.schemaVersion}");

        if (rows.Length != data.gridLength)
            errors.Add($"SCHEMA_ROW_COUNT: Expected {data.gridLength} rows, got {rows.Length}");

        for (int i = 0; i < rows.Length; i++)
        {
            if (rows[i].Length != data.gridWidth)
                errors.Add($"SCHEMA_ROW_WIDTH: Row {i} has {rows[i].Length} cols, expected {data.gridWidth}");
            for (int j = 0; j < rows[i].Length; j++)
            {
                if (!"0123458".Contains(rows[i][j]))
                    errors.Add($"INVALID_CHARACTER: Invalid char '{rows[i][j]}' at col {j}, row {i}");
            }
        }

        return errors;
    }

    public static List<string> Validate(LevelData data) => ValidateReady(data);

    public static List<string> ValidateReady(LevelData data)
    {
        var errors = ValidateSchema(data);
        if (errors.Count > 0) return errors;

        string[] rows = SplitRows(data.mazeDataString);
        int width = data.gridWidth;
        int length = data.gridLength;

        if (data.magnetDurationMoves < 1)
            errors.Add($"MAGNET_DURATION_INVALID: magnetDurationMoves must be at least 1. Got {data.magnetDurationMoves}");
        if (float.IsNaN(data.magnetRadiusTiles) || float.IsInfinity(data.magnetRadiusTiles) || data.magnetRadiusTiles <= 0f)
            errors.Add($"MAGNET_RADIUS_INVALID: magnetRadiusTiles must be finite and greater than 0. Got {data.magnetRadiusTiles}");

        int count8 = 0, count4 = 0, count3 = 0, count5 = 0;
        int startX = -1, startZ = -1;

        for (int z = 0; z < length; z++)
        {
            for (int x = 0; x < width; x++)
            {
                char c = rows[z][x];
                if (c == '8') { count8++; startX = x; startZ = z; }
                else if (c == '4') count4++;
                else if (c == '3') count3++;
                else if (c == '5') count5++;
            }
        }

        if (count8 != 1)
            errors.Add($"TRAIN_START_COUNT: Grid must have exactly 1 '8' cell, found {count8}");

        var boats = data.boatQueues ?? new BoatQueueConfig[0];
        if (count4 != boats.Length)
            errors.Add($"STATION_CONFIG_MISMATCH: Grid has {count4} '4' cells, config has {boats.Length}");

        var bridges = data.bridges ?? new BridgeConfig[0];
        if (count3 != bridges.Length)
            errors.Add($"BRIDGE_CONFIG_MISMATCH: Grid has {count3} '3' cells, config has {bridges.Length}");

        var gates = data.gates ?? new GateConfig[0];
        if (count5 != gates.Length)
            errors.Add($"GATE_CONFIG_MISMATCH: Grid has {count5} '5' cells, config has {gates.Length}");

        var usedCoords = new HashSet<(int, int)>();
        foreach (var b in boats)
        {
            if (b.x < 0 || b.x >= width || b.z < 0 || b.z >= length)
            { errors.Add($"CONFIG_OUT_OF_BOUNDS: Boat config at {b.x},{b.z}"); continue; }
            if (rows[b.z][b.x] != '4')
                errors.Add($"CONFIG_CELL_MISMATCH: Boat config at {b.x},{b.z} points to '{rows[b.z][b.x]}'");
            if (!usedCoords.Add((b.x, b.z)))
                errors.Add($"CONFIG_DUPLICATE: Duplicate boat config at {b.x},{b.z}");
            if (b.boatSequence == null || b.boatSequence.Count == 0)
                errors.Add($"BOAT_SEQUENCE_EMPTY: Boat at {b.x},{b.z} must have a non-empty sequence.");
            else
            {
                foreach (var m in b.boatSequence)
                {
                    if (!Enum.IsDefined(typeof(MineralType), m))
                        errors.Add($"INVALID_MINERAL_TYPE: Boat at {b.x},{b.z} requests invalid mineral {(int)m}");
                }
            }
        }

        usedCoords.Clear();
        foreach (var br in bridges)
        {
            if (br.x < 0 || br.x >= width || br.z < 0 || br.z >= length)
            { errors.Add($"CONFIG_OUT_OF_BOUNDS: Bridge config at {br.x},{br.z}"); continue; }
            if (rows[br.z][br.x] != '3')
                errors.Add($"CONFIG_CELL_MISMATCH: Bridge config at {br.x},{br.z} points to '{rows[br.z][br.x]}'");
            if (!usedCoords.Add((br.x, br.z)))
                errors.Add($"CONFIG_DUPLICATE: Duplicate bridge config at {br.x},{br.z}");
            if (!IsCardinalRotation(br.rotationY))
                errors.Add($"ROTATION_INVALID: Bridge rotation {br.rotationY} at {br.x},{br.z}");
        }

        usedCoords.Clear();
        foreach (var g in gates)
        {
            if (g.x < 0 || g.x >= width || g.z < 0 || g.z >= length)
            { errors.Add($"CONFIG_OUT_OF_BOUNDS: Gate config at {g.x},{g.z}"); continue; }
            if (rows[g.z][g.x] != '5')
                errors.Add($"CONFIG_CELL_MISMATCH: Gate config at {g.x},{g.z} points to '{rows[g.z][g.x]}'");
            if (!usedCoords.Add((g.x, g.z)))
                errors.Add($"CONFIG_DUPLICATE: Duplicate gate config at {g.x},{g.z}");
            if (!IsCardinalRotation(g.rotationY))
                errors.Add($"ROTATION_INVALID: Gate rotation {g.rotationY} at {g.x},{g.z}");
            if (g.isReversible && g.flipsAfterPasses < 1)
                errors.Add($"GATE_FLIPS_INVALID: Reversible gate at {g.x},{g.z} must have flipsAfterPasses >= 1 (got {g.flipsAfterPasses})");
        }

        usedCoords.Clear();
        var tunnelOpeningRots = new Dictionary<(int, int), int>();
        foreach (var tp in data.teleports ?? new TeleportConfig[0])
        {
            if (tp == null)
            {
                errors.Add("TELEPORT_NULL: Teleport configuration cannot be null");
                continue;
            }

            if (tp.entryX < 0 || tp.entryX >= width || tp.entryZ < 0 || tp.entryZ >= length)
            {
                errors.Add($"TELEPORT_OUT_OF_BOUNDS: Entry at {tp.entryX},{tp.entryZ}");
                continue;
            }
            if (tp.exitX < 0 || tp.exitX >= width || tp.exitZ < 0 || tp.exitZ >= length)
            {
                errors.Add($"TELEPORT_OUT_OF_BOUNDS: Exit at {tp.exitX},{tp.exitZ}");
                continue;
            }
            if (tp.entryX == tp.exitX && tp.entryZ == tp.exitZ)
            {
                errors.Add($"TELEPORT_SAME_CELL: Entry and exit cannot be the same cell {tp.entryX},{tp.entryZ}");
                continue;
            }

            char entryCell = rows[tp.entryZ][tp.entryX];
            if (entryCell != '0')
                errors.Add($"TELEPORT_CELL_INVALID: Entry at {tp.entryX},{tp.entryZ} must be '0' track (got '{entryCell}')");

            char exitCell = rows[tp.exitZ][tp.exitX];
            if (exitCell != '0')
                errors.Add($"TELEPORT_CELL_INVALID: Exit at {tp.exitX},{tp.exitZ} must be '0' track (got '{exitCell}')");

            if (!usedCoords.Add((tp.entryX, tp.entryZ)))
                errors.Add($"TELEPORT_DUPLICATE: Duplicate teleport endpoint at {tp.entryX},{tp.entryZ}");
            else
                tunnelOpeningRots[(tp.entryX, tp.entryZ)] = tp.entryExitRotationY;

            if (!usedCoords.Add((tp.exitX, tp.exitZ)))
                errors.Add($"TELEPORT_DUPLICATE: Duplicate teleport endpoint at {tp.exitX},{tp.exitZ}");
            else
                tunnelOpeningRots[(tp.exitX, tp.exitZ)] = tp.exitExitRotationY;

            if (tp.entryExitRotationY != -1 && !IsCardinalRotation(tp.entryExitRotationY))
                errors.Add($"TELEPORT_ROTATION_INVALID: entryExitRotationY {tp.entryExitRotationY} at {tp.entryX},{tp.entryZ}");
            if (tp.exitExitRotationY != -1 && !IsCardinalRotation(tp.exitExitRotationY))
                errors.Add($"TELEPORT_ROTATION_INVALID: exitExitRotationY {tp.exitExitRotationY} at {tp.exitX},{tp.exitZ}");
        }


        usedCoords.Clear();
        foreach (var exit in data.shovelExits ?? new ShovelExitConfig[0])
        {
            if (exit == null)
            {
                errors.Add("SHOVEL_EXIT_NULL: Exit configuration cannot be null");
                continue;
            }

            if (exit.x < 0 || exit.x >= width || exit.z < 0 || exit.z >= length)
            {
                errors.Add($"SHOVEL_EXIT_OUT_OF_BOUNDS: Exit at {exit.x},{exit.z}");
                continue;
            }

            char exitCell = rows[exit.z][exit.x];
            if (exitCell != '0' && exitCell != '8')
                errors.Add($"SHOVEL_EXIT_CELL_INVALID: Exit at {exit.x},{exit.z} points to '{exitCell}'");
            if (!usedCoords.Add((exit.x, exit.z)))
                errors.Add($"SHOVEL_EXIT_DUPLICATE: Duplicate exit at {exit.x},{exit.z}");
            if (exit.exitRotationY != -1 && !IsCardinalRotation(exit.exitRotationY))
                errors.Add($"SHOVEL_EXIT_ROTATION_INVALID: Rotation {exit.exitRotationY} at {exit.x},{exit.z}");
        }

        for (int z = 0; z < length; z++)
        {
            for (int x = 0; x < width; x++)
            {
                if (!LevelGridCellRules.IsTrack(rows[z][x])) continue;
                int neighbors = 0;
                if (x > 0 && LevelGridCellRules.IsTrack(rows[z][x - 1])) neighbors++;
                if (x < width - 1 && LevelGridCellRules.IsTrack(rows[z][x + 1])) neighbors++;
                if (z > 0 && LevelGridCellRules.IsTrack(rows[z - 1][x])) neighbors++;
                if (z < length - 1 && LevelGridCellRules.IsTrack(rows[z + 1][x])) neighbors++;

                if (tunnelOpeningRots.TryGetValue((x, z), out int openRotY))
                {
                    if (neighbors < 1)
                        errors.Add($"DEAD_END: Tunnel at {x},{z} has no adjacent track cells");
                    else if (openRotY >= 0 && IsCardinalRotation(openRotY))
                    {
                        Vector2Int delta = LevelGridDirectionRules.RotationToCellDelta(openRotY);
                        int ox = x + delta.x, oz = z + delta.y;
                        if (ox < 0 || ox >= width || oz < 0 || oz >= length || !LevelGridCellRules.IsTrack(rows[oz][ox]))
                            errors.Add($"TELEPORT_OPENING_BLOCKED: Tunnel at {x},{z} opens toward blocked cell {ox},{oz}");
                    }
                    continue;
                }

                if (neighbors < 2)
                    errors.Add($"DEAD_END: Track at {x},{z} has only {neighbors} track neighbor(s)");
            }
        }

        if (count8 == 1)
        {
            bool hasAdjTrack = false;
            foreach (var (dx, dz) in CardinalDirs)
            {
                int nx = startX + dx, nz = startZ + dz;
                if (nx >= 0 && nx < width && nz >= 0 && nz < length && LevelGridCellRules.IsTrack(rows[nz][nx]))
                { hasAdjTrack = true; break; }
            }
            if (!hasAdjTrack)
                errors.Add($"START_NO_LEGAL_MOVE: TrainStart at {startX},{startZ} has no adjacent track cells");
        }


        if (data.UsesFixedPuzzleData)
        {
            if (data.fixedWaves == null || data.fixedWaves.Length == 0)
                errors.Add("FIXED_WAVES_MISSING: Campaign level must have fixedWaves.");
            else
            {
                var waveMinerals = new Dictionary<MineralType, int>();
                for (int w = 0; w < data.fixedWaves.Length; w++)
                {
                    var wave = data.fixedWaves[w];
                    if (wave == null)
                        errors.Add($"WAVE_NULL: fixedWave {w} is null.");
                    else if (wave.placements == null || wave.placements.Length == 0)
                        errors.Add($"WAVE_EMPTY: fixedWave {w} is empty.");
                    else
                    {
                        var waveCoords = new HashSet<(int, int)>();
                        foreach (var p in wave.placements)
                        {
                            if (p == null) { errors.Add($"WAVE_PLACEMENT_NULL: wave {w} contains null placement."); continue; }
                            if (p.x < 0 || p.x >= width || p.z < 0 || p.z >= length)
                                errors.Add($"WAVE_OUT_OF_BOUNDS: wave {w} placement at {p.x},{p.z}.");
                            else
                            {
                                char c = rows[p.z][p.x];
                                if (c != '0' && c != '8')
                                    errors.Add($"WAVE_CELL_INVALID: wave {w} placement at {p.x},{p.z} is '{c}'.");
                            }
                            if (!waveCoords.Add((p.x, p.z)))
                                errors.Add($"WAVE_DUPLICATE: wave {w} duplicate placement at {p.x},{p.z}.");
                            
                            if (waveMinerals.ContainsKey(p.type)) waveMinerals[p.type]++;
                            else waveMinerals[p.type] = 1;
                        }
                    }
                }
                
                var reqMinerals = new Dictionary<MineralType, int>();
                if (data.boatQueues != null)
                {
                    foreach (var b in data.boatQueues)
                    {
                        if (b.boatSequence != null)
                        {
                            foreach (var type in b.boatSequence)
                            {
                                if (reqMinerals.ContainsKey(type)) reqMinerals[type] += GameConstants.BoatCapacity;
                                else reqMinerals[type] = GameConstants.BoatCapacity;
                            }
                        }
                    }
                }
                
                foreach (var kvp in reqMinerals)
                {
                    int provided = waveMinerals.ContainsKey(kvp.Key) ? waveMinerals[kvp.Key] : 0;
                    if (provided < kvp.Value)
                        errors.Add($"MINERAL_SHORTAGE: Not enough {kvp.Key}. Required {kvp.Value}, provided {provided}.");
                }
            }
        }

        usedCoords.Clear();
        foreach (var t in data.teleports ?? new TeleportConfig[0])
        {
            if (t == null) { errors.Add("TELEPORT_NULL: Teleport cannot be null"); continue; }
            if (t.entryX < 0 || t.entryX >= width || t.entryZ < 0 || t.entryZ >= length)
                errors.Add($"TELEPORT_OUT_OF_BOUNDS: Entry at {t.entryX},{t.entryZ}");
            else if (rows[t.entryZ][t.entryX] != '0')
                errors.Add($"TELEPORT_CELL_INVALID: Entry at {t.entryX},{t.entryZ} points to '{rows[t.entryZ][t.entryX]}'");
            if (t.exitX < 0 || t.exitX >= width || t.exitZ < 0 || t.exitZ >= length)
                errors.Add($"TELEPORT_OUT_OF_BOUNDS: Exit at {t.exitX},{t.exitZ}");
            else if (rows[t.exitZ][t.exitX] != '0')
                errors.Add($"TELEPORT_CELL_INVALID: Exit at {t.exitX},{t.exitZ} points to '{rows[t.exitZ][t.exitX]}'");
        }
        
        usedCoords.Clear();

        if (count8 == 1 && errors.Count == 0)
        {
            RunGateSimulation(startX, startZ, data.trainStartYRotation, rows, width, length, bridges, gates, data.teleports ?? new TeleportConfig[0], errors);
        }

        return errors;
    }

    private static void RunGateSimulation(
        int startX, int startZ, float trainStartRot,
        string[] rows, int width, int length,
        BridgeConfig[] bridges, GateConfig[] gates, TeleportConfig[] teleports,
        List<string> errors)
    {
        var bridgeMap = new Dictionary<(int, int), BridgeConfig>();
        foreach (var br in bridges) bridgeMap[(br.x, br.z)] = br;
        var gateMap = new Dictionary<(int, int), GateConfig>();
        foreach (var g in gates) gateMap[(g.x, g.z)] = g;
        var tunnelMap = new Dictionary<(int, int), (int destX, int destZ, int openRot, int destOpenRot)>();
        foreach (var tp in teleports)
        {
            if (tp == null) continue;
            tunnelMap[(tp.entryX, tp.entryZ)] = (tp.exitX, tp.exitZ, tp.entryExitRotationY, tp.exitExitRotationY);
            if (tp.bidirectional)
                tunnelMap[(tp.exitX, tp.exitZ)] = (tp.entryX, tp.entryZ, tp.exitExitRotationY, tp.entryExitRotationY);
        }

        var validAdj = new List<(int dx, int dz)>();
        foreach (var (dx, dz) in CardinalDirs)
        {
            int nx = startX + dx, nz = startZ + dz;
            if (nx >= 0 && nx < width && nz >= 0 && nz < length && LevelGridCellRules.IsTrack(rows[nz][nx]))
                validAdj.Add((dx, dz));
        }
        if (validAdj.Count == 0) return;

        var visitedStates = new HashSet<SimState>();
        var simQ = new Queue<SimState>();
        var visitedCells = new HashSet<(int x, int z)>();

        foreach (var (dx, dz) in validAdj)
        {
            var startState = new SimState(startX, startZ, dx, dz);
            simQ.Enqueue(startState);
            visitedStates.Add(startState);
        }

        int statesCount = 0;
        while (simQ.Count > 0)
        {
            if (statesCount > 100000)
            {
                errors.Add("SIMULATION_STATE_LIMIT: Exceeded 100,000 states.");
                return;
            }

            var curr = simQ.Dequeue();
            statesCount++;
            visitedCells.Add((curr.x, curr.z));

            char cType = rows[curr.z][curr.x];
            if (tunnelMap.TryGetValue((curr.x, curr.z), out var tLink))
            {
                visitedCells.Add((tLink.destX, tLink.destZ));
                bool warpedAny = false;
                foreach (var (dx, dz) in CardinalDirs)
                {
                    if (tLink.destOpenRot >= 0)
                    {
                        Vector2Int od = LevelGridDirectionRules.RotationToCellDelta(tLink.destOpenRot);
                        if (dx != od.x || dz != od.y) continue;
                    }
                    int nx = tLink.destX + dx, nz = tLink.destZ + dz;
                    if (nx < 0 || nx >= width || nz < 0 || nz >= length) continue;
                    if (!LevelGridCellRules.IsTrack(rows[nz][nx])) continue;
                    var nextState = new SimState(nx, nz, dx, dz);
                    if (visitedStates.Add(nextState))
                        simQ.Enqueue(nextState);
                    warpedAny = true;
                }
                if (warpedAny) continue;
            }

            var allowedDirs = new List<(int dx, int dz)>();

            if (cType == '3')
            {
                int fx = curr.x + curr.dirX;
                int fz = curr.z + curr.dirZ;
                bool straightValid = (fx >= 0 && fx < width && fz >= 0 && fz < length && LevelGridCellRules.IsTrack(rows[fz][fx]));
                if (straightValid)
                {
                    allowedDirs.Add((curr.dirX, curr.dirZ));
                }
                else
                {
                    foreach (var (dx, dz) in CardinalDirs)
                    {
                        if (dx == -curr.dirX && dz == -curr.dirZ) continue;
                        allowedDirs.Add((dx, dz));
                    }
                }
            }
            else
            {
                foreach (var (dx, dz) in CardinalDirs)
                {
                    if (dx == -curr.dirX && dz == -curr.dirZ) continue;
                    allowedDirs.Add((dx, dz));
                }
            }

            int nextMovesFound = 0;
            bool blockedByReversibleGate = false;
            foreach (var (dx, dz) in allowedDirs)
            {
                int nx = curr.x + dx, nz = curr.z + dz;
                if (nx < 0 || nx >= width || nz < 0 || nz >= length) continue;
                char nType = rows[nz][nx];
                if (!LevelGridCellRules.IsTrack(nType)) continue;

                if (nType == '5' && gateMap.TryGetValue((nx, nz), out var gConfig))
                {
                    Vector2Int gateDirection =
                        LevelGridDirectionRules.RotationToCellDelta(gConfig.rotationY);
                    float dot = (dx * gateDirection.x) + (dz * gateDirection.y);
                    if (dot <= 0.5f)
                    {
                        if (gConfig.isReversible) blockedByReversibleGate = true;
                        continue;
                    }
                }

                if (tunnelMap.TryGetValue((nx, nz), out var nextTunnel) && nextTunnel.openRot >= 0)
                {
                    Vector2Int openDir = LevelGridDirectionRules.RotationToCellDelta(nextTunnel.openRot);
                    if (dx != -openDir.x || dz != -openDir.y) continue;
                }

                var nextState = new SimState(nx, nz, dx, dz);
                if (visitedStates.Add(nextState))
                {
                    simQ.Enqueue(nextState);
                }
                nextMovesFound++;
            }

            if (nextMovesFound == 0 && cType != '4' && !blockedByReversibleGate)
            {
                errors.Add($"GATE_SOFT_LOCK: Train gets soft-locked at {curr.x},{curr.z} with gate state []");
            }
        }

        for (int z = 0; z < length; z++)
        {
            for (int x = 0; x < width; x++)
            {
                if (LevelGridCellRules.IsTrack(rows[z][x]) && !visitedCells.Contains((x, z)))
                {
                    if (rows[z][x] == '4')
                        errors.Add($"STATION_UNREACHABLE: Station at {x},{z} cannot be reached by train.");
                    else
                        errors.Add($"DISCONNECTED_TRACK: Track at {x},{z} is not connected to TrainStart.");
                }
            }
        }
    }

    private static readonly (int dx, int dz)[] CardinalDirs = { (0, -1), (1, 0), (0, 1), (-1, 0) };
    private static bool IsCardinalRotation(int rotationY) => rotationY % 90 == 0;
    
    private static string[] SplitRows(string maze)
    {
        var raw = maze.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
        var result = new List<string>();
        foreach (var r in raw)
        {
            string t = r.Trim();
            if (!string.IsNullOrEmpty(t)) result.Add(t);
        }
        return result.ToArray();
    }
    private static string MakeHash(int[] passes) => string.Join(",", passes);

        private struct SimState : IEquatable<SimState>
    {
        public int x, z, dirX, dirZ;
        public SimState(int x, int z, int dirX, int dirZ)
        {
            this.x = x; this.z = z; this.dirX = dirX; this.dirZ = dirZ;
        }
        public bool Equals(SimState o) => x == o.x && z == o.z && dirX == o.dirX && dirZ == o.dirZ;
        public override bool Equals(object obj) => obj is SimState o && Equals(o);
        public override int GetHashCode()
        {
            unchecked
            {
                int hash = 17;
                hash = hash * 31 + x;
                hash = hash * 31 + z;
                hash = hash * 31 + dirX;
                hash = hash * 31 + dirZ;
                return hash;
            }
        }
    }




}

