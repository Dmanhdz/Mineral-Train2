using UnityEditor;
using UnityEngine;
using System.Collections.Generic;
using System.Diagnostics;
using Debug = UnityEngine.Debug;

/// <summary>
/// Shared certification pipeline used by Mark Ready, Validate All, Solution Authoring,
/// Decoy Generator, and Procedural Generator.
/// Pipeline: ValidateSchema → ValidateGameplayData → Solve → Replay → Certify.
/// </summary>
public static class LevelCertificationService
{
    // ========================================================================
    // Result types
    // ========================================================================

    public enum CertificationStatus
    {
        Valid,
        ValidationFailed,
        SolverFailed,
        ReplayFailed,
        SearchLimitReached,
        Error
    }

    public sealed class CertificationResult
    {
        public CertificationStatus status;
        public List<string> validationErrors = new List<string>();
        public PureSolverStatus solverStatus;
        public List<PureGridDirection> solution = new List<PureGridDirection>();
        public bool replaySuccess;
        public string fingerprint;
        public int expandedNodes;
        public int visitedStates;
        public int maxCargo;
        public int deadEndBranches;
        public long elapsedMs;
        public string message;
    }

    // ========================================================================
    // Public API
    // ========================================================================

    /// <summary>Run full validation only (no solver).</summary>
    public static CertificationResult ValidateOnly(LevelData data)
    {
        var result = new CertificationResult();
        var sw = Stopwatch.StartNew();

        if (data.isLegacyRandomMode)
        {
            result.status = CertificationStatus.ValidationFailed;
            result.validationErrors.Add("Cannot validate Legacy Random Mode for certification.");
            result.message = "Cannot validate Legacy Random Mode for certification.";
            result.elapsedMs = sw.ElapsedMilliseconds;
            return result;
        }

        result.validationErrors = LevelDataValidation.ValidateReady(data);
        if (result.validationErrors.Count > 0)
        {
            result.status = CertificationStatus.ValidationFailed;
            result.message = $"Validation failed with {result.validationErrors.Count} error(s).";
        }
        else
        {
            result.status = CertificationStatus.Valid;
            result.fingerprint = LevelGameplayFingerprint.Compute(data);
            result.message = "Validation passed.";
        }

        result.elapsedMs = sw.ElapsedMilliseconds;
        return result;
    }

    /// <summary>
    /// Run full certification pipeline: Validate → Solve → Replay.
    /// Does NOT write to the asset — call WriteCertification separately.
    /// </summary>
    public static CertificationResult Certify(LevelData data, int maxStates = 100000)
    {
        var result = new CertificationResult();
        var sw = Stopwatch.StartNew();

        if (data.isLegacyRandomMode)
        {
            result.status = CertificationStatus.ValidationFailed;
            result.message = "Cannot certify Legacy Random Mode. Must use Fixed Puzzle Data.";
            result.elapsedMs = sw.ElapsedMilliseconds;
            return result;
        }

        // Step 1: Validate
        result.validationErrors = LevelDataValidation.ValidateReady(data);
        if (result.validationErrors.Count > 0)
        {
            result.status = CertificationStatus.ValidationFailed;
            result.message = $"Validation failed with {result.validationErrors.Count} error(s).";
            result.elapsedMs = sw.ElapsedMilliseconds;
            return result;
        }

        // Step 2: Solve
        PureSolverResult solveResult = PureGameplaySolver.Validate(data, maxStates);
        result.solverStatus = solveResult.status;
        result.expandedNodes = solveResult.expandedNodes;
        result.visitedStates = solveResult.visitedStates;
        result.maxCargo = solveResult.maxCargo;
        result.deadEndBranches = solveResult.deadEndBranches;

        if (solveResult.status == PureSolverStatus.SearchLimit)
        {
            result.status = CertificationStatus.SearchLimitReached;
            result.message = "Solver hit search limit. Cannot certify — result is inconclusive.";
            result.elapsedMs = sw.ElapsedMilliseconds;
            return result;
        }

        if (solveResult.status != PureSolverStatus.Solvable)
        {
            result.status = CertificationStatus.SolverFailed;
            result.message = $"Solver status: {solveResult.status}. {solveResult.message}";
            result.elapsedMs = sw.ElapsedMilliseconds;
            return result;
        }

        result.solution = new List<PureGridDirection>(solveResult.solution);

        // Step 3: Replay solution on a FRESH simulator
        result.replaySuccess = ReplaySolutionInternal(data, result.solution, out string replayMsg);
        if (!result.replaySuccess)
        {
            result.status = CertificationStatus.ReplayFailed;
            result.message = $"Replay failed: {replayMsg}";
            result.elapsedMs = sw.ElapsedMilliseconds;
            return result;
        }

        // Success
        result.status = CertificationStatus.Valid;
        result.fingerprint = LevelGameplayFingerprint.Compute(data);
        result.message = $"Certified. Solution: {result.solution.Count} decisions, " +
                         $"{result.visitedStates} states explored in {sw.ElapsedMilliseconds}ms.";
        result.elapsedMs = sw.ElapsedMilliseconds;
        return result;
    }

    /// <summary>
    /// Replay a given solution on a fresh simulator. Returns true if it reaches IsComplete.
    /// </summary>
    public static bool ReplaySolution(LevelData data, List<PureGridDirection> solution, out string message)
    {
        return ReplaySolutionInternal(data, solution, out message);
    }

    /// <summary>
    /// Verify that an existing certification is still valid for the current data.
    /// </summary>
    public static CertificationResult VerifyExistingCertification(LevelData data)
    {
        var result = new CertificationResult();

        if (string.IsNullOrEmpty(data.certifiedGameplayFingerprint))
        {
            result.status = CertificationStatus.Error;
            result.message = "No certification exists.";
            return result;
        }

        string currentFP = LevelGameplayFingerprint.Compute(data);
        if (currentFP != data.certifiedGameplayFingerprint)
        {
            result.status = CertificationStatus.Error;
            result.fingerprint = currentFP;
            result.message = "Certification stale: gameplay data has changed since last certification.";
            return result;
        }

        if (data.certifiedRulesVersion != LevelGameplayFingerprint.CurrentRulesVersion)
        {
            result.status = CertificationStatus.Error;
            result.message = $"Certification uses rules v{data.certifiedRulesVersion}, current is v{LevelGameplayFingerprint.CurrentRulesVersion}.";
            return result;
        }

        // Replay certified solution
        if (data.certifiedCoreSolution == null || data.certifiedCoreSolution.Count == 0)
        {
            result.status = CertificationStatus.Error;
            result.message = "Certification has no solution.";
            return result;
        }

        result.replaySuccess = ReplaySolutionInternal(data, data.certifiedCoreSolution, out string msg);
        if (!result.replaySuccess)
        {
            result.status = CertificationStatus.ReplayFailed;
            result.message = $"Certified solution no longer replays successfully: {msg}";
            return result;
        }

        result.status = CertificationStatus.Valid;
        result.fingerprint = currentFP;
        result.message = "Existing certification is valid.";
        return result;
    }

    /// <summary>
    /// Write a successful certification result to a LevelData asset.
    /// Call only after Certify returns Valid.
    /// </summary>
    public static void WriteCertification(LevelData data, CertificationResult result)
    {
        if (result.status != CertificationStatus.Valid || !result.replaySuccess || result.solution == null || result.solution.Count == 0)
        {
            Debug.LogError("Cannot write certification: result is not a valid, replayed full certification with a solution.");
            return;
        }
        
        string currentFingerprint = LevelGameplayFingerprint.Compute(data);
        if (currentFingerprint != result.fingerprint)
        {
            Debug.LogError("Cannot write certification: LevelData has been modified since it was certified.");
            return;
        }

        Undo.RecordObject(data, "Certify Level");
        
        // Update solution first, so it is included in the new fingerprint calculation
        data.certifiedCoreSolution = new List<PureGridDirection>(result.solution);

        string newFingerprint = LevelGameplayFingerprint.Compute(data);
        data.certifiedGameplayFingerprint = newFingerprint;
        data.certifiedRulesVersion = LevelGameplayFingerprint.CurrentRulesVersion;
        data.status = LevelStatus.Ready;
        
        EditorUtility.SetDirty(data);
    }

    // ========================================================================
    // Internal
    // ========================================================================

    private static bool ReplaySolutionInternal(LevelData data, List<PureGridDirection> solution, out string message)
    {
        if (!PureGameplaySimulator.TryCreate(data, out var sim, out var createErrors))
        {
            message = $"Simulator creation failed: {string.Join(", ", createErrors)}";
            return false;
        }

        for (int i = 0; i < solution.Count; i++)
        {
            PureMoveResult move = sim.TryAdvance(solution[i]);
            if (!move.accepted)
            {
                message = $"Decision {i} ({solution[i]}) rejected: {move.message}";
                return false;
            }
            if (sim.IsGameOver)
            {
                message = $"Game over at decision {i} ({solution[i]})";
                return false;
            }
            if (sim.IsComplete)
            {
                message = $"Completed at decision {i}.";
                return true;
            }
        }

        if (sim.IsComplete)
        {
            message = "Completed.";
            return true;
        }

        message = $"Solution exhausted after {solution.Count} decisions without reaching completion.";
        return false;
    }

    public static void RecertifyAllCatalogLevelsBatch()
    {
        LevelCatalog catalog = AssetDatabase.LoadAssetAtPath<LevelCatalog>("Assets/Scripts/LevelCatalog.asset");
        if (catalog == null || catalog.levels == null || catalog.levels.Count == 0)
            throw new System.InvalidOperationException("LevelCatalog.asset not found or empty.");

        int passed = 0;
        var failures = new List<string>();
        foreach (LevelData level in catalog.levels)
        {
            if (level == null) continue;
            CertificationResult res = Certify(level, 200000);
            if (res.status != CertificationStatus.Valid)
            {
                string errDetail = res.validationErrors != null && res.validationErrors.Count > 0
                    ? " | " + string.Join("; ", res.validationErrors)
                    : string.Empty;
                failures.Add($"Level {level.levelNumber} ({level.name}): {res.status} - {res.message}{errDetail}");
                Debug.LogError($"[Recertify] FAIL {level.name}: {res.status} - {res.message}{errDetail}");
                continue;
            }

            WriteCertification(level, res);
            passed++;
            Debug.Log($"[Recertify] PASS {level.name}: {res.solution.Count} decisions, {res.visitedStates} states, {res.elapsedMs}ms");
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        SolverBenchmarkWindow.ExportReportsOnlyBatch();

        if (failures.Count > 0)
            throw new System.Exception($"Recertification failed for {failures.Count} level(s):\n{string.Join("\n", failures)}");

        Debug.Log($"[Recertify] All {passed} catalog levels certified under rules v{LevelGameplayFingerprint.CurrentRulesVersion} and benchmark exported.");
    }
}
