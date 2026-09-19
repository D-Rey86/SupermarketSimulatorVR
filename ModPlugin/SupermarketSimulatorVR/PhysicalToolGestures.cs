using System;
using __Project__.Scripts.Interaction;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace SupermarketSimulatorVR;

// Runs after the tracked tool attachments have been placed. The game owns the
// hit/cleaning effects; this class only decides when physical motion should
// drive those existing actions.
internal static class PhysicalToolGestures
{
    private sealed class MotionWindow
    {
        internal bool HasSample;
        internal Vector3 Previous;
        internal Vector3 Origin;
        internal float StartedAt;
        internal float Travel;
        internal float ActiveUntil;
        internal float LastTravel;
        internal float LastDisplacement;
        internal float LastDuration;

        internal void Reset()
        {
            HasSample = false;
            Travel = 0f;
            ActiveUntil = 0f;
        }

        internal bool Sample(Vector3 position, Vector3 planeNormal,
            float minimumTravel, float minimumDisplacement,
            float windowSeconds = 0.12f, float holdSeconds = 0.12f)
        {
            float now = Time.unscaledTime;
            if (!HasSample)
            {
                HasSample = true;
                Previous = position;
                Origin = position;
                StartedAt = now;
                return false;
            }

            Vector3 step = Vector3.ProjectOnPlane(position - Previous, planeNormal);
            Previous = position;
            Travel += step.magnitude;
            if (now - StartedAt >= windowSeconds)
            {
                Vector3 net = Vector3.ProjectOnPlane(position - Origin, planeNormal);
                LastTravel = Travel;
                LastDisplacement = net.magnitude;
                LastDuration = now - StartedAt;
                if (Travel >= minimumTravel &&
                    net.magnitude >= minimumDisplacement)
                {
                    ActiveUntil = now + holdSeconds;
                }
                Origin = position;
                StartedAt = now;
                Travel = 0f;
            }
            return now < ActiveUntil;
        }
    }

    private sealed class DisplayPose
    {
        internal bool Valid;
        internal Vector3 Position;
        internal Quaternion Rotation;
        internal Collider ContactCollider;
        internal Collider LoggedCollider;
        internal float NextContactLogAt;

        internal void Reset()
        {
            Valid = false;
            ContactCollider = null;
            LoggedCollider = null;
        }
    }

    private static readonly MotionWindow MopMotion = new();
    private static readonly MotionWindow SpongeMotion = new();
    private static readonly DisplayPose BatDisplayPose = new();
    private static readonly DisplayPose SpongeDisplayPose = new();
    private static readonly Il2CppStructArray<RaycastHit> SweepHits = new(64);
    private static readonly Il2CppReferenceArray<Collider> ContactHits = new(128);
    private static readonly Vector3[] BatSamples = new Vector3[3];
    private static readonly Vector3[] SpongeSamples = new Vector3[4];
    private const string StreetNpcBatContactName = "SSVR Street NPC Bat Contact";
    private static CapsuleCollider _batContactShape;
    private static BoxCollider _spongeContactShape;
    private static Vector3 _previousBatBase;
    private static Vector3 _previousBatTip;
    private static Vector3 _previousBatRelativeTip;
    private static bool _batSampled;
    private static float _nextBatHitAt;
    private static bool _mopUsing;
    private static bool _spongeUsing;
    private static bool _processorLogged;
    private static bool _batReadyLogged;
    private static bool _batSwingLogged;
    private static bool _spongeReadyLogged;
    private static bool _mopStrokeLogged;
    private static bool _spongeWipeLogged;
    private static bool? _mopActionReadiness;
    private static bool? _spongeActionReadiness;
    private static bool _streetNpcProxiesEnabled;
    private static bool _streetNpcManagerLogged;
    private static float _nextStreetNpcContactRefreshAt;
    private static int _lastProcessedFrame = -1;
    private static MopInteraction _mopInteraction;
    private static GlassInteraction _glassInteraction;

    internal static MopInteraction ResolveMop(PlayerInstance player)
    {
        if (player == null)
        {
            return null;
        }
        if (_mopInteraction != null &&
            (_mopInteraction.transform.IsChildOf(player.transform) ||
                (_mopInteraction.PlayerInstance != null &&
                    _mopInteraction.PlayerInstance.Pointer == player.Pointer)))
        {
            return _mopInteraction;
        }
        foreach (MopInteraction candidate in
            player.GetComponentsInChildren<MopInteraction>(true))
        {
            if (candidate != null)
            {
                _mopInteraction = candidate;
                return candidate;
            }
        }
        Mop localTool = player.transform.Find("Camera Pivot/Mop")?.GetComponent<Mop>();
        if (localTool == null)
        {
            return null;
        }
        if (_mopInteraction != null && _mopInteraction.m_Mop != null &&
            _mopInteraction.m_Mop.Pointer == localTool.Pointer)
        {
            return _mopInteraction;
        }
        foreach (MopInteraction candidate in
            UnityEngine.Object.FindObjectsOfType<MopInteraction>(true))
        {
            if ((candidate.PlayerInstance != null &&
                    candidate.PlayerInstance.Pointer == player.Pointer) ||
                (candidate.m_Mop != null &&
                    candidate.m_Mop.Pointer == localTool.Pointer))
            {
                _mopInteraction = candidate;
                return candidate;
            }
        }
        return null;
    }

    private static GlassInteraction ResolveGlass(PlayerInstance player)
    {
        if (player == null)
        {
            return null;
        }
        if (_glassInteraction != null &&
            (_glassInteraction.transform.IsChildOf(player.transform) ||
                (_glassInteraction.PlayerInstance != null &&
                    _glassInteraction.PlayerInstance.Pointer == player.Pointer)))
        {
            return _glassInteraction;
        }
        foreach (GlassInteraction candidate in
            player.GetComponentsInChildren<GlassInteraction>(true))
        {
            if (candidate != null)
            {
                _glassInteraction = candidate;
                return candidate;
            }
        }
        Sponge localTool = player.transform.Find("Camera Pivot/Sponge")?.GetComponent<Sponge>();
        if (localTool == null)
        {
            return null;
        }
        if (_glassInteraction != null && _glassInteraction.sponge != null &&
            _glassInteraction.sponge.Pointer == localTool.Pointer)
        {
            return _glassInteraction;
        }
        foreach (GlassInteraction candidate in
            UnityEngine.Object.FindObjectsOfType<GlassInteraction>(true))
        {
            if ((candidate.PlayerInstance != null &&
                    candidate.PlayerInstance.Pointer == player.Pointer) ||
                (candidate.sponge != null &&
                    candidate.sponge.Pointer == localTool.Pointer))
            {
                _glassInteraction = candidate;
                return candidate;
            }
        }
        return null;
    }

    internal static bool OwnsShoplifterScan(ShoplifterInteraction interaction)
    {
        PlayerInstance player = GameplayVrBinding.LocalPlayer;
        return player != null && interaction != null &&
            player.ShoplifterInteraction != null &&
            interaction.Pointer == player.ShoplifterInteraction.Pointer &&
            interaction.Enable && interaction.BaseballBat != null &&
            interaction.BaseballBat.IsEnabled;
    }

    internal static bool OwnsMopScan(MopInteraction interaction)
    {
        PlayerInstance player = GameplayVrBinding.LocalPlayer;
        MopInteraction local = ResolveMop(player);
        return player != null && interaction != null && local != null &&
            interaction.Pointer == local.Pointer &&
            interaction.Enable && interaction.m_Mop != null &&
            interaction.m_Mop.IsEnabled;
    }

    internal static bool OwnsGlassScan(GlassInteraction interaction)
    {
        PlayerInstance player = GameplayVrBinding.LocalPlayer;
        GlassInteraction local = ResolveGlass(player);
        return player != null && interaction != null && local != null &&
            interaction.Pointer == local.Pointer &&
            interaction.Enable && interaction.sponge != null &&
            interaction.sponge.IsEnabled;
    }

    internal static void Process(PlayerInstance player, Transform bat,
        Transform mop, Transform sponge)
    {
        if (_lastProcessedFrame == Time.frameCount)
        {
            ApplyDisplayPose(bat, BatDisplayPose);
            ApplyDisplayPose(sponge, SpongeDisplayPose);
            return;
        }
        _lastProcessedFrame = Time.frameCount;
        if (player == null || Time.timeScale <= 0f || VrSettingsMenu.IsOpen)
        {
            UpdateStreetNpcContacts(false);
            StopCleaning(player);
            _batSampled = false;
            BatDisplayPose.Reset();
            SpongeDisplayPose.Reset();
            return;
        }
        if (!_processorLogged)
        {
            _processorLogged = true;
            Plugin.Logger.LogInfo("[ToolGesture] physical tool processing active.");
        }

        try
        {
            ProcessBat(player, bat);
            ProcessMop(player, mop);
            ConstrainSponge(player, sponge);
            ProcessSponge(player, sponge);
        }
        catch (Exception exception)
        {
            UpdateStreetNpcContacts(false);
            StopCleaning(player);
            _batSampled = false;
            BatDisplayPose.Reset();
            SpongeDisplayPose.Reset();
            Plugin.Logger.LogError($"[ToolGesture] contact processing failed: {exception}");
        }
    }

    private static void ApplyDisplayPose(Transform tool, DisplayPose pose)
    {
        if (tool != null && tool.gameObject.activeInHierarchy && pose.Valid)
        {
            tool.SetPositionAndRotation(pose.Position, pose.Rotation);
        }
    }

    private static void ProcessBat(PlayerInstance player, Transform bat)
    {
        ShoplifterInteraction interaction = player.ShoplifterInteraction;
        if (bat == null || !bat.gameObject.activeInHierarchy)
        {
            UpdateStreetNpcContacts(false);
            _batSampled = false;
            _batReadyLogged = false;
            _batSwingLogged = false;
            BatDisplayPose.Reset();
            return;
        }

        MeshFilter filter = bat.GetComponentInChildren<MeshFilter>(true);
        if (filter == null || filter.sharedMesh == null)
        {
            UpdateStreetNpcContacts(false);
            _batSampled = false;
            if (!_batReadyLogged)
            {
                _batReadyLogged = true;
                Plugin.Logger.LogWarning("[BatGesture] visible bat has no child mesh.");
            }
            BatDisplayPose.Reset();
            return;
        }
        Bounds mesh = filter.sharedMesh.bounds;
        UpdateStreetNpcContacts(true);
        Transform meshTransform = filter.transform;
        Vector3 desiredTip = meshTransform.TransformPoint(new Vector3(0f,
            Mathf.Lerp(mesh.min.y, mesh.max.y, 0.92f), 0f));
        if (!_batReadyLogged)
        {
            _batReadyLogged = true;
            Plugin.Logger.LogInfo($"[BatGesture] mesh='{filter.name}'; " +
                $"nativeActionReady={OwnsShoplifterScan(interaction)}.");
        }
        ConstrainBat(player, bat, meshTransform, mesh);
        float bottom = mesh.min.y;
        float top = mesh.max.y;
        Vector3 batBase = meshTransform.TransformPoint(new Vector3(0f,
            Mathf.Lerp(bottom, top, 0.42f), 0f));
        Vector3 batTip = meshTransform.TransformPoint(new Vector3(0f,
            Mathf.Lerp(bottom, top, 0.92f), 0f));
        if (!OwnsShoplifterScan(interaction) ||
            GameplayVrBinding.IsOpenXrInteractionTriggerPressed)
        {
            _batSampled = false;
            return;
        }
        if (!_batSampled)
        {
            _previousBatBase = batBase;
            _previousBatTip = batTip;
            _previousBatRelativeTip =
                player.transform.InverseTransformPoint(desiredTip);
            _batSampled = true;
            BatDisplayPose.Position = bat.position;
            BatDisplayPose.Rotation = bat.rotation;
            BatDisplayPose.Valid = true;
            return;
        }

        // The visible bat stops at contact. Measure the requested controller
        // swing before that correction so contact does not erase its speed.
        Vector3 relativeTip = player.transform.InverseTransformPoint(desiredTip);
        float relativeTravel = Vector3.Distance(relativeTip, _previousBatRelativeTip);
        float speed = relativeTravel / Mathf.Max(0.001f, Time.unscaledDeltaTime);
        if (speed >= 0.7f && !_batSwingLogged)
        {
            _batSwingLogged = true;
            Plugin.Logger.LogInfo($"[BatGesture] controller swing measured; " +
                $"speed={speed:F2}m/s; NPC not required.");
        }
        if (Time.unscaledTime >= _nextBatHitAt && speed >= 0.7f)
        {
            int mask = (int)interaction.m_CustomerInteractionLayer;
            Collider blocked = BatDisplayPose.ContactCollider;
            Customer customer = blocked == null ? null :
                blocked.GetComponentInParent<Customer>();
            ShoplifterTutorialCustomer tutorial = blocked == null ? null :
                blocked.GetComponentInParent<ShoplifterTutorialCustomer>();
            // Sweep the striking half of the measured mesh, including rotation
            // about the hand. A point-only tip check misses broadside swings.
            for (int sample = 0; sample < 3 && customer == null && tutorial == null;
                ++sample)
            {
                float fraction = sample * 0.5f;
                Vector3 previous = Vector3.Lerp(_previousBatBase,
                    _previousBatTip, fraction);
                Vector3 current = Vector3.Lerp(batBase, batTip, fraction);
                Vector3 motion = current - previous;
                if (motion.sqrMagnitude < 0.000001f)
                {
                    continue;
                }
                int hitCount = Physics.SphereCastNonAlloc(previous,
                    Mathf.Max(mesh.extents.x, mesh.extents.z) *
                    Mathf.Max(meshTransform.lossyScale.x,
                        meshTransform.lossyScale.z),
                    motion.normalized, SweepHits, motion.magnitude, mask,
                    QueryTriggerInteraction.Collide);
                for (int hitIndex = 0; hitIndex < hitCount; ++hitIndex)
                {
                    RaycastHit hit = SweepHits[hitIndex];
                    if (hit.collider == null)
                    {
                        continue;
                    }
                    customer = hit.collider.GetComponentInParent<Customer>();
                    tutorial = hit.collider.GetComponentInParent<ShoplifterTutorialCustomer>();
                    if (customer != null || tutorial != null)
                    {
                        break;
                    }
                }
            }
            if (customer == null && tutorial == null)
            {
                int contactCount = Physics.OverlapCapsuleNonAlloc(batBase, batTip,
                    Mathf.Max(mesh.extents.x, mesh.extents.z) *
                        Mathf.Max(meshTransform.lossyScale.x,
                            meshTransform.lossyScale.z),
                    ContactHits, mask, QueryTriggerInteraction.Collide);
                for (int contactIndex = 0; contactIndex < contactCount;
                    ++contactIndex)
                {
                    Collider collider = ContactHits[contactIndex];
                    customer = collider == null ? null :
                        collider.GetComponentInParent<Customer>();
                    tutorial = collider == null ? null :
                        collider.GetComponentInParent<ShoplifterTutorialCustomer>();
                    if (customer != null || tutorial != null)
                    {
                        break;
                    }
                }
            }
            if (customer != null || tutorial != null)
            {
                interaction.m_CurrentCustomer = customer;
                interaction.m_ShoplifterTutorialCustomer = tutorial;
                interaction.OnUse(true);
                _nextBatHitAt = Time.unscaledTime + 0.8f;
                Plugin.Logger.LogInfo($"[BatGesture] physical contact; target='{(customer != null ? customer.name : tutorial.name)}'; speed={speed:F2}m/s.");
            }
        }
        _previousBatBase = batBase;
        _previousBatTip = batTip;
        _previousBatRelativeTip = relativeTip;
    }

    private static void ConstrainBat(PlayerInstance player, Transform bat,
        Transform meshTransform, Bounds mesh)
    {
        BatSamples[0] = bat.InverseTransformPoint(
            meshTransform.TransformPoint(new Vector3(0f,
                Mathf.Lerp(mesh.min.y, mesh.max.y, 0.42f), 0f)));
        BatSamples[1] = bat.InverseTransformPoint(
            meshTransform.TransformPoint(new Vector3(0f,
                Mathf.Lerp(mesh.min.y, mesh.max.y, 0.68f), 0f)));
        BatSamples[2] = bat.InverseTransformPoint(
            meshTransform.TransformPoint(new Vector3(0f,
                Mathf.Lerp(mesh.min.y, mesh.max.y, 0.92f), 0f)));
        float radius = Mathf.Max(mesh.extents.x, mesh.extents.z) *
            Mathf.Max(meshTransform.lossyScale.x,
                meshTransform.lossyScale.z);
        CapsuleCollider shape = GetBatContactShape(mesh, meshTransform);
        ConstrainDisplayPose(player, bat, meshTransform, shape,
            BatDisplayPose, BatSamples, radius);
    }

    private static void ConstrainSponge(PlayerInstance player, Transform sponge)
    {
        // The game's sponge mesh can become active at its native floor pose
        // before the equipped interaction is ready. Starting a contact sweep
        // there can strand the visible sponge far from the controller.
        if (sponge == null || !sponge.gameObject.activeInHierarchy ||
            !OwnsGlassScan(ResolveGlass(player)))
        {
            _spongeReadyLogged = false;
            SpongeDisplayPose.Reset();
            return;
        }
        MeshFilter filter = sponge.GetComponent<MeshFilter>();
        if (filter == null || filter.sharedMesh == null)
        {
            SpongeDisplayPose.Reset();
            return;
        }
        Bounds mesh = filter.sharedMesh.bounds;
        if (!_spongeReadyLogged)
        {
            _spongeReadyLogged = true;
            Plugin.Logger.LogInfo($"[SpongeGesture] mesh='{filter.name}'; " +
                $"nativeActionReady={OwnsGlassScan(ResolveGlass(player))}.");
        }
        SpongeSamples[0] = mesh.center +
            new Vector3(-mesh.extents.x, 0f, -mesh.extents.z);
        SpongeSamples[1] = mesh.center +
            new Vector3(-mesh.extents.x, 0f, mesh.extents.z);
        SpongeSamples[2] = mesh.center +
            new Vector3(mesh.extents.x, 0f, -mesh.extents.z);
        SpongeSamples[3] = mesh.center +
            new Vector3(mesh.extents.x, 0f, mesh.extents.z);
        float radius = Mathf.Abs(mesh.extents.y * sponge.lossyScale.y);
        BoxCollider shape = GetSpongeContactShape(mesh, sponge);
        ConstrainDisplayPose(player, sponge, sponge, shape,
            SpongeDisplayPose, SpongeSamples, radius);
    }

    private static CapsuleCollider GetBatContactShape(Bounds mesh,
        Transform meshTransform)
    {
        if (_batContactShape == null)
        {
            GameObject probe = new("SSVR Bat Contact Shape");
            probe.layer = 2;
            probe.transform.position = new Vector3(0f, -10000f, 0f);
            _batContactShape = probe.AddComponent<CapsuleCollider>();
            _batContactShape.direction = 1;
        }
        _batContactShape.center = mesh.center;
        _batContactShape.radius = Mathf.Max(mesh.extents.x, mesh.extents.z);
        _batContactShape.height = mesh.size.y;
        _batContactShape.transform.localScale = meshTransform.lossyScale;
        return _batContactShape;
    }

    private static BoxCollider GetSpongeContactShape(Bounds mesh,
        Transform meshTransform)
    {
        if (_spongeContactShape == null)
        {
            GameObject probe = new("SSVR Sponge Contact Shape");
            probe.layer = 2;
            probe.transform.position = new Vector3(0f, -10000f, 0f);
            _spongeContactShape = probe.AddComponent<BoxCollider>();
        }
        _spongeContactShape.center = mesh.center;
        _spongeContactShape.size = mesh.size;
        _spongeContactShape.transform.localScale = meshTransform.lossyScale;
        return _spongeContactShape;
    }

    private static void ConstrainDisplayPose(PlayerInstance player, Transform tool,
        Transform geometry, Collider shape, DisplayPose previous,
        Vector3[] localSamples, float radius)
    {
        Vector3 desiredPosition = tool.position;
        Quaternion desiredRotation = tool.rotation;
        previous.ContactCollider = null;
        if (!previous.Valid)
        {
            previous.Valid = true;
            previous.Position = desiredPosition;
            previous.Rotation = desiredRotation;
        }

        float allowed = 1f;
        foreach (Vector3 local in localSamples)
        {
            Vector3 scaledLocal = Vector3.Scale(local, tool.lossyScale);
            Vector3 from = previous.Position + previous.Rotation * scaledLocal;
            Vector3 to = desiredPosition + desiredRotation * scaledLocal;
            Vector3 movement = to - from;
            float distance = movement.magnitude;
            if (distance < 0.001f)
            {
                continue;
            }
            int count = Physics.SphereCastNonAlloc(from, radius,
                movement / distance, SweepHits, distance, ~0,
                QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; ++i)
            {
                Collider hit = SweepHits[i].collider;
                if (hit == null || hit.transform.IsChildOf(player.transform) ||
                    hit.gameObject.layer == 29 || hit.gameObject.layer == 30 ||
                    IsCleanupCollider(hit))
                {
                    continue;
                }
                float fraction = Mathf.Clamp01(
                    (SweepHits[i].distance - 0.005f) / distance);
                if (fraction < allowed)
                {
                    allowed = fraction;
                    previous.ContactCollider = hit;
                }
            }
        }
        if (allowed < 1f)
        {
            tool.SetPositionAndRotation(
                Vector3.Lerp(previous.Position, desiredPosition, allowed),
                Quaternion.Slerp(previous.Rotation, desiredRotation, allowed));
        }
        ResolveCurrentOverlaps(player, tool, geometry, shape, previous);
        if (previous.ContactCollider != null &&
            Time.unscaledTime >= previous.NextContactLogAt &&
            previous.ContactCollider != previous.LoggedCollider)
        {
            string toolName = ReferenceEquals(previous, BatDisplayPose)
                ? "Bat" : "Sponge";
            Plugin.Logger.LogInfo($"[{toolName}Gesture] solid contact: " +
                $"'{previous.ContactCollider.name}' " +
                $"layer={previous.ContactCollider.gameObject.layer}.");
            previous.LoggedCollider = previous.ContactCollider;
            previous.NextContactLogAt = Time.unscaledTime + 2f;
        }
        else if (previous.ContactCollider == null)
        {
            previous.LoggedCollider = null;
        }
        previous.Position = tool.position;
        previous.Rotation = tool.rotation;
    }

    private static void ResolveCurrentOverlaps(PlayerInstance player,
        Transform tool, Transform geometry, Collider shape,
        DisplayPose display)
    {
        if (shape == null)
        {
            return;
        }
        // The mop's working floor constraint tests the current renderer pose.
        // Test the current bat/sponge volume too: a sweep alone misses a
        // collider when its starting shape is already overlapping it.
        for (int pass = 0; pass < 3; ++pass)
        {
            int count;
            if (shape is CapsuleCollider capsule)
            {
                Vector3 scale = geometry.lossyScale;
                float radius = capsule.radius *
                    Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
                float halfSegment = Mathf.Max(0f,
                    capsule.height * 0.5f - capsule.radius) *
                    Mathf.Abs(scale.y);
                Vector3 center = geometry.TransformPoint(capsule.center);
                Vector3 axis = geometry.up * halfSegment;
                count = Physics.OverlapCapsuleNonAlloc(center - axis,
                    center + axis, radius, ContactHits, ~0,
                    QueryTriggerInteraction.Collide);
            }
            else if (shape is BoxCollider box)
            {
                Vector3 scale = geometry.lossyScale;
                Vector3 half = box.size * 0.5f;
                Vector3 extents = new(
                    Mathf.Abs(half.x * scale.x),
                    Mathf.Abs(half.y * scale.y),
                    Mathf.Abs(half.z * scale.z));
                count = Physics.OverlapBoxNonAlloc(
                    geometry.TransformPoint(box.center), extents,
                    ContactHits, geometry.rotation, ~0,
                    QueryTriggerInteraction.Collide);
            }
            else
            {
                return;
            }

            bool changed = false;
            for (int i = 0; i < count; ++i)
            {
                Collider hit = ContactHits[i];
                bool streetNpcContact = ReferenceEquals(display, BatDisplayPose) &&
                    hit != null && hit.name == StreetNpcBatContactName &&
                    hit.GetComponentInParent<NPC>() != null;
                if (hit == null || hit == shape ||
                    hit.transform.IsChildOf(player.transform) ||
                    ((hit.gameObject.layer == 29 ||
                        hit.gameObject.layer == 30) && !streetNpcContact) ||
                    IsCleanupCollider(hit) ||
                    (hit.isTrigger && !streetNpcContact &&
                        !IsToolContactTrigger(hit)))
                {
                    continue;
                }
                if (!Physics.ComputePenetration(shape,
                    geometry.position, geometry.rotation,
                    hit, hit.transform.position, hit.transform.rotation,
                    out Vector3 direction, out float depth) ||
                    depth <= 0f)
                {
                    continue;
                }
                tool.position += direction * (depth + 0.005f);
                display.ContactCollider = hit;
                changed = true;
            }
            if (!changed)
            {
                return;
            }
        }
    }

    private static bool IsToolContactTrigger(Collider hit)
    {
        return hit.GetComponentInParent<Customer>() != null ||
            hit.GetComponentInParent<ShoplifterTutorialCustomer>() != null ||
            hit.GetComponentInParent<Cashier>() != null ||
            hit.GetComponentInParent<CustomerHelper>() != null ||
            hit.GetComponentInParent<OnlineOrderCustomer>() != null ||
            (hit.gameObject.layer == 18 && hit.name == "Variants");
    }

    private static void UpdateStreetNpcContacts(bool enabled)
    {
        if (_streetNpcProxiesEnabled == enabled &&
            Time.unscaledTime < _nextStreetNpcContactRefreshAt)
        {
            return;
        }
        _streetNpcProxiesEnabled = enabled;
        _nextStreetNpcContactRefreshAt = Time.unscaledTime + 0.5f;
        // Instance performs the scene lookup lazily. HasInstance only checks
        // its cache, so guarding the lookup can keep this path disabled.
        NPCTrafficManager traffic = NPCTrafficManager.Instance;
        if (traffic == null || traffic.ActiveNPCs == null)
        {
            return;
        }
        if (enabled && !_streetNpcManagerLogged)
        {
            _streetNpcManagerLogged = true;
            Plugin.Logger.LogInfo($"[BatGesture] street NPC manager found; " +
                $"active={traffic.ActiveNPCs.Count}.");
        }
        for (int i = 0; i < traffic.ActiveNPCs.Count; ++i)
        {
            WaypointNavigator navigator = traffic.ActiveNPCs[i];
            NPC npc = navigator == null ? null : navigator.M_Npc;
            if (npc == null)
            {
                continue;
            }
            Transform proxy = npc.transform.Find(StreetNpcBatContactName);
            if (proxy == null && enabled)
            {
                CapsuleCollider original = npc.GetComponent<CapsuleCollider>();
                if (original == null || original.enabled)
                {
                    continue;
                }
                GameObject contact = new(StreetNpcBatContactName);
                // The game's Placing Mode layer has no physics collision pairs,
                // but explicit overlap queries still see it. This keeps the
                // contact out of pedestrian movement and native hit masks.
                contact.layer = 19;
                proxy = contact.transform;
                proxy.SetParent(npc.transform, false);
                CapsuleCollider capsule = contact.AddComponent<CapsuleCollider>();
                capsule.center = original.center;
                capsule.radius = original.radius;
                capsule.height = original.height;
                capsule.direction = original.direction;
                capsule.isTrigger = true;
                Plugin.Logger.LogInfo($"[BatGesture] street NPC contact added to '{npc.name}'.");
            }
            if (proxy != null)
            {
                CapsuleCollider capsule = proxy.GetComponent<CapsuleCollider>();
                if (capsule != null)
                {
                    capsule.enabled = enabled;
                }
            }
        }
    }

    private static bool IsCleanupCollider(Collider hit)
    {
        return hit.GetComponentInParent<Dust>() != null ||
            hit.GetComponentInParent<Dirt>() != null;
    }

    private static void ProcessMop(PlayerInstance player, Transform mop)
    {
        MopInteraction interaction = ResolveMop(player);
        Transform head = mop == null ? null : mop.Find("SM_Mop_1");
        bool visible = mop != null && mop.gameObject.activeInHierarchy;
        bool ready = head != null && head.gameObject.activeInHierarchy &&
            OwnsMopScan(interaction);
        if (visible && _mopActionReadiness != ready)
        {
            _mopActionReadiness = ready;
            Plugin.Logger.LogInfo($"[MopGesture] headFound={head != null}; " +
                $"nativeActionReady={ready}.");
        }
        else if (!visible)
        {
            _mopActionReadiness = null;
            _mopStrokeLogged = false;
        }
        if (!ready)
        {
            StopMop(interaction);
            return;
        }
        if (GameplayVrBinding.IsOpenXrInteractionTriggerPressed)
        {
            _mopUsing = false;
            MopMotion.Reset();
            return;
        }
        MeshFilter filter = head.GetComponent<MeshFilter>();
        Dirt dirt = null;
        if (filter != null && filter.sharedMesh != null)
        {
            Bounds mesh = filter.sharedMesh.bounds;
            Vector3 center = head.TransformPoint(mesh.center);
            Vector3 localCenter = player.transform.InverseTransformPoint(center);
            bool moving = MopMotion.Sample(localCenter, Vector3.up,
                0.080f, 0.050f, 0.25f, 0.20f);
            if (moving && !_mopStrokeLogged)
            {
                _mopStrokeLogged = true;
                Plugin.Logger.LogInfo(
                    "[MopGesture] head stroke measured; dirt not required; " +
                    $"travel={MopMotion.LastTravel:F3}m; " +
                    $"net={MopMotion.LastDisplacement:F3}m; " +
                    $"duration={MopMotion.LastDuration:F3}s.");
            }
            Vector3 extents = Vector3.Scale(mesh.extents, head.lossyScale);
            int contactCount = Physics.OverlapBoxNonAlloc(center,
                extents + new Vector3(0.02f, 0.025f, 0.02f),
                ContactHits, head.rotation,
                (int)interaction.m_MopInteractionLayer,
                QueryTriggerInteraction.Collide);
            for (int contactIndex = 0; contactIndex < contactCount;
                ++contactIndex)
            {
                Collider hit = ContactHits[contactIndex];
                dirt = hit == null ? null : hit.GetComponentInParent<Dirt>();
                if (dirt != null)
                {
                    break;
                }
            }
            if (dirt != null)
            {
                if (moving)
                {
                    interaction.SetCurrentDirt(dirt);
                    interaction.m_IsFloorOrDirt = true;
                    if (!_mopUsing)
                    {
                        interaction.OnUse(true);
                        _mopUsing = true;
                        Plugin.Logger.LogInfo("[MopGesture] native cleaning started from head motion on dirt.");
                    }
                    // Native Update scans with a desktop ray before checking
                    // the held action. Run its existing cleaning step now,
                    // while the physically contacted dirt is selected.
                    interaction.CheckHoldingInteraction();
                    return;
                }
                StopMop(interaction, false);
                return;
            }
        }
        // Preserve the ongoing stroke while crossing clean floor. The native
        // cleaning action still requires actual dirt contact.
        StopMop(interaction, false);
    }

    private static void ProcessSponge(PlayerInstance player, Transform sponge)
    {
        GlassInteraction interaction = ResolveGlass(player);
        bool visible = sponge != null && sponge.gameObject.activeInHierarchy;
        bool ready = visible && OwnsGlassScan(interaction);
        if (visible && _spongeActionReadiness != ready)
        {
            _spongeActionReadiness = ready;
            Plugin.Logger.LogInfo($"[SpongeGesture] nativeActionReady={ready}.");
        }
        else if (!visible)
        {
            _spongeActionReadiness = null;
            _spongeWipeLogged = false;
        }
        if (!ready)
        {
            StopSponge(interaction);
            return;
        }
        if (GameplayVrBinding.IsOpenXrInteractionTriggerPressed)
        {
            _spongeUsing = false;
            SpongeMotion.Reset();
            return;
        }
        MeshFilter filter = sponge.GetComponent<MeshFilter>();
        Dust dust = null;
        Collider surfaceCollider = SpongeDisplayPose.ContactCollider;
        if (filter != null && filter.sharedMesh != null)
        {
            Bounds mesh = filter.sharedMesh.bounds;
            Vector3 center = sponge.TransformPoint(mesh.center);
            Vector3 extents = Vector3.Scale(mesh.extents, sponge.lossyScale);
            int contactCount = Physics.OverlapBoxNonAlloc(center,
                extents + new Vector3(0.015f, 0.02f, 0.015f),
                ContactHits, sponge.rotation,
                (int)interaction.m_SqueegeeInteractionLayer,
                QueryTriggerInteraction.Collide);
            for (int contactIndex = 0; contactIndex < contactCount;
                ++contactIndex)
            {
                Collider hit = ContactHits[contactIndex];
                Dust candidate = hit == null ? null : hit.GetComponentInParent<Dust>();
                if (candidate != null)
                {
                    surfaceCollider = hit;
                }
                if (candidate != null && !candidate.IsClean)
                {
                    dust = candidate;
                    break;
                }
            }
            bool moving = false;
            if (surfaceCollider != null)
            {
                Vector3 localCenter = player.transform.InverseTransformPoint(center);
                Vector3 normal = player.transform.InverseTransformDirection(
                    GetSurfaceNormal(surfaceCollider, center));
                moving = SpongeMotion.Sample(localCenter, normal,
                    0.060f, 0.040f, 0.25f, 0.15f);
                if (moving && !_spongeWipeLogged)
                {
                    _spongeWipeLogged = true;
                    Plugin.Logger.LogInfo(
                        "[SpongeGesture] surface wipe measured; grime not required; " +
                        $"travel={SpongeMotion.LastTravel:F3}m; " +
                        $"net={SpongeMotion.LastDisplacement:F3}m; " +
                        $"duration={SpongeMotion.LastDuration:F3}s.");
                }
            }
            else
            {
                SpongeMotion.Reset();
            }
            if (dust != null)
            {
                if (moving)
                {
                    interaction.SetCurrentDust(dust);
                    if (!_spongeUsing)
                    {
                        interaction.OnUse(true);
                        _spongeUsing = true;
                        Plugin.Logger.LogInfo("[SpongeGesture] native cleaning started from wipe motion on glass.");
                    }
                    interaction.CheckHoldingInteraction();
                    return;
                }
                StopSponge(interaction, false);
                return;
            }
        }
        StopSponge(interaction, false);
    }

    private static Vector3 GetSurfaceNormal(Collider surface,
        Vector3 samplePosition)
    {
        Vector3 separation = samplePosition - surface.ClosestPoint(samplePosition);
        if (separation.sqrMagnitude > 0.000004f)
        {
            return separation.normalized;
        }
        if (surface is BoxCollider box)
        {
            Vector3 size = Vector3.Scale(box.size,
                box.transform.lossyScale);
            float x = Mathf.Abs(size.x);
            float y = Mathf.Abs(size.y);
            float z = Mathf.Abs(size.z);
            if (x <= y && x <= z)
            {
                return box.transform.right;
            }
            if (y <= z)
            {
                return box.transform.up;
            }
            return box.transform.forward;
        }
        return surface.transform.forward;
    }

    private static void StopMop(MopInteraction interaction, bool resetMotion = true)
    {
        if (resetMotion)
        {
            MopMotion.Reset();
        }
        if (_mopUsing && interaction != null)
        {
            interaction.OnUse(false);
        }
        _mopUsing = false;
    }

    private static void StopSponge(GlassInteraction interaction, bool resetMotion = true)
    {
        if (resetMotion)
        {
            SpongeMotion.Reset();
        }
        if (_spongeUsing && interaction != null)
        {
            interaction.OnUse(false);
        }
        _spongeUsing = false;
    }

    private static void StopCleaning(PlayerInstance player)
    {
        StopMop(ResolveMop(player));
        StopSponge(ResolveGlass(player));
    }
}
