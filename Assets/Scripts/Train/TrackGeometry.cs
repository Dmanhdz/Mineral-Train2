using System.Collections.Generic;
using UnityEngine;

/// <summary>Chronological route. S increases forwards; D is its stable polyline address.</summary>
public static class TrackGeometry
{
    private const float Epsilon = 0.00001f;
    public struct PathSegment
    {
        public bool isArc;
        public bool isBezier;
        public float polyDStart, polyDEnd, arcSStart, arcSEnd;
        public Vector3 p0, p1, center, v1, v2;
        public float angleDegrees;
        public int cornerId;
        public float[] bezierLUT;
    }

    [System.ThreadStatic]
    private static List<Vector3> s_points;
    [System.ThreadStatic]
    private static List<int> s_rawIndices;

    public static List<PathSegment> BuildPath(List<Vector3> source, float radius, float headPolyD = -1f, Dictionary<int, float> cornerTrims = null, int startingIndex = 0, bool readOnly = false)
    {
        var result = new List<PathSegment>();
        if (source == null) return result;
        if (s_points == null) s_points = new List<Vector3>(32);
        else s_points.Clear();
        if (s_rawIndices == null) s_rawIndices = new List<int>(32);
        else s_rawIndices.Clear();
        var points = s_points;
        var rawIndices = s_rawIndices;
        for (int k = 0; k < source.Count; k++)
        {
            Vector3 p = source[k];
            if (points.Count > 0 && (p - points[points.Count - 1]).sqrMagnitude < Epsilon * Epsilon) continue;
            while (points.Count >= 2)
            {
                Vector3 a = points[points.Count - 1] - points[points.Count - 2];
                Vector3 b = p - points[points.Count - 1];
                if (Vector3.Dot(a.normalized, b.normalized) < 0.999999f) break;
                points.RemoveAt(points.Count - 1);
                rawIndices.RemoveAt(rawIndices.Count - 1);
            }
            points.Add(p);
            rawIndices.Add(startingIndex + k);
        }
        if (points.Count < 2) return result;
        int n = points.Count;
        var d = new float[n];
        var trim = new float[n];
        var bezEntryTrim = new float[n];
        var isBez = new bool[n];
        var angles = new float[n];
        for (int i = 1; i < n; i++) d[i] = d[i - 1] + Vector3.Distance(points[i - 1], points[i]);
        for (int i = 1; i < n - 1; i++)
        {
            Vector3 incoming = (points[i] - points[i - 1]).normalized;
            Vector3 outgoing = (points[i + 1] - points[i]).normalized;
            if (Mathf.Abs(incoming.y) > Epsilon || Mathf.Abs(outgoing.y) > Epsilon) continue;
            float dot = Vector3.Dot(incoming, outgoing);
            if (dot > 0.9999f || dot < -0.9999f || radius <= Epsilon) continue;
            angles[i] = Mathf.Atan2(Vector3.Cross(incoming, outgoing).y, dot) * Mathf.Rad2Deg;
            float t = radius * Mathf.Tan(Mathf.Abs(angles[i]) * Mathf.Deg2Rad * 0.5f);
            float maxLegTrim = 0.45f * Mathf.Min(d[i] - d[i - 1], d[i + 1] - d[i]);
            float standardTrim = Mathf.Min(t, maxLegTrim);
            trim[i] = standardTrim;

            int cornerId = rawIndices[i];
            float savedTrim;
            if (cornerTrims != null && cornerTrims.TryGetValue(cornerId, out savedTrim))
            {
                if (savedTrim < -0.5f)
                {
                    isBez[i] = true;
                    trim[i] = -savedTrim - 1f;
                    if (cornerTrims.TryGetValue(~cornerId, out float savedEntry) && savedEntry > Epsilon)
                        bezEntryTrim[i] = Mathf.Min(savedEntry, maxLegTrim);
                }
                else trim[i] = savedTrim;
            }
            else
            {
                if (headPolyD >= 0f)
                {
                    float headToCorner = d[i] - headPolyD;
                    if (headToCorner > -standardTrim && headToCorner < standardTrim - 0.02f)
                    {
                        isBez[i] = true;
                        trim[i] = Mathf.Min(radius, maxLegTrim);
                        bezEntryTrim[i] = headToCorner > Epsilon ? Mathf.Min(headToCorner, maxLegTrim) : 0f;
                    }
                }

                if (cornerTrims != null && !readOnly)
                {
                    if (isBez[i])
                    {
                        cornerTrims[cornerId] = -trim[i] - 1f;
                        if (bezEntryTrim[i] > Epsilon) cornerTrims[~cornerId] = bezEntryTrim[i];
                    }
                    else cornerTrims[cornerId] = trim[i];
                }
            }
        }
        float s = 0f;
        for (int i = 0; i < n - 1; i++)
        {
            float currentTrim = trim[i];
            float nextTrim = (i + 1 < n && isBez[i + 1]) ? bezEntryTrim[i + 1] : trim[i + 1];

            Vector3 direction = (points[i + 1] - points[i]).normalized;
            Vector3 start = points[i] + direction * currentTrim;
            Vector3 end = points[i + 1] - direction * nextTrim;
            float length = Vector3.Distance(start, end);
            if (length > Epsilon)
            {
                result.Add(new PathSegment { p0 = start, p1 = end,
                    polyDStart = d[i] + currentTrim, polyDEnd = d[i + 1] - nextTrim,
                    arcSStart = s, arcSEnd = s + length, cornerId = -1 });
                s += length;
            }

            int j = i + 1;
            if (j >= n - 1) continue;

            if (isBez[j])
            {
                float E = bezEntryTrim[j];
                float R = trim[j];
                Vector3 prevDir = direction;
                Vector3 nextDir = (points[j + 1] - points[j]).normalized;

                Vector3 P0 = points[j] - prevDir * E;
                Vector3 P3 = points[j] + nextDir * R;
                float entryRatio = R > Epsilon ? Mathf.Clamp01(E / R) : 0f;
                float bell = 4f * entryRatio * (1f - entryRatio);
                float h0 = R * (0.5f - 0.30f * bell + 0.05228f * entryRatio);
                float h1 = R * (0.5f + 0.34f * bell + 0.05228f * entryRatio);
                Vector3 P1 = P0 + prevDir * h0;
                Vector3 P2 = P3 - nextDir * h1;

                float[] lut = new float[201];
                float totalLen = 0f;
                Vector3 lastP = P0;
                for (int k = 1; k <= 200; k++)
                {
                    float tB = k / 200f;
                    float u = 1f - tB;
                    float tt = tB * tB, uu = u * u;
                    float uuu = uu * u, ttt = tt * tB;
                    Vector3 p = P0 * uuu + P1 * (3f * uu * tB) + P2 * (3f * u * tt) + P3 * ttt;
                    totalLen += Vector3.Distance(lastP, p);
                    lut[k] = totalLen;
                    lastP = p;
                }

                result.Add(new PathSegment {
                    isBezier = true,
                    p0 = P0, p1 = P3, v1 = P1, v2 = P2,
                    polyDStart = d[j] - E, polyDEnd = d[j] + R,
                    arcSStart = s, arcSEnd = s + totalLen,
                    cornerId = rawIndices[j],
                    bezierLUT = lut
                });
                s += totalLen;
            }
            else if (trim[j] > Epsilon)
            {
                float r = trim[j] / Mathf.Tan(Mathf.Abs(angles[j]) * Mathf.Deg2Rad * 0.5f);
                Vector3 nextDir = (points[j + 1] - points[j]).normalized;
                Vector3 exit = points[j] + nextDir * trim[j];
                Vector3 center = end + Vector3.Cross(Vector3.up, direction) * Mathf.Sign(angles[j]) * r;
                float arcLength = r * Mathf.Abs(angles[j]) * Mathf.Deg2Rad;
                result.Add(new PathSegment { isArc = true, p0 = end, p1 = exit,
                    center = center, v1 = end - center, v2 = exit - center, angleDegrees = angles[j],
                    polyDStart = d[j] - trim[j], polyDEnd = d[j] + trim[j],
                    arcSStart = s, arcSEnd = s + arcLength, cornerId = rawIndices[j] });
                s += arcLength;
            }
        }
        return result;
    }

    public static float Length(List<PathSegment> path)
    {
        return path != null && path.Count > 0 ? path[path.Count - 1].arcSEnd : 0f;
    }

    public static void EvaluateAtArcLength(List<PathSegment> path, float s, out Vector3 pos, out Vector3 tangent)
    {
        EvaluateAtArcLengthWithSegment(path, s, out pos, out tangent, out _);
    }

    public static void EvaluateAtArcLengthWithSegment(List<PathSegment> path, float s, out Vector3 pos, out Vector3 tangent, out PathSegment segment)
    {
        if (path == null || path.Count == 0) { pos = Vector3.zero; tangent = Vector3.forward; segment = default; return; }
        PathSegment first = path[0], last = path[path.Count - 1];
        if (s < first.arcSStart)
        {
            segment = first;
            EvaluateSegment(first, 0f, out pos, out tangent);
            pos += tangent * (s - first.arcSStart);
            return;
        }
        if (s > last.arcSEnd)
        {
            segment = last;
            EvaluateSegment(last, 1f, out pos, out tangent);
            pos += tangent * (s - last.arcSEnd);
            return;
        }
        int lo = 0, hi = path.Count - 1;
        while (lo < hi)
        {
            int mid = (lo + hi) / 2;
            if (s > path[mid].arcSEnd) lo = mid + 1; else hi = mid;
        }
        segment = path[lo];
        float t = Mathf.Clamp01((s - segment.arcSStart) / Mathf.Max(Epsilon, segment.arcSEnd - segment.arcSStart));
        EvaluateSegment(segment, t, out pos, out tangent);
    }

    private static void EvaluateSegment(PathSegment seg, float t, out Vector3 pos, out Vector3 tangent)
    {
        if (seg.isBezier)
        {
            float localS = t * (seg.arcSEnd - seg.arcSStart);
            int lo = 0, hi = 199;
            float[] lut = seg.bezierLUT;
            while (lo < hi)
            {
                int mid = (lo + hi) >> 1;
                if (lut[mid + 1] < localS) lo = mid + 1;
                else hi = mid;
            }
            int k = lo;
            float s0 = lut[k];
            float s1 = lut[k + 1];
            float fraction = (s1 > s0) ? (localS - s0) / (s1 - s0) : 0f;
            float realT = (k + fraction) / 200f;
            
            float u = 1f - realT;
            float tt = realT * realT, uu = u * u;
            float uuu = uu * u, ttt = tt * realT;
            pos = seg.p0 * uuu + seg.v1 * (3f * uu * realT) + seg.v2 * (3f * u * tt) + seg.p1 * ttt;
            tangent = ((seg.v1 - seg.p0) * (3f * uu) + (seg.v2 - seg.v1) * (6f * u * realT) + (seg.p1 - seg.v2) * (3f * tt)).normalized;
        }
        else if (!seg.isArc)
        {
            pos = Vector3.LerpUnclamped(seg.p0, seg.p1, t);
            tangent = (seg.p1 - seg.p0).normalized;
        }
        else
        {
            Vector3 radial = Quaternion.AngleAxis(seg.angleDegrees * t, Vector3.up) * seg.v1;
            pos = seg.center + radial;
            tangent = Vector3.Cross(Vector3.up, radial).normalized * Mathf.Sign(seg.angleDegrees);
        }
    }

    public static float PolylineDistanceToArcLength(List<PathSegment> path, float d)
    {
        return ConvertDistance(path, d, true);
    }

    public static float ArcLengthToPolylineDistance(List<PathSegment> path, float s)
    {
        return ConvertDistance(path, s, false);
    }

    private static float ConvertDistance(List<PathSegment> path, float value, bool fromPolyline)
    {
        if (path == null || path.Count == 0) return value;
        PathSegment first = path[0], last = path[path.Count - 1];
        float a0 = fromPolyline ? first.polyDStart : first.arcSStart;
        float b0 = fromPolyline ? first.arcSStart : first.polyDStart;
        if (value < a0) return b0 + value - a0;
        float aN = fromPolyline ? last.polyDEnd : last.arcSEnd;
        float bN = fromPolyline ? last.arcSEnd : last.polyDEnd;
        if (value > aN) return bN + value - aN;
        int lo = 0, hi = path.Count - 1;
        while (lo < hi)
        {
            int mid = (lo + hi) >> 1;
            float midEnd = fromPolyline ? path[mid].polyDEnd : path[mid].arcSEnd;
            if (value > midEnd + Epsilon) lo = mid + 1;
            else hi = mid;
        }
        PathSegment seg = path[lo];
        float a = fromPolyline ? seg.polyDStart : seg.arcSStart;
        float b = fromPolyline ? seg.polyDEnd : seg.arcSEnd;
        float t = Mathf.Clamp01((value - a) / Mathf.Max(Epsilon, b - a));
        return Mathf.Lerp(fromPolyline ? seg.arcSStart : seg.polyDStart,
            fromPolyline ? seg.arcSEnd : seg.polyDEnd, t);
    }
}
