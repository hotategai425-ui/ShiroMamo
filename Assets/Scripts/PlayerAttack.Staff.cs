using Unity.Netcode;
using UnityEngine;

public partial class PlayerAttack
{
    private ItemData StaffDefinition => stats != null && stats.Equipment.UsesTwoHandedWeapon
        ? stats.Equipment.TwoHandedWeaponInstance.Definition : null;
    public bool HasExplosiveOrb => StaffDefinition != null && StaffDefinition.HasExplosiveOrb;
    public bool CanStartExplosiveOrb => IsSpawned && IsOwner && HasExplosiveOrb && CanAttack()
        && !stats.Equipment.IsControlBlocked && IsSecondaryActionReady;
    public int StaffPelletCount => StaffDefinition != null ? StaffDefinition.staffPelletCount : 0;
    public float StaffSpreadAngle => StaffDefinition != null ? StaffDefinition.staffSpreadAngle : 0f;
    public float StaffPelletDamagePreview => StaffDefinition != null ? stats.GetAttack(true) * StaffDefinition.staffPelletDamageMultiplier : 0f;
    public float StaffParticleDamagePreview => StaffDefinition != null ? stats.GetAttack(true) * StaffDefinition.staffParticleDamageMultiplier : 0f;
    public float StaffParticleDamageMultiplier => StaffDefinition != null ? StaffDefinition.staffParticleDamageMultiplier : 0f;
    public float ExplosiveOrbDamagePreview => HasExplosiveOrb ? stats.GetAttack(true) * StaffDefinition.explosiveOrbDamageMultiplier : 0f;
    public float ExplosiveOrbRadius => HasExplosiveOrb ? StaffDefinition.explosiveOrbRadius : 0f;
    public float ExplosiveOrbSpeed => HasExplosiveOrb ? StaffDefinition.explosiveOrbSpeed : 0f;
    public float ExplosiveOrbLifetime => HasExplosiveOrb ? StaffDefinition.explosiveOrbLifetime : 0f;

    private int BeginExplosiveOrb(Vector3 aim)
    {
        if (!CanStartExplosiveOrb || !PositiveFinite(aim.sqrMagnitude) || nextAttackId == int.MaxValue) return 0;
        int id = ++nextAttackId;
        ExplosiveOrbRpc(id, stats.Equipment.TwoHandedWeaponInstance.InstanceId, aim);
        return id;
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void ExplosiveOrbRpc(int id, ulong instanceId, Vector3 aim)
    {
        if (!CanAttack() || !HasExplosiveOrb || stats.Equipment.IsControlBlocked || !IsSecondaryActionReady
            || id <= 0 || id <= lastAcceptedRightAttackId || stats.Equipment.TwoHandedWeaponInstance.InstanceId != instanceId
            || !PositiveFinite(aim.sqrMagnitude)) return;
        var weapon = StaffDefinition;
        if (weapon.explosiveOrbPrefab == null || !PositiveFinite(weapon.explosiveOrbSpeed)
            || !PositiveFinite(weapon.explosiveOrbLifetime) || !PositiveFinite(weapon.explosiveOrbRadius)
            || !PositiveFinite(weapon.explosiveOrbDamageMultiplier) || !PositiveFinite(weapon.secondaryActionCooldown)) return;
        aim.Normalize();
        var damage = stats.RollAttackDamage(true); damage.Amount *= weapon.explosiveOrbDamageMultiplier;
        lastAcceptedRightAttackId = id;
        secondaryReadyAt = Time.timeAsDouble + weapon.secondaryActionCooldown;
        RefreshSecondaryActionCooldown();
        // Start at the eye, without teleporting the projectile through a wall in front of the player.
        var orb = Instantiate(weapon.explosiveOrbPrefab, transform.position + Vector3.up * 0.6f, Quaternion.LookRotation(aim));
        orb.Init(stats, aim, damage, weapon.explosiveOrbSpeed, weapon.explosiveOrbLifetime, weapon.explosiveOrbRadius);
        orb.NetworkObject.Spawn(true);
    }

    private void FireStaffParticles(ItemData weapon, Vector3 aim)
    {
        StaffTrace($"Host fire id={lastAcceptedLeftAttackId} prefab={weapon.staffParticlePrefab} multiplier={weapon.staffParticleDamageMultiplier} origin={transform.position + Vector3.up * 0.6f} aim={aim}");
        var damage = stats.RollAttackDamage(true); damage.Amount *= weapon.staffParticleDamageMultiplier;
        var effect = Instantiate(weapon.staffParticlePrefab, transform.position + Vector3.up * 0.6f, Quaternion.LookRotation(aim));
        uint seed = (uint)Random.Range(1, int.MaxValue);
        effect.Init(stats, damage, seed, lastAcceptedLeftAttackId);
        effect.NetworkObject.Spawn(true);
        StaffTrace($"Host spawned id={lastAcceptedLeftAttackId} object={effect.NetworkObjectId} seed={seed}");
    }

    [System.Diagnostics.Conditional("UNITY_EDITOR"), System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
    private void StaffTrace(string message) => Debug.Log($"[StaffDiag] owner={OwnerClientId} server={IsServer} {message}", this);

    [System.Diagnostics.Conditional("UNITY_EDITOR"), System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
    private void TraceStaffInput()
    {
        if (!GameInput.HandPressed(true) || IsSpawned && !IsOwner) return;
        var equipment = stats != null ? stats.Equipment : null;
        var weapon = equipment != null ? equipment.GetWeapon(true) : null;
        var wave = WaveManager.Instance;
        StaffTrace($"Input left spawned={IsSpawned} owner={IsOwner} phase={(wave != null ? wave.Phase.ToString() : "none")} staff={weapon != null && weapon.IsStaff} canAttack={stats != null && CanAttack()} blocked={equipment != null && equipment.IsControlBlocked} next={localNextLeftAttack} now={Time.timeAsDouble}");
    }

    [System.Diagnostics.Conditional("UNITY_EDITOR"), System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
    private void TraceStaffHostRequest(bool leftHand, int id)
    {
        var weapon = stats.Equipment.GetWeapon(leftHand);
        if (leftHand && weapon != null && weapon.IsStaff)
            StaffTrace($"Host request id={id} canAttack={CanAttack()} enabled={stats.Equipment.IsAttackHandEnabled(true)} next={nextLeftAttack} now={Time.timeAsDouble} last={lastAcceptedLeftAttackId} valid={ValidStaffParticles(weapon)}");
    }

    internal static Vector3 StaffPelletDirection(int index, int count, float angle)
    {
        if (index == 0 || count <= 1) return Vector3.forward;
        double half = System.Math.Max(0, System.Math.Min(180, angle)) * System.Math.PI / 360.0;
        double around = (index - 1) * System.Math.PI * 2.0 / (count - 1);
        return new Vector3((float)(System.Math.Sin(half) * System.Math.Cos(around)),
            (float)(System.Math.Sin(half) * System.Math.Sin(around)), (float)System.Math.Cos(half));
    }
    private static bool ValidStaffParticles(ItemData weapon) => weapon.staffParticlePrefab != null && PositiveFinite(weapon.staffParticleDamageMultiplier);
}
