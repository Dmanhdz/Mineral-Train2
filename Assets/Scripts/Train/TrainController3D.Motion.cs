
using System;
using System.Collections.Generic;
using UnityEngine;

// Grid events continue to use the logical root. Renderer, SAT and Undo share the physical pose.
public partial class TrainController3D
{
    private const string MotionBuildId = "2026-10-12-bounded-forecast-sweep-v3";
    private System.Collections.Generic.Dictionary<int, float> _tempTrims = new System.Collections.Generic.Dictionary<int, float>();
    private float[] _scratchProposedD = new float[16];
    private float[] _scratchMaxAllowedD = new float[16];
    private float[] _scratchFollowerCurveLimits = new float[16];
    private float _routeOriginD, _historyLengthD, _headPathD;
    private bool _pathKeyValid, _previewValid, _idleSettlingComplete;
    private bool _isBranchCommitted;
    private Vector3 _committedTargetPosition, _committedNextDirection;
    private int _pathKeyCount;
    private Vector3 _pathKeyFirst, _pathKeyLast, _pathKeyTarget, _pathKeyPreview, _previewPoint;
    private readonly List<Vector3> _pathPoints = new List<Vector3>();
    private readonly List<Vector3> _lookaheadPoints = new List<Vector3>();
    private readonly List<Vector3> _pathKeyLookahead = new List<Vector3>();
    private readonly List<Vector3> _virtualPointsScratch = new List<Vector3>(32);
    private readonly List<List<TrackGeometry.PathSegment>> _cachedVirtualPaths = new List<List<TrackGeometry.PathSegment>>(4);
    private int _virtualCacheTick = -1, _virtualCacheTrailCount = -1, _virtualCacheDropped = -1;
    private float _virtualCacheHeadPolyD = float.NaN;
    private Vector3 _virtualCacheTarget, _virtualCacheTrailFirst, _virtualCacheCommittedDir;
    private bool _virtualCacheCommitted;
    private System.Collections.Generic.Dictionary<int, float> _pendingCornerTrims = new System.Collections.Generic.Dictionary<int, float>();
    private Transform _headVisualRoot;
    private Vector3 _headVisualPosition, _headRenderOffset, _headOffsetVelocity;
    private Quaternion _headVisualRotation;
    private float _headTurnBlendRemaining;
    private bool _visualInitialized, _blockedMotionReported;
    private WagonPlan[] _motionPlans = Array.Empty<WagonPlan>();
        private readonly Dictionary<Transform, Footprint> _footprints = new Dictionary<Transform, Footprint>();
    private readonly Dictionary<Vector3, Queue<float>> _boomerangAddresses = new Dictionary<Vector3, Queue<float>>();
    private readonly List<Transform> _deadWagonKeys = new List<Transform>();
    private int _lastCleanupFrame = -1;
    private int _headStallFrames;
    private float _headStallAccumulatedTime;
    private bool _isHeadStallEpisodeActive;
    private string _pendingSatRejectLog;
    private int _lastStallFrame = -1;
    private Vector3 _headStallStartPosition;

    private struct Footprint
    {
        public Vector2 extents;
        public Vector3 center;
    }

    private float CornerRadius => Mathf.Clamp(cornerRadiusRatio, 0.1f, 0.45f) * Mathf.Max(gridSize, 0.1f);
    private Vector3 HeadVisualPosition => _visualInitialized ? _headVisualPosition : transform.position;
    private float BaseGap(bool head) => Mathf.Max(0.01f, (head ? headToFirstDistance : wagonToWagonDistance) * gridSize);

    private static Quaternion FlatRotation(Vector3 tangent)
    {
        tangent.y = 0f;
        return tangent.sqrMagnitude > 0.000001f ? Quaternion.LookRotation(tangent.normalized, Vector3.up) : Quaternion.identity;
    }

    private void InitializeMotionVisual()
    {
        if (_visualInitialized) return;
        // Wrapper preserves all authored model offsets and scales. No prefab mutation.
        var children = new List<Transform>();
        foreach (Transform child in transform)
            if (child.GetComponentInChildren<Renderer>(true) != null) children.Add(child);
        if (children.Count > 0)
        {
            _headVisualRoot = new GameObject("LocomotiveMotionVisual").transform;
            _headVisualRoot.SetParent(transform, false);
            foreach (Transform child in children) child.SetParent(_headVisualRoot, true);
        }
        _headVisualPosition = transform.position;
        _headVisualRotation = transform.rotation;
        _visualInitialized = true;
    }

    private void SyncVisualToLogicalHead()
    {
        InitializeMotionVisual();
        _headVisualPosition = transform.position;
        _headVisualRotation = transform.rotation;
        _headRenderOffset = _headOffsetVelocity = Vector3.zero;
        _headTurnBlendRemaining = 0f;
        ApplyHeadVisual(_headVisualPosition, _headVisualRotation);
    }

    private void ApplyHeadVisual(Vector3 position, Quaternion rotation)
    {
        _headVisualPosition = position;
        _headVisualRotation = rotation;
        if (_headVisualRoot != null)
        {
            _headVisualRoot.position = position;
            _headVisualRoot.rotation = rotation;
        }
    }

    private void ResetRouteAfterTeleport()
    {
        ClearTrainPresentation();
        _routeOriginD = _historyLengthD = _headPathD = 0f;
        _lastCommittedHeadD = 0f;
        _consistSpeed = 0f;
        _lastAcceptedStepDt = 0f;
        _lastCommittedFollowerCurveLimit = 0f;
        _lastCommittedMaxAvoidableExcess = 0f;
        _smoothedAvoidableExcess = 0f;
        _hasCommittedIncomingRoute = false;
        _hasInitialTurnCurve = _initialChoiceFacingCaptured = false;
        _headStallFrames = 0;
        _headStallAccumulatedTime = 0f;
        _isHeadStallEpisodeActive = false;
				_hasDumpedStallThisEpisode = false;
        _pendingSatRejectLog = null;
        _pathKeyValid = false;
        _isBranchCommitted = false;
        _wagonCurrentDistances.Clear();
        _wagonLastVelocity.Clear();
        _wagonLastDt.Clear();
        _wagonLastVelocityFrame.Clear();
        _evalFollowerPrevV = -1f;
        _evalFollowerPrevDt = -1f;
        _evalHasLeaderContext = false;
        _evalLeaderS = _evalFollowerTargetSpeed = -1f;
        _evalPrecomputedFollowerCurveLimit = -1f;
        _idleSettlingComplete = false;
        SyncVisualToLogicalHead();
    }

    private void UpdatePathSegments()
    {
        InitializeMotionVisual();
        if (_gridTrail.Count == 0) _gridTrail.Add(transform.position);
        Vector3 preview = targetPosition;
        bool hasPreview = false;
        _lookaheadPoints.Clear();
        Vector3 incoming = targetPosition - _gridTrail[0];
        incoming.y = 0f;
        if (incoming.sqrMagnitude > 0.0001f && gridNavigator != null)
        {
            incoming.Normalize();

            float targetD = _routeOriginD + _historyLengthD + Vector3.Distance(_gridTrail[0], targetPosition);
            bool headInCorner = _headPathD > (targetD - CornerRadius - 0.01f);

            System.Collections.Generic.List<Vector3> choices = GetValidDirections(targetPosition);
            choices.RemoveAll(d => Vector3.Dot(d, incoming) < -0.9f);
            Vector3 next = Vector3.zero;
            if (gridNavigator.IsBridge(targetPosition) && choices.Contains(incoming)) next = incoming;
            else if (choices.Count == 1) next = choices[0];
            else if (hasBufferedInput && choices.Contains(bufferedDirection) &&
                     !IsBlockedCorridorChoice(targetPosition, bufferedDirection, choices)) next = bufferedDirection;

            if (headInCorner)
            {
                if (!_isBranchCommitted || Vector3.Distance(_committedTargetPosition, targetPosition) > 0.001f)
                {
                    if (next.sqrMagnitude > 0.5f)
                    {
                        _isBranchCommitted = true;
                        _committedTargetPosition = targetPosition;
                        _committedNextDirection = next;
                    }
                }

                if (_isBranchCommitted)
                {
                    next = _committedNextDirection;
                }
            }
            else
            {
                _isBranchCommitted = false;
            }

            if (next.sqrMagnitude > 0.5f)
            {
                preview = gridNavigator.CalculateNextTarget(targetPosition, next, pathTrainY, bridgeTrainY);
                if (Vector3.Distance(preview, targetPosition) > 0.0001f)
                {
                    hasPreview = true;
                    _lookaheadPoints.Add(preview);
                    bool bufferedAvailable = hasBufferedInput && next != bufferedDirection;
                    Vector3 laDir = next;
                    for (int laStep = 1; laStep < 4; laStep++)
                    {
                        Vector3 laOrigin = _lookaheadPoints[_lookaheadPoints.Count - 1];
                        List<Vector3> laChoices = GetValidDirections(laOrigin);
                        laChoices.RemoveAll(d => Vector3.Dot(d, laDir) < -0.9f);
                        Vector3 laNext = Vector3.zero;
                        if (gridNavigator.IsBridge(laOrigin) && laChoices.Contains(laDir)) laNext = laDir;
                        else if (laChoices.Count == 1)
                        {
                            laNext = laChoices[0];
                            if (bufferedAvailable && laNext == bufferedDirection) bufferedAvailable = false;
                        }
                        else if (bufferedAvailable && laChoices.Contains(bufferedDirection) &&
                                 !IsBlockedCorridorChoice(laOrigin, bufferedDirection, laChoices))
                        {
                            laNext = bufferedDirection;
                            bufferedAvailable = false;
                        }
                        if (laNext.sqrMagnitude < 0.5f) break;
                        Vector3 laPoint = gridNavigator.CalculateNextTarget(laOrigin, laNext, pathTrainY, bridgeTrainY);
                        if (Vector3.Distance(laPoint, laOrigin) < 0.0001f || Vector3.Distance(laPoint, targetPosition) < 0.0001f) break;
                        bool repeated = false;
                        for (int k = 0; k < _lookaheadPoints.Count; k++)
                        {
                            if (Vector3.Distance(laPoint, _lookaheadPoints[k]) < 0.0001f) { repeated = true; break; }
                        }
                        if (repeated) break;
                        _lookaheadPoints.Add(laPoint);
                        laDir = laNext;
                    }
                }
            }
        }
        if (incoming.sqrMagnitude <= 0.0001f && _previewValid && targetPosition == _pathKeyTarget)
        {
            hasPreview = true;
            preview = _previewPoint;
            _lookaheadPoints.Add(preview);
        }
        bool lookaheadMatch = _pathKeyLookahead.Count == _lookaheadPoints.Count;
        for (int k = 0; lookaheadMatch && k < _lookaheadPoints.Count; k++)
        {
            if (Vector3.Distance(_pathKeyLookahead[k], _lookaheadPoints[k]) > 0.00001f) lookaheadMatch = false;
        }
        bool changed = !_pathKeyValid || _pathKeyCount != _gridTrail.Count ||
            _pathKeyFirst != _gridTrail[0] || _pathKeyLast != _gridTrail[_gridTrail.Count - 1] ||
            _pathKeyTarget != targetPosition || _pathKeyPreview != preview || !lookaheadMatch;
        if (changed)
        {
            _pathPoints.Clear();
            _historyLengthD = 0f;
            for (int i = _gridTrail.Count - 1; i >= 0; i--)
            {
                _pathPoints.Add(_gridTrail[i]);
                if (i > 0) _historyLengthD += Vector3.Distance(_gridTrail[i], _gridTrail[i - 1]);
            }
            if (Vector3.Distance(_pathPoints[_pathPoints.Count - 1], targetPosition) > 0.00001f)
                _pathPoints.Add(targetPosition);
            for (int k = 0; k < _lookaheadPoints.Count; k++) _pathPoints.Add(_lookaheadPoints[k]);
            if (_pathPoints.Count == 1)
            {
                Vector3 forward = currentDirection.sqrMagnitude > 0.5f ? currentDirection : transform.forward;
                _pathPoints.Add(transform.position + forward.normalized * Mathf.Max(gridSize, 0.1f));
            }
            _pendingCornerTrims.Clear();
            foreach (var kvp in _cornerTrims) _pendingCornerTrims.Add(kvp.Key, kvp.Value);
            _currentPathSegments = TrackGeometry.BuildPath(_pathPoints, CornerRadius, _headPathD - _routeOriginD, _pendingCornerTrims, _pointsDropped, false);
            RetainInitialTurnCurve();
            _previewValid = hasPreview;
            _previewPoint = preview;
            _pathKeyCount = _gridTrail.Count;
            _pathKeyFirst = _gridTrail[0];
            _pathKeyLast = _gridTrail[_gridTrail.Count - 1];
            _pathKeyTarget = targetPosition;
            _pathKeyPreview = preview;
            _pathKeyLookahead.Clear();
            _pathKeyLookahead.AddRange(_lookaheadPoints);
            _pathKeyValid = true;
        }
        _headPathD = _routeOriginD + _historyLengthD + Vector3.Distance(_gridTrail[0], transform.position);
        if (changed)
        {
            _idleSettlingComplete = false;
            EvaluateRouteD(_headPathD, out Vector3 desired, out Vector3 tangent);
            // Replanning affects the head only; stable D addresses keep older wagons in place.
            _headRenderOffset = _headVisualPosition - desired;
            _headOffsetVelocity = Vector3.zero;
            if (_headRenderOffset.sqrMagnitude > 0.000001f ||
                Quaternion.Angle(_headVisualRotation, FlatRotation(tangent)) > 0.5f)
                _headTurnBlendRemaining = 0.12f;
        }
    }

    private float RouteDToS(float d) => TrackGeometry.PolylineDistanceToArcLength(_currentPathSegments, d - _routeOriginD);
    private float RouteSToD(float s) => _routeOriginD + TrackGeometry.ArcLengthToPolylineDistance(_currentPathSegments, s);

    private void EvaluateRouteD(float d, out Vector3 position, out Vector3 tangent)
    {
        TrackGeometry.EvaluateAtArcLength(_currentPathSegments, RouteDToS(d), out position, out tangent);
    }

    // Compatibility for callers that ask for a distance behind the head.
    private Vector3 GetPositionOnTrail(float distance, out bool isExtrapolated)
    {
        UpdatePathSegments();
        float s = RouteDToS(_headPathD) - distance;
        isExtrapolated = s < 0f;
        TrackGeometry.EvaluateAtArcLength(_currentPathSegments, s, out Vector3 p, out _);
        return p;
    }

    private Vector3 GetSmoothPositionOnTrail(float distance, float radius, out bool isExtrapolated)
        => GetPositionOnTrail(distance, out isExtrapolated);
    private Vector3 GetSmoothPositionOnTrail(float distance, float radius = 0.25f)
        => GetPositionOnTrail(distance, out _);
    private Vector3 GetSmoothTangent(float distance, float halfLen)
    {
        UpdatePathSegments();
        TrackGeometry.EvaluateAtArcLength(_currentPathSegments, RouteDToS(_headPathD) - distance, out _, out Vector3 tangent);
        return tangent;
    }

    private Footprint GetFootprint(Transform member, bool isHead)
    {
        Transform root = member == transform && _headVisualRoot != null ? _headVisualRoot : member;
        if (root == null) return new Footprint { extents = isHead ? new Vector2(0.41f, 0.45f) : new Vector2(0.41f, 0.40f) };
        if (_footprints.TryGetValue(root, out Footprint cached)) return cached;
        
        Vector3 tempScale = root.localScale;
        bool isTunnel = _tunnelWagons.TryGetValue(root, out var tws);
        
        try
        {
            if (isTunnel) root.localScale = tws.originalScale;
            
            Vector3 right = root.rotation * Vector3.right, forward = root.rotation * Vector3.forward;
            Vector2 min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            Vector2 max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            bool found = false;
            foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                Renderer renderer = filter.GetComponent<Renderer>();
                if (filter.sharedMesh == null || renderer == null || !renderer.enabled) continue;
                if (TrainDecoration3D.IsDecorative(filter.transform, root)) continue;
                bool visible = true;
                for (Transform ancestor = filter.transform; ancestor != null && ancestor != root; ancestor = ancestor.parent)
                    if (!ancestor.gameObject.activeSelf) { visible = false; break; }
                if (!visible) continue;
                Bounds b = filter.sharedMesh.bounds;
                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 local = b.center + Vector3.Scale(b.extents,
                        new Vector3((corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f));
                    Vector3 delta = filter.transform.TransformPoint(local) - root.position;
                    Vector2 projected = new Vector2(Vector3.Dot(delta, right), Vector3.Dot(delta, forward));
                    min = Vector2.Min(min, projected);
                    max = Vector2.Max(max, projected);
                    found = true;
                }
            }
            found = found && (max - min).sqrMagnitude > 0.0001f;
            if (!found && !isHead && bodySegmentPrefab != null && root != bodySegmentPrefab.transform)
                return GetFootprint(bodySegmentPrefab.transform, false);
                
            cached = found ? new Footprint { extents = (max - min) * 0.5f, center = new Vector3((max.x + min.x) * 0.5f, 0f, (max.y + min.y) * 0.5f) }
                : new Footprint { extents = isHead ? new Vector2(0.41f, 0.45f) : new Vector2(0.41f, 0.40f) };
                
            if (cached.extents.sqrMagnitude > 0.0001f) _footprints[root] = cached;
            return cached;
        }
        finally
        {
            root.localScale = tempScale;
        }
    }
    
    private Vector2 GetWagonExtents(Transform member, bool isHead) => GetFootprint(member, isHead).extents;
    private Vector3 FootprintCenter(Transform member, Vector3 pos, Quaternion rot)
        => pos + rot * GetFootprint(member, member == transform).center;

    private static bool AxisOverlaps(Vector2 delta, Vector2 axis, Vector2 fa, Vector2 ra, Vector2 ea,
        Vector2 fb, Vector2 rb, Vector2 eb)
    {
        float a = ea.y * Mathf.Abs(Vector2.Dot(fa, axis)) + ea.x * Mathf.Abs(Vector2.Dot(ra, axis));
        float b = eb.y * Mathf.Abs(Vector2.Dot(fb, axis)) + eb.x * Mathf.Abs(Vector2.Dot(rb, axis));
        return Mathf.Abs(Vector2.Dot(delta, axis)) <= a + b;
    }

    private bool CheckOBBIntersection(Vector3 a, Quaternion qa, Vector2 ea, Vector3 b, Quaternion qb, Vector2 eb)
    {
        Vector3 af = qa * Vector3.forward, ar = qa * Vector3.right, bf = qb * Vector3.forward, br = qb * Vector3.right;
        Vector2 fa = new Vector2(af.x, af.z).normalized, ra = new Vector2(ar.x, ar.z).normalized;
        Vector2 fb = new Vector2(bf.x, bf.z).normalized, rb = new Vector2(br.x, br.z).normalized;
        Vector2 delta = new Vector2(a.x - b.x, a.z - b.z);
        return AxisOverlaps(delta, fa, fa, ra, ea, fb, rb, eb) &&
            AxisOverlaps(delta, ra, fa, ra, ea, fb, rb, eb) &&
            AxisOverlaps(delta, fb, fa, ra, ea, fb, rb, eb) &&
            AxisOverlaps(delta, rb, fa, ra, ea, fb, rb, eb);
    }

    private bool TryFindSafeDistance(System.Collections.Generic.List<TrackGeometry.PathSegment> path, float leaderS, Vector3 leaderPos, Quaternion leaderRot,
        Vector2 leaderExtents, Vector2 myExtents, float baseGap, out float safeS, Vector3 centerOffset = default(Vector3))
    {
        Vector2 pad = Vector2.one * couplingClearance;
        float previous = leaderS;
        float s = leaderS - Mathf.Max(0.01f, baseGap);
        safeS = s;
        for (int step = 0; step < 80; step++)
        {
            Vector3 p; Quaternion q; EvaluatePhysicalPoseAtS(path, s, out p, out q);
            if (!CheckOBBIntersection(leaderPos, leaderRot, leaderExtents + pad, p + q * centerOffset, q, myExtents + pad))
            {
                if (step == 0) { safeS = s; return true; }
                float safe = s, unsafeS = previous;
                for (int j = 0; j < 12 && unsafeS - safe > 0.0001f; j++)
                {
                    float mid = (safe + unsafeS) * 0.5f;
                    EvaluatePhysicalPoseAtS(path, mid, out p, out q);
                    if (CheckOBBIntersection(leaderPos, leaderRot, leaderExtents + pad, p + q * centerOffset, q, myExtents + pad))
                        unsafeS = mid;
                    else safe = mid;
                }
                safeS = UnityEngine.Mathf.Max(s, safe - 0.0005f);
                return true;
            }
            previous = s;
            s -= 0.025f * Mathf.Max(gridSize, 0.1f);
        }
        return false;
    }

    private float AnticipatedTarget(float leaderS, Vector3 leaderPos, Quaternion leaderRot,
        Transform leader, Transform follower, bool first, out bool success)
    {
        Footprint my = GetFootprint(follower, false);
        Vector2 le = GetWagonExtents(leader, first);
        return AnticipatedTargetForFootprint(leaderS, leaderPos, leaderRot, leader, le, my, out success);
    }

    // FORECAST_SCRATCH_BEGIN
    private const float MotionAngularRateLimit = 1140f;
    // Trial feedback only: never published as committed movement state.
    private float _headAngularRetryScale = 1f;
    private static readonly float[] s_headSampleOffsets = new float[] { 0f, 0.02f, 0.04f, 0.06f, 0.08f, 0.11f, 0.15f, 0.20f, 0.26f, 0.33f, 0.42f, 0.53f, 0.66f, 0.80f, 0.95f, 1.12f, 1.30f };
    private float _lastAcceptedStepDt;
    private float _lastCommittedFollowerCurveLimit;
    private float _lastCommittedMaxAvoidableExcess;
    private float _smoothedAvoidableExcess;
    private readonly Dictionary<Transform, float> _wagonLastVelocity = new Dictionary<Transform, float>();
    private readonly Dictionary<Transform, float> _wagonLastDt = new Dictionary<Transform, float>();
    private readonly Dictionary<Transform, int> _wagonLastVelocityFrame = new Dictionary<Transform, int>();
    private int _motionTickId;
    private readonly Dictionary<Transform, float> _trialWagonVelocity = new Dictionary<Transform, float>();
    private readonly Dictionary<Transform, float> _trialWagonDt = new Dictionary<Transform, float>();
    private float _evalFollowerPrevV = -1f;
    private float _evalFollowerPrevDt = -1f;
    private float _evalFollowerTargetSpeed = -1f;
    private float _evalLeaderS = -1f;
    private float _evalPrecomputedFollowerCurveLimit = -1f;
    private bool _evalHasLeaderContext;
    private bool _hasCommittedIncomingRoute, _hasInitialTurnCurve, _initialChoiceFacingCaptured;
    private Vector3 _initialChoiceFacing;
    private TrackGeometry.PathSegment _initialTurnCurve;
    private float _initialTurnStartD;

    private bool HasIncomingMotion()
    {
        if (_hasCommittedIncomingRoute || _gridTrail.Count > 1) return true;
        if (_gridTrail.Count == 0) return false;
        Vector3 delta = transform.position - _gridTrail[0];
        delta.y = 0f;
        return delta.sqrMagnitude > 0.000001f;
    }

    private bool IsFullyHiddenForInitialHeading(Transform member)
    {
        return _tunnelWagons.TryGetValue(member, out TunnelWagonState state) && state.emergenceProgress <= 0f;
    }

    private bool IsInputTargetOccupied(Vector3 input)
    {
        Vector3 target = gridNavigator.CalculateNextTarget(transform.position, input, pathTrainY, bridgeTrainY);
        Quaternion rotation = FlatRotation(input);
        Vector2 pad = Vector2.one * couplingClearance;
        Footprint head = GetFootprint(transform, true);
        Vector3 center = target + rotation * head.center;
        foreach (Transform body in _bodySegments)
        {
            if (body == null || IsFullyHiddenForInitialHeading(body) || Mathf.Abs(target.y - body.position.y) > 0.2f) continue;
            Footprint bounds = GetFootprint(body, false);
            if (CheckOBBIntersection(center, rotation, head.extents + pad,
                body.position + body.rotation * bounds.center, body.rotation, bounds.extents + pad)) return true;
        }
        return false;
    }

    private static Vector3 CardinalHeading(Vector3 direction)
    {
        if (direction.sqrMagnitude < 0.5f) return Vector3.zero;
        return Mathf.Abs(direction.x) > Mathf.Abs(direction.z) ? Vector3.right * Mathf.Sign(direction.x) : Vector3.forward * Mathf.Sign(direction.z);
    }

    private bool TryPrepareInitialTurn(Vector3 input, out TrackGeometry.PathSegment curve, out bool needed)
    {
        curve = default;
        float angle = PhysicalYawAngle(_headVisualRotation, FlatRotation(input));
        needed = angle > 0.0001f;
        if (!needed) return true;
        if (gridNavigator == null || gridNavigator.Grid == null) return false;

        bool canFreeStartSnap = !HasIncomingMotion() && _bodySegments.Count == 0 && GetValidDirections(transform.position).Contains(CardinalHeading(input));
        Vector3 forwardDir = CardinalHeading(_headVisualRotation * Vector3.forward);
        bool facingIntoWall = !GetValidDirections(transform.position).Contains(forwardDir);

        if (!facingIntoWall && angle <= 90.01f)
        {
            Vector3 target = gridNavigator.CalculateNextTarget(transform.position, input, pathTrainY, bridgeTrainY);
            float distance = Vector3.Distance(transform.position, target);
            float span = Mathf.Min(CornerRadius, distance * 0.45f);
            if (span <= 0.0001f) return false;
            Vector3 outgoing = (target - transform.position).normalized;
            curve = new TrackGeometry.PathSegment {
                isBezier = true, p0 = transform.position, p1 = transform.position + outgoing * span,
                v1 = transform.position + (_headVisualRotation * Vector3.forward) * (span * 0.5f),
                v2 = transform.position + outgoing * (span * 0.5f), polyDStart = 0f, polyDEnd = span,
                bezierLUT = new float[201]
            };
            Footprint head = GetFootprint(transform, true);
            Vector2 padded = head.extents + Vector2.one * (couplingClearance + Vector3.Distance(_headRenderOffset, Vector3.zero));
            // Bounded route search, not a clearance relaxation: a fixed handle can
            // graze a wall on a smaller tile even though another curve fits. Reuse
            // the LUT and certify each candidate with the same sweep oracle.
            for (int candidate = 0; candidate < 9; candidate++)
            {
                curve.v1 = curve.p0 + (_headVisualRotation * Vector3.forward) * (span * (0.5f + 0.0625f * candidate));
                Vector3 previous = curve.p0;
                for (int i = 1; i <= 200; i++)
                {
                    Vector3 point = ForecastBezierPoint(curve, i / 200f);
                    curve.bezierLUT[i] = curve.bezierLUT[i - 1] + Vector3.Distance(previous, point);
                    previous = point;
                }
                curve.arcSEnd = curve.bezierLUT[200];
                bool safe = IsInitialTurnCorridorSafe(curve, head.center, padded);
                float minY = Mathf.Min(Mathf.Min(curve.p0.y, curve.p1.y), Mathf.Min(curve.v1.y, curve.v2.y));
                float maxY = Mathf.Max(Mathf.Max(curve.p0.y, curve.p1.y), Mathf.Max(curve.v1.y, curve.v2.y));
                foreach (Transform body in _bodySegments)
                {
                    if (!safe) break;
                    if (body == null || IsFullyHiddenForInitialHeading(body) || body.position.y < minY - 0.2f || body.position.y > maxY + 0.2f) continue;
                    Footprint bounds = GetFootprint(body, false);
                    int remaining = 512;
                    safe = IsForecastSweepSafe(curve, 0f, 1f, head.center, padded,
                        body.position + body.rotation * bounds.center, body.rotation, bounds.extents + Vector2.one * couplingClearance, 0, ref remaining);
                }
                if (safe) return true;
            }
        }

        if (canFreeStartSnap)
        {
            Quaternion targetRot = FlatRotation(input);
            transform.rotation = targetRot;
            ApplyHeadVisual(transform.position, targetRot);
            needed = false;
            curve = default;
            return true;
        }
        return false;
    }

    private bool IsInitialTurnCorridorSafe(TrackGeometry.PathSegment curve, Vector3 offset, Vector2 extents)
    {
        var grid = gridNavigator.Grid;
        float radius = (float)Math.Sqrt(extents.x * extents.x + extents.y * extents.y) + Vector3.Distance(offset, Vector3.zero);
        Vector3 low = new Vector3(Mathf.Min(Mathf.Min(curve.p0.x, curve.p1.x), Mathf.Min(curve.v1.x, curve.v2.x)) - radius, 0f,
            Mathf.Min(Mathf.Min(curve.p0.z, curve.p1.z), Mathf.Min(curve.v1.z, curve.v2.z)) - radius);
        Vector3 high = new Vector3(Mathf.Max(Mathf.Max(curve.p0.x, curve.p1.x), Mathf.Max(curve.v1.x, curve.v2.x)) + radius, 0f,
            Mathf.Max(Mathf.Max(curve.p0.z, curve.p1.z), Mathf.Max(curve.v1.z, curve.v2.z)) + radius);
        var a = grid.WorldToCell(low); var b = grid.WorldToCell(high);
        int minX = Math.Min(a.x, b.x), maxX = Math.Max(a.x, b.x), minZ = Math.Min(a.y, b.y), maxZ = Math.Max(a.y, b.y);
        if ((maxX - minX + 1) * (maxZ - minZ + 1) > 64) return false;
        for (int x = minX; x <= maxX; x++) for (int z = minZ; z <= maxZ; z++)
        {
            var cell = a; cell.x = x; cell.y = z;
            if (grid.IsTrack(cell)) continue;
            int remaining = 512;
            if (!IsForecastSweepSafe(curve, 0f, 1f, offset, extents, grid.CellToWorld(cell), Quaternion.identity,
                Vector2.one * (grid.TileSize * 0.5f), 0, ref remaining)) return false;
        }
        return true;
    }

    private void RetainInitialTurnCurve()
    {
        if (!_hasInitialTurnCurve) return;
        float start = _initialTurnStartD - _routeOriginD;
        if (start + _initialTurnCurve.polyDEnd <= 0f) { _hasInitialTurnCurve = false; return; }
        InsertInitialTurnCurve(_currentPathSegments, _initialTurnCurve, start);
    }

    private static void InsertInitialTurnCurve(List<TrackGeometry.PathSegment> path, TrackGeometry.PathSegment initial, float start)
    {
        float end = start + initial.polyDEnd;
        for (int i = 0; i < path.Count; i++)
        {
            var old = path[i];
            if (old.isArc || old.isBezier || Mathf.Abs(old.polyDStart - start) > 0.0001f || old.polyDEnd < end - 0.0001f) continue;
            var curve = initial;
            curve.polyDStart = start; curve.polyDEnd = end;
            curve.arcSStart = old.arcSStart; curve.arcSEnd = curve.arcSStart + curve.bezierLUT[200];
            float delta = curve.bezierLUT[200] - (end - start);
            for (int j = i + 1; j < path.Count; j++)
            {
                var next = path[j]; next.arcSStart += delta; next.arcSEnd += delta; path[j] = next;
            }
            path[i] = curve;
            if (old.polyDEnd > end + 0.00001f)
                path.Insert(i + 1, new TrackGeometry.PathSegment { p0 = curve.p1, p1 = old.p1,
                    polyDStart = end, polyDEnd = old.polyDEnd, arcSStart = curve.arcSEnd, arcSEnd = old.arcSEnd + delta });
            return;
        }
        // Missing occurrence is not permission to silently replace the curve.
        throw new InvalidOperationException("Retained initial turn is missing its committed route interval.");
    }

    private static float SignedYawDelta(float from, float to)
    {
        float delta = (to - from) % 360f;
        if (delta > 180f) delta -= 360f;
        if (delta < -180f) delta += 360f;
        return delta;
    }

    private static float PhysicalYawAngle(Quaternion a, Quaternion b)
    {
        // All motion poses are planar. Unlike Quaternion.Angle's near-equal
        // quaternion shortcut, this does not round a small real yaw to zero.
        return Mathf.Abs(SignedYawDelta(a.eulerAngles.y, b.eulerAngles.y));
    }

    private static Quaternion ClampSegmentRotation(Quaternion rawRot, TrackGeometry.PathSegment segment)
    {
        if (!segment.isBezier) return rawRot;
        // Use the cubic's own endpoint derivatives. This also works for a
        // speculative segment without consulting the live route or its S origin.
        float incoming = FlatRotation(segment.v1 - segment.p0).eulerAngles.y;
        float outgoing = FlatRotation(segment.p1 - segment.v2).eulerAngles.y;
        float turn = SignedYawDelta(incoming, outgoing);
        float heading = SignedYawDelta(incoming, rawRot.eulerAngles.y);
        if (turn < -0.1f) heading = Mathf.Clamp(heading, turn, 0f);
        else if (turn > 0.1f) heading = Mathf.Clamp(heading, 0f, turn);
        return Quaternion.AngleAxis(incoming + heading, Vector3.up);
    }

    private static float PhysicalSweepAngleBound(TrackGeometry.PathSegment segment,
        Quaternion rawReference, float rawBound, out Quaternion physicalReference)
    {
        physicalReference = ClampSegmentRotation(rawReference, segment);
        if (!segment.isBezier) return rawBound;
        float incoming = FlatRotation(segment.v1 - segment.p0).eulerAngles.y;
        float relative = SignedYawDelta(incoming, rawReference.eulerAngles.y);
        // Crossing the yaw unwrap cut invalidates an ordered scalar interval.
        // Retain the full rotation bound until subdivision resolves it.
        if (rawBound >= 180f || Mathf.Abs(relative) + rawBound >= 179.9f) return 180f;
        // The tangent-control cone bounds every raw yaw in this interval.
        // Projection onto the fixed incoming/outgoing yaw interval is monotone
        // and non-expansive, so its two projected endpoints bound ALL physical
        // rotations, not just sampled poses. Include rounding in the envelope.
        Quaternion low = ClampSegmentRotation(Quaternion.AngleAxis(rawReference.eulerAngles.y - rawBound, Vector3.up), segment);
        Quaternion high = ClampSegmentRotation(Quaternion.AngleAxis(rawReference.eulerAngles.y + rawBound, Vector3.up), segment);
        return Mathf.Min(180f, Mathf.Max(PhysicalYawAngle(physicalReference, low),
            PhysicalYawAngle(physicalReference, high)) + 0.0001f);
    }

    Quaternion ClampCornerRotation(Quaternion rawRot, float s, System.Collections.Generic.List<TrackGeometry.PathSegment> path = null)
    {
        System.Collections.Generic.List<TrackGeometry.PathSegment> segments = path ?? _currentPathSegments;
        if (segments == null || segments.Count == 0) return rawRot;
        for (int k = 0; k < segments.Count; k++)
        {
            TrackGeometry.PathSegment seg = segments[k];
            if (seg.isBezier && s >= seg.arcSStart - 0.001f && s <= seg.arcSEnd + 0.001f)
            {
                return ClampSegmentRotation(rawRot, seg);
            }
        }
        return rawRot;
    }

    private void EvaluatePhysicalPoseAtS(System.Collections.Generic.List<TrackGeometry.PathSegment> path, float s, out Vector3 pos, out Quaternion rot)
    {
        TrackGeometry.EvaluateAtArcLengthWithSegment(path, s, out pos, out Vector3 tangent, out TrackGeometry.PathSegment seg);
        Quaternion raw = FlatRotation(tangent);
        rot = seg.isBezier ? ClampSegmentRotation(raw, seg) : raw;
    }

    private void EvaluatePhysicalPoseAtS(float s, out Vector3 pos, out Quaternion rot)
    {
        EvaluatePhysicalPoseAtS(_currentPathSegments, s, out pos, out rot);
    }

    private const int ForecastSeedCapacity = 96;
    private const int ForecastEvaluationBudget = 256;
    private readonly float[] _forecastSeeds = new float[ForecastSeedCapacity];
    private readonly float[] _forecastValues = new float[ForecastSeedCapacity];
    private readonly Vector3[] _forecastLeaderCenters = new Vector3[ForecastEvaluationBudget];
    private readonly Quaternion[] _forecastLeaderRotations = new Quaternion[ForecastEvaluationBudget];
    private int _forecastPoseCount;
    private const int ForecastSweepCapacity = 64;
    private const int ForecastSweepWorkBudget = 512;
    private struct ForecastSweep
    {
        public TrackGeometry.PathSegment segment;
        public float start, end;
        public Vector3 centerOffset;
    }
    private readonly ForecastSweep[] _forecastSweeps = new ForecastSweep[ForecastSweepCapacity];
    private int _forecastSweepCount, _forecastSweepChecks;
    internal static System.Action<int, float, float, float, float, bool> s_slideWagonHintObserver;
    // FORECAST_SCRATCH_END

    private bool AddForecastSeed(float ahead, float start, float end, ref int count)
        {
            if (ahead < start || ahead > end) return true;
            for (int i = 0; i < count; i++)
                if (Mathf.Abs(_forecastSeeds[i] - ahead) < 0.0001f) return true;
            if (count == ForecastSeedCapacity) return false;
            _forecastSeeds[count++] = ahead;
            return true;
        }
    private bool EvaluateForecastReserve(System.Collections.Generic.List<TrackGeometry.PathSegment> path,
            float leaderVS, float ahead, float leaderS, Vector3 leaderCenterOffset, Vector2 le,
            Footprint my, float baseGap, out float reserve)
        {
            reserve = 0f;
            if (_forecastPoseCount == ForecastEvaluationBudget) return false;
            EvaluatePhysicalPoseAtS(path, leaderVS + ahead, out Vector3 root, out Quaternion rotation);
            Vector3 center = root + rotation * leaderCenterOffset;
            _forecastLeaderCenters[_forecastPoseCount] = center;
            _forecastLeaderRotations[_forecastPoseCount++] = rotation;
            if (!TryFindSafeDistance(path, leaderVS + ahead, center, rotation, le, my.extents,
                baseGap, out float future, my.center)) return false;

            // Both routes have the same retained raw history. Map through its D
            // address; subtracting two unrelated arc-length origins is not valid.
            float futureD = _routeOriginD + TrackGeometry.ArcLengthToPolylineDistance(path, future);
            reserve = leaderS - RouteDToS(futureD);
            return !float.IsNaN(reserve) && !float.IsInfinity(reserve);
        }
    private bool ForecastReserveWindow(System.Collections.Generic.List<TrackGeometry.PathSegment> path,
            float leaderVS, float start, float end, float leaderS, Vector3 leaderCenterOffset,
            Vector2 le, Footprint my, float baseGap, ref float gap)
        {
            if (end <= start + 0.00001f) return true;
            if (!RetainForecastSweeps(path, leaderVS + start, leaderVS + end, leaderCenterOffset)) return false;
        bool curved = false;
        foreach (var segment in path)
        {
            if ((segment.isArc || segment.isBezier) && segment.arcSEnd >= leaderVS + start &&
                segment.arcSStart <= leaderVS + end) { curved = true; break; }
        }
        // A linear window needs no hill-climbing proposal. The retained sweep
        // still certifies the whole interval for the final stored-D slot.
        if (!curved) return true;
            int count = 0;
            for (int i = 0; i <= 3; i++)
                if (!AddForecastSeed(start + (end - start) * i / 3f, start, end, ref count)) return false;

            foreach (var segment in path)
            {
                if (!segment.isArc && !segment.isBezier) continue;
                float entry = segment.arcSStart - leaderVS;
                float exit = segment.arcSEnd - leaderVS;
                if (!AddForecastSeed(entry, start, end, ref count) ||
                    !AddForecastSeed(entry + 0.01f, start, end, ref count) ||
                    !AddForecastSeed(entry + 0.02f, start, end, ref count) ||
                    !AddForecastSeed(entry + 0.035f, start, end, ref count) ||
                    !AddForecastSeed(entry + 0.05f, start, end, ref count) ||
                    !AddForecastSeed(entry + 0.1f, start, end, ref count) ||
                    !AddForecastSeed(exit, start, end, ref count) ||
                    !AddForecastSeed(exit + 0.02f, start, end, ref count)) return false;
            }

            for (int i = 0; i < count; i++)
            {
                if (!EvaluateForecastReserve(path, leaderVS, _forecastSeeds[i], leaderS,
                    leaderCenterOffset, le, my, baseGap, out _forecastValues[i])) return false;
                gap = Mathf.Max(gap, _forecastValues[i]);
            }

            // This is a bounded proposal search, not a proof of a global SAT maximum.
            // Every sampled pose is retained and the final held slot is checked
            // directly against it, including samples that the search did not rank.
            for (int rank = 0; rank < 2 && count > 0; rank++)
            {
                int best = -1;
                float value = float.MinValue;
                for (int i = 0; i < count; i++)
                    if (_forecastValues[i] > value) { best = i; value = _forecastValues[i]; }
                if (best < 0) break;
                float ahead = _forecastSeeds[best];
                _forecastValues[best] = float.MinValue;
                float step = (end - start) * 0.25f;
                for (int iteration = 0; iteration < 5; iteration++)
                {
                    step *= 0.5f;
                    float left = Mathf.Clamp(ahead - step, start, end);
                    float right = Mathf.Clamp(ahead + step, start, end);
                    if (!EvaluateForecastReserve(path, leaderVS, left, leaderS, leaderCenterOffset,
                        le, my, baseGap, out float leftValue) ||
                        !EvaluateForecastReserve(path, leaderVS, right, leaderS, leaderCenterOffset,
                        le, my, baseGap, out float rightValue)) return false;
                    if (leftValue > value) { value = leftValue; ahead = left; }
                    if (rightValue > value) { value = rightValue; ahead = right; }
                    gap = Mathf.Max(gap, value);
                }
            }
            return true;
        }
    private bool IsForecastSlotSafeD(float d, Vector2 le, Footprint my)
        {
            _forecastSweepChecks = 0;
            if (float.IsNaN(d) || float.IsInfinity(d) || _forecastPoseCount == 0) return false;
            EvaluatePhysicalPoseAtS(RouteDToS(d), out Vector3 root, out Quaternion rotation);
            Vector3 center = root + rotation * my.center;
            Vector2 pad = Vector2.one * couplingClearance;
            for (int i = 0; i < _forecastPoseCount; i++)
                if (CheckOBBIntersection(_forecastLeaderCenters[i], _forecastLeaderRotations[i], le + pad,
                    center, rotation, my.extents + pad)) return false;
            for (int i = 0; i < _forecastSweepCount; i++)
            {
                int remaining = ForecastSweepWorkBudget;
                ForecastSweep sweep = _forecastSweeps[i];
                if (!IsForecastSweepSafe(sweep.segment, sweep.start, sweep.end, sweep.centerOffset,
                    le + pad, center, rotation, my.extents + pad, 0, ref remaining)) return false;
            }
            return true;
        }
    private static float ForecastParameterAtS(TrackGeometry.PathSegment segment, float s)
        {
            float fraction = Mathf.Clamp01((s - segment.arcSStart) /
                Mathf.Max(0.00001f, segment.arcSEnd - segment.arcSStart));
            if (!segment.isBezier) return fraction;
            float local = fraction * (segment.arcSEnd - segment.arcSStart);
            int lo = 0, hi = 199;
            float[] lut = segment.bezierLUT;
            while (lo < hi)
            {
                int mid = (lo + hi) >> 1;
                if (lut[mid + 1] < local) lo = mid + 1;
                else hi = mid;
            }
            int k = lo;
            float a = lut[k], b = lut[k + 1];
            return (k + (b > a ? (local - a) / (b - a) : 0f)) / 200f;
        }
    private bool StoreForecastSweep(TrackGeometry.PathSegment segment, float a, float b, Vector3 offset)
        {
            if (_forecastSweepCount == ForecastSweepCapacity) return false;
            _forecastSweeps[_forecastSweepCount++] = new ForecastSweep {
                segment = segment, start = a, end = b, centerOffset = offset };
            return true;
        }
    private bool RetainForecastSweeps(System.Collections.Generic.List<TrackGeometry.PathSegment> path,
            float startS, float endS, Vector3 offset)
        {
            if (path == null || path.Count == 0) return false;
            // Tunnel cursors can legitimately precede the retained route. Its
            // extrapolation is linear, just like EvaluateAtArcLength.
            if (startS < path[0].arcSStart)
            {
                TrackGeometry.EvaluateAtArcLength(path, startS, out Vector3 a, out Vector3 tangent);
                TrackGeometry.EvaluateAtArcLength(path, Mathf.Min(endS, path[0].arcSStart), out Vector3 b, out tangent);
                if (!StoreForecastSweep(new TrackGeometry.PathSegment { p0 = a, p1 = b }, 0f, 1f, offset)) return false;
            }
            foreach (var segment in path)
            {
                float a = Mathf.Max(startS, segment.arcSStart), b = Mathf.Min(endS, segment.arcSEnd);
                if (b < a || b < segment.arcSStart || a > segment.arcSEnd) continue;
                if (!StoreForecastSweep(segment, ForecastParameterAtS(segment, a),
                    ForecastParameterAtS(segment, b), offset)) return false;
            }
            return true;
        }
    private static Vector3 ForecastBezierPoint(TrackGeometry.PathSegment segment, float t)
        {
            float u = 1f - t;
            return segment.p0 * (u * u * u) + segment.v1 * (3f * u * u * t) +
                segment.v2 * (3f * u * t * t) + segment.p1 * (t * t * t);
        }
    private static Vector3 ForecastBezierTangent(TrackGeometry.PathSegment segment, float t)
        {
            float u = 1f - t;
            return (segment.v1 - segment.p0) * (3f * u * u) +
                (segment.v2 - segment.v1) * (6f * u * t) + (segment.p1 - segment.v2) * (3f * t * t);
        }
    private static float ForecastControlAngle(Vector3 control, Vector3 reference)
        {
            control.y = reference.y = 0f;
            if (reference.sqrMagnitude < 0.0000000001f) return 180f;
            if (control.sqrMagnitude == 0f) return 0f;
            double dot = (double)control.x * reference.x + (double)control.z * reference.z;
            // Without a common open half-plane the tangent-control cone may
            // contain the origin. Do not claim a tighter angular bound.
            if (dot <= 0f) return 180f;
            // acos(normalized dot) can round a narrow, nonzero cone to zero.
            // atan2(cross,dot) retains that angle without subtracting near-one
            // floating-point values, including in the final subdivisions.
            double cross = (double)control.x * reference.z - (double)control.z * reference.x;
            return (float)Math.Atan2(Math.Abs(cross), dot) * Mathf.Rad2Deg;
        }
    private static float ForecastAxisSeparation(Vector2 delta, Vector2 axis,
            Vector2 fa, Vector2 ra, Vector2 ea, Vector2 fb, Vector2 rb, Vector2 eb)
        {
            float a = ea.y * Mathf.Abs(Vector2.Dot(fa, axis)) + ea.x * Mathf.Abs(Vector2.Dot(ra, axis));
            float b = eb.y * Mathf.Abs(Vector2.Dot(fb, axis)) + eb.x * Mathf.Abs(Vector2.Dot(rb, axis));
            return Mathf.Abs(Vector2.Dot(delta, axis)) - a - b;
        }
    private bool IsForecastSweepSafe(TrackGeometry.PathSegment segment, float a, float b, Vector3 offset,
            Vector2 leaderExtents, Vector3 followerCenter, Quaternion followerRotation, Vector2 followerExtents,
            int depth, ref int remaining)
        {
            if (remaining-- <= 0) return false;
            _forecastSweepChecks++;
            float mid = (a + b) * 0.5f, span = b - a;
            Vector3 root, tangent;
            float rootBound, angleBound;
            if (segment.isBezier)
            {
                root = ForecastBezierPoint(segment, mid);
                tangent = ForecastBezierTangent(segment, mid);
                Vector3 p0 = ForecastBezierPoint(segment, a), p3 = ForecastBezierPoint(segment, b);
                Vector3 da = ForecastBezierTangent(segment, a), db = ForecastBezierTangent(segment, b);
                // Exact control polygon of the restricted cubic (Hermite form).
                Vector3 p1 = p0 + da * (span / 3f), p2 = p3 - db * (span / 3f);
                rootBound = Mathf.Max(Mathf.Max(Vector3.Distance(root, p0), Vector3.Distance(root, p1)),
                    Mathf.Max(Vector3.Distance(root, p2), Vector3.Distance(root, p3)));
                Vector3 second = ((segment.v2 - segment.v1 * 2f + segment.p0) * (1f - a) +
                    (segment.p1 - segment.v2 * 2f + segment.v1) * a) * 6f;
                Vector3 dc = da + second * (span * 0.5f);
                // A quadratic's tangent lies in the cone of its three restricted
                // controls. Refine if the cone cannot give a tight bound.
                angleBound = Mathf.Max(ForecastControlAngle(da, tangent),
                    Mathf.Max(ForecastControlAngle(dc, tangent), ForecastControlAngle(db, tangent)));
            }
            else if (segment.isArc)
            {
                Vector3 radial = Quaternion.AngleAxis(segment.angleDegrees * mid, Vector3.up) * segment.v1;
                root = segment.center + radial;
                tangent = Vector3.Cross(Vector3.up, radial) * Mathf.Sign(segment.angleDegrees);
                angleBound = Mathf.Abs(segment.angleDegrees) * span * 0.5f;
                rootBound = Vector3.Distance(segment.v1, Vector3.zero) * angleBound * Mathf.Deg2Rad;
            }
            else
            {
                root = segment.p0 + (segment.p1 - segment.p0) * mid;
                tangent = segment.p1 - segment.p0;
                rootBound = Vector3.Distance(segment.p0, segment.p1) * span * 0.5f;
                angleBound = 0f;
            }
            Quaternion rawRotation = FlatRotation(tangent.normalized);
            angleBound = PhysicalSweepAngleBound(segment, rawRotation, angleBound, out Quaternion rotation);
            Vector3 center = root + rotation * offset;
            Vector3 af = rotation * Vector3.forward, ar = rotation * Vector3.right;
            Vector3 bf = followerRotation * Vector3.forward, br = followerRotation * Vector3.right;
            Vector2 fa = new Vector2(af.x, af.z).normalized, ra = new Vector2(ar.x, ar.z).normalized;
            Vector2 fb = new Vector2(bf.x, bf.z).normalized, rb = new Vector2(br.x, br.z).normalized;
            Vector2 delta = new Vector2(center.x - followerCenter.x, center.z - followerCenter.z);
            float separation = Mathf.Max(Mathf.Max(ForecastAxisSeparation(delta, fa, fa, ra, leaderExtents, fb, rb, followerExtents),
                ForecastAxisSeparation(delta, ra, fa, ra, leaderExtents, fb, rb, followerExtents)),
                Mathf.Max(ForecastAxisSeparation(delta, fb, fa, ra, leaderExtents, fb, rb, followerExtents),
                ForecastAxisSeparation(delta, rb, fa, ra, leaderExtents, fb, rb, followerExtents)));
            if (separation <= 0f) return false; // A directly unsafe midpoint.
            float radius = (float)Math.Sqrt(leaderExtents.x * leaderExtents.x + leaderExtents.y * leaderExtents.y) + Vector3.Distance(offset, Vector3.zero);
            float movementBound = rootBound + 2f * radius * (float)Math.Sin(Mathf.Min(180f, angleBound) * Mathf.Deg2Rad * 0.5f);
            float arithmeticMargin = 0.0000004f * (1f + Mathf.Abs(root.x) + Mathf.Abs(root.z) +
                Mathf.Abs(followerCenter.x) + Mathf.Abs(followerCenter.z));
            if (separation > movementBound + arithmeticMargin) return true;
            // An unresolved interval is not success. Subdivision has a hard depth
            // and total-work cap; an alternate farther-back slot can still pass.
            if (depth >= 12 || span <= 0.000001f) return false;
            return IsForecastSweepSafe(segment, a, mid, offset, leaderExtents, followerCenter, followerRotation,
                       followerExtents, depth + 1, ref remaining) &&
                   IsForecastSweepSafe(segment, mid, b, offset, leaderExtents, followerCenter, followerRotation,
                       followerExtents, depth + 1, ref remaining);
        }

    private float AnticipatedTargetForFootprint(float leaderS, Vector3 leaderPos, Quaternion leaderRot,
        Transform leader, Vector2 le, Footprint my, out bool success)
    {
        success = false;
        _forecastPoseCount = 0;
        _forecastSweepCount = 0;
        float baseGap = le.y + my.extents.y + couplingClearance;
        if (!TryFindSafeDistance(_currentPathSegments, leaderS, leaderPos, leaderRot, le, my.extents,
            baseGap, out float canonical, my.center)) return canonical;

        _forecastLeaderCenters[0] = leaderPos;
        _forecastLeaderRotations[0] = leaderRot;
        _forecastPoseCount = 1;
        Vector3 centerOffset = GetFootprint(leader, leader == transform).center;
        float gap = leaderS - canonical;
        float maxAhead = 0.75f * Mathf.Max(gridSize, 0.1f);
        float available = Mathf.Clamp(TrackGeometry.Length(_currentPathSegments) - leaderS, 0f, maxAhead);
        if (!ForecastReserveWindow(_currentPathSegments, leaderS, 0f, available, leaderS,
            centerOffset, le, my, baseGap, ref gap)) return canonical;

        bool committed = _isBranchCommitted && Vector3.Distance(_committedTargetPosition, targetPosition) < 0.001f;
        float junctionPolyD = 0f;
        for (int i = 1; i < _gridTrail.Count; i++)
            junctionPolyD += Vector3.Distance(_gridTrail[i - 1], _gridTrail[i]);
        junctionPolyD += Vector3.Distance(_gridTrail.Count > 0 ? _gridTrail[0] : transform.position, targetPosition);
        float junctionS = RouteDToS(_routeOriginD + junctionPolyD);
        // A buffered preview is not a committed branch. Its long tail must not
        // hide alternative late choices while this junction is within reach.
        if (gridNavigator != null && (available < maxAhead || (!committed && junctionS - leaderS < maxAhead)))
        {
            Vector3 trailFirst = _gridTrail.Count > 0 ? _gridTrail[0] : transform.position;
            float currentHeadPolyD = _headPathD - _routeOriginD;
            Vector3 committedDirKey = committed ? _committedNextDirection : Vector3.zero;
            bool cacheHit = _virtualCacheTick == _motionTickId &&
                _virtualCacheTrailCount == _gridTrail.Count &&
                _virtualCacheDropped == _pointsDropped &&
                _virtualCacheCommitted == committed &&
                Vector3.Distance(_virtualCacheTrailFirst, trailFirst) < 0.00001f &&
                Vector3.Distance(_virtualCacheTarget, targetPosition) < 0.00001f &&
                Mathf.Abs(_virtualCacheHeadPolyD - currentHeadPolyD) < 0.00001f &&
                (!committed || Vector3.Distance(_virtualCacheCommittedDir, committedDirKey) < 0.00001f);

            if (!cacheHit)
            {
                _cachedVirtualPaths.Clear();
                var choices = GetValidDirections(targetPosition);
                Vector3 incoming = targetPosition - trailFirst;
                incoming.y = 0f;
                if (incoming.sqrMagnitude > 0.0001f) incoming.Normalize();
                else { incoming = currentDirection; incoming.y = 0f; if (incoming.sqrMagnitude > 0.5f) incoming.Normalize(); }
                if (committed)
                {
                    choices.Clear();
                    choices.Add(_committedNextDirection);
                }
                else if (incoming.sqrMagnitude > 0.5f)
                {
                    choices.RemoveAll(d => Vector3.Dot(d, incoming) < -0.9f);
                    if (gridNavigator.IsBridge(targetPosition) && choices.Contains(incoming))
                    {
                        choices.Clear();
                        choices.Add(incoming);
                    }
                }

                _virtualPointsScratch.Clear();
                for (int ti = _gridTrail.Count - 1; ti >= 0; ti--)
                    _virtualPointsScratch.Add(_gridTrail[ti]);
                if (_virtualPointsScratch.Count == 0) _virtualPointsScratch.Add(transform.position);
                if (Vector3.Distance(_virtualPointsScratch[_virtualPointsScratch.Count - 1], targetPosition) > 0.001f)
                    _virtualPointsScratch.Add(targetPosition);

                float targetPolyD = 0f;
                for (int i = 1; i < _virtualPointsScratch.Count; i++)
                    targetPolyD += Vector3.Distance(_virtualPointsScratch[i - 1], _virtualPointsScratch[i]);
                float evalHeadPolyD = committed ? targetPolyD : Mathf.Min(targetPolyD, currentHeadPolyD);

                int baseCount = _virtualPointsScratch.Count;
                for (int ci = 0; ci < choices.Count; ci++)
                {
                    Vector3 direction = choices[ci];
                    while (_virtualPointsScratch.Count > baseCount)
                        _virtualPointsScratch.RemoveAt(_virtualPointsScratch.Count - 1);
                    _virtualPointsScratch.Add(gridNavigator.CalculateNextTarget(targetPosition, direction, pathTrainY, bridgeTrainY));

                    _tempTrims.Clear();
                    var routeTrims = committed ? _pendingCornerTrims : _cornerTrims;
                    foreach (var trim in routeTrims) _tempTrims.Add(trim.Key, trim.Value);

                    _cachedVirtualPaths.Add(TrackGeometry.BuildPath(_virtualPointsScratch, CornerRadius, evalHeadPolyD,
                        _tempTrims, _pointsDropped, true));
                }

                _virtualCacheTick = _motionTickId;
                _virtualCacheTrailCount = _gridTrail.Count;
                _virtualCacheDropped = _pointsDropped;
                _virtualCacheCommitted = committed;
                _virtualCacheTrailFirst = trailFirst;
                _virtualCacheTarget = targetPosition;
                _virtualCacheCommittedDir = committedDirKey;
                _virtualCacheHeadPolyD = currentHeadPolyD;
            }

            float leaderD = RouteSToD(leaderS);
            for (int vpIdx = 0; vpIdx < _cachedVirtualPaths.Count; vpIdx++)
            {
                var virtualPath = _cachedVirtualPaths[vpIdx];
                float virtualS = TrackGeometry.PolylineDistanceToArcLength(virtualPath, leaderD - _routeOriginD);
                float end = Mathf.Min(maxAhead, TrackGeometry.Length(virtualPath) - virtualS);
                float virtualStart = available < maxAhead ? available : 0f;
                if (!committed && virtualStart > 0f)
                {
                    for (int si = 0; si < virtualPath.Count; si++)
                    {
                        var seg = virtualPath[si];
                        if ((seg.isArc || seg.isBezier) && seg.arcSEnd > virtualS && seg.arcSStart < virtualS + virtualStart)
                        {
                            virtualStart = Mathf.Max(0f, seg.arcSStart - virtualS);
                            break;
                        }
                    }
                }
                if (!ForecastReserveWindow(virtualPath, virtualS, virtualStart, end, leaderS,
                    centerOffset, le, my, baseGap, ref gap)) return canonical;
            }
        }

        // A minimum of nearest-safe future positions need not itself be safe:
        // SAT has disconnected safe intervals on S/U routes. Never silently
        // replace a rejected prepared slot with the current-only canonical one.
        float preparedD = RouteSToD(leaderS - gap);
        float stepD = 0.025f * Mathf.Max(gridSize, 0.1f);
        for (int step = 0; step < 80; step++)
        {
            float candidateD = preparedD - step * stepD;
            if (IsForecastSlotSafeD(candidateD, le, my))
            {
                if (step > 0)
                {
                    float unsafeD = preparedD - (step - 1) * stepD;
                    for (int refine = 0; refine < 12 && unsafeD - candidateD > 0.0001f; refine++)
                    {
                        float midD = (candidateD + unsafeD) * 0.5f;
                        if (midD <= candidateD || midD >= unsafeD) break;
                        if (IsForecastSlotSafeD(midD, le, my)) candidateD = midD;
                        else unsafeD = midD;
                    }
                    // The safe endpoint, not the last tested midpoint, owns
                    // the certificate. Avoid .025-wide reserve oscillations.
                }
                success = true;
                return RouteDToS(candidateD);
            }
        }
        return canonical; // success remains false; caller must not commit/spawn.
    }
private float _lastCommittedHeadD, _consistSpeed;

        private bool IsSafeAtS(float s, Vector3 leaderPos, Quaternion leaderRot, Vector2 leaderExtents, Vector2 myExtents, Footprint bounds, float tolerance = 0f)
    {
        if (float.IsNaN(s) || float.IsInfinity(s)) return false;
        Vector3 p; Quaternion q; EvaluatePhysicalPoseAtS(s, out p, out q);
        Vector2 pad = Vector2.one * UnityEngine.Mathf.Max(0f, couplingClearance - tolerance);
        return !CheckOBBIntersection(leaderPos, leaderRot, leaderExtents + pad,
            p + q * bounds.center, q, myExtents + pad);
    }

    private void LogFullDiagnostic(Transform follower, Transform leader, int index, string reason, float currentS, float idealS, float candidateS, float target, Vector2 leaderExtents, Vector2 myExtents)
    {
        if (!enableDiagnosticLog) return;
        int id = follower.GetInstanceID();
        if (_wagonDiagnosticStates.TryGetValue(id, out string lastReason) && lastReason == reason)
            return;

        _wagonDiagnosticStates[id] = reason;
        UnityEngine.Debug.Log($"[Diagnostic] {reason}! Follower index: {index}, ID: {id}. currentS: {currentS}, idealS: {idealS}, candidateS: {candidateS}, target: {target}. Leader: {leader.name} (ID: {leader.GetInstanceID()}). LeaderExt: {leaderExtents}, FollowerExt: {myExtents}. Clearance: {couplingClearance}. OriginD: {_routeOriginD}");
    }

        private bool TryFindSafeFollowerD(float currentD, float idealD,
        Vector3 leaderPos, Quaternion leaderRot, Vector2 leaderExtents, 
        Vector2 myExtents, Footprint bounds, out float bestD)
    {
        bestD = currentD;
        if (float.IsNaN(currentD) || float.IsInfinity(currentD) || float.IsNaN(idealD) || float.IsInfinity(idealD)) return false;
        // The refinement interval must never extend behind the committed cursor,
        // even when a caller's forecast target lies behind it (a legal hold).
        idealD = Mathf.Max(currentD, idealD);
        float currentS = RouteDToS(currentD);
        float idealS = RouteDToS(idealD);
        
        if (idealD >= currentD && IsSafeAtS(idealS, leaderPos, leaderRot, leaderExtents, myExtents, bounds))
        {
            bestD = idealD;
            return true;
        }

        float maxD = idealD;
        if (maxD < currentD) maxD = currentD;

        float lengthD = maxD - currentD;
        float stepD = UnityEngine.Mathf.Min(0.05f * UnityEngine.Mathf.Max(gridSize, 0.1f), UnityEngine.Mathf.Max(0.001f, lengthD / 5f));
        
        int numSteps = (stepD > 0.00001f) ? UnityEngine.Mathf.CeilToInt(lengthD / stepD) : 0;
        
        bool found = false;
        float closestSafeD = 0f;
        float minDistanceToIdeal = float.MaxValue;
        
        for (int stepIdx = 0; stepIdx <= numSteps; stepIdx++)
        {
            float testD = (stepIdx == numSteps) ? maxD : (currentD + stepIdx * stepD);
            if (testD > maxD) testD = maxD;
            
            if (IsSafeAtS(RouteDToS(testD), leaderPos, leaderRot, leaderExtents, myExtents, bounds))
            {
                float dist = UnityEngine.Mathf.Abs(testD - idealD);
                if (dist < minDistanceToIdeal)
                {
                    minDistanceToIdeal = dist;
                    closestSafeD = testD;
                    found = true;
                }
            }
        }
        
        if (found)
        {
            float safeD = closestSafeD;
            float unsafeD = idealD;
            for (int i = 0; i < 12 && UnityEngine.Mathf.Abs(unsafeD - safeD) > 0.0001f; i++)
            {
                float midD = (safeD + unsafeD) * 0.5f;
                if (IsSafeAtS(RouteDToS(midD), leaderPos, leaderRot, leaderExtents, myExtents, bounds))
                    safeD = midD;
                else
                    unsafeD = midD;
            }
            bestD = safeD;
            return true;
        }
        
        return false;
    }

    private static bool HasCurveInArcWindow(List<TrackGeometry.PathSegment> path, float minS, float maxS)
    {
        if (path == null || path.Count == 0) return false;
        for (int i = 0; i < path.Count; i++)
        {
            TrackGeometry.PathSegment seg = path[i];
            if ((seg.isArc || seg.isBezier) && seg.arcSEnd >= minS && seg.arcSStart <= maxS)
                return true;
        }
        return false;
    }

    private float ComputeCurveSpeedLimitAtS(float baseS, float maxCap)
    {
        if (!HasCurveInArcWindow(_currentPathSegments, baseS - 0.02f, baseS + 1.36f))
            return maxCap;

        const float chord = 0.02f;
        float aMaxDecel = speed * 3.0f;
        float curveLimit = maxCap;
        for (int k = 0; k < s_headSampleOffsets.Length; k++)
        {
            float u = s_headSampleOffsets[k];
            EvaluatePhysicalPoseAtS(baseS + u, out _, out Quaternion ru0);
            EvaluatePhysicalPoseAtS(baseS + u + chord, out _, out Quaternion ru1);
            float cur = PhysicalYawAngle(ru0, ru1) / chord;
            if (cur > 10f)
            {
                float limit = MotionAngularRateLimit / cur;
                float cap = (float)Math.Sqrt(limit * limit + 2f * aMaxDecel * u);
                if (cap < curveLimit) curveLimit = cap;
            }
        }
        return curveLimit;
    }

    private float FollowerAdvanceBudget(float dt, float currentS, float targetS, float leaderAdvanceS)
    {
        float prevFollowerV = _evalFollowerPrevV;
        float prevFollowerDt = _evalFollowerPrevDt;
        // Follow the leader's planned S-progress without an independent spool-up.
        // Only the excess gap closes exponentially, so removing a middle wagon
        // does not send a cap-speed catch-up burst down the remaining consist.
        float advance = Mathf.Max(0f, leaderAdvanceS);
        float excess = Mathf.Max(0f, targetS - currentS - advance);

        float globalCatchUpCap = Mathf.Max(speed + 4.5f, 3.0f);
        float followerCurveLimit = _evalPrecomputedFollowerCurveLimit >= 0f
            ? _evalPrecomputedFollowerCurveLimit
            : ComputeCurveSpeedLimitAtS(currentS, globalCatchUpCap);

        float actualLeaderS = _evalHasLeaderContext ? _evalLeaderS : (targetS + 0.72f);
        float leaderCurveLimit = ComputeCurveSpeedLimitAtS(actualLeaderS, globalCatchUpCap);

        bool recoveringCornerReserve = false;
        if (_currentPathSegments != null)
        {
            float grid = Mathf.Max(gridSize, 0.1f);
            for (int si = 0; si < _currentPathSegments.Count; si++)
            {
                var segment = _currentPathSegments[si];
                if ((segment.isArc || segment.isBezier) && segment.arcSEnd >= currentS - 3.5f * grid &&
                    segment.arcSStart <= currentS + 1.3f * grid)
                {
                    recoveringCornerReserve = true;
                    break;
                }
            }
        }
        bool inCurveOrApproach = followerCurveLimit < speed - 0.2f;
        float inCurveRate = excess > 0.05f ? (inCurveOrApproach ? 9f : 18f) : (inCurveOrApproach ? 4.5f : 11f);
        float closure = excess * (1f - Mathf.Exp(-inCurveRate * Mathf.Max(0f, dt)));
        if (inCurveOrApproach)
        {
            closure = Mathf.Min(closure, excess > 0.05f ? 6f * Mathf.Max(0f, dt) : 3f * Mathf.Max(0f, dt));
        }

        float leaderSpeed = dt > 0f ? advance / dt : speed;
        // Stationary means slow, not merely a short substep at high frame rates.
        bool leaderStopped = Mathf.Abs(leaderAdvanceS) < 0.0001f && leaderSpeed < 0.01f;
        float maxFollowerSpeed = followerCurveLimit;
        if (leaderStopped)
        {
            maxFollowerSpeed = Mathf.Min(followerCurveLimit, Mathf.Min(globalCatchUpCap, 3.0f));
        }

        float distToTarget = Mathf.Max(0f, targetS - currentS);
        float baseTargetSpeed = (_evalFollowerTargetSpeed >= 0f) ? _evalFollowerTargetSpeed : leaderSpeed;
        // A released SAT reserve needs catch-up; an ordinary prepared braking
        // target must retain its original speed and acceleration ceilings.
        if (recoveringCornerReserve && excess > 0.02f)
            baseTargetSpeed = Mathf.Max(baseTargetSpeed, leaderSpeed + (dt > 0.0001f ? closure / dt : 0f));
        float effectiveTargetSpeed = Mathf.Min(baseTargetSpeed, followerCurveLimit);
        if (excess <= 0.02f && leaderCurveLimit < effectiveTargetSpeed)
            effectiveTargetSpeed = leaderCurveLimit;
        if (leaderStopped)
        {
            effectiveTargetSpeed = 0f;
        }
        else if (leaderSpeed >= 0f && leaderSpeed < effectiveTargetSpeed && excess <= 0.005f &&
                 (_evalFollowerTargetSpeed < 0f || _evalFollowerTargetSpeed <= leaderSpeed))
        {
            effectiveTargetSpeed = leaderSpeed;
        }

        float aMaxWagon = speed * 6f;
        float vTargetCap = effectiveTargetSpeed;
        if (dt > 0.0001f)
        {
            float aDt = aMaxWagon * dt;
            vTargetCap = effectiveTargetSpeed + (float)Math.Sqrt(2f * aMaxWagon * distToTarget + aDt * aDt) - aDt;
        }
        else
        {
            vTargetCap = effectiveTargetSpeed + (float)Math.Sqrt(2f * aMaxWagon * distToTarget);
        }
        if (vTargetCap < maxFollowerSpeed) maxFollowerSpeed = vTargetCap;

        float vFloor = 0f;
        if (prevFollowerV >= 0f && dt > 0.0001f)
        {
            float interval = (prevFollowerDt > 0.001f) ? 0.5f * (prevFollowerDt + dt) : dt;
            float aRamp = recoveringCornerReserve && excess > 0.15f ? speed * 10f : aMaxWagon;
            float vRamped = prevFollowerV + aRamp * interval;
            if (vRamped < maxFollowerSpeed) maxFollowerSpeed = vRamped;

            vFloor = Mathf.Max(0f, prevFollowerV - aMaxWagon * interval);
        }

        float upperCeiling = Mathf.Min(distToTarget, maxFollowerSpeed * Mathf.Max(0f, dt));
        float budgeted = Mathf.Min(advance + closure, upperCeiling);
        if (distToTarget > 0.0001f && vFloor > 0f && leaderAdvanceS > 0.001f && effectiveTargetSpeed > 1.5f)
        {
            float safePacedBudget = Mathf.Min(upperCeiling, Mathf.Min(advance, vFloor * Mathf.Max(0f, dt)));
            budgeted = Mathf.Max(budgeted, safePacedBudget);
        }
        budgeted = Mathf.Clamp(budgeted, 0f, upperCeiling);
        if (dt > 0f && budgeted > 0.0001f)
        {
            float maxAllowedAngle = MotionAngularRateLimit * dt;
            EvaluatePhysicalPoseAtS(currentS, out _, out Quaternion currentRot);
            EvaluatePhysicalPoseAtS(currentS + budgeted, out _, out Quaternion proposedRot);
            if (PhysicalYawAngle(proposedRot, currentRot) > maxAllowedAngle)
            {
                float lo = 0f;
                float hi = budgeted;
                for (int iter = 0; iter < 12; iter++)
                {
                    float mid = (lo + hi) * 0.5f;
                    EvaluatePhysicalPoseAtS(currentS + mid, out _, out Quaternion midRot);
                    if (PhysicalYawAngle(midRot, currentRot) <= maxAllowedAngle)
                        lo = mid;
                    else
                        hi = mid;
                }
                budgeted = lo;
            }
        }
        return budgeted;
    }

        private bool SlideWagons(float dt, bool freezeHead, out bool progressMade)
    {
        progressMade = false;
        _trialWagonVelocity.Clear();
        _trialWagonDt.Clear();
        _headAngularRetryScale = 1f;
        UpdatePathSegments();
        _bodySegments.RemoveAll(w => w == null);
        if (_lastCleanupFrame != SimulationClock.FrameCount)
        {
            _lastCleanupFrame = SimulationClock.FrameCount;
            _deadWagonKeys.Clear();
            foreach (var entry in _wagonCurrentDistances)
                if (entry.Key == null || !_bodySegments.Contains(entry.Key)) _deadWagonKeys.Add(entry.Key);
            foreach (Transform dead in _deadWagonKeys)
            {
                _wagonCurrentDistances.Remove(dead);
                _wagonLastVelocity.Remove(dead);
                _wagonLastDt.Remove(dead);
                _wagonLastVelocityFrame.Remove(dead);
                _footprints.Remove(dead);
                _rearStallFrames.Remove(dead);
                _rearStallLastCheckedFrame.Remove(dead);
                _dumpedWagonsThisEpisode.Remove(dead);
            }
        }
        if (_motionPlans.Length < _bodySegments.Count) _motionPlans = new WagonPlan[_bodySegments.Count];
        Vector3 headPosition;
        Quaternion headRotation;
        Vector3 newHeadRenderOffset = _headRenderOffset;
        Vector3 newHeadOffsetVelocity = _headOffsetVelocity;
        float newHeadTurnBlend = _headTurnBlendRemaining;

        if (!freezeHead)
        {
            EvaluatePhysicalPoseAtS(RouteDToS(_headPathD), out Vector3 preferredHead, out headRotation);
            if (dt > 0f) newHeadRenderOffset = Vector3.SmoothDamp(_headRenderOffset, Vector3.zero, ref newHeadOffsetVelocity, 0.06f, Mathf.Infinity, dt);
            if (newHeadTurnBlend > 0f)
            {
                float decay = dt * speed * 2f;
                if (decay > newHeadTurnBlend) newHeadTurnBlend = 0f;
                else newHeadTurnBlend -= decay;
            }
            headPosition = preferredHead + newHeadRenderOffset;
            // Physical heading is the shared route pose, not a fraction-of-frame
            // Slerp. The old blend could release rotation lag in an arbitrarily
            // short substep and disagreed with the forecast's orientation policy.
            // Position-offset smoothing remains unchanged and is SAT certified.
        }
        else
        {
            headPosition = _headVisualPosition;
            headRotation = _headVisualRotation;
        }

        if (!freezeHead && dt > 0f)
        {
            float angle = PhysicalYawAngle(_headVisualRotation, headRotation);
            float allowed = MotionAngularRateLimit * dt;
            if (angle > allowed + 0.00001f)
            {
                _headAngularRetryScale = Mathf.Clamp(0.98f * allowed / angle, 0.05f, 0.95f);
                if (enableDiagnosticLog) _pendingSatRejectLog = "[SATReject] Head angular budget requires a slower physical S-step.";
                return false;
            }
        }

        // --- BACKTRACKING SAT LOOP ---
        if (_scratchProposedD.Length < _bodySegments.Count)
        {
            int newSize = UnityEngine.Mathf.NextPowerOfTwo(_bodySegments.Count);
            _scratchProposedD = new float[newSize];
            _scratchMaxAllowedD = new float[newSize];
            _scratchFollowerCurveLimits = new float[newSize];
        }
        float[] proposedD = _scratchProposedD;
        float[] maxAllowedD = _scratchMaxAllowedD;
        float catchUpCap = Mathf.Max(speed + 4.5f, 3.0f);
        float minFollowerCurveLimit = speed;
        for (int i = 0; i < _bodySegments.Count; i++)
        {
            float currentD = _wagonCurrentDistances[_bodySegments[i]];
            float currentS = RouteDToS(currentD);
            float followerCurveLimit = ComputeCurveSpeedLimitAtS(currentS, catchUpCap);
            _scratchFollowerCurveLimits[i] = followerCurveLimit;
            if (followerCurveLimit < minFollowerCurveLimit) minFollowerCurveLimit = followerCurveLimit;
            float maxSpeed = Mathf.Min(followerCurveLimit, catchUpCap);
            float maxS = currentS + dt * maxSpeed;
            maxAllowedD[i] = RouteSToD(maxS);
            proposedD[i] = currentD;
        }

        int wIndex = 0;
        int backtrackCount = 0;

        while (wIndex < _bodySegments.Count)
        {
            if (backtrackCount > 300)
            {
                if (enableDiagnosticLog) _pendingSatRejectLog = $"[SATReject] Search exhausted/infeasible. Backtrack limit exceeded. wIndex={wIndex}";
                return false;
            }

            UnityEngine.Transform wagon = _bodySegments[wIndex];
            float currentD = _wagonCurrentDistances[wagon];
            
            float leaderD; float leaderS; Vector3 leaderPos; Quaternion leaderRot; Transform leader; Vector2 leaderExtents;
            if (wIndex == 0)
            {
                leaderD = _headPathD;
                leaderS = RouteDToS(leaderD);
                leaderPos = FootprintCenter(transform, headPosition, headRotation);
                leaderRot = headRotation;
                leader = transform;
                leaderExtents = GetWagonExtents(leader, true);
            }
            else
            {
                leaderD = proposedD[wIndex - 1];
                leaderS = RouteDToS(leaderD);
                leader = _bodySegments[wIndex - 1];
                leaderExtents = GetWagonExtents(leader, false);
                EvaluatePhysicalPoseAtS(leaderS, out Vector3 p, out leaderRot);
                leaderPos = FootprintCenter(leader, p, leaderRot);
            }

            Footprint bounds = GetFootprint(wagon, false);
            Vector2 myExtents = bounds.extents;

            bool valid; float targetS = AnticipatedTarget(leaderS, leaderPos, leaderRot, leader, wagon, wIndex == 0, out valid);
            float targetD = RouteSToD(targetS);

            float committedLeaderD = wIndex == 0 ? _lastCommittedHeadD : _wagonCurrentDistances[leader];
            float leaderAdvanceS = leaderS - RouteDToS(committedLeaderD);
            float prevFollowerV = -1f;
            float prevFollowerDt = -1f;
            if (_wagonLastVelocity.TryGetValue(wagon, out float pv))
            {
                prevFollowerV = pv;
                prevFollowerDt = _wagonLastDt.TryGetValue(wagon, out float pdt) ? pdt : dt;
            }
            else
            {
                float leaderV = (wIndex == 0) ? _consistSpeed : 
                    (_wagonLastVelocity.TryGetValue(_bodySegments[wIndex - 1], out float lv) ? lv : 
                    (_trialWagonVelocity.TryGetValue(_bodySegments[wIndex - 1], out float tlv) ? tlv : 0f));
                prevFollowerV = leaderV;
                prevFollowerDt = dt;
                _trialWagonVelocity[wagon] = prevFollowerV;
                _trialWagonDt[wagon] = prevFollowerDt;
            }

            float targetSpeedHint = -1f;
            if (_committedVisualTargets != null && wIndex < _committedVisualCount && wIndex < _committedVisualTargets.Length && _committedVisualTargets[wIndex].member == wagon && dt > 0.0001f)
            {
                float mappedPreviousS = _committedVisualTargets[wIndex].s;
                if (_committedVisualPath != null && _committedVisualPath.Count > 0)
                {
                    float prevGlobalD = _committedVisualOriginD + TrackGeometry.ArcLengthToPolylineDistance(_committedVisualPath, mappedPreviousS);
                    mappedPreviousS = RouteDToS(prevGlobalD);
                }
                float prevTargetS = mappedPreviousS;
                bool hasAnyCurves = false;
                if (_currentPathSegments != null)
                {
                    for (int cs = 0; cs < _currentPathSegments.Count; cs++)
                    {
                        if (_currentPathSegments[cs].isBezier || _currentPathSegments[cs].isArc)
                        {
                            hasAnyCurves = true;
                            break;
                        }
                    }
                }
                float slotAdvanceS = targetS - prevTargetS;
                float leaderSpeed = dt > 0.0001f ? Mathf.Max(0f, leaderAdvanceS) / dt : 0f;
                float rawSlotSpeed = dt > 0.0001f ? Mathf.Max(0f, slotAdvanceS) / dt : 0f;

                if (slotAdvanceS <= 0.000001f)
                {
                    // Non-advancing slot: stationary when leader is stopped; smooth cushion when leader moves into corner reserve expansion.
                    if (leaderAdvanceS <= 0.0001f && leaderSpeed < 0.01f)
                    {
                        targetSpeedHint = 0f;
                    }
                    else
                    {
                        targetSpeedHint = Mathf.Max(leaderSpeed * 0.75f, leaderSpeed + (slotAdvanceS / dt) * 0.25f);
                    }
                }
                else if (rawSlotSpeed > catchUpCap)
                {
                    // Reserve release jump: discrete coordinate step beyond physical kinematics, bounded by catch-up capacity.
                    targetSpeedHint = Mathf.Min(rawSlotSpeed, catchUpCap);
                }
                else if (hasAnyCurves && rawSlotSpeed > leaderSpeed)
                {
                    // The slot releases corner reserve and may briefly outpace its leader.
                    targetSpeedHint = Mathf.Min(rawSlotSpeed, catchUpCap);
                }
                else if (!hasAnyCurves &&
                         _forecastPoseCount == 1 &&
                         leaderSpeed > 1.5f &&
                         prevFollowerV > 1.5f &&
                         rawSlotSpeed > 1.5f &&
                         Mathf.Abs(slotAdvanceS - leaderAdvanceS) < 0.001f)
                {
                    // Certified straight-line translation: established cruising motion far from junctions/curves,
                    // sub-millimeter delta difference is numerical bisection quantization noise; translate with leader.
                    targetSpeedHint = leaderSpeed;
                }
                else if (leaderAdvanceS > 0.0001f && rawSlotSpeed < leaderSpeed * 0.75f && hasAnyCurves)
                {
                    // Preserve momentum while a curved SAT reserve temporarily slows the target slot.
                    targetSpeedHint = Mathf.Max(rawSlotSpeed, leaderSpeed * 0.75f);
                }
                else
                {
                    // Continuous physical slot motion (micro-step translation, curve entry, hold crawl, or physical catch-up).
                    targetSpeedHint = rawSlotSpeed;
                }

                if (s_slideWagonHintObserver != null)
                {
                    s_slideWagonHintObserver(wIndex, targetSpeedHint, leaderAdvanceS, slotAdvanceS, dt, hasAnyCurves);
                }
            }

            _evalFollowerPrevV = prevFollowerV;
            _evalFollowerPrevDt = prevFollowerDt;
            _evalFollowerTargetSpeed = targetSpeedHint;
            _evalLeaderS = leaderS;
            _evalPrecomputedFollowerCurveLimit = _scratchFollowerCurveLimits[wIndex];
            _evalHasLeaderContext = true;
            float advanceS = FollowerAdvanceBudget(dt, RouteDToS(currentD), targetS, leaderAdvanceS);
            _evalFollowerPrevV = -1f;
            _evalFollowerPrevDt = -1f;
            _evalFollowerTargetSpeed = -1f;
            _evalLeaderS = -1f;
            _evalPrecomputedFollowerCurveLimit = -1f;
            _evalHasLeaderContext = false;
            float pacedD = RouteSToD(RouteDToS(currentD) + advanceS);
            maxAllowedD[wIndex] = Mathf.Min(maxAllowedD[wIndex], pacedD);
            float idealD = targetD;
            if (idealD > maxAllowedD[wIndex]) idealD = maxAllowedD[wIndex];
            if (idealD < currentD) idealD = currentD;
            
            float bestD = currentD;
            bool safe = false;
            
            if (valid)
            {
                // Strict canonical certification
                safe = TryFindSafeFollowerD(currentD, idealD, leaderPos, leaderRot, leaderExtents, myExtents, bounds, out bestD);
            }
            
            if (safe)
            {
                if (dt > 0f && !_tunnelWagons.ContainsKey(wagon))
                {
                    float maxAngle = MotionAngularRateLimit * dt;
                    EvaluatePhysicalPoseAtS(RouteDToS(bestD), out _, out Quaternion rotBest);
                    if (PhysicalYawAngle(rotBest, wagon.rotation) > maxAngle)
                    {
                        float loD = currentD;
                        float hiD = bestD;
                        for (int iter = 0; iter < 12; iter++)
                        {
                            float midD = (loD + hiD) * 0.5f;
                            EvaluatePhysicalPoseAtS(RouteDToS(midD), out _, out Quaternion rotMid);
                            if (PhysicalYawAngle(rotMid, wagon.rotation) <= maxAngle)
                                loD = midD;
                            else
                                hiD = midD;
                        }
                        bestD = loD;
                    }
                }
                RecordPresentationTarget(wIndex, wagon, targetS);
                proposedD[wIndex] = bestD;
                wIndex++;
            }
            else
            {
                if (wIndex == 0)
                {
                    if (enableDiagnosticLog)
                    {
                        EvaluateRouteD(currentD, out Vector3 sampledCurrent, out Vector3 sampledTangent);
                        bool currentSafe = IsSafeAtS(RouteDToS(currentD), leaderPos, leaderRot, leaderExtents, myExtents, bounds);
                        var invariant = System.Globalization.CultureInfo.InvariantCulture;
                        _pendingSatRejectLog = string.Format("[SATReject] No safe pose for wagon {0} (idx={1}). leader={2}, leaderD={3:R}, currentD={4:R}, targetD={5:R}, validTarget={6}, idealD={7:R}, maxAllowedD={8:R}, currentSafeOnCandidatePath={9}, leaderCenter={10}, leaderRot={11}, leaderExtents={12}, followerExtents={13}, followerCenter={14}, storedPose={15}, sampledCurrentPose={16}, sampledCurrentTangent={17}, proposedHead={18}",
                            wagon.name, wIndex, leader.name, leaderD, currentD, targetD, valid, idealD, maxAllowedD[wIndex], currentSafe,
                            leaderPos.ToString("G9", invariant), leaderRot.eulerAngles.ToString("G9", invariant), leaderExtents.ToString("G9", invariant),
                            myExtents.ToString("G9", invariant), bounds.center.ToString("G9", invariant), wagon.position.ToString("G9", invariant),
                            sampledCurrent.ToString("G9", invariant), sampledTangent.ToString("G9", invariant), headPosition.ToString("G9", invariant));
                    }
                    return false;
                }
                else
                {
                    wIndex--;
                    backtrackCount++;
                    maxAllowedD[wIndex] = proposedD[wIndex] - 0.002f;
                    float prevCurrentD = _wagonCurrentDistances[_bodySegments[wIndex]];
                    if (maxAllowedD[wIndex] < prevCurrentD)
                    {
                        maxAllowedD[wIndex] = prevCurrentD;
                        if (proposedD[wIndex] <= prevCurrentD + 0.0001f)
                        {
                            if (wIndex > 0)
                            {
                                wIndex--;
                                maxAllowedD[wIndex] = proposedD[wIndex] - 0.002f;
                            }
                            else
                            {
                                if (enableDiagnosticLog) _pendingSatRejectLog = "[SATReject] First follower blocking head after backtrack.";
                                return false;
                            }
                        }
                    }
                }
            }
        }

        int simFrame = SimulationClock.FrameCount;
        for (int i = 0; i < _bodySegments.Count; i++)
        {
            UnityEngine.Transform w = _bodySegments[i];
            float bestD = proposedD[i];
            float currentD = _wagonCurrentDistances[w];
            float bestS = RouteDToS(bestD);
            float currentS = RouteDToS(currentD);
            float cSpeed = dt > 0f ? (bestS - currentS) / dt : 0f;
            
            if (UnityEngine.Mathf.Abs(cSpeed) > 0.001f)
            {
                _rearStallFrames[w] = 0;
                _dumpedWagonsThisEpisode.Remove(w);
                _rearStallLastCheckedFrame[w] = simFrame;
            }
            else if (_consistSpeed > 0.1f && !isUnloading && !isUndoing)
            {
                float leaderS; Vector3 leaderPos; Quaternion leaderRot; Transform leader;
                if (i == 0)
                {
                    leaderS = RouteDToS(_headPathD);
                    leaderPos = FootprintCenter(transform, headPosition, headRotation);
                    leaderRot = headRotation;
                    leader = transform;
                }
                else
                {
                    leaderS = RouteDToS(proposedD[i - 1]);
                    Vector3 lp; Vector3 lt; TrackGeometry.EvaluateAtArcLength(_currentPathSegments, leaderS, out lp, out lt);
                    leaderRot = FlatRotation(lt);
                    leader = _bodySegments[i - 1];
                    leaderPos = FootprintCenter(leader, lp, leaderRot);
                }
                
                bool valid; float targetS = AnticipatedTarget(leaderS, leaderPos, leaderRot, leader, w, i == 0, out valid);
                float gap = targetS - currentS;
                
                if (!valid || gap <= 0.005f)
                {
                    _rearStallFrames[w] = 0;
                    _dumpedWagonsThisEpisode.Remove(w);
                    _rearStallLastCheckedFrame[w] = simFrame;
                }
                else
                {
                    int lastChecked;
                    if (!_rearStallLastCheckedFrame.TryGetValue(w, out lastChecked) || lastChecked != simFrame)
                    {
                        _rearStallLastCheckedFrame[w] = simFrame;
                        if (!_rearStallFrames.ContainsKey(w)) _rearStallFrames[w] = 0;
                        _rearStallFrames[w]++;
                        
                        if (_rearStallFrames[w] > 30 && enableDiagnosticLog && !_dumpedWagonsThisEpisode.Contains(w))
                        {
                            _dumpedWagonsThisEpisode.Add(w);
                            _pendingSatRejectLog = $"[RearStall] Wagon {i} ({w.name}) no-progress. Gap={gap.ToString("R", System.Globalization.CultureInfo.InvariantCulture)}, cSpeed={cSpeed.ToString("R", System.Globalization.CultureInfo.InvariantCulture)}, dt={dt.ToString("R", System.Globalization.CultureInfo.InvariantCulture)}, frame={simFrame}";
                            DumpStallDiagnosticState("Rear-Only Stall", dt);
                        }
                    }
                }
            }
            
            EvaluatePhysicalPoseAtS(bestS, out Vector3 p, out Quaternion rot);
            _motionPlans[i] = new WagonPlan { dist = bestD, pos = p, rot = rot };
            if (UnityEngine.Mathf.Abs(cSpeed) > 0.001f) progressMade = true;
        }
        // --- END BACKTRACKING SAT LOOP ---

        // --- FINAL JOINT VALIDATION ON PROPOSED POSES ---
        Transform testLeader = transform;
        Vector3 testLeaderCenter = FootprintCenter(transform, headPosition, headRotation);
        Quaternion testLeaderRot = headRotation;
        Vector2 certPad = Vector2.one * couplingClearance;
        Vector2 testLeaderExtents = GetWagonExtents(transform, true) + certPad;

        bool finalJointsSafe = true;
        int failedJointIdx = -1;
        for (int i = 0; i < _bodySegments.Count; i++)
        {
            Transform wagon = _bodySegments[i];
            WagonPlan plan = _motionPlans[i];
            Footprint fp = GetFootprint(wagon, false);
            Vector3 wagonCenter = plan.pos + plan.rot * fp.center;
            Quaternion wagonRot = plan.rot;
            Vector2 wagonExtents = fp.extents + certPad;

            if (CheckOBBIntersection(testLeaderCenter, testLeaderRot, testLeaderExtents,
                wagonCenter, wagonRot, wagonExtents))
            {
                finalJointsSafe = false;
                failedJointIdx = i;
                break;
            }

            testLeader = wagon;
            testLeaderCenter = wagonCenter;
            testLeaderRot = wagonRot;
            testLeaderExtents = wagonExtents;
        }

        if (!finalJointsSafe)
        {
            if (enableDiagnosticLog)
                _pendingSatRejectLog = $"[SATReject] Final joint validation failed at wagon index {failedJointIdx}. Leader={testLeader.name}, Follower={_bodySegments[failedJointIdx].name}";
            return false;
        }

        // ALL SAT PASSED, COMMIT HEAD VISUALS
        if (!freezeHead)
        {
            _headRenderOffset = newHeadRenderOffset;
            _headOffsetVelocity = newHeadOffsetVelocity;
            _headTurnBlendRemaining = newHeadTurnBlend;
        }
        ApplyHeadVisual(headPosition, headRotation);
        float headAdvanceD = _headPathD - _lastCommittedHeadD;
        if (!freezeHead && _headPathD > _lastCommittedHeadD + 0.00001f) _hasCommittedIncomingRoute = true;
        _lastCommittedHeadD = _headPathD;

        float maxAvoidableExcess = 0f;
        for (int i = 0; i < _bodySegments.Count; i++)
        {
            if (i < _candidateVisualTargets.Length)
            {
                float targetS = _candidateVisualTargets[i].s;
                float bestS = RouteDToS(proposedD[i]);
                float exc = Mathf.Max(0f, targetS - bestS);
                if (exc > maxAvoidableExcess) maxAvoidableExcess = exc;
            }
        }
        _lastCommittedMaxAvoidableExcess = maxAvoidableExcess;
        if (dt > 0f)
        {
            _smoothedAvoidableExcess = maxAvoidableExcess > _smoothedAvoidableExcess
                ? Mathf.Lerp(_smoothedAvoidableExcess, maxAvoidableExcess, 1f - Mathf.Exp(-10f * dt))
                : Mathf.Lerp(_smoothedAvoidableExcess, maxAvoidableExcess, 1f - Mathf.Exp(-0.6f * dt));
        }
        else
        {
            _smoothedAvoidableExcess = maxAvoidableExcess;
        }
        _lastCommittedFollowerCurveLimit = minFollowerCurveLimit;
        
        // COMMIT PENDING GEOMETRY
        _cornerTrims.Clear();
        foreach (var kv in _pendingCornerTrims) _cornerTrims[kv.Key] = kv.Value;
        UndoMoveRecord owner = activeMoveRecord ?? activeSettlingRecord;
        if (owner != null)
        {
            if (owner.playbackTrimsSnapshot == null)
                owner.playbackTrimsSnapshot = new System.Collections.Generic.Dictionary<int, float>(_cornerTrims.Count);
            else
                owner.playbackTrimsSnapshot.Clear();
            foreach (var kv in _cornerTrims) owner.playbackTrimsSnapshot[kv.Key] = kv.Value;
            // A live prefix may be pruned before this move ends. Playback still
            // owns the earlier occurrence used by its start poses/snapshots.
            if (_hasInitialTurnCurve)
            {
                owner.playbackHasInitialTurnCurve = true;
                owner.playbackInitialTurnCurve = _initialTurnCurve;
                owner.playbackInitialTurnStartD = _initialTurnStartD;
            }
        }
        
        bool completedTunnel = false;

        for (int i = 0; i < _bodySegments.Count; i++)
        {
            UnityEngine.Transform wagon = _bodySegments[i];
            WagonPlan plan = _motionPlans[i];
            float oldD = _wagonCurrentDistances[wagon];
            if (dt > 0.0001f)
            {
                float ds = RouteDToS(plan.dist) - RouteDToS(oldD);
                float aMaxWagon = speed * 6f;
                if (_motionTickId > 0 &&
                    _wagonLastVelocityFrame.TryGetValue(wagon, out int prevFrame) &&
                    prevFrame == _motionTickId &&
                    _wagonLastVelocity.TryGetValue(wagon, out float prevFrameV) &&
                    _wagonLastDt.TryGetValue(wagon, out float prevFrameDt) &&
                    prevFrameDt > 0.0001f)
                {
                    float combinedDt = prevFrameDt + dt;
                    float momentumFloor = Mathf.Min(_consistSpeed * 0.65f, prevFrameV);
                    float effDs = (headAdvanceD > 0.0001f && _consistSpeed > 1f && !isUnloading && !isUndoing)
                        ? Mathf.Max(ds, Mathf.Max(momentumFloor, prevFrameV - aMaxWagon * dt) * dt)
                        : ds;
                    _wagonLastVelocity[wagon] = (prevFrameV * prevFrameDt + effDs) / combinedDt;
                    _wagonLastDt[wagon] = combinedDt;
                }
                else
                {
                    float stepV = ds / dt;
                    if (headAdvanceD > 0.0001f && _consistSpeed > 1f && !isUnloading && !isUndoing &&
                        (_wagonLastVelocity.TryGetValue(wagon, out float prevV) ||
                         _trialWagonVelocity.TryGetValue(wagon, out prevV)))
                    {
                        float momentumFloor = Mathf.Min(_consistSpeed * 0.65f, prevV);
                        stepV = Mathf.Max(stepV, Mathf.Max(momentumFloor, prevV - aMaxWagon * dt));
                    }
                    _wagonLastVelocity[wagon] = stepV;
                    _wagonLastDt[wagon] = dt;
                    _wagonLastVelocityFrame[wagon] = _motionTickId;
                }
            }
            else if (!_wagonLastVelocity.ContainsKey(wagon) && _trialWagonVelocity.TryGetValue(wagon, out float seededV))
            {
                _wagonLastVelocity[wagon] = seededV;
                _wagonLastDt[wagon] = _trialWagonDt.TryGetValue(wagon, out float seededDt) ? seededDt : dt;
                _wagonLastVelocityFrame[wagon] = _motionTickId;
            }
            _wagonCurrentDistances[wagon] = plan.dist;
            TunnelWagonState tunnel; if (_tunnelWagons.TryGetValue(wagon, out tunnel))
            {
                if (plan.dist < _routeOriginD - 0.0001f)
                {
                    float distBeforeEntry = _routeOriginD - plan.dist;
                    if (SampleChainedTunnelLegs(
                        tunnel.entryLegs,
                        distBeforeEntry,
                        tunnelEntryPosition,
                        tunnelEntryDirection,
                        out UnityEngine.Vector3 entryPos,
                        out UnityEngine.Vector3 entryFwd,
                        out float scaleFactor))
                    {
                        wagon.position = entryPos;
                        wagon.rotation = UnityEngine.Quaternion.LookRotation(entryFwd, UnityEngine.Vector3.up);
                        wagon.localScale = tunnel.originalScale * scaleFactor;
                        UpdateSegmentLayer(wagon.gameObject, entryFwd);
                    }
                    else
                    {
                        wagon.position = tunnelExitPosition + UnityEngine.Vector3.down * 0.18f;
                        wagon.localScale = UnityEngine.Vector3.zero;
                    }
                    continue;
                }
                tunnel.emergenceProgress = UnityEngine.Mathf.Min(1f, tunnel.emergenceProgress + dt / 0.15f);
                float t = UnityEngine.Mathf.SmoothStep(0f, 1f, tunnel.emergenceProgress);
                wagon.localScale = tunnel.originalScale * t;
                wagon.position = plan.pos;
                wagon.rotation = plan.rot;
                if (tunnel.emergenceProgress >= 1f)
                {
                    wagon.localScale = tunnel.originalScale;
                    foreach (UnityEngine.Collider collider in tunnel.colliders) if (collider != null) collider.enabled = true;
                    _tunnelWagons.Remove(wagon);
                    completedTunnel = true;
                }
            }
            else
            {
                wagon.position = plan.pos;
                wagon.rotation = plan.rot;
            }
            UpdateSegmentLayer(wagon.gameObject, plan.rot * UnityEngine.Vector3.forward);
        }
        CaptureCommittedPresentationRoute();
        if (completedTunnel && _tunnelWagons.Count == 0)
        {
            System.Action callback = allTunnelWagonsEmergedCallback;
            allTunnelWagonsEmergedCallback = null;
            if (callback != null) callback.Invoke();
            if (isMoving) BeginMoveRecord();
        }
        _trialWagonVelocity.Clear();
        _trialWagonDt.Clear();
        return true;
    }

    public static bool SampleChainedTunnelLegs(
        List<TunnelTrailLeg> legs,
        float distBehindLatestMouth,
        UnityEngine.Vector3 fallbackOrigin,
        UnityEngine.Vector3 fallbackDir,
        out UnityEngine.Vector3 position,
        out UnityEngine.Vector3 forward,
        out float scaleFactor)
    {
        if (legs == null || legs.Count == 0)
        {
            position = fallbackOrigin;
            forward = fallbackDir.sqrMagnitude > 0.001f ? fallbackDir.normalized : UnityEngine.Vector3.forward;
            scaleFactor = 0f;
            return false;
        }

        float remaining = UnityEngine.Mathf.Max(0f, distBehindLatestMouth);
        for (int legIdx = 0; legIdx < legs.Count; legIdx++)
        {
            TunnelTrailLeg leg = legs[legIdx];
            if (leg == null) continue;
            if (remaining <= leg.totalLength || legIdx == legs.Count - 1)
            {
                UnityEngine.Vector3 legOrigin = leg.points != null && leg.points.Count > 0 ? leg.points[0] : fallbackOrigin;
                SampleTunnelEntryTrail(leg.points, remaining, legOrigin, leg.fallbackDir, out position, out forward);
                float enterScale = UnityEngine.Mathf.SmoothStep(0f, 1f, UnityEngine.Mathf.Clamp01((remaining - 0.04f) / 0.36f));
                if (legIdx < legs.Count - 1)
                {
                    float distFromExit = UnityEngine.Mathf.Max(0f, leg.totalLength - remaining);
                    float exitScale = UnityEngine.Mathf.SmoothStep(0f, 1f, UnityEngine.Mathf.Clamp01((distFromExit - 0.02f) / 0.36f));
                    scaleFactor = UnityEngine.Mathf.Min(enterScale, exitScale);
                }
                else
                {
                    scaleFactor = enterScale;
                }
                return true;
            }
            remaining -= leg.totalLength;
        }

        position = fallbackOrigin;
        forward = fallbackDir.sqrMagnitude > 0.001f ? fallbackDir.normalized : UnityEngine.Vector3.forward;
        scaleFactor = 0f;
        return false;
    }

    public static void SampleTunnelEntryTrail(
        List<UnityEngine.Vector3> trail,
        float distBehindMouth,
        UnityEngine.Vector3 fallbackOrigin,
        UnityEngine.Vector3 fallbackDir,
        out UnityEngine.Vector3 position,
        out UnityEngine.Vector3 forward)
    {
        UnityEngine.Vector3 normFallback = fallbackDir.sqrMagnitude > 0.001f ? fallbackDir.normalized : UnityEngine.Vector3.forward;
        if (trail == null || trail.Count < 2)
        {
            position = fallbackOrigin - normFallback * distBehindMouth;
            forward = normFallback;
            return;
        }

        float remaining = UnityEngine.Mathf.Max(0f, distBehindMouth);
        const float cornerRadius = 0.30f;

        for (int k = 0; k < trail.Count - 1; k++)
        {
            UnityEngine.Vector3 a = trail[k];
            UnityEngine.Vector3 b = trail[k + 1];
            UnityEngine.Vector3 ab = b - a;
            float segLen = ab.magnitude;
            if (segLen < 0.0001f) continue;

            UnityEngine.Vector3 dirToMouth = (a - b) / segLen;
            if (remaining <= segLen || k == trail.Count - 2)
            {
                // Check corner fillet around vertex a (if k >= 1)
                if (k >= 1 && remaining < cornerRadius && segLen > cornerRadius)
                {
                    UnityEngine.Vector3 prev = trail[k - 1];
                    UnityEngine.Vector3 prevDir = (prev - a);
                    float prevLen = prevDir.magnitude;
                    if (prevLen > cornerRadius)
                    {
                        prevDir /= prevLen;
                        if (UnityEngine.Vector3.Angle(prevDir, dirToMouth) > 20f)
                        {
                            float t = UnityEngine.Mathf.Clamp01((cornerRadius - remaining) / (2f * cornerRadius));
                            UnityEngine.Vector3 p0 = a - dirToMouth * cornerRadius;
                            UnityEngine.Vector3 p2 = a + prevDir * cornerRadius;
                            float omt = 1f - t;
                            position = omt * omt * p0 + 2f * omt * t * a + t * t * p2;
                            UnityEngine.Vector3 tang = 2f * omt * (a - p0) + 2f * t * (p2 - a);
                            forward = tang.sqrMagnitude > 0.0001f ? tang.normalized : dirToMouth;
                            return;
                        }
                    }
                }

                // Check corner fillet around vertex b (if k + 2 < trail.Count)
                if (k + 2 < trail.Count && segLen - remaining < cornerRadius && segLen > cornerRadius)
                {
                    UnityEngine.Vector3 next = trail[k + 2];
                    UnityEngine.Vector3 nextDir = (b - next);
                    float nextLen = nextDir.magnitude;
                    if (nextLen > cornerRadius)
                    {
                        nextDir /= nextLen;
                        if (UnityEngine.Vector3.Angle(dirToMouth, nextDir) > 20f)
                        {
                            float distFromB = segLen - remaining;
                            float t = UnityEngine.Mathf.Clamp01((cornerRadius + distFromB) / (2f * cornerRadius));
                            UnityEngine.Vector3 p0 = b - nextDir * cornerRadius;
                            UnityEngine.Vector3 p2 = b + dirToMouth * cornerRadius;
                            float omt = 1f - t;
                            position = omt * omt * p0 + 2f * omt * t * b + t * t * p2;
                            UnityEngine.Vector3 tang = 2f * omt * (b - p0) + 2f * t * (p2 - b);
                            forward = tang.sqrMagnitude > 0.0001f ? tang.normalized : dirToMouth;
                            return;
                        }
                    }
                }

                position = a - dirToMouth * remaining;
                forward = dirToMouth;
                return;
            }

            remaining -= segLen;
        }

        position = fallbackOrigin - normFallback * distBehindMouth;
        forward = normFallback;
    }

    private bool NeedsSettling()
    {
        if (_tunnelWagons.Count > 0) return true;
        float s = RouteDToS(_headPathD);
        Vector3 p = FootprintCenter(transform, _headVisualPosition, _headVisualRotation);
        Quaternion q = _headVisualRotation;
        Transform leader = transform;
        for (int i = 0; i < _bodySegments.Count; i++)
        {
            Transform wagon = _bodySegments[i];
            if (wagon == null || !_wagonCurrentDistances.TryGetValue(wagon, out float d)) continue;
            bool valid; float target = AnticipatedTarget(s, p, q, leader, wagon, i == 0, out valid);
            float current = RouteDToS(d);
            if (valid && target > current + 0.002f) return true;
            s = current;
            EvaluatePhysicalPoseAtS(current, out Vector3 root, out q);
            p = FootprintCenter(wagon, root, q);
            leader = wagon;
        }
        return _headRenderOffset.sqrMagnitude > 0.000001f || _headTurnBlendRemaining > 0f;
    }

    
        private void RunMotionPhase()
    {
        if (isUnloading)
        {
            HandleUnloading();
        }
        else if (isMoving)
        {
            MoveAll();
        }
    }

    private void RunSettlingPhase()
    {
        if (isTunneling || shovelControlsLocked || boomerangControlsLocked)
        {
            SyncVisualToLogicalHead();
            for (int wi = 0; wi < _bodySegments.Count; wi++)
            {
                Transform w = _bodySegments[wi];
                if (w != null) { _wagonLastVelocity[w] = 0f; _wagonLastDt[w] = 0f; }
            }
            _unconsumedTime = 0f;
            return;
        }
        if (undoControlsLocked || isUndoing) 
        {
            for (int wi = 0; wi < _bodySegments.Count; wi++)
            {
                Transform w = _bodySegments[wi];
                if (w != null) { _wagonLastVelocity[w] = 0f; _wagonLastDt[w] = 0f; }
            }
            _unconsumedTime = 0f;
            return;
        }
        if (!SimulationClock.isSimulating && GameManager.Instance != null && (GameManager.Instance.isGameOver || GameManager.Instance.isLevelComplete)) 
        {
            _unconsumedTime = 0f;
            return;
        }
        if (currentOutcome == TrainSimulationOutcome.SelfCollision || currentOutcome == TrainSimulationOutcome.DeadEnd || currentOutcome == TrainSimulationOutcome.SetupFailed)
        {
            _unconsumedTime = 0f;
            return;
        }

        if (isMoving) return;
        
        _consistSpeed = 0f;
        _lastAcceptedStepDt = 0f;
        if (_unconsumedTime <= 0.00001f) return;
        if (_idleSettlingComplete && _tunnelWagons.Count == 0 && _headRenderOffset.sqrMagnitude <= 0.000001f && _headTurnBlendRemaining <= 0f)
        {
            _unconsumedTime = 0f;
            return;
        }
        
        UpdatePathSegments();
        UndoMoveRecord owner = activeMoveRecord ?? activeSettlingRecord;
        bool pM1; 
        if (NeedsSettling())
        {
            if (SlideWagons(_unconsumedTime, isUnloading, out pM1))
            {
                if (owner == (activeMoveRecord ?? activeSettlingRecord)) AdvanceRecordClock(_unconsumedTime);
                RecordFrameSnapshot();
                _unconsumedTime = 0f;
            }
            else
            {
                for (int wi = 0; wi < _bodySegments.Count; wi++)
                {
                    Transform w = _bodySegments[wi];
                    if (w != null)
                    {
                        if (_motionTickId > 0 && _wagonLastVelocityFrame.TryGetValue(w, out int lastFrame) && lastFrame == _motionTickId)
                        {
                            continue;
                        }
                        _wagonLastVelocity[w] = 0f;
                        _wagonLastDt[w] = _unconsumedTime;
                    }
                }
                _unconsumedTime = 0f;
            }
        }
        else
        {
            _idleSettlingComplete = true;
            for (int wi = 0; wi < _bodySegments.Count; wi++)
            {
                Transform w = _bodySegments[wi];
                if (w != null)
                {
                    if (_motionTickId > 0 && _wagonLastVelocityFrame.TryGetValue(w, out int lastFrame) && lastFrame == _motionTickId)
                    {
                        continue;
                    }
                    _wagonLastVelocity[w] = 0f;
                    _wagonLastDt[w] = _unconsumedTime;
                }
            }
            _unconsumedTime = 0f;
        }
    }

    public void TickMovementPhases(float dt)
    {
        _motionTickId++;
        _unconsumedTime = dt;
        
        bool locked = false;
        if (isTunneling || shovelControlsLocked || boomerangControlsLocked || undoControlsLocked || isUndoing) locked = true;
        if (!SimulationClock.isSimulating && GameManager.Instance != null && (GameManager.Instance.isGameOver || GameManager.Instance.isLevelComplete)) locked = true;
        if (currentOutcome == TrainSimulationOutcome.SelfCollision || currentOutcome == TrainSimulationOutcome.DeadEnd || currentOutcome == TrainSimulationOutcome.SetupFailed) locked = true;

        if (!locked)
        {
            RunMotionPhase();
        }

        RunSettlingPhase();
    }

    private void LateUpdate()
    {
        RunSettlingPhase();
        RefreshTrainPresentation();
    }

    private int _blockedFramesCount = 0;
    private System.Collections.Generic.Dictionary<UnityEngine.Transform, int> _rearStallFrames = new System.Collections.Generic.Dictionary<UnityEngine.Transform, int>();
    private System.Collections.Generic.Dictionary<UnityEngine.Transform, int> _rearStallLastCheckedFrame = new System.Collections.Generic.Dictionary<UnityEngine.Transform, int>();
    private System.Collections.Generic.HashSet<UnityEngine.Transform> _dumpedWagonsThisEpisode = new System.Collections.Generic.HashSet<UnityEngine.Transform>();
	private bool _hasDumpedStallThisEpisode = false;
    private System.Collections.Generic.Dictionary<int, string> _wagonDiagnosticStates = new System.Collections.Generic.Dictionary<int, string>();
    private void TryPromoteClearedLateBeziers()
    {
        if (_currentPathSegments == null || _currentPathSegments.Count == 0 || _cornerTrims.Count == 0 || isUndoing || isTunneling)
            return;

        const float exitMargin = 0.02f;
        const float entryMargin = 0.02f;
        bool promotedAny = false;

        for (int i = 0; i < _currentPathSegments.Count; i++)
        {
            TrackGeometry.PathSegment seg = _currentPathSegments[i];
            if (!seg.isBezier || seg.cornerId < 0)
                continue;

            if (!_cornerTrims.TryGetValue(seg.cornerId, out float savedTrim) || savedTrim >= -0.5f)
                continue;

            float R = -savedTrim - 1f;
            if (R <= 0.05f)
                continue;

            float E = _cornerTrims.TryGetValue(~seg.cornerId, out float savedE) ? savedE : 0f;
            if (E >= R - 0.02f)
                continue;

            float cornerGlobalD = _routeOriginD + seg.polyDEnd - R;
            float currentZoneMinD = cornerGlobalD - E - 0.01f;
            float zoneMaxD = cornerGlobalD + R + exitMargin;

            if (_headPathD <= zoneMaxD)
                continue;

            float nearestAheadD = _headPathD;
            bool nearestAheadIsHead = true;
            float nearestBehindD = float.NegativeInfinity;
            bool occupied = false;

            for (int wi = 0; wi < _bodySegments.Count; wi++)
            {
                Transform w = _bodySegments[wi];
                if (w == null) continue;
                if (!_wagonCurrentDistances.TryGetValue(w, out float wd))
                {
                    occupied = true;
                    break;
                }
                if (wd >= currentZoneMinD && wd <= zoneMaxD)
                {
                    occupied = true;
                    break;
                }
                if (wd > zoneMaxD)
                {
                    if (wd < nearestAheadD)
                    {
                        nearestAheadD = wd;
                        nearestAheadIsHead = false;
                    }
                }
                else
                {
                    if (wd > nearestBehindD) nearestBehindD = wd;
                }
            }

            if (occupied)
                continue;

            float maxSafeEntry = float.IsNegativeInfinity(nearestBehindD)
                ? R
                : Mathf.Min(R, cornerGlobalD - nearestBehindD - entryMargin);

            bool promoteToFullArc = maxSafeEntry >= R - 0.02f;
            if (!promoteToFullArc && maxSafeEntry <= E + 0.08f)
                continue;

            if (!float.IsNegativeInfinity(nearestBehindD))
            {
                float minSafeGap = (nearestAheadIsHead ? 0.72f : 0.66f) * Mathf.Max(gridSize, 0.1f);
                float targetE = promoteToFullArc ? R : maxSafeEntry;
                float newCurveArcS = promoteToFullArc ? (Mathf.PI * 0.5f * R) : ((targetE + R) * 0.90f);
                float aheadExtra = nearestAheadD - (cornerGlobalD + R);
                float behindExtra = (cornerGlobalD - targetE) - nearestBehindD;
                if (newCurveArcS + aheadExtra + behindExtra < minSafeGap)
                    continue;
            }

            if (promoteToFullArc)
            {
                _cornerTrims[seg.cornerId] = R;
                _cornerTrims.Remove(~seg.cornerId);
                _pendingCornerTrims[seg.cornerId] = R;
                _pendingCornerTrims.Remove(~seg.cornerId);
            }
            else
            {
                _cornerTrims[~seg.cornerId] = maxSafeEntry;
                _pendingCornerTrims[~seg.cornerId] = maxSafeEntry;
            }
            promotedAny = true;
        }

        if (promotedAny)
        {
            _pathKeyValid = false;
            _virtualCacheTick = -1;
            _idleSettlingComplete = false;
        }
    }

private void MoveAll()
	{
		
		
		
		
		
		
		
		
		
		
		
		
		
		
		
		
		
		
		
		
		
		
		
		
		
		
		
		
		
		
		
		
		
		
		
		
		
		
		
		
		
		
		
		
		        foreach (UnityEngine.Transform wagon in _bodySegments)
        {
            if (wagon == null) continue;
            if (!_wagonCurrentDistances.TryGetValue(wagon, out float d))
            {
                if (enableDiagnosticLog) UnityEngine.Debug.LogError($"[Invariant Violation] Live wagon {wagon.name} missing D cursor! Movement safely aborted.");
                isMoving = false;
                currentOutcome = TrainSimulationOutcome.SetupFailed;
                CheckAndReleasePendingTools();
                return;
            }
            if (float.IsNaN(d) || float.IsInfinity(d))
            {
                if (enableDiagnosticLog) UnityEngine.Debug.LogError($"[Invariant Violation] Live wagon {wagon.name} has InvalidNumericCursor {d}! Movement safely aborted.");
                isMoving = false;
                currentOutcome = TrainSimulationOutcome.SetupFailed;
                CheckAndReleasePendingTools();
                return;
            }
        }
if (speed <= 0.0001f)
		{
			return;
		}
		_idleSettlingComplete = false;
		float frameStartSpeed = _consistSpeed;
		int num2 = 0;
		float substepPacedSpeed = speed;
		while (_unconsumedTime > 1E-05f && isMoving && ++num2 <= 192)
		{
			TryPromoteClearedLateBeziers();
			UpdatePathSegments();
			float num3 = Vector3.Distance(transform.position, targetPosition);
			if (num3 < 1E-05f)
			{
				isMoving = false;
				_consistSpeed = 0f;
				_lastAcceptedStepDt = 0f;
				break;
			}
			float num4 = RouteDToS(_headPathD);
			float num5 = RouteDToS(_routeOriginD + _historyLengthD + Vector3.Distance(_gridTrail[0], targetPosition));
			float num6 = Mathf.Max(0f, num5 - num4);
			if (num6 < 1E-06f)
			{
				if (num3 > 0.001f)
				{
					_pathKeyValid = false;
					UpdatePathSegments();
					num4 = RouteDToS(_headPathD);
					num5 = RouteDToS(_routeOriginD + _historyLengthD + Vector3.Distance(_gridTrail[0], targetPosition));
					num6 = Mathf.Max(0f, num5 - num4);
				}
				if (num6 < 1E-06f)
				{
					isMoving = false;
					isGeometryBlocked = false;
					_consistSpeed = 0f;
					_lastAcceptedStepDt = 0f;
					break;
				}
			}

			float targetSpeed = speed;

			// 1. Head curvature limit with kinematic anticipatory deceleration
			float headCurveCap = ComputeCurveSpeedLimitAtS(num4, speed);

			// 1b. Unresolved junction approach envelope:
			// Look ahead through forced/known segments to detect upcoming unresolved decisions early.
			float vTurnLimit = Mathf.Min(speed, Mathf.Max(2.50f, speed * 0.72f));
			float aApproachDecel = speed * 3.0f;
			float lookaheadHorizon = Mathf.Max(0f, (speed * speed - vTurnLimit * vTurnLimit) / (2f * aApproachDecel)) + CornerRadius + 0.5f * Mathf.Max(gridSize, 0.5f);

			Vector3 currTarget = targetPosition;
			Vector3 currIncoming = targetPosition - (_gridTrail.Count > 0 ? _gridTrail[0] : transform.position);
			currIncoming.y = 0f;
			if (currIncoming.sqrMagnitude > 0.0001f) currIncoming.Normalize();
			else { currIncoming = currentDirection; currIncoming.y = 0f; if (currIncoming.sqrMagnitude > 0.5f) currIncoming.Normalize(); }

			float distAccum = num6;
			bool hasBuffered = hasBufferedInput;
			Vector3 bufferedDir = bufferedDirection;

			for (int step = 0; step < 6 && distAccum <= lookaheadHorizon; step++)
			{
				bool stepResolved = false;
				Vector3 nextDir = Vector3.zero;

				if (step == 0 && _isBranchCommitted && Vector3.Distance(_committedTargetPosition, currTarget) < 0.001f)
				{
					stepResolved = true;
					nextDir = _committedNextDirection;
				}
				else
				{
					var choices = GetValidDirections(currTarget);
					if (currIncoming.sqrMagnitude > 0.5f)
					{
						choices.RemoveAll(d => Vector3.Dot(d, currIncoming) < -0.9f);
					}

					if (gridNavigator != null && gridNavigator.IsBridge(currTarget) && choices.Contains(currIncoming))
					{
						stepResolved = true;
						nextDir = currIncoming;
					}
					else if (choices.Count == 1)
					{
						stepResolved = true;
						nextDir = choices[0];
						if (hasBuffered && nextDir == bufferedDir) hasBuffered = false;
					}
					else if (hasBuffered && choices.Contains(bufferedDir) &&
					         !IsBlockedCorridorChoice(currTarget, bufferedDir, choices))
					{
						stepResolved = true;
						nextDir = bufferedDir;
						hasBuffered = false;
					}
				}

				if (!stepResolved)
				{
					float dApproach = Mathf.Max(0f, distAccum - CornerRadius);
					float junctionCap = (float)Math.Sqrt(vTurnLimit * vTurnLimit + 2f * aApproachDecel * dApproach);
					if (junctionCap < headCurveCap) headCurveCap = junctionCap;
					break;
				}

				if (nextDir.sqrMagnitude > 0.5f && gridNavigator != null)
				{
					Vector3 nextWaypoint = gridNavigator.CalculateNextTarget(currTarget, nextDir, pathTrainY, bridgeTrainY);
					float segLen = Vector3.Distance(new Vector3(currTarget.x, 0, currTarget.z), new Vector3(nextWaypoint.x, 0, nextWaypoint.z));
					if (segLen < 0.001f) break;
					distAccum += segLen;
					currIncoming = nextDir;
					currTarget = nextWaypoint;
				}
				else
				{
					break;
				}
			}

			if (headCurveCap < targetSpeed) targetSpeed = headCurveCap;

			// 2. Consist curve coordination: coordinate with followers currently traversing curves
			if (_lastCommittedFollowerCurveLimit > 0.001f)
			{
				float curveCoordCap = Mathf.Max(speed * 0.60f, _lastCommittedFollowerCurveLimit);
				if (curveCoordCap < targetSpeed) targetSpeed = curveCoordCap;
			}

			if (_currentPathSegments != null && _currentPathSegments.Count > 0)
			{
				bool anyMemberNearBezier = false;
				for (int si = 0; si < _currentPathSegments.Count && !anyMemberNearBezier; si++)
				{
					var segment = _currentPathSegments[si];
					if (!segment.isBezier) continue;
					if (num4 >= segment.arcSStart - 0.45f && num4 <= segment.arcSEnd + 0.05f)
					{
						anyMemberNearBezier = true;
						break;
					}
					for (int wi = 0; wi < _bodySegments.Count; wi++)
					{
						Transform w = _bodySegments[wi];
						if (w == null) continue;
						float ws = RouteDToS(_wagonCurrentDistances[w]);
						if (ws >= segment.arcSStart - 0.45f && ws <= segment.arcSEnd + 0.05f)
						{
							anyMemberNearBezier = true;
							break;
						}
					}
				}
				if (anyMemberNearBezier)
				{
					float sharedBezierCap = _lastCommittedFollowerCurveLimit > 0.001f
						? Mathf.Max(speed * 0.55f, _lastCommittedFollowerCurveLimit)
						: speed * 0.55f;
					targetSpeed = Mathf.Min(targetSpeed, sharedBezierCap);
				}
			}

			// 3. Avoidable excess gap recovery: smoothed envelope avoids per-wagon sawtooth braking
			if (_smoothedAvoidableExcess > 0.35f)
			{
				float rawTension = speed - (_smoothedAvoidableExcess - 0.35f) * 3.2f;
				if (_smoothedAvoidableExcess > 0.85f)
					rawTension -= (_smoothedAvoidableExcess - 0.85f) * 4.5f;
				float floorFraction = _smoothedAvoidableExcess > 0.75f ? 0.35f : 0.55f;
				float tensionLimit = Mathf.Max(speed * floorFraction, rawTension);
				if (tensionLimit < targetSpeed) targetSpeed = tensionLimit;
			}

			targetSpeed = Mathf.Min(targetSpeed, substepPacedSpeed);
			targetSpeed = Mathf.Min(speed, Mathf.Max(0.2f, targetSpeed));

			float distCap = Mathf.Min(num6, 0.06f * Mathf.Max(gridSize, 0.1f));

			// 4. Rate bounding: ensure neither whole-frame nor substep positive or negative acceleration exceeds aMax = speed * 6f
			float aMax = speed * 6f;
			float headPacedSpeed;
			if (targetSpeed > _consistSpeed)
			{
				float vFrameCap = frameStartSpeed + aMax * SimulationClock.DeltaTime;
				float vTimeBound = _consistSpeed + aMax * _unconsumedTime;
				float vDistBound = 0.5f * (_consistSpeed + (float)Math.Sqrt(_consistSpeed * _consistSpeed + 4f * aMax * distCap));
				float vAllowed = Mathf.Min(vFrameCap, Mathf.Min(vTimeBound, vDistBound));

				if (_lastAcceptedStepDt > 0.001f)
				{
					float B = _consistSpeed + 0.5f * aMax * _lastAcceptedStepDt;
					float C = 0.5f * aMax * distCap;
					float vMidDist = 0.5f * (B + (float)Math.Sqrt(B * B + 4f * C));
					float vMidTime = _consistSpeed + aMax * 0.5f * (_lastAcceptedStepDt + _unconsumedTime);
					vAllowed = Mathf.Min(vAllowed, Mathf.Min(vMidDist, vMidTime));
				}

				headPacedSpeed = Mathf.Min(targetSpeed, vAllowed);
			}
			else
			{
				float vFrameFloor = frameStartSpeed - aMax * SimulationClock.DeltaTime;
				float vTimeFloor = _consistSpeed - aMax * _unconsumedTime;
				float vDistFloor = 0f;
				if (_consistSpeed * _consistSpeed > 4f * aMax * distCap)
				{
					vDistFloor = 0.5f * (_consistSpeed + (float)Math.Sqrt(_consistSpeed * _consistSpeed - 4f * aMax * distCap));
				}
				float vFloor = Mathf.Max(vFrameFloor, Mathf.Max(vTimeFloor, vDistFloor));

				if (_lastAcceptedStepDt > 0.001f)
				{
					float B = _consistSpeed - 0.5f * aMax * _lastAcceptedStepDt;
					float C = 0.5f * aMax * distCap;
					float vMidDistFloor = 0f;
					if (B > 0f && B * B > 4f * C)
					{
						vMidDistFloor = 0.5f * (B + (float)Math.Sqrt(B * B - 4f * C));
					}
					float vMidTimeFloor = _consistSpeed - aMax * 0.5f * (_lastAcceptedStepDt + _unconsumedTime);
					vFloor = Mathf.Max(vFloor, Mathf.Max(vMidDistFloor, vMidTimeFloor));
				}

				headPacedSpeed = Mathf.Max(targetSpeed, vFloor);
			}

			headPacedSpeed = Mathf.Min(headPacedSpeed, headCurveCap);
			headPacedSpeed = Mathf.Min(speed, Mathf.Max(0.0001f, headPacedSpeed));

			float num7 = Mathf.Min(num6, headPacedSpeed * _unconsumedTime);
			Vector3 position = transform.position;
			Quaternion rotation = transform.rotation;
			float headPathD = _headPathD;
			bool flag = false;
			float num8 = 0f;
			UndoMoveRecord undoMoveRecord = activeMoveRecord;
			for (int i = 0; i < 9; i++)
			{
				// The first trial always runs: at very high frame rates a valid
				// launch step (aMax * dt^2) is far below the retry floor.
				if (!(num7 > 0f) || (i > 0 && !(num7 > 5E-05f)))
				{
					break;
				}
				float num9 = RouteSToD(num4 + num7);
				transform.position = Vector3.MoveTowards(position, targetPosition, Mathf.Max(0f, num9 - headPathD));
				num8 = num7 / Mathf.Max(headPacedSpeed, 0.0001f);
				if (currentDirection.sqrMagnitude > 0.5f)
				{
					transform.rotation = FlatRotation(currentDirection);
				}
				if (SlideWagons(num8, freezeHead: false, out var _))
				{
					flag = true;
					break;
				}
				transform.position = position;
				transform.rotation = rotation;
				ApplyHeadVisual(_headVisualPosition, _headVisualRotation);
				_headPathD = headPathD;
				if (_headAngularRetryScale < 1f)
				{
					// Reduce SPEED rather than halving distance and time together.
					// Consume exactly the accepted step's real dt, within the same
					// remaining frame budget; no independent head-rotation lag.
					substepPacedSpeed = Mathf.Max(0.0001f, headPacedSpeed * _headAngularRetryScale);
					headPacedSpeed = substepPacedSpeed;
					num7 = Mathf.Min(num7, headPacedSpeed * _unconsumedTime);
				}
				else num7 *= 0.5f;
			}
			if (!flag)
			{
				if (!_isHeadStallEpisodeActive)
				{
					_isHeadStallEpisodeActive = true;
					_headStallStartPosition = position;
					if (enableDiagnosticLog)
					{
						Debug.Log(string.Format("[HeadStall] Head blocked at ({0:F3},{1:F3},{2:F3}), D={3:F4}. Target=({4:F3},{5:F3},{6:F3}), remaining={7:F4}", new object[8]
						{
							transform.position.x,
							transform.position.y,
							transform.position.z,
							headPathD,
							targetPosition.x,
							targetPosition.y,
							targetPosition.z,
							Vector3.Distance(transform.position, targetPosition)
						}));
						if (!string.IsNullOrEmpty(_pendingSatRejectLog))
						{
							Debug.Log(_pendingSatRejectLog);
						}
					}
				}
				_headPathD = headPathD;
				num7 = 0f;
				num8 = Mathf.Min(_unconsumedTime, 0.05f);
				if (SlideWagons(num8, freezeHead: true, out var progressMade2) & progressMade2)
				{
					flag = true;
					_headStallAccumulatedTime += num8;
					headPacedSpeed = 0f;
				}
			}
			if (!flag)
			{
				_consistSpeed *= 0.5f;
				_lastAcceptedStepDt = 0f;
				_blockedFramesCount++;
				_headStallAccumulatedTime += _unconsumedTime;
				if (SimulationClock.FrameCount != _lastStallFrame)
				{
					_headStallFrames++;
					_lastStallFrame = SimulationClock.FrameCount;
				}
				if (_blockedFramesCount > 5)
				{
					isGeometryBlocked = true;
					currentOutcome = TrainSimulationOutcome.GeometryBlocked;
					DumpStallDiagnosticState("BlockedFramesCount > 5", num8);
					if (logBlockedMotion && !_blockedMotionReported)
					{
						Debug.LogWarning("Consist stuck for multiple frames. Attempting to unblock tools.", this);
					}
					_blockedMotionReported = true;
					if (!CheckAndReleasePendingTools() && hasBufferedInput && _gridTrail.Count > 0 && Vector3.Distance(transform.position, _gridTrail[0]) < 0.001f)
					{
						Vector3 input = bufferedDirection;
						hasBufferedInput = false;
						SubmitDirection(input);
					}
				}
				break;
			}
			_unconsumedTime = Mathf.Max(0f, _unconsumedTime - num8);
			_consistSpeed = headPacedSpeed;
			_lastAcceptedStepDt = num8;
			if (undoMoveRecord == activeMoveRecord)
			{
				AdvanceRecordClock(num8);
			}
			bool flag2 = Vector3.Distance(transform.position, targetPosition) < 0.0001f;
			if (flag2)
			{
				transform.position = targetPosition;
				_gridTrail.Insert(0, transform.position);
				if (undoMoveRecord != null)
				{
					AppendRoutePoint(undoMoveRecord, transform.position);
				}
				_pathKeyValid = false;
			}
			RecordFrameSnapshot();
			if (_isHeadStallEpisodeActive && Vector3.Distance(transform.position, _headStallStartPosition) > 0.005f)
			{
				_blockedFramesCount = 0;
				_headStallFrames = 0;
				_headStallAccumulatedTime = 0f;
				_isHeadStallEpisodeActive = false;
				_hasDumpedStallThisEpisode = false;
				_pendingSatRejectLog = null;
				isGeometryBlocked = false;
				_blockedMotionReported = false;
				currentOutcome = TrainSimulationOutcome.Running;
			}
			else if (_isHeadStallEpisodeActive)
			{
				_consistSpeed *= 0.85f;
				if (SimulationClock.FrameCount != _lastStallFrame)
				{
					_headStallFrames++;
					_lastStallFrame = SimulationClock.FrameCount;
				}
				if (!isUnloading && !isUndoing && (_headStallFrames > 8 || _headStallAccumulatedTime >= 0.4f))
				{
					isGeometryBlocked = true;
					currentOutcome = TrainSimulationOutcome.GeometryBlocked;
					DumpStallDiagnosticState("BlockedFramesCount > 5", num8);
					if (logBlockedMotion && !_blockedMotionReported)
					{
						Debug.LogWarning("Head stalled: followers settling but head cannot advance. Surfacing blocked state.", this);
					}
					_blockedMotionReported = true;
					_blockedFramesCount = Mathf.Max(_blockedFramesCount, 6);
					if (!CheckAndReleasePendingTools() && hasBufferedInput && _gridTrail.Count > 0 && Vector3.Distance(transform.position, _gridTrail[0]) < 0.001f)
					{
						Vector3 input2 = bufferedDirection;
						hasBufferedInput = false;
						SubmitDirection(input2);
					}
					break;
				}
			}
			UpdateSegmentLayer(gameObject, currentDirection);
			if (CheckBodyCollision())
			{
				FinalizeActiveMove();
				break;
			}
			if (flag2)
			{
				OnArriveAtGridPoint();
				if (!isMoving)
				{
					_consistSpeed = 0f;
					_lastAcceptedStepDt = 0f;
				}
			}
		}
		if (!isMoving)
		{
			_consistSpeed = 0f;
			_lastAcceptedStepDt = 0f;
		}
	}

private void AdvanceRecordClock(float dt)
	{
		if (activeMoveRecord != null || activeSettlingRecord != null)
		{
			_currentRecordTime += Mathf.Max(0f, dt);
		}
	}

private float GetMaxOccupiedTrailDistance()
	{
		return GetTotalTargetTrailDistance();
	}

private float GetTotalTargetTrailDistance()
	{
		UpdatePathSegments();
		float num = _headPathD;
		foreach (Transform bodySegment in _bodySegments)
		{
			if (bodySegment != null)
			{
			    if (_wagonCurrentDistances.TryGetValue(bodySegment, out var value))
			    {
				    num = UnityEngine.Mathf.Min(num, value);
			    }
                else
                {
                    if (enableDiagnosticLog) UnityEngine.Debug.LogError($"[Invariant Violation] Live wagon {bodySegment.name} is missing its D cursor in _wagonCurrentDistances! History pruning is aborted.");
                    return float.NaN;
                }
            }
		}
		return UnityEngine.Mathf.Max(0f, _headPathD - num);
	}

public string _lastSpawnFailureReason;
    public Transform AddBodySegment(Color color, MineralType type)
	{
		_lastSpawnFailureReason = null;
		if (bodySegmentPrefab == null)
		{
            _lastSpawnFailureReason = "bodySegmentPrefab is null";
			return null;
		}
		float spawnDistanceForNewWagon = GetSpawnDistanceForNewWagon(null, out _lastSpawnFailureReason);
		if (float.IsNaN(spawnDistanceForNewWagon))
		{
			return null;
		}
		EvaluatePhysicalPoseAtS(RouteDToS(spawnDistanceForNewWagon), out var position, out var rotation);
		Transform val = AddBodySegmentInternal(color, type, position, rotation);
		if (val != null)
		{
			_wagonCurrentDistances[val] = spawnDistanceForNewWagon;
			_idleSettlingComplete = false;
		}
        else
        {
            _lastSpawnFailureReason = "AddBodySegmentInternal returned null";
        }
		return val;
	}




void AppendRoutePoint(UndoMoveRecord record, Vector3 point)
	{
		
		
		
		if (record.routePoints.Count == 0 || Vector3.Distance(record.routePoints[record.routePoints.Count - 1], point) > 1E-05f)
		{
			record.routePoints.Add(point);
		}
	}




private float GetSpawnDistanceForNewWagon(Transform newWagon, out string failureReason)
    {
        failureReason = null;
        UpdatePathSegments();
        float leaderD = _headPathD;
        float leaderS = RouteDToS(leaderD);
        Vector3 leaderPos = FootprintCenter(transform, _headVisualPosition, _headVisualRotation);
        Quaternion leaderRot = _headVisualRotation;
        Transform leader = transform;
        bool isHead = true;

        if (_bodySegments.Count > 0)
        {
            leader = _bodySegments[_bodySegments.Count - 1];
            if (leader == null || !_wagonCurrentDistances.TryGetValue(leader, out leaderD))
            {
                failureReason = "Tail cursor missing in _wagonCurrentDistances";
                return float.NaN;
            }
            leaderS = RouteDToS(leaderD);
            Vector3 rootPos;
            EvaluatePhysicalPoseAtS(leaderS, out rootPos, out leaderRot);
            leaderPos = FootprintCenter(leader, rootPos, leaderRot);
            isHead = false;
        }

        if (float.IsNaN(leaderD) || float.IsInfinity(leaderD) || float.IsNaN(leaderS) || float.IsInfinity(leaderS))
        {
            failureReason = "InvalidNumericLeaderCursor";
            return float.NaN;
        }

        Transform member = newWagon != null ? newWagon : (bodySegmentPrefab != null ? bodySegmentPrefab.transform : null);
        if (member == null)
        {
            failureReason = "Missing prefab for footprint eval";
            return float.NaN;
        }

        Footprint footprint = GetFootprint(member, false);
        if (newWagon == null && useCompactProfile)
        {
            footprint.extents = new UnityEngine.Vector2(footprint.extents.x * compactBodyScaleMultiplier.x, footprint.extents.y * compactBodyScaleMultiplier.z);
            footprint.center = UnityEngine.Vector3.Scale(footprint.center, compactBodyScaleMultiplier);
        }
        Vector2 myExtents = footprint.extents;
        Vector2 leaderExtents = GetWagonExtents(leader, isHead);
        
        bool targetValid;
        float targetS = AnticipatedTargetForFootprint(leaderS, leaderPos, leaderRot, leader,
            leaderExtents, footprint, out targetValid);
        if (!targetValid)
        {
            failureReason = "No safe forecast slot for prospective footprint";
            return float.NaN;
        }
        float startD = RouteSToD(targetS);
        float stepD = 0.025f * UnityEngine.Mathf.Max(gridSize, 0.1f);
        
        float bestD = float.NaN;
        bool outOfBounds = false;
        for (int step = 0; step < 80; step++)
        {
            float testD = startD - step * stepD;
            if (_tunnelWagons.Count == 0 && testD < _routeOriginD - 0.001f) 
            {
                outOfBounds = true;
                break;
            }

            if (IsSafeAtS(RouteDToS(testD), leaderPos, leaderRot, leaderExtents, myExtents, footprint, 0f)
                && IsForecastSlotSafeD(testD, leaderExtents, footprint))
            {
                if (step == 0) { bestD = testD; break; }
                
                float safeD = testD;
                float unsafeD = testD + stepD;
                for (int i = 0; i < 12 && (unsafeD - safeD) > 0.0001f; i++)
                {
                    float midD = (safeD + unsafeD) * 0.5f;
                    if (IsSafeAtS(RouteDToS(midD), leaderPos, leaderRot, leaderExtents, myExtents, footprint, 0f)
                        && IsForecastSlotSafeD(midD, leaderExtents, footprint))
                        safeD = midD;
                    else
                        unsafeD = midD;
                }
                bestD = safeD;
                break;
            }
        }

        if (float.IsNaN(bestD))
        {
            if (outOfBounds) failureReason = "NoRetainedHistory / OutOfDomain";
            else failureReason = "Canonical SAT rejected (Search Budget Exhausted)";
            return float.NaN;
        }
        
        if (_tunnelWagons.Count == 0 && bestD < _routeOriginD - 0.001f)
        {
            failureReason = $"Slot D {bestD:R} out of bounds (Origin: {_routeOriginD:R})";
            return float.NaN;
        }
            
        return bestD;
    }

	private void DumpStallDiagnosticState(string triggerReason, float stepDt = 0f)
    {
        if (!enableDiagnosticLog) return;
        if (_hasDumpedStallThisEpisode && triggerReason != "Rear-Only Stall") return; // Allow rear stalls to bypass latch
        if (triggerReason != "Rear-Only Stall") _hasDumpedStallThisEpisode = true;

        try {
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        sb.AppendLine($"[Stall Diagnostic Dump] Reason: {triggerReason}");
        sb.AppendLine($"Compiled MotionBuildId: {MotionBuildId}; Unity: {Application.unityVersion}");
#if UNITY_EDITOR
        // Label these as on-disk hashes: hot reload / disabled domain reload can
        // otherwise make a source-file hash look like proof of the running build.
        foreach (string sourceName in new[] { "TrainController3D.cs", "TrainController3D.Motion.cs", "TrackGeometry.cs", "Wagon3D.cs" })
        {
            string sourcePath = System.IO.Path.Combine(Application.dataPath, "Scripts", sourceName);
            if (!System.IO.File.Exists(sourcePath)) continue;
            using (var hash = System.Security.Cryptography.SHA256.Create())
                sb.AppendLine($"OnDiskSHA256 {sourceName}: {BitConverter.ToString(hash.ComputeHash(System.IO.File.ReadAllBytes(sourcePath))).Replace("-", "")}");
        }
#endif
        sb.AppendLine($"Time: {System.DateTime.Now}");
        sb.AppendLine($"_pendingSatRejectLog: {_pendingSatRejectLog}");
        sb.AppendLine($"Head D: {_headPathD.ToString("R", System.Globalization.CultureInfo.InvariantCulture)}, S: {RouteDToS(_headPathD).ToString("R", System.Globalization.CultureInfo.InvariantCulture)}, Origin D: {_routeOriginD.ToString("R", System.Globalization.CultureInfo.InvariantCulture)}");
        sb.AppendLine($"Head Logical Pos: {transform.position.ToString("G9", System.Globalization.CultureInfo.InvariantCulture)}, Rot: {transform.rotation.eulerAngles.ToString("G9", System.Globalization.CultureInfo.InvariantCulture)}");
        sb.AppendLine($"Head Visual Pos: {_headVisualPosition.ToString("G9", System.Globalization.CultureInfo.InvariantCulture)}, Rot: {_headVisualRotation.eulerAngles.ToString("G9", System.Globalization.CultureInfo.InvariantCulture)}");
        sb.AppendLine($"Target Pos: {targetPosition.ToString("G9", System.Globalization.CultureInfo.InvariantCulture)}");
        sb.AppendLine($"Direction: {currentDirection}; buffered: {hasBufferedInput}/{bufferedDirection}; committedBranch: {_isBranchCommitted}/{_committedTargetPosition}/{_committedNextDirection}");
        sb.AppendLine($"Moving: {isMoving}; unloading: {isUnloading}; outcome: {currentOutcome}; locks shovel/boomerang/undo/tunnel: {shovelControlsLocked}/{boomerangControlsLocked}/{undoControlsLocked}/{isTunneling}; undoing: {isUndoing}");
        Footprint headFootprint = GetFootprint(transform, true);
        sb.AppendLine($"Head footprint: center={headFootprint.center.ToString("G9", System.Globalization.CultureInfo.InvariantCulture)}, extents={headFootprint.extents.ToString("G9", System.Globalization.CultureInfo.InvariantCulture)}; clearance={couplingClearance:R}; radius={CornerRadius:R}; profile={useCompactProfile}/{compactHeadScaleMultiplier}/{compactBodyScaleMultiplier}");
        sb.AppendLine($"_consistSpeed: {_consistSpeed.ToString("R", System.Globalization.CultureInfo.InvariantCulture)}, speed: {speed.ToString("R", System.Globalization.CultureInfo.InvariantCulture)}");
        sb.AppendLine($"Path key valid: {_pathKeyValid}");
        sb.AppendLine($"Points Dropped: {_pointsDropped}");
        sb.AppendLine($"_dt: {stepDt.ToString("R", System.Globalization.CultureInfo.InvariantCulture)} (step), _unconsumedTime: {_unconsumedTime.ToString("R", System.Globalization.CultureInfo.InvariantCulture)}, frame: {SimulationClock.FrameCount}");
        sb.AppendLine($"Head Visual Offset: {_headRenderOffset.ToString("G9", System.Globalization.CultureInfo.InvariantCulture)}, Vel: {_headOffsetVelocity.ToString("G9", System.Globalization.CultureInfo.InvariantCulture)}, Blend: {_headTurnBlendRemaining.ToString("R", System.Globalization.CultureInfo.InvariantCulture)}");
        sb.AppendLine($"Corners: {_cornerTrims.Count} committed, {_pendingCornerTrims.Count} pending");
        foreach(var kv in _cornerTrims) sb.AppendLine($"  Trim {kv.Key}: {kv.Value.ToString("R", System.Globalization.CultureInfo.InvariantCulture)}");
        foreach(var kv in _pendingCornerTrims) sb.AppendLine($"  PendingTrim {kv.Key}: {kv.Value.ToString("R", System.Globalization.CultureInfo.InvariantCulture)}");
        sb.AppendLine($"Candidate path: preview={_previewValid}/{_previewPoint}; lastCertifiedHeadD={_lastCommittedHeadD:R}; segments={_currentPathSegments?.Count ?? 0}");
        if (_currentPathSegments != null)
            foreach (TrackGeometry.PathSegment segment in _currentPathSegments)
                sb.AppendLine($"  Segment D={segment.polyDStart:R}..{segment.polyDEnd:R}, S={segment.arcSStart:R}..{segment.arcSEnd:R}, arc={segment.isArc}, bezier={segment.isBezier}, p0={segment.p0}, p1={segment.p1}, center={segment.center}, v1={segment.v1}, v2={segment.v2}, angle={segment.angleDegrees:R}");
        sb.AppendLine($"_gridTrail count: {_gridTrail.Count}");
        for(int i = 0; i < _gridTrail.Count; i++)
        {
            sb.AppendLine($"  Trail[{i}]: {_gridTrail[i].ToString("G9", System.Globalization.CultureInfo.InvariantCulture)}");
        }
        sb.AppendLine($"Wagons ({_bodySegments.Count}):");
        for(int i = 0; i < _bodySegments.Count; i++)
        {
            UnityEngine.Transform w = _bodySegments[i];
            if (w == null) continue;
            float dist = _wagonCurrentDistances.ContainsKey(w) ? _wagonCurrentDistances[w] : -1f;
            Footprint fp = GetFootprint(w, false);
            sb.AppendLine($"  Idx {i} ({w.name}): pos={w.position.ToString("G9", System.Globalization.CultureInfo.InvariantCulture)}, rot={w.rotation.eulerAngles.ToString("G9", System.Globalization.CultureInfo.InvariantCulture)}, D={dist.ToString("R", System.Globalization.CultureInfo.InvariantCulture)}, S={RouteDToS(dist).ToString("R", System.Globalization.CultureInfo.InvariantCulture)}, center={fp.center.ToString("G9", System.Globalization.CultureInfo.InvariantCulture)}, extents={fp.extents.ToString("G9", System.Globalization.CultureInfo.InvariantCulture)}");
        }

        string dir = System.IO.Path.Combine(UnityEngine.Application.dataPath, "../Artifacts");
        if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
        string filename = $"StallDiagnostic_{System.DateTime.Now:yyyyMMdd_HHmmss_fff}_{UnityEngine.Random.Range(1000,9999)}.txt";
        string file = System.IO.Path.Combine(dir, filename);
        System.IO.File.WriteAllText(file, sb.ToString());
        UnityEngine.Debug.LogWarning($"[Diagnostic] Dumped exact stall state to {file}");
        } catch (System.Exception e) { UnityEngine.Debug.LogError("[Diagnostic] IO Exception: " + e.Message); }
    }
}
