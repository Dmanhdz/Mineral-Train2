using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>Owned, collider-free visuals. Driven by the train after its settling/commit.</summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public sealed class TrainPresentation3D : MonoBehaviour
{
    public Material couplerMaterial;
    public bool enableCouplingCapture;
    private int couplingCapturesRemaining = 8;
    private const string CouplingBuild = "solid-clevis-continuity-20261008-v2";
    private int capturePair = -1, captureStride = 1, captureLastFrame = -1;
    private float captureStart, captureEnd;
    private bool captureWindowArmed;
    public void ArmCouplingCapture(int pairIndex, float delaySeconds, float durationSeconds, int maxEntries = 64, int everyFrames = 1)
    {
        capturePair = pairIndex; captureStart = Time.unscaledTime + Mathf.Max(0, delaySeconds);
        captureEnd = captureStart + Mathf.Clamp(durationSeconds, .1f, 10f);
        couplingCapturesRemaining = Mathf.Clamp(maxEntries, 1, 120); captureStride = Mathf.Clamp(everyFrames, 1, 60);
        captureLastFrame = -1; captureWindowArmed = true; enableCouplingCapture = true;
        foreach (Link link in links) link.captured = false;
    }
    private sealed class Link
    {
        public GameObject node;
        public LineRenderer renderer;
        public TrainCouplerVisual3D solid;
        public readonly Vector3[] points = new Vector3[TrainPresentationGeometry.CertifiedLinkPoints];
        public bool captured;
        public TrainPresentationGeometry.HideReason lastReason;
    }
    private sealed class Flight
    {
        public GameObject node;
        public MeshFilter filter;
        public MeshRenderer renderer;
        public Boat3D receiver;
        public Vector3 start, scale;
        public Quaternion rotation;
        public float age, grid;
        public int slotIndex;
        public bool flightRegistered;
        public bool active;
    }
    private readonly List<Link> links = new List<Link>();
    private readonly Flight[] flights = new Flight[4];
    private GameObject visualRoot;

    private void EnsureRoot()
    {
        if (visualRoot != null) return;
        ReleaseLostRootBindings();
        // Sibling world-space presentation; never wrapped into LocomotiveMotionVisual.
        visualRoot = new GameObject("TrainPresentation (transient)");
        visualRoot.hideFlags = HideFlags.DontSave;
        visualRoot.AddComponent<TrainDecoration3D>();
        if (gameObject.scene.IsValid() && gameObject.scene.isLoaded)
            SceneManager.MoveGameObjectToScene(visualRoot, gameObject.scene);
    }

    private void ReleaseLostRootBindings()
    {
        visualRoot = null;
        // Preserve pooled link records/point buffers, discard only dead bindings.
        foreach (Link link in links) { link.node = null; link.renderer = null; link.solid = null; }
        for (int i = 0; i < flights.Length; i++) { if (flights[i] != null) Release(flights[i]); flights[i] = null; }
    }

    private Link GetLink(int index)
    {
        EnsureRoot();
        while (links.Count <= index) links.Add(new Link());
        Link link = links[index];
        if (link.renderer == null)
        {
            if (link.node == null)
            {
                link.node = new GameObject("Articulated coupler");
                link.node.transform.SetParent(visualRoot.transform, false);
            }
            // A missing CLR record may still have a live component on our node.
            var line = link.node.GetComponent<LineRenderer>();
            if (line == null) line = link.node.AddComponent<LineRenderer>();
            line.sharedMaterial = couplerMaterial; line.useWorldSpace = true;
            line.positionCount = TrainPresentationGeometry.CertifiedLinkPoints;
            line.numCapVertices = 0; line.numCornerVertices = 0;
            line.generateLightingData = false;
            line.shadowCastingMode = ShadowCastingMode.Off; line.receiveShadows = false;
            line.enabled = false;
            link.renderer = line;
        }
        if (link.solid == null) link.solid = link.node.GetComponent<TrainCouplerVisual3D>();
        if (link.solid == null) link.solid = link.node.AddComponent<TrainCouplerVisual3D>();
        return link;
    }

    public void RenderCommitted(TrainController3D train, float dt)
    {
        if (train == null || !train.PresentationVisible || !isActiveAndEnabled)
        {
            if (train != null && enableCouplingCapture && links.Count > 0)
            {
                int index = Mathf.Clamp(capturePair, 0, links.Count - 1);
                CaptureCoupling(train, links[index], index, default, default, default,
                    new TrainPresentationGeometry.LinkGeometry { reason = TrainPresentationGeometry.HideReason.PresentationHidden }, false);
            }
            Clear(); return;
        }
        if (visualRoot == null) ReleaseLostRootBindings();
        for (int i = 0; i < train.WagonCount; i++)
        {
            Link link = GetLink(i);
            bool visible = train.TryGetVisualMember(i - 1, out var leader) & train.TryGetVisualMember(i, out var follower);
            bool materialReady = couplerMaterial != null;
            var coupling = default(TrainPresentationGeometry.Coupling);
            var geometry = new TrainPresentationGeometry.LinkGeometry { reason = materialReady ? TrainPresentationGeometry.HideReason.MissingMember : TrainPresentationGeometry.HideReason.MissingMaterial };
            visible &= materialReady;
            if (visible)
            {
                var start = new TrainPresentationGeometry.Attachment(follower.position, follower.frontPin, follower.s,
                    follower.layer, follower.hidden, follower.pinsValid);
                var end = new TrainPresentationGeometry.Attachment(leader.position, leader.rearPin, leader.s,
                    leader.layer, leader.hidden, leader.pinsValid);
                bool known = train.TryGetVisualCoupling(i, leader, follower, out coupling);
                visible = known && TrainPresentationGeometry.SampleCertifiedLink(train.CommittedPresentationPath, start, end, coupling,
                    train.gridSize, link.points, out geometry);
                if (!known) geometry.reason = TrainPresentationGeometry.HideReason.UnknownCoupling;
                if (visible)
                {
                    link.renderer.gameObject.layer = leader.layer;
                    link.renderer.widthMultiplier = 2f * TrainPresentationGeometry.CouplerSpineRadius * train.gridSize;
                    link.renderer.SetPositions(link.points);
                    visible = link.solid.Show(link.points, train.gridSize, couplerMaterial, leader.layer);
                }
            }
            // Keep the path component for diagnostics/recovery, not a second
            // camera-facing ribbon whose silhouette changes with view/rotation.
            link.renderer.enabled = false;
            if (!visible) link.solid.Hide();
            CaptureCoupling(train, link, i, leader, follower, coupling, geometry, visible);
        }
        for (int i = train.WagonCount; i < links.Count; i++) DisableLink(links[i]);
        TickFlights(dt);
    }

    private void CaptureCoupling(TrainController3D train, Link link, int index, TrainController3D.VisualMember leader,
        TrainController3D.VisualMember follower, TrainPresentationGeometry.Coupling coupling,
        TrainPresentationGeometry.LinkGeometry geometry, bool visible)
    {
        // Bounded opt-in evidence. No interpolation/log-string allocation while off.
        if (!enableCouplingCapture || couplingCapturesRemaining <= 0) return;
        if (captureWindowArmed)
        {
            if ((capturePair >= 0 && index != capturePair) || Time.unscaledTime < captureStart || Time.unscaledTime > captureEnd ||
                (captureLastFrame >= 0 && Time.frameCount - captureLastFrame < captureStride)) return;
        }
        else if (link.captured && link.lastReason == geometry.reason) return;
        captureLastFrame = Time.frameCount;
        link.captured = true; link.lastReason = geometry.reason; couplingCapturesRemaining--;
        float origin = train.CommittedPresentationOriginD;
        float followerD = origin + TrackGeometry.ArcLengthToPolylineDistance(train.CommittedPresentationPath, follower.s);
        float leaderD = origin + TrackGeometry.ArcLengthToPolylineDistance(train.CommittedPresentationPath, leader.s);
        int followerId = follower.member != null ? follower.member.GetInstanceID() : 0, leaderId = leader.member != null ? leader.member.GetInstanceID() : 0;
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        Debug.Log($"[Coupling] build={CouplingBuild}, frame={Time.frameCount}, commit={train.PresentationCommitSequence}, idx={index}, members={followerId}/{leaderId}, occurrenceD={followerD:R}..{leaderD:R}, S={follower.s:R}/{leader.s:R}, originD={origin:R}, logicalHead={train.PresentationLogicalHead.ToString("G9", inv)}, logicalRot={train.PresentationLogicalRotation.eulerAngles}, visualHead={train.PresentationVisualHead.ToString("G9", inv)}, visualRot={train.PresentationVisualRotation.eulerAngles}, leaderPose={leader.position.ToString("G9", inv)}, leaderRot={leader.rotation.eulerAngles}, followerPose={follower.position.ToString("G9", inv)}, offset={train.PresentationHeadOffset.ToString("G9", inv)}, blend={train.PresentationHeadBlend:R}, gap={coupling.gap:R}, canonical={coupling.canonicalGap:R}, reserve={coupling.reserve:R}, excess={coupling.excess:R}, pins={follower.frontPin.ToString("G9", inv)}/{leader.rearPin.ToString("G9", inv)}, projectedS={geometry.startS:R}..{geometry.endS:R}, deviation={geometry.startDeviation:R}/{geometry.endDeviation:R}, span={geometry.endS-geometry.startS:R}, envelope={geometry.envelopeRadius:R}, spineRadius={TrainPresentationGeometry.CouplerSpineRadius*train.gridSize:R}, layers={follower.layer}/{leader.layer}, heights={follower.position.y:R}/{leader.position.y:R}, hidden={follower.hidden}/{leader.hidden}, pathSegments={train.CommittedPresentationPath?.Count ?? 0}, visible={visible}, ribbonEnabled={link.renderer != null && link.renderer.enabled}, solidEnabled={link.solid != null && link.solid.Visible}, reason={geometry.reason}", this);
    }

    private Flight GetFlight()
    {
        EnsureRoot();
        for (int i = 0; i < flights.Length; i++)
        {
            if (flights[i] == null)
            {
                var node = new GameObject("Delivered mineral (visual only)");
                node.transform.SetParent(visualRoot.transform, false);
                var filter = node.AddComponent<MeshFilter>(); var renderer = node.AddComponent<MeshRenderer>();
                renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
                flights[i] = new Flight { node = node, filter = filter, renderer = renderer };
                node.SetActive(false);
            }
            if (!flights[i].active) return flights[i];
        }
        // Do not grow an unbounded pool or delay the cargo transaction.
        return null;
    }

    public void PlayDelivery(Wagon3D cargo, Boat3D receiver, float gridSize)
    {
        TryPlayDelivery(cargo, receiver, gridSize, -1);
    }

    public bool TryPlayDelivery(Wagon3D cargo, Boat3D receiver, float gridSize, int targetSlotIndex = -1)
    {
        if (!isActiveAndEnabled || cargo == null || receiver == null || cargo.mineralRenderer == null) return false;
        MeshRenderer source = cargo.mineralRenderer;
        MeshFilter sourceFilter = source.GetComponent<MeshFilter>();
        if (sourceFilter == null || sourceFilter.sharedMesh == null || source.sharedMaterial == null) return false;
        Flight flight = GetFlight(); if (flight == null) return false;
        flight.node.name = "Delivered " + cargo.mineralType + " (visual only)";
        flight.filter.sharedMesh = sourceFilter.sharedMesh; flight.renderer.sharedMaterial = source.sharedMaterial;
        flight.start = source.transform.position; flight.rotation = source.transform.rotation; flight.scale = source.transform.lossyScale;
        flight.receiver = receiver; flight.age = 0; flight.grid = Mathf.Max(.1f, gridSize);
        flight.slotIndex = targetSlotIndex;
        flight.flightRegistered = receiver.HasCargoTrayVisual && targetSlotIndex >= 0;
        if (flight.flightRegistered)
            receiver.RegisterDeliveryFlight();
        flight.active = true;
        flight.node.layer = source.gameObject.layer;
        flight.node.transform.SetPositionAndRotation(flight.start, flight.rotation);
        flight.node.transform.localScale = flight.scale;
        flight.node.SetActive(true);
        return true;
    }

    private void TickFlights(float dt)
    {
        foreach (Flight flight in flights)
        {
            if (flight == null || !flight.active) continue;
            if (flight.node == null || flight.filter == null || flight.renderer == null) { Release(flight, false); continue; }
            flight.age += Mathf.Max(0f, dt);
            bool receiverAlive = flight.receiver != null && flight.receiver.gameObject.activeInHierarchy;
            if (!TrainPresentationGeometry.KeepDelivery(true, receiverAlive, flight.age)) { Release(flight, receiverAlive); continue; }
            float t = flight.age / TrainPresentationGeometry.DeliveryDuration;

            if (flight.receiver.HasCargoTrayVisual && flight.slotIndex >= 0)
            {
                Vector3 destination = flight.receiver.GetSlotLandingWorldPosition(flight.slotIndex);
                Quaternion targetRot = flight.receiver.GetSlotLandingWorldRotation(flight.slotIndex);
                float targetScale = flight.receiver.GetSlotLandingOreScale();
                flight.node.transform.position = TrainPresentationGeometry.DeliveryPosition(flight.start, destination, t, flight.grid);
                Quaternion spinRot = Quaternion.AngleAxis(55f * t, Vector3.up) * flight.rotation;
                float alignBlend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.55f) / 0.45f));
                flight.node.transform.rotation = Quaternion.Slerp(spinRot, targetRot, alignBlend);
                flight.node.transform.localScale = Vector3.Lerp(flight.scale, Vector3.one * targetScale, Mathf.SmoothStep(0f, 1f, t));
            }
            else
            {
                Transform target = flight.receiver.visualTransform != null ? flight.receiver.visualTransform : flight.receiver.transform;
                Vector3 destination = target.position + Vector3.up * .25f * flight.grid;
                flight.node.transform.position = TrainPresentationGeometry.DeliveryPosition(flight.start, destination, t, flight.grid);
                flight.node.transform.rotation = Quaternion.AngleAxis(55f * t, Vector3.up) * flight.rotation;
                flight.node.transform.localScale = flight.scale * TrainPresentationGeometry.DeliveryScale(t);
            }
        }
    }

    private static void Release(Flight flight, bool notifyLanded = true)
    {
        Boat3D receiver = flight.receiver;
        int slotIndex = flight.slotIndex;
        bool registered = flight.flightRegistered;

        flight.active = false;
        flight.receiver = null;
        flight.slotIndex = -1;
        flight.flightRegistered = false;
        if (flight.node != null) flight.node.SetActive(false);
        if (flight.filter != null) flight.filter.sharedMesh = null;
        if (flight.renderer != null) flight.renderer.sharedMaterial = null;

        if (notifyLanded && registered && receiver != null)
            receiver.NotifyDeliveryLanded(slotIndex);
    }

    private static void DisableLink(Link link)
    {
        if (link.renderer != null) link.renderer.enabled = false;
        else link.renderer = null;
        if (link.node == null) link.node = null;
        if (link.solid != null) link.solid.Hide();
    }

    public void Clear()
    {
        foreach (Link link in links) DisableLink(link);
        foreach (Flight flight in flights) if (flight != null) Release(flight);
    }
    private void OnDisable() { Dispose(); }
    private void OnDestroy() { Dispose(); }
    private void Dispose()
    {
        Clear();
        if (visualRoot != null) { if (Application.isPlaying) Destroy(visualRoot); else DestroyImmediate(visualRoot); }
        visualRoot = null; links.Clear();
        for (int i = 0; i < flights.Length; i++) flights[i] = null;
    }
}
