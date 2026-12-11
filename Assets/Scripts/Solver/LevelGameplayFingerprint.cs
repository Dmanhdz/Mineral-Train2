using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

/// <summary>
/// Computes a deterministic fingerprint from gameplay-affecting data in a LevelData.
/// Used to detect when certification becomes stale due to data changes.
/// Presentation fields (levelName, colors, dock offsets, materials) are excluded.
/// </summary>
public static class LevelGameplayFingerprint
{
    /// <summary>Current rules/simulator version. Increment when gameplay logic changes.</summary>
    public const int CurrentRulesVersion = 5;

    /// <summary>
    /// Compute a hex-encoded SHA256 fingerprint from all gameplay-affecting fields.
    /// Deterministic: same data always produces the same fingerprint regardless of
    /// Dictionary iteration order or platform line endings.
    /// </summary>
    public static string Compute(LevelData data)
    {
        if (data == null) return string.Empty;

        var sb = new StringBuilder(4096);

        // Schema and mode
        sb.Append("sv:").Append(data.schemaVersion).Append('|');
        sb.Append("legacy:").Append(data.isLegacyRandomMode ? 1 : 0).Append('|');
        sb.Append("rv:").Append(CurrentRulesVersion).Append('|');
        sb.Append("cap:").Append(GameConstants.BoatCapacity).Append('|');

        // Grid dimensions
        sb.Append("w:").Append(data.gridWidth).Append('|');
        sb.Append("l:").Append(data.gridLength).Append('|');

        // Maze — normalize line endings
        string maze = data.mazeDataString ?? string.Empty;
        maze = maze.Replace("\r\n", "\n").Replace("\r", "\n").Trim();
        sb.Append("maze:").Append(maze).Append('|');

        // Train start
        sb.Append("rot:").Append(NormalizeRotation(data.trainStartYRotation)).Append('|');

        // Fixed waves — preserve wave and placement order (order matters for gameplay)
        sb.Append("waves:");
        if (data.fixedWaves != null)
        {
            for (int w = 0; w < data.fixedWaves.Length; w++)
            {
                var wave = data.fixedWaves[w];
                sb.Append('W').Append(w).Append('[');
                if (wave?.placements != null)
                {
                    // Sort placements deterministically by (x, z, type) for stability
                    var sorted = new List<FixedMineralPlacement>(wave.placements);
                    sorted.Sort((a, b) =>
                    {
                        if (a == null && b == null) return 0;
                        if (a == null) return -1;
                        if (b == null) return 1;
                        int cmp = a.x.CompareTo(b.x);
                        if (cmp != 0) return cmp;
                        cmp = a.z.CompareTo(b.z);
                        if (cmp != 0) return cmp;
                        return ((int)a.type).CompareTo((int)b.type);
                    });
                    foreach (var p in sorted)
                    {
                        if (p == null) { sb.Append("(null)"); continue; }
                        sb.Append('(').Append(p.x).Append(',').Append(p.z)
                          .Append(',').Append((int)p.type).Append(')');
                    }
                }
                sb.Append(']');
            }
        }
        sb.Append('|');

        // Boat queues — order matters
        sb.Append("boats:");
        if (data.boatQueues != null)
        {
            foreach (var bq in data.boatQueues)
            {
                if (bq == null) { sb.Append("null,"); continue; }
                sb.Append('(').Append(bq.x).Append(',').Append(bq.z)
                  .Append(",r:").Append(NormalizeRotation(bq.rotationY));
                sb.Append(",seq:");
                if (bq.boatSequence != null)
                {
                    foreach (var mt in bq.boatSequence)
                        sb.Append((int)mt).Append(';');
                }
                sb.Append(')');
            }
        }
        sb.Append('|');

        // Bridges — sorted by position for determinism
        sb.Append("bridges:");
        if (data.bridges != null)
        {
            var sorted = new List<BridgeConfig>(data.bridges);
            sorted.Sort((a, b) =>
            {
                if (a == null && b == null) return 0;
                if (a == null) return -1;
                if (b == null) return 1;
                int cmp = a.x.CompareTo(b.x);
                return cmp != 0 ? cmp : a.z.CompareTo(b.z);
            });
            foreach (var br in sorted)
            {
                if (br == null) { sb.Append("(null)"); continue; }
                sb.Append('(').Append(br.x).Append(',').Append(br.z)
                  .Append(",r:").Append(NormalizeRotation(br.rotationY)).Append(')');
            }
        }
        sb.Append('|');

        // Gates — sorted by position
        sb.Append("gates:");
        if (data.gates != null)
        {
            var sorted = new List<GateConfig>(data.gates);
            sorted.Sort((a, b) =>
            {
                if (a == null && b == null) return 0;
                if (a == null) return -1;
                if (b == null) return 1;
                int cmp = a.x.CompareTo(b.x);
                return cmp != 0 ? cmp : a.z.CompareTo(b.z);
            });
            foreach (var g in sorted)
            {
                if (g == null) { sb.Append("(null)"); continue; }
                sb.Append('(').Append(g.x).Append(',').Append(g.z)
                  .Append(",r:").Append(NormalizeRotation(g.rotationY))
                  .Append(",rev:").Append(g.isReversible ? 1 : 0)
                  .Append(",grp:").Append(g.groupId)
                  .Append(",flp:").Append(g.flipsAfterPasses)
                  .Append(')');
            }
        }
        sb.Append('|');

        
        sb.Append("teleports:");
        if (data.teleports != null)
        {
            var sorted = new List<TeleportConfig>(data.teleports);
            sorted.Sort((a, b) => {
                if (a == null && b == null) return 0;
                if (a == null) return -1;
                if (b == null) return 1;
                int c = a.entryX.CompareTo(b.entryX); return c != 0 ? c : a.entryZ.CompareTo(b.entryZ); 
            });
            foreach (var t in sorted)
            {
                if (t == null) { sb.Append("(null)"); continue; }
                sb.Append('(').Append(t.entryX).Append(',').Append(t.entryZ)
                  .Append(",exit:").Append(t.exitX).Append(',').Append(t.exitZ)
                  .Append(",clr:").Append(t.pairColorIndex)
                  .Append(",bi:").Append(t.bidirectional ? 1 : 0)
                  .Append(",er:").Append(t.entryExitRotationY == -1 ? -1 : NormalizeRotation(t.entryExitRotationY))
                  .Append(",xr:").Append(t.exitExitRotationY == -1 ? -1 : NormalizeRotation(t.exitExitRotationY))
                  .Append(')');
            }
        }
        sb.Append('|');
        
        sb.Append("solution:");
        if (data.certifiedCoreSolution != null)
        {
            foreach (var step in data.certifiedCoreSolution)
                sb.Append((int)step).Append(',');
        }
        sb.Append('|');

        // Hash
        using (var sha = SHA256.Create())
        {
            byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(sb.ToString()));
            var hex = new StringBuilder(hash.Length * 2);
            foreach (byte b in hash)
                hex.Append(b.ToString("x2"));
            return hex.ToString();
        }
    }

    private static int NormalizeRotation(int rot)
    {
        rot = rot % 360;
        if (rot < 0) rot += 360;
        return rot;
    }
}





