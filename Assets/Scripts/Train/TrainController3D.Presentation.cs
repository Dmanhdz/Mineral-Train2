using System;
using System.Collections.Generic;
using UnityEngine;

public partial class TrainController3D
{
    private struct VisualTarget { public Transform member; public float s; }
    private VisualTarget[] _candidateVisualTargets = Array.Empty<VisualTarget>();
    private VisualTarget[] _committedVisualTargets = Array.Empty<VisualTarget>();
    private int _committedVisualCount;
    private List<TrackGeometry.PathSegment> _committedVisualPath;
    private float _committedVisualOriginD;
    private int _presentationCommitSequence;
    private TrainPresentation3D _trainPresentation;

    internal readonly struct VisualMember
    {
        public readonly Transform member;
        public readonly Vector3 position, center;
        public readonly Quaternion rotation;
        public readonly Vector2 extents;
        public readonly float s, excess;
        public readonly bool hidden;
        public readonly int layer;
        public readonly Vector3 frontPin, rearPin;
        public readonly bool pinsValid;
        public VisualMember(Transform member, Vector3 position, Quaternion rotation, Vector2 extents, Vector3 offset, float s, float excess, bool hidden)
        {
            this.member = member; this.position = position; this.rotation = rotation;
            center = position + rotation * offset; this.extents = extents;
            this.s = s; this.excess = excess; this.hidden = hidden; layer = member.gameObject.layer;
            TrainCouplingPins3D pins = member.GetComponent<TrainCouplingPins3D>();
            pinsValid = pins != null;
            frontPin = rearPin = default;
            if (pinsValid) pins.Evaluate(position, rotation, out frontPin, out rearPin);
        }
    }

    internal bool TryGetVisualCoupling(int index, VisualMember leader, VisualMember follower,
        out TrainPresentationGeometry.Coupling coupling)
    {
        coupling = default;
        if (_committedVisualPath == null || index < 0 || index >= _committedVisualCount ||
            _committedVisualTargets[index].member != follower.member || leader.s <= follower.s) return false;
        // Read-only canonical spacing on the accepted occurrence; no speculative
        // route/choices or motion policy are changed by this presentation query.
        Vector2 pad = Vector2.one * couplingClearance;
        bool pairSafe = !CheckOBBIntersection(leader.center, leader.rotation, leader.extents + pad,
            follower.center, follower.rotation, follower.extents + pad);
        Footprint bounds = GetFootprint(follower.member, false);
        bool canonicalValid = TryFindSafeDistance(_committedVisualPath, leader.s, leader.center, leader.rotation,
            leader.extents, follower.extents, leader.extents.y + follower.extents.y + couplingClearance,
            out float canonicalS, bounds.center);
        if (!pairSafe || !canonicalValid) return false;
        float canonicalGap = leader.s - canonicalS;
        float forecastGap = leader.s - _committedVisualTargets[index].s;
        coupling = new TrainPresentationGeometry.Coupling(leader.s - follower.s, canonicalGap,
            Mathf.Max(0f, forecastGap - canonicalGap), follower.excess);
        return coupling.IsValid;
    }

    // Candidate-only observer. It cannot change any solver input or decision.
    private void RecordPresentationTarget(int index, Transform member, float targetS)
    {
        if (_candidateVisualTargets.Length < _bodySegments.Count)
            Array.Resize(ref _candidateVisualTargets, Mathf.NextPowerOfTwo(_bodySegments.Count));
        _candidateVisualTargets[index] = new VisualTarget { member = member, s = targetS };
    }

    private void CaptureCommittedPresentationRoute()
    {
        // BuildPath replaces the list; old accepted lists are not mutated by previews.
        _committedVisualPath = _currentPathSegments;
        _presentationCommitSequence++;
        _committedVisualOriginD = _routeOriginD;
        VisualTarget[] previous = _committedVisualTargets;
        _committedVisualTargets = _candidateVisualTargets; _candidateVisualTargets = previous;
        _committedVisualCount = _bodySegments.Count;
        if (_committedVisualTargets.Length > _committedVisualCount)
            Array.Clear(_committedVisualTargets, _committedVisualCount, _committedVisualTargets.Length - _committedVisualCount);
    }

    internal bool PresentationVisible => !isUndoing && !isTunneling && !undoControlsLocked &&
        !shovelControlsLocked &&
        currentOutcome != TrainSimulationOutcome.SelfCollision && currentOutcome != TrainSimulationOutcome.DeadEnd &&
        currentOutcome != TrainSimulationOutcome.SetupFailed &&
        (SimulationClock.isSimulating || GameManager.Instance == null ||
            (!GameManager.Instance.isGameOver && !GameManager.Instance.isLevelComplete));
    internal List<TrackGeometry.PathSegment> CommittedPresentationPath => _committedVisualPath;
    internal float CommittedPresentationOriginD => _committedVisualOriginD;
    internal int PresentationCommitSequence => _presentationCommitSequence;
    internal Vector3 PresentationLogicalHead => transform.position;
    internal Quaternion PresentationLogicalRotation => transform.rotation;
    internal Vector3 PresentationVisualHead => _headVisualPosition;
    internal Quaternion PresentationVisualRotation => _headVisualRotation;
    internal Vector3 PresentationHeadOffset => _headRenderOffset;
    internal float PresentationHeadBlend => _headTurnBlendRemaining;

    internal bool TryGetVisualMember(int index, out VisualMember result)
    {
        result = default;
        if (_committedVisualPath == null) return false;
        Transform member; Vector3 position; Quaternion rotation; float d, excess = 0f; bool hidden;
        if (index < 0)
        {
            member = transform; position = _headVisualPosition; rotation = _headVisualRotation;
            d = _lastCommittedHeadD; hidden = isTunneling;
        }
        else
        {
            if (index >= _bodySegments.Count || index >= _committedVisualCount) return false;
            member = _bodySegments[index];
            if (member == null || _committedVisualTargets[index].member != member || !_wagonCurrentDistances.TryGetValue(member, out d)) return false;
            position = member.position; rotation = member.rotation; hidden = _tunnelWagons.ContainsKey(member);
        }
        float s = TrackGeometry.PolylineDistanceToArcLength(_committedVisualPath, d - _committedVisualOriginD);
        if (float.IsNaN(s) || float.IsInfinity(s)) return false;
        if (index >= 0) excess = Mathf.Max(0f, _committedVisualTargets[index].s - s);
        Footprint footprint = GetFootprint(member, index < 0);
        result = new VisualMember(member, position, rotation, footprint.extents, footprint.center, s, excess, hidden);
        return true;
    }

    private TrainPresentation3D Presentation
    {
        get { if (_trainPresentation == null) _trainPresentation = GetComponent<TrainPresentation3D>(); return _trainPresentation; }
    }
    private void RefreshTrainPresentation() { if (Presentation != null) Presentation.RenderCommitted(this, Time.deltaTime); }
    private void ClearTrainPresentation()
    {
        _committedVisualPath = null; _committedVisualCount = 0;
        Array.Clear(_candidateVisualTargets, 0, _candidateVisualTargets.Length);
        Array.Clear(_committedVisualTargets, 0, _committedVisualTargets.Length);
        if (Presentation != null) Presentation.Clear();
    }
    private void PlaySuccessfulDelivery(Transform wagon, Boat3D receiver, int slotIndex = -1)
    {
        // Gameplay receipt already succeeded. Presentation never calls the receiver.
        bool started = false;
        if (Presentation != null && PresentationVisible && wagon != null && receiver != null)
        {
            Wagon3D cargo = wagon.GetComponent<Wagon3D>();
            if (cargo != null)
                started = Presentation.TryPlayDelivery(cargo, receiver, gridSize, slotIndex);
        }
        if (!started && receiver != null)
            receiver.NotifyDeliverySkipped(slotIndex);
    }
}
