using System;
using __Project__.Scripts.Interaction;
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

        internal void Reset()
        {
            HasSample = false;
            Travel = 0f;
            ActiveUntil = 0f;
        }

        internal bool Sample(Vector3 position, Vector3 planeNormal,
            float minimumTravel, float minimumDisplacement)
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
            if (now - StartedAt >= 0.12f)
            {
                Vector3 net = Vector3.ProjectOnPlane(position - Origin, planeNormal);
                if (Travel >= minimumTravel &&
                    net.magnitude >= minimumDisplacement)
                {
                    ActiveUntil = now + 0.12f;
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
    private static readonly RaycastHit[] SweepHits = new RaycastHit[32];
    private static readonly Collider[] ContactHits = new Collider[32];
    private static readonly Vector3[] BatSamples = new Vector3[3];
    private static readonly Vector3[] SpongeSamples = new Vector3[4];
    private static Vector3 _previousBatBase;
    private static Vector3 _previousBatTip;
    private static Vector3 _previousBatRelativeTip;
    private static bool _batSampled;
    private static float _nextBatHitAt;
    private static bool _mopUsing;
    private static bool _spongeUsing;
    private static bool _processorLogged;
    private static bool _batReadyLogged;
    private static bool _mopReadyLogged;
    private static bool _spongeReadyLogged;
    private static int _lastProcessedFrame = -1;
    private static MopInteraction _mopInteraction;
    private static GlassInteraction _glassInteraction;

    internal static MopInteraction ResolveMop(PlayerInstance player)
    {
        if (player == null)
        {
            return null;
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
            if (candidate.m_Mop != null &&
                candidate.m_Mop.Pointer == localTool.Pointer)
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
            if (candidate.sponge != null &&
                candidate.sponge.Pointer == localTool.Pointer)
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
            _batSampled = false;
            _batReadyLogged = false;
            BatDisplayPose.Reset();
            return;
        }

        MeshFilter filter = bat.GetComponentInChildren<MeshFilter>(true);
        if (filter == null || filter.sharedMesh == null)
        {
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
        if (!_batReadyLogged)
        {
            _batReadyLogged = true;
            Plugin.Logger.LogInfo($"[BatGesture] mesh='{filter.name}'; " +
                $"nativeActionReady={OwnsShoplifterScan(interaction)}.");
        }
        ConstrainBat(player, bat, filter.transform, mesh);
        float bottom = mesh.min.y;
        float top = mesh.max.y;
        Transform meshTransform = filter.transform;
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
            _previousBatRelativeTip = player.transform.InverseTransformPoint(batTip);
            _batSampled = true;
            BatDisplayPose.Position = bat.position;
            BatDisplayPose.Rotation = bat.rotation;
            BatDisplayPose.Valid = true;
            return;
        }

        Vector3 relativeTip = player.transform.InverseTransformPoint(batTip);
        float relativeTravel = Vector3.Distance(relativeTip, _previousBatRelativeTip);
        float speed = relativeTravel / Mathf.Max(0.001f, Time.unscaledDeltaTime);
        if (Time.unscaledTime >= _nextBatHitAt &&
            relativeTravel >= 0.006f && speed >= 0.7f)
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
        ConstrainDisplayPose(player, bat, BatDisplayPose, BatSamples, radius);
    }

    private static void ConstrainSponge(PlayerInstance player, Transform sponge)
    {
        if (sponge == null || !sponge.gameObject.activeInHierarchy)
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
        ConstrainDisplayPose(player, sponge, SpongeDisplayPose, SpongeSamples, radius);
    }

    private static void ConstrainDisplayPose(PlayerInstance player, Transform tool,
        DisplayPose previous, Vector3[] localSamples, float radius)
    {
        Vector3 desiredPosition = tool.position;
        Quaternion desiredRotation = tool.rotation;
        previous.ContactCollider = null;
        if (!previous.Valid)
        {
            previous.Valid = true;
            previous.Position = desiredPosition;
            previous.Rotation = desiredRotation;
            return;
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
                    hit.gameObject.layer == 29 || hit.gameObject.layer == 30)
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

    private static void ProcessMop(PlayerInstance player, Transform mop)
    {
        MopInteraction interaction = ResolveMop(player);
        Transform head = mop == null ? null : mop.Find("SM_Mop_1");
        if (head == null || !head.gameObject.activeInHierarchy ||
            !OwnsMopScan(interaction))
        {
            if (mop != null && mop.gameObject.activeInHierarchy &&
                !_mopReadyLogged)
            {
                _mopReadyLogged = true;
                Plugin.Logger.LogWarning($"[MopGesture] headFound={head != null}; " +
                    "nativeActionReady=false.");
            }
            else if (mop == null || !mop.gameObject.activeInHierarchy)
            {
                _mopReadyLogged = false;
            }
            StopMop(interaction);
            return;
        }
        if (!_mopReadyLogged)
        {
            _mopReadyLogged = true;
            Plugin.Logger.LogInfo($"[MopGesture] head='{head.name}'; " +
                $"nativeActionReady={OwnsMopScan(interaction)}.");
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
                Vector3 localCenter = player.transform.InverseTransformPoint(center);
                bool moving = MopMotion.Sample(localCenter, Vector3.up,
                    0.020f, 0.010f);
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
        StopMop(interaction);
    }

    private static void ProcessSponge(PlayerInstance player, Transform sponge)
    {
        GlassInteraction interaction = ResolveGlass(player);
        if (sponge == null || !sponge.gameObject.activeInHierarchy ||
            !OwnsGlassScan(interaction))
        {
            if (sponge != null && sponge.gameObject.activeInHierarchy &&
                !_spongeReadyLogged)
            {
                _spongeReadyLogged = true;
                Plugin.Logger.LogWarning(
                    "[SpongeGesture] visible sponge; nativeActionReady=false.");
            }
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
        Collider dustCollider = null;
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
                if (candidate != null && !candidate.IsClean)
                {
                    dust = candidate;
                    dustCollider = hit;
                    break;
                }
            }
            if (dust != null)
            {
                Vector3 localCenter = player.transform.InverseTransformPoint(center);
                Vector3 normal = player.transform.InverseTransformDirection(
                    GetSurfaceNormal(dustCollider));
                bool moving = SpongeMotion.Sample(localCenter, normal,
                    0.015f, 0.008f);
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
        StopSponge(interaction);
    }

    private static Vector3 GetSurfaceNormal(Collider surface)
    {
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
