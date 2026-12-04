using System.Collections.Generic;
using UnityEngine;

/// <summary>Read-only geometry/policy for small decorative links and delivery copies.</summary>
public static class TrainPresentationGeometry
{
    public const int LinkPoints = 9;
    public const float DeliveryDuration = .38f;
    public const int CertifiedLinkPoints = 65;
    public const float CouplerSpineRadius = .055f;
    public const float CouplerCollarRadius = .075f;
    public static float RenderRadius(int index, int count, float gridSize)
    {
        // A narrower physical axle neck joins the wider socket/spine. Its .03
        // radius is also certified at the rigid pin (including head blend),
        // rather than hiding a wider end ring behind the old ribbon envelope.
        float radius = index == 0 || index == count - 1 ? .03f :
            index == 1 || index == count - 2 ? CouplerCollarRadius : CouplerSpineRadius;
        return radius * Mathf.Max(.1f, gridSize);
    }
    public enum HideReason { None, MissingPins, UnknownCoupling, Excess, Hidden, InvalidRoute, Disconnected,
        OriginOffOccurrence, UnprovenLayerHeight, PinOutsideCorridor, ReversedProjection, InsufficientSampling,
        PresentationHidden, MissingMember, MissingMaterial }
    public readonly struct Coupling
    {
        public readonly float gap, canonicalGap, reserve, excess;
        public Coupling(float gap, float canonicalGap, float reserve, float excess)
        { this.gap = gap; this.canonicalGap = canonicalGap; this.reserve = reserve; this.excess = excess; }
        public bool IsValid => Finite(gap) && Finite(canonicalGap) && Finite(reserve) && Finite(excess) &&
            gap > 0f && canonicalGap > 0f && reserve >= 0f && excess >= 0f;
    }
    public readonly struct Attachment
    {
        public readonly Vector3 origin, pin;
        public readonly float s;
        public readonly int layer;
        public readonly bool hidden, valid;
        public Attachment(Vector3 origin, Vector3 pin, float s, int layer, bool hidden, bool valid)
        { this.origin = origin; this.pin = pin; this.s = s; this.layer = layer; this.hidden = hidden; this.valid = valid; }
    }
    public struct LinkGeometry
    {
        public HideReason reason;
        public float startS, endS, startDeviation, endDeviation, envelopeRadius;
    }
    private static bool Finite(float f) => !float.IsNaN(f) && !float.IsInfinity(f);
    private static bool Finite(Vector3 p) => Finite(p.x) && Finite(p.y) && Finite(p.z);

    /// <summary>Certify and build an articulated link in the adjacent accepted
    /// occurrence only. Pins are rigid-body points, not +/- half-length in S.</summary>
    public static bool SampleCertifiedLink(List<TrackGeometry.PathSegment> path, Attachment follower, Attachment leader,
        Coupling coupling, float gridSize, Vector3[] points, out LinkGeometry geometry)
    {
        geometry = default;
        float grid = Mathf.Max(.1f, gridSize), radius = RenderRadius(0, CertifiedLinkPoints, grid), corridor = .25f * grid;
        if (!follower.valid || !leader.valid) { geometry.reason = HideReason.MissingPins; return false; }
        if (!coupling.IsValid || !Finite(follower.s) || !Finite(leader.s) ||
            Mathf.Abs((leader.s - follower.s) - coupling.gap) > .002f * grid)
        { geometry.reason = HideReason.UnknownCoupling; return false; }
        float excessLimit = (HasCurveBetween(path, follower.s - 3.0f * grid, leader.s) ? 1.15f : .15f) * grid;
        if (coupling.excess > excessLimit || coupling.gap > coupling.canonicalGap + coupling.reserve + excessLimit)
        { geometry.reason = HideReason.Excess; return false; }
        if (follower.hidden || leader.hidden) { geometry.reason = HideReason.Hidden; return false; }
        if (!Finite(follower.origin) || !Finite(leader.origin) || !Finite(follower.pin) || !Finite(leader.pin) ||
            !Continuous(path, follower.s, leader.s, grid))
        { geometry.reason = HideReason.InvalidRoute; return false; }
        TrackGeometry.EvaluateAtArcLength(path, follower.s, out Vector3 routeFollower, out _);
        TrackGeometry.EvaluateAtArcLength(path, leader.s, out Vector3 routeLeader, out _);
        if (!Finite(routeFollower) || !Finite(routeLeader) || Vector3.Distance(routeFollower, follower.origin) > corridor - radius ||
            Vector3.Distance(routeLeader, leader.origin) > corridor - radius)
        { geometry.reason = HideReason.OriginOffOccurrence; return false; }
        bool transition = follower.layer != leader.layer || Mathf.Abs(follower.origin.y - leader.origin.y) > .08f * grid;
        if (transition && (Mathf.Abs(routeLeader.y - routeFollower.y) <= .08f * grid ||
            Mathf.Abs((routeLeader.y - routeFollower.y) - (leader.origin.y - follower.origin.y)) > .04f * grid))
        { geometry.reason = HideReason.UnprovenLayerHeight; return false; }
        // Both projections are confined to this pair's S interval. A repeated XZ
        // crossing elsewhere in history can never win the nearest-point search.
        if (!Project(path, follower.pin, follower.s, leader.s, grid, out geometry.startS, out Vector3 from) ||
            !Project(path, leader.pin, follower.s, leader.s, grid, out geometry.endS, out Vector3 to))
        { geometry.reason = HideReason.InvalidRoute; return false; }
        geometry.startDeviation = Vector3.Distance(from, follower.pin);
        geometry.endDeviation = Vector3.Distance(to, leader.pin);
        if (Mathf.Max(geometry.startDeviation, geometry.endDeviation) + radius > corridor)
        { geometry.reason = HideReason.PinOutsideCorridor; return false; }
        if (geometry.endS <= geometry.startS + .00001f * grid)
        { geometry.reason = HideReason.ReversedProjection; return false; }
        if (points == null || points.Length != CertifiedLinkPoints)
        { geometry.reason = HideReason.InsufficientSampling; return false; }
        float liftFrom = follower.pin.y - from.y, liftTo = leader.pin.y - to.y;
        float stepS = (geometry.endS - geometry.startS) / (CertifiedLinkPoints - 3);
        // Any centreline chord lies <= half its arc interval from that curve.
        // Add lift, tube/cap radius and LUT tolerance: a bound for every point on
        // every rendered segment, not just a threshold on endpoint displacement.
        float collarRadius = CouplerCollarRadius * grid;
        float spineBound = stepS * .5f + Mathf.Max(Mathf.Abs(liftFrom), Mathf.Abs(liftTo)) + .002f * grid + collarRadius;
        // Each arm's centre and radius interpolate linearly between the actual
        // pin ring and the socket collar. Convexity bounds its entire frustum by
        // the larger endpoint deviation+radius, not an obsolete ribbon width.
        geometry.envelopeRadius = Mathf.Max(spineBound, Mathf.Max(geometry.startDeviation, geometry.endDeviation) + radius);
        if (geometry.envelopeRadius > corridor)
        { geometry.reason = HideReason.InsufficientSampling; return false; }
        points[0] = follower.pin;
        for (int i = 1; i < CertifiedLinkPoints - 1; i++)
        {
            float t = (i - 1f) / (CertifiedLinkPoints - 3);
            TrackGeometry.EvaluateAtArcLength(path, Mathf.Lerp(geometry.startS, geometry.endS, t), out Vector3 p, out _);
            p.y += Mathf.Lerp(liftFrom, liftTo, t); points[i] = p;
        }
        points[CertifiedLinkPoints - 1] = leader.pin;
        return true;
    }

    private static bool HasCurveBetween(List<TrackGeometry.PathSegment> path, float lo, float hi)
    {
        if (path == null || hi <= lo) return false;
        for (int i = 0; i < path.Count; i++)
        {
            var seg = path[i];
            if (seg.arcSEnd < lo || seg.arcSStart > hi) continue;
            if (seg.isArc || seg.isBezier) return true;
        }
        return false;
    }

    private static bool Continuous(List<TrackGeometry.PathSegment> path, float lo, float hi, float grid)
    {
        if (path == null || path.Count == 0 || hi <= lo || lo < path[0].arcSStart - .0001f * grid ||
            hi > path[path.Count - 1].arcSEnd + .0001f * grid) return false;
        for (int i = 0; i < path.Count; i++)
        {
            var segment = path[i];
            if (segment.arcSEnd < lo || segment.arcSStart > hi) continue;
            if (!Finite(segment.p0) || !Finite(segment.p1) || !Finite(segment.arcSStart) || !Finite(segment.arcSEnd) ||
                segment.arcSEnd <= segment.arcSStart) return false;
            if (segment.isArc && (!Finite(segment.center) || !Finite(segment.v1) || !Finite(segment.v2) || !Finite(segment.angleDegrees))) return false;
            if (segment.isBezier)
            {
                if (!Finite(segment.v1) || !Finite(segment.v2) || segment.bezierLUT == null || segment.bezierLUT.Length != 201) return false;
                for (int k = 0; k < segment.bezierLUT.Length; k++)
                    if (!Finite(segment.bezierLUT[k]) || (k > 0 && segment.bezierLUT[k] < segment.bezierLUT[k - 1])) return false;
            }
            if (i + 1 < path.Count && segment.arcSEnd < hi)
            {
                var next = path[i + 1];
                if (Mathf.Abs(next.arcSStart - segment.arcSEnd) > .0001f * grid ||
                    Vector3.Distance(segment.p1, next.p0) > .0001f * grid) return false;
            }
        }
        return true;
    }

    private static bool Project(List<TrackGeometry.PathSegment> path, Vector3 pin, float lo, float hi, float grid,
        out float bestS, out Vector3 bestPoint)
    {
        bestS = lo; bestPoint = default; float best = float.PositiveInfinity;
        // Segment-local search avoids interpolation across a corner/discontinuity.
        // Straight pieces are analytic; curved pieces use bounded coarse brackets
        // and refinement, with no arrays, strings or global path-nearest lookup.
        for (int i = 0; i < path.Count; i++)
        {
            var segment = path[i]; float a = Mathf.Max(lo, segment.arcSStart), b = Mathf.Min(hi, segment.arcSEnd);
            if (b < a) continue;
            float candidate;
            if (!segment.isArc && !segment.isBezier)
            {
                Vector3 delta = segment.p1 - segment.p0;
                float t = delta.sqrMagnitude > .00000001f ? Vector3.Dot(pin - segment.p0, delta) / delta.sqrMagnitude : 0f;
                candidate = Mathf.Clamp(Mathf.Lerp(segment.arcSStart, segment.arcSEnd, t), a, b);
            }
            else
            {
                int steps = Mathf.Clamp(Mathf.CeilToInt((b - a) / (.025f * grid)), 4, 128);
                float winner = a, score = float.PositiveInfinity, spacing = (b - a) / steps;
                for (int j = 0; j <= steps; j++)
                {
                    float s = a + spacing * j;
                    TrackGeometry.EvaluateAtArcLength(path, s, out Vector3 p, out _);
                    float distance = (pin - p).sqrMagnitude;
                    if (distance < score) { score = distance; winner = s; }
                }
                float left = Mathf.Max(a, winner - spacing), right = Mathf.Min(b, winner + spacing);
                for (int j = 0; j < 18; j++)
                {
                    float u = (2f * left + right) / 3f, v = (left + 2f * right) / 3f;
                    TrackGeometry.EvaluateAtArcLength(path, u, out Vector3 pu, out _);
                    TrackGeometry.EvaluateAtArcLength(path, v, out Vector3 pv, out _);
                    if ((pin - pu).sqrMagnitude <= (pin - pv).sqrMagnitude) right = v; else left = u;
                }
                candidate = (left + right) * .5f;
            }
            TrackGeometry.EvaluateAtArcLength(path, candidate, out Vector3 projected, out _);
            float error = (pin - projected).sqrMagnitude;
            if (error < best) { best = error; bestS = candidate; bestPoint = projected; }
        }
        return Finite(best) && Finite(bestPoint);
    }

    public static bool CanShowLink(float startS, float endS, float gridSize,
        bool hidden, int leaderLayer, int followerLayer, float leaderY, float followerY, float excess)
    {
        float grid = Mathf.Max(.1f, gridSize);
        return !hidden && leaderLayer == followerLayer && Mathf.Abs(leaderY - followerY) <= .08f * grid &&
            !float.IsNaN(startS) && !float.IsInfinity(startS) && !float.IsNaN(endS) && !float.IsInfinity(endS) &&
            endS > startS && endS - startS <= .55f * grid && excess <= .15f * grid;
    }

    public static bool SampleLink(List<TrackGeometry.PathSegment> path, float startS, float endS,
        Vector3 startAnchor, Vector3 endAnchor, float gridSize, Vector3[] points)
    {
        if (path == null || path.Count == 0 || points == null || points.Length < LinkPoints) return false;
        TrackGeometry.EvaluateAtArcLength(path, startS, out Vector3 start, out _);
        TrackGeometry.EvaluateAtArcLength(path, endS, out Vector3 end, out _);
        Vector3 startDelta = startAnchor - start, endDelta = endAnchor - end;
        // Vertical offsets are chassis height. Large lateral offsets are not
        // bridged with a grass-cutting chord, including head render transitions.
        if (new Vector2(startDelta.x, startDelta.z).magnitude > .12f * gridSize ||
            new Vector2(endDelta.x, endDelta.z).magnitude > .12f * gridSize) return false;
        for (int i = 0; i < LinkPoints; i++)
        {
            float t = i / (float)(LinkPoints - 1);
            TrackGeometry.EvaluateAtArcLength(path, Mathf.Lerp(startS, endS, t), out Vector3 p, out _);
            // Attach at actual committed endpoints while the interior follows S.
            points[i] = p + startDelta * ((1f - t) * (1f - t)) + endDelta * (t * t);
            points[i].y = Mathf.Lerp(startAnchor.y, endAnchor.y, t);
        }
        return true;
    }

    public static Vector3 DeliveryPosition(Vector3 start, Vector3 receiver, float normalizedTime, float gridSize)
    {
        float t = Mathf.Clamp01(normalizedTime), eased = t * t * (3f - 2f * t);
        return Vector3.Lerp(start, receiver, eased) + Vector3.up * (4f * t * (1f - t) * .22f * gridSize);
    }

    public static float DeliveryScale(float normalizedTime)
    {
        float t = Mathf.Clamp01(normalizedTime);
        float shrink = Mathf.Clamp01((t - .6f) / .4f);
        return (1f + .12f * Mathf.Sin(t * Mathf.PI)) * (1f - shrink * shrink * (3f - 2f * shrink));
    }

    public static bool KeepDelivery(bool ownerVisible, bool receiverAlive, float age)
        => ownerVisible && receiverAlive && age < DeliveryDuration;
}
