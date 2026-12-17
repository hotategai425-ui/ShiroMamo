using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public struct SpinAttackState : INetworkSerializable, IEquatable<SpinAttackState>
{
    public bool Active;
    public int AttackId;
    public ulong InstanceId;
    public float Remaining, Duration, RotationDegrees, SpeedMultiplier;
    public float BaseDamage, Range, BaseHitInterval;
    public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
    {
        serializer.SerializeValue(ref Active); serializer.SerializeValue(ref AttackId);
        serializer.SerializeValue(ref InstanceId); serializer.SerializeValue(ref Remaining);
        serializer.SerializeValue(ref Duration); serializer.SerializeValue(ref RotationDegrees);
        serializer.SerializeValue(ref SpeedMultiplier);
        serializer.SerializeValue(ref BaseDamage); serializer.SerializeValue(ref Range); serializer.SerializeValue(ref BaseHitInterval);
    }
    public bool Equals(SpinAttackState other) => Active == other.Active && AttackId == other.AttackId
        && InstanceId == other.InstanceId && Remaining.Equals(other.Remaining) && Duration.Equals(other.Duration)
        && RotationDegrees.Equals(other.RotationDegrees) && SpeedMultiplier.Equals(other.SpeedMultiplier)
        && BaseDamage.Equals(other.BaseDamage) && Range.Equals(other.Range) && BaseHitInterval.Equals(other.BaseHitInterval);
}

public partial class PlayerAttack
{
    private NetworkVariable<SpinAttackState> spinAttack = new();
    private bool localSpinPending;
    private int localSpinId;
    private ItemData spinWeapon;
    private float spinBaseDamage, savedSpinRange, savedSpinHeight, savedSpinInterval, savedSpinRotation;
    private double spinHitProgress;
    private double lastSpinTickAt;

    public SpinAttackState CurrentSpinAttack => spinAttack.Value;
    public bool HasSpinAttack => stats != null && stats.Equipment.UsesTwoHandedWeapon
        && stats.Equipment.TwoHandedWeaponInstance.Definition != null
        && stats.Equipment.TwoHandedWeaponInstance.Definition.HasSpinAttack;
    public bool HasSecondaryAction => HasGroundSlam || HasSpinAttack || HasExplosiveOrb;
    public bool IsSpinAttackActive => spinAttack.Value.Active && !stats.IsDead && HasSpinAttack
        && stats.Equipment.TwoHandedWeaponInstance.InstanceId == spinAttack.Value.InstanceId;
    public float SpinDuration => IsSpinAttackActive ? spinAttack.Value.Duration : HasSpinAttack ? stats.Equipment.TwoHandedWeaponInstance.Definition.spinDuration : 0f;
    public float SpinRange => IsSpinAttackActive ? spinAttack.Value.Range : HasSpinAttack ? stats.Equipment.TwoHandedWeaponInstance.Definition.spinRange : 0f;
    public float SpinDamagePreview => IsSpinAttackActive ? spinAttack.Value.BaseDamage : HasSpinAttack
        ? stats.GetAttack(true) * stats.Equipment.TwoHandedWeaponInstance.Definition.spinDamageMultiplier : 0f;
    public float SpinHitInterval => HasSpinAttack
        ? GetSpinHitInterval(IsSpinAttackActive ? spinAttack.Value.BaseHitInterval : stats.Equipment.TwoHandedWeaponInstance.Definition.spinHitInterval, stats.AttackSpeedMultiplier) : 0f;
    public bool CanStartSpinAttack => IsSpawned && IsOwner && HasSpinAttack && CanAttack()
        && !stats.Equipment.IsControlBlocked && !spinAttack.Value.Active && !groundSlam.Value.Active
        && !localSpinPending && !localSlamPending && Time.timeAsDouble >= localPrimaryEndsAt && IsSecondaryActionReady;

    private int BeginSpinAttack()
    {
        if (!CanStartSpinAttack) return 0;
        localSpinId = ++nextAttackId;
        localSpinPending = true;
        StartSpinRpc(localSpinId, stats.Equipment.TwoHandedWeaponInstance.InstanceId);
        return localSpinId;
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void StartSpinRpc(int attackId, ulong instanceId)
    {
        if (!CanAttack() || stats.Equipment.IsControlBlocked || !HasSpinAttack
            || spinAttack.Value.Active || groundSlam.Value.Active || attackId <= 0 || attackId <= lastAcceptedRightAttackId
            || stats.Equipment.TwoHandedWeaponInstance.InstanceId != instanceId || !IsSecondaryActionReady
            || leftSwing.Weapon != null && Time.timeAsDouble < leftSwing.MotionEndsAt)
        { SpinRejectedRpc(attackId); return; }
        var weapon = stats.Equipment.TwoHandedWeaponInstance.Definition;
        if (!PositiveFinite(weapon.spinDuration) || !PositiveFinite(weapon.spinRange)
            || !PositiveFinite(weapon.spinHitInterval) || !PositiveFinite(weapon.spinDamageMultiplier)
            || !PositiveFinite(weapon.secondaryActionCooldown)
            || !(weapon.spinHeightTolerance >= 0f) || float.IsInfinity(weapon.spinHeightTolerance)
            || !(weapon.spinRotationDegreesPerSecond >= 0f) || float.IsInfinity(weapon.spinRotationDegreesPerSecond))
        { SpinRejectedRpc(attackId); return; }
        spinWeapon = weapon;
        spinBaseDamage = stats.GetAttack(true) * weapon.spinDamageMultiplier;
        savedSpinRange = weapon.spinRange; savedSpinHeight = weapon.spinHeightTolerance;
        savedSpinInterval = weapon.spinHitInterval; savedSpinRotation = weapon.spinRotationDegreesPerSecond;
        spinHitProgress = 0;
        lastSpinTickAt = Time.timeAsDouble;
        leftSwing.Weapon = null; rightSwing.Weapon = null;
        lastAcceptedRightAttackId = attackId;
        secondaryReadyAt = Time.timeAsDouble + weapon.secondaryActionCooldown;
        RefreshSecondaryActionCooldown();
        spinAttack.Value = new SpinAttackState { Active = true, AttackId = attackId, InstanceId = instanceId,
            Remaining = weapon.spinDuration, Duration = weapon.spinDuration, SpeedMultiplier = stats.AttackSpeedMultiplier,
            BaseDamage = spinBaseDamage, Range = savedSpinRange, BaseHitInterval = savedSpinInterval };
        ResolveSpinHit();
    }

    [Rpc(SendTo.Owner)]
    private void SpinRejectedRpc(int attackId)
    {
        if (attackId == localSpinId) localSpinPending = false;
    }

    private void TickSpinAttack()
    {
        var state = spinAttack.Value;
        if (!state.Active) return;
        var wave = WaveManager.Instance;
        if (stats.IsDead || !HasSpinAttack || stats.Equipment.TwoHandedWeaponInstance.InstanceId != state.InstanceId
            || stats.Equipment.TwoHandedWeaponInstance.Definition != spinWeapon || wave == null || wave.Phase != GamePhase.Combat)
        { state.Active = false; spinAttack.Value = state; return; }
        double now = Time.timeAsDouble;
        if (stats.IsGamePaused || Time.timeScale == 0f) { lastSpinTickAt = now; return; }
        float elapsed = (float)Math.Min(state.Remaining, Math.Max(0, now - lastSpinTickAt));
        lastSpinTickAt = now;
        state.Remaining = Math.Max(0f, state.Remaining - elapsed);
        state.SpeedMultiplier = stats.AttackSpeedMultiplier;
        // Rotation is visual only; neither per-hit damage nor duration depends on attack speed.
        state.RotationDegrees = (float)((state.RotationDegrees + (double)savedSpinRotation * state.SpeedMultiplier * elapsed) % 360.0);
        state.Active = state.Remaining > 0f;
        spinAttack.Value = state;
        if (state.Active && AdvanceSpinHit(ref spinHitProgress, elapsed, GetSpinHitInterval(savedSpinInterval, state.SpeedMultiplier)))
            ResolveSpinHit();
    }

    internal static float GetSpinHitInterval(float basicInterval, float speed) => Math.Max(0.02f, basicInterval / speed);

    private void CancelSpinAttack()
    {
        if (!IsServer || !spinAttack.Value.Active) return;
        var state = spinAttack.Value;
        state.Active = false;
        spinAttack.Value = state;
    }

    // At most one hit per update; discard missed whole ticks rather than burst on recovery.
    internal static bool AdvanceSpinHit(ref double progress, float elapsed, float interval)
    {
        progress += elapsed / (double)interval;
        if (progress < 1.0 - 0.000001) return false;
        progress = Math.Max(0, progress - Math.Floor(progress + 0.000001));
        return true;
    }

    internal static bool IsInsideSpin(Vector3 origin, Vector3 target, float range, float height)
    {
        Vector3 delta = target - origin;
        return Math.Abs(delta.y) <= height && (double)delta.x * delta.x + (double)delta.z * delta.z <= (double)range * range;
    }

    private void ResolveSpinHit()
    {
        // Match existing melee: one critical roll per hit tick, shared by all enemies hit in that tick.
        float chance = stats.CriticalChance;
        bool critical = chance >= 1f || chance > 0f && UnityEngine.Random.value < chance;
        var damage = new AttackDamageResult { Amount = spinBaseDamage * (critical ? stats.CriticalMultiplier : 1f), IsCritical = critical };
        Vector3 origin = transform.position;
        var seen = new HashSet<ulong>();
        foreach (var enemy in Monster.All.ToArray())
        {
            if (enemy == null || !enemy.IsAlive || !enemy.IsServer || enemy.NetworkManager != NetworkManager
                || !seen.Add(enemy.NetworkObjectId) || !IsInsideSpin(origin, enemy.transform.position, savedSpinRange, savedSpinHeight)) continue;
            Vector3 eye = origin + Vector3.up * 0.6f;
            Vector3 line = enemy.transform.position - eye;
            bool blocked = false;
            foreach (var hit in Physics.RaycastAll(eye, line.normalized, line.magnitude, ~0, QueryTriggerInteraction.Ignore))
                if (hit.collider.GetComponentInParent<PlayerStats>() == null && hit.collider.GetComponentInParent<Monster>() == null)
                { blocked = true; break; }
            if (!blocked) enemy.TryTakeDamage(DamageContext.Direct(damage, stats), default, 0f);
        }
    }
}
