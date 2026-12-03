using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public struct GroundSlamState : INetworkSerializable, IEquatable<GroundSlamState>
{
    public bool Active, Fired;
    public bool Airborne, Diving;
    public int AttackId;
    public ulong InstanceId;
    public Vector3 Direction;
    public float Remaining, Duration;
    public float StartHeight, Range, FallSpeed, HorizontalFactor;
    public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
    {
        serializer.SerializeValue(ref Active); serializer.SerializeValue(ref Fired); serializer.SerializeValue(ref AttackId);
        serializer.SerializeValue(ref InstanceId); serializer.SerializeValue(ref Direction);
        serializer.SerializeValue(ref Remaining); serializer.SerializeValue(ref Duration);
        serializer.SerializeValue(ref Airborne); serializer.SerializeValue(ref Diving);
        serializer.SerializeValue(ref StartHeight); serializer.SerializeValue(ref Range);
        serializer.SerializeValue(ref FallSpeed); serializer.SerializeValue(ref HorizontalFactor);
    }
    public bool Equals(GroundSlamState other) => Active == other.Active && Fired == other.Fired && AttackId == other.AttackId
        && InstanceId == other.InstanceId && Direction.Equals(other.Direction) && Remaining.Equals(other.Remaining) && Duration.Equals(other.Duration)
        && Airborne == other.Airborne && Diving == other.Diving && StartHeight.Equals(other.StartHeight) && Range.Equals(other.Range)
        && FallSpeed.Equals(other.FallSpeed) && HorizontalFactor.Equals(other.HorizontalFactor);
}

public struct SecondaryActionCooldownState : INetworkSerializable, IEquatable<SecondaryActionCooldownState>
{
    public ulong InstanceId;
    public float Remaining;
    public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
    { serializer.SerializeValue(ref InstanceId); serializer.SerializeValue(ref Remaining); }
    public bool Equals(SecondaryActionCooldownState other) => InstanceId == other.InstanceId && Remaining.Equals(other.Remaining);
}

public partial class PlayerAttack
{
    private NetworkVariable<GroundSlamState> groundSlam = new();
    private bool localSlamPending;
    private int localSlamId;
    private double localPrimaryEndsAt;
    private ItemData slamWeapon;
    private AttackDamageResult slamDamage;
    private WeaponSkillLoadout slamSkills;
    private float savedSlamRange, savedSlamAngle, savedSlamHeight, savedSlamKnockback;
    private bool airLandingReported;
    private int lastSlamRangeVisualId;
    private NetworkVariable<SecondaryActionCooldownState> secondaryCooldown = new(default, NetworkVariableReadPermission.Owner);
    private double secondaryReadyAt;
    private ulong secondaryEquippedId;

    public GroundSlamState CurrentGroundSlam => groundSlam.Value;
    public bool HasGroundSlam => stats != null && stats.Equipment.HasGroundSlam;
    public bool HasAirSlam => HasGroundSlam;
    public bool IsAirSlamActive => groundSlam.Value.Active && groundSlam.Value.Airborne;
    public float GroundSlamDamagePreview => HasGroundSlam ? stats.GetAttack(true) * stats.Equipment.TwoHandedWeaponInstance.Definition.slamDamageMultiplier : 0f;
    public float GroundSlamRange => HasGroundSlam ? stats.Equipment.TwoHandedWeaponInstance.Definition.slamRange : 0f;
    public float GroundSlamAngle => HasGroundSlam ? stats.Equipment.TwoHandedWeaponInstance.Definition.slamAngle : 0f;
    public float SecondaryActionCooldownDuration => HasSecondaryAction ? stats.Equipment.TwoHandedWeaponInstance.Definition.secondaryActionCooldown : 0f;
    public float SecondaryActionCooldownRemaining
    {
        get
        {
            if (!IsSpawned || !HasSecondaryAction || stats.IsDead) return 0f;
            if (IsServer) RefreshSecondaryActionCooldown();
            var state = secondaryCooldown.Value;
            return state.InstanceId == stats.Equipment.TwoHandedWeaponInstance.InstanceId ? state.Remaining : 0f;
        }
    }
    public bool IsSecondaryActionReady => IsSpawned && HasSecondaryAction && !stats.IsDead && SecondaryActionCooldownRemaining <= 0f;
    // Compatibility: this now reports the dedicated speed-independent CD, not the old slam interval.
    public float GroundSlamInterval => SecondaryActionCooldownDuration;
    public bool CanStartGroundSlam => IsSpawned && IsOwner && HasGroundSlam && CanAttack() && !stats.Equipment.IsControlBlocked
        && !groundSlam.Value.Active && !localSlamPending
        && Time.timeAsDouble >= localPrimaryEndsAt && IsSecondaryActionReady
        && (!IsServer || leftSwing.Weapon == null || Time.timeAsDouble >= leftSwing.MotionEndsAt);

    private bool IsStandingForSlam() => GetComponent<PlayerController3D>() is PlayerController3D movement && movement.IsGroundedForAttack;
    private static bool PositiveFinite(float value) => value > 0f && !float.IsInfinity(value);

    private int BeginGroundSlam(Vector3 aim)
    {
        if (!IsOwner || !CanStartGroundSlam || Time.timeAsDouble < localPrimaryEndsAt) return 0;
        aim.y = 0f;
        if (!PositiveFinite(aim.sqrMagnitude)) return 0;
        bool airborne = !IsStandingForSlam();
        if (airborne && !GetComponent<PlayerController3D>().TryGetSlamStartHeight(out _)) return 0;
        localSlamId = ++nextAttackId;
        localSlamPending = true;
        BeginGroundSlamRpc(localSlamId, stats.Equipment.TwoHandedWeaponInstance.InstanceId, aim.normalized, airborne);
        return localSlamId;
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void BeginGroundSlamRpc(int attackId, ulong instanceId, Vector3 aim, bool airborne)
    {
        RefreshSecondaryActionCooldown();
        if (!CanAttack() || !HasGroundSlam || groundSlam.Value.Active || (airborne ? IsStandingForSlam() : !IsStandingForSlam())
            || stats.Equipment.TwoHandedWeaponInstance.InstanceId != instanceId || attackId <= lastAcceptedRightAttackId
            || attackId <= 0 || SecondaryActionCooldownRemaining > 0f
            || leftSwing.Weapon != null && Time.timeAsDouble < leftSwing.MotionEndsAt)
        { GroundSlamRejectedRpc(attackId); return; }
        var weapon = stats.Equipment.TwoHandedWeaponInstance.Definition;
        float startHeight = 0f;
        if (airborne && (!GetComponent<PlayerController3D>().TryGetSlamStartHeight(out startHeight)
            || !PositiveFinite(weapon.airSlamWindup) || !PositiveFinite(weapon.airSlamFallSpeed)
            || !(weapon.airSlamHorizontalFactor >= 0f && weapon.airSlamHorizontalFactor <= 1f)))
        { GroundSlamRejectedRpc(attackId); return; }
        aim.y = 0f;
        if (!PositiveFinite(aim.sqrMagnitude) || !PositiveFinite(weapon.slamRange) || !PositiveFinite(weapon.slamWindup)
            || !PositiveFinite(weapon.secondaryActionCooldown) || !PositiveFinite(weapon.slamDamageMultiplier)
            || !(weapon.slamAngle >= 0f && weapon.slamAngle <= 360f)
            || !(weapon.slamHeightTolerance >= 0f) || float.IsInfinity(weapon.slamHeightTolerance)
            || !(weapon.slamKnockbackMultiplier >= 0f) || float.IsInfinity(weapon.slamKnockbackMultiplier))
        { GroundSlamRejectedRpc(attackId); return; }
        slamWeapon = weapon;
        slamDamage = stats.RollAttackDamage(true);
        slamDamage.Amount *= weapon.slamDamageMultiplier;
        slamSkills = stats.Equipment.GetWeaponSkills(true);
        savedSlamRange = SlamRangeForHeight(weapon.slamRange, startHeight);
        savedSlamAngle = weapon.slamAngle;
        savedSlamHeight = weapon.slamHeightTolerance;
        savedSlamKnockback = weapon.slamKnockbackMultiplier;
        leftSwing.Weapon = null; // Late primary pose packets must not strike during the slam.
        rightSwing.Weapon = null;
        lastAcceptedRightAttackId = attackId;
        secondaryReadyAt = Time.timeAsDouble + SecondaryActionCooldownDuration;
        RefreshSecondaryActionCooldown();
        airLandingReported = false;
        float duration = airborne ? weapon.airSlamWindup : weapon.slamWindup;
        groundSlam.Value = new GroundSlamState { Active = true, AttackId = attackId, InstanceId = instanceId,
            Direction = aim.normalized, Remaining = duration, Duration = duration, Airborne = airborne,
            StartHeight = startHeight, Range = savedSlamRange, FallSpeed = weapon.airSlamFallSpeed, HorizontalFactor = weapon.airSlamHorizontalFactor };
    }

    [Rpc(SendTo.Owner)]
    private void GroundSlamRejectedRpc(int attackId)
    {
        if (localSlamId != attackId) return;
        localSlamPending = false;
    }

    private void CancelGroundSlam(bool force = false)
    {
        if (!IsServer || !groundSlam.Value.Active) return;
        // Existing level-up cancellation callback also runs on a shared pause; preserve this windup.
        if (!force && stats.IsGamePaused && !stats.IsDead && stats.Equipment.TwoHandedWeaponInstance.InstanceId == groundSlam.Value.InstanceId) return;
        var state = groundSlam.Value;
        state.Active = false;
        state.Fired = false;
        groundSlam.Value = state;
    }

    private void TickGroundSlam()
    {
        RefreshSecondaryActionCooldown();
        var state = groundSlam.Value;
        if (!state.Active) return;
        var wave = WaveManager.Instance;
        if (stats.IsDead || !HasGroundSlam || stats.Equipment.TwoHandedWeaponInstance.InstanceId != state.InstanceId
            || stats.Equipment.TwoHandedWeaponInstance.Definition != slamWeapon || wave == null || wave.Phase != GamePhase.Combat)
        { CancelGroundSlam(true); return; }
        if (stats.IsGamePaused || Time.timeScale == 0f) return;
        if (state.Airborne && state.Diving)
        {
            // A reliable landing hint can precede the owner's position update; keep waiting for corroboration.
            if (!airLandingReported || !GetComponent<PlayerController3D>().HasSlamFloorSupport) return;
            state.Active = false;
            state.Fired = true;
            groundSlam.Value = state;
            ResolveGroundSlam(state.Direction);
            return;
        }
        if (!state.Airborne && !IsStandingForSlam()) { CancelGroundSlam(); return; }
        state = AdvanceSlamPreparation(state, Time.deltaTime);
        groundSlam.Value = state;
        if (!state.Active && state.Fired) ResolveGroundSlam(state.Direction);
    }

    public void ReportAirSlamLanding(int attackId, ulong instanceId)
    {
        if (IsSpawned && IsOwner) AirSlamLandingRpc(attackId, instanceId);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void AirSlamLandingRpc(int attackId, ulong instanceId)
    {
        var state = groundSlam.Value;
        if (!state.Active || !state.Airborne || !state.Diving || state.AttackId != attackId || state.InstanceId != instanceId
            || stats.IsDead || !HasGroundSlam || stats.Equipment.TwoHandedWeaponInstance.InstanceId != instanceId) return;
        airLandingReported = true;
    }

    internal static float SlamRangeForHeight(float baseRange, float height)
        => (float)Math.Min(float.MaxValue, (double)baseRange + height);

    public void ResetSecondaryActionCooldown()
    {
        if (!IsSpawned || !IsServer) return;
        CancelSpinAttack();
        secondaryReadyAt = 0;
        secondaryEquippedId = !stats.IsDead && HasSecondaryAction ? stats.Equipment.TwoHandedWeaponInstance.InstanceId : 0;
        secondaryCooldown.Value = new SecondaryActionCooldownState { InstanceId = secondaryEquippedId };
    }

    private void RefreshSecondaryActionCooldown()
    {
        if (!IsSpawned || !IsServer) return;
        ulong id = !stats.IsDead && HasSecondaryAction ? stats.Equipment.TwoHandedWeaponInstance.InstanceId : 0;
        if (id != secondaryEquippedId || stats.IsDead) ResetSecondaryActionCooldown();
        float remaining = SecondaryCooldownRemainingAt(secondaryReadyAt, Time.timeAsDouble);
        var state = new SecondaryActionCooldownState { InstanceId = id, Remaining = remaining };
        if (!state.Equals(secondaryCooldown.Value)) secondaryCooldown.Value = state;
    }

    internal static float SecondaryCooldownRemainingAt(double readyAt, double now) => (float)Math.Max(0, readyAt - now);

    internal static GroundSlamState AdvanceSlamPreparation(GroundSlamState state, float elapsed)
    {
        if (!state.Active || state.Diving) return state;
        state.Remaining = Math.Max(0f, state.Remaining - elapsed);
        if (state.Remaining > 0f) return state;
        if (state.Airborne) state.Diving = true;
        else { state.Active = false; state.Fired = true; }
        return state;
    }

    private void ResolveGroundSlam(Vector3 direction)
    {
        Vector3 origin = transform.position;
        int attackId = groundSlam.Value.AttackId;
        float range = savedSlamRange;
        float angle = savedSlamAngle;
        var seen = new HashSet<ulong>();
        foreach (var enemy in Monster.All.ToArray())
        {
            if (enemy == null || !enemy.IsAlive || !enemy.IsServer || enemy.NetworkManager != NetworkManager || !seen.Add(enemy.NetworkObjectId)) continue;
            Vector3 delta = enemy.transform.position - origin;
            if (!IsInsideGroundSlam(origin, direction, enemy.transform.position, range, angle, savedSlamHeight)) continue;
            delta.y = 0f;
            Vector3 eye = origin + Vector3.up * 0.6f;
            Vector3 contact = enemy.transform.position;
            bool blocked = false;
            Vector3 line = contact - eye;
            foreach (var hit in Physics.RaycastAll(eye, line.normalized, line.magnitude, ~0, QueryTriggerInteraction.Ignore))
                if (hit.collider.GetComponentInParent<PlayerStats>() == null && hit.collider.GetComponentInParent<Monster>() == null)
                { blocked = true; break; }
            if (!blocked) enemy.TryTakeDamage(DamageContext.Direct(slamDamage, stats, slamSkills), delta, savedSlamKnockback);
        }
        ShowSlamRangeRpc(attackId, origin, direction, range, angle);
    }

    [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
    private void ShowSlamRangeRpc(int attackId, Vector3 origin, Vector3 direction, float range, float angle)
    {
        if (!TryAcceptSlamRangeVisual(ref lastSlamRangeVisualId, attackId)) return;
        SlamRangeVisual.Show(origin, direction, range, angle);
    }

    internal static bool TryAcceptSlamRangeVisual(ref int lastAttackId, int attackId)
    {
        if (attackId <= 0 || attackId <= lastAttackId) return false;
        lastAttackId = attackId;
        return true;
    }

    internal static bool IsInsideGroundSlam(Vector3 origin, Vector3 direction, Vector3 target, float range, float angle, float height)
    {
        Vector3 delta = target - origin;
        if (Math.Abs(delta.y) > height) return false;
        double squared = (double)delta.x * delta.x + (double)delta.z * delta.z;
        if (squared > (double)range * range) return false;
        double dot = (double)direction.x * delta.x + (double)direction.z * delta.z;
        // Tolerate rounding at the inclusive angular edge, without expanding the configured range.
        return dot + 0.000001 >= Math.Cos(angle * Math.PI / 360.0) * Math.Sqrt(squared);
    }
}
