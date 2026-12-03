using System;
using Unity.Netcode;
using UnityEngine;

public struct WitchPreparationState : INetworkSerializable, IEquatable<WitchPreparationState>
{
    public bool Preparing;
    public int ShotId;
    public Vector3 Direction;
    public float Remaining, Duration;
    public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
    {
        serializer.SerializeValue(ref Preparing); serializer.SerializeValue(ref ShotId);
        serializer.SerializeValue(ref Direction); serializer.SerializeValue(ref Remaining); serializer.SerializeValue(ref Duration);
    }
    public bool Equals(WitchPreparationState other) => Preparing == other.Preparing && ShotId == other.ShotId
        && Direction.Equals(other.Direction) && Remaining.Equals(other.Remaining) && Duration.Equals(other.Duration);
}

[DisallowMultipleComponent, RequireComponent(typeof(Monster))]
public sealed class WitchAttackController : NetworkBehaviour
{
    [SerializeField, Min(0.01f)] private float windupSeconds = 0.8f;
    [SerializeField, Min(0.01f)] private float projectileSpeed = 8f;
    [SerializeField, Min(0.01f)] private float projectileLifetime = 3f;
    [SerializeField] private float muzzleHeight = 0.6f;
    [SerializeField] private WitchProjectile projectilePrefab;
    private NetworkVariable<WitchPreparationState> preparation = new();
    private Monster monster;
    private WitchAttackVisual visual;
    private float pendingDamage;
    private int nextShotId;
    public WitchPreparationState CurrentPreparation => preparation.Value;
    public bool IsPreparing => preparation.Value.Preparing;
    public Vector3 MuzzlePosition => transform.position + Vector3.up * muzzleHeight;

    private void Awake()
    {
        monster = GetComponent<Monster>();
        visual = GetComponent<WitchAttackVisual>();
    }

    public override void OnNetworkSpawn()
    {
        preparation.OnValueChanged += OnPreparationChanged;
        ApplyVisual(preparation.Value);
    }

    public override void OnNetworkDespawn()
    {
        preparation.OnValueChanged -= OnPreparationChanged;
        if (visual != null) visual.SetPreparationVisual(false, Vector3.zero, 0f, 0f);
    }

    private void OnPreparationChanged(WitchPreparationState previous, WitchPreparationState current) => ApplyVisual(current);
    private void ApplyVisual(WitchPreparationState state)
    {
        if (visual != null) visual.SetPreparationVisual(state.Preparing, state.Direction, state.Remaining, state.Duration);
    }
    // Read the synchronized state after tint callbacks as well, including while clocks are frozen.
    private void LateUpdate() { if (IsSpawned) ApplyVisual(preparation.Value); }

    internal bool BeginAttack(Vector3 target, float damage)
    {
        if (!IsServer || !IsSpawned || !monster.IsAlive || IsPreparing || projectilePrefab == null) return false;
        Vector3 direction = target - MuzzlePosition;
        if (!(direction.sqrMagnitude > 0f) || float.IsInfinity(direction.sqrMagnitude)) return false;
        pendingDamage = damage;
        float duration = Mathf.Max(0.01f, windupSeconds);
        preparation.Value = new WitchPreparationState { Preparing = true, ShotId = ++nextShotId,
            Direction = direction.normalized, Duration = duration, Remaining = duration };
        return true;
    }

    private void Update()
    {
        if (!IsServer || !IsSpawned || !IsPreparing) return;
        var wave = WaveManager.Instance;
        if (!monster.IsAlive || wave == null || wave.NetworkManager != NetworkManager || wave.Phase != GamePhase.Combat)
        {
            var cancelled = preparation.Value; cancelled.Preparing = false; preparation.Value = cancelled;
            return;
        }
        if (TeamProgression.IsPaused(NetworkManager) || CreatorMode.AreMonstersPaused(NetworkManager)) return;
        var state = AdvancePreparation(preparation.Value, Time.deltaTime);
        preparation.Value = state;
        if (state.Preparing) return;
        var shot = Instantiate(projectilePrefab, MuzzlePosition, Quaternion.LookRotation(state.Direction));
        shot.Initialize(monster, state.Direction, pendingDamage, projectileSpeed, projectileLifetime);
        shot.NetworkObject.Spawn(true);
    }

    internal static WitchPreparationState AdvancePreparation(WitchPreparationState state, float elapsed)
    {
        if (!state.Preparing) return state;
        state.Remaining = Math.Max(0f, state.Remaining - Math.Max(0f, elapsed));
        if (state.Remaining <= 0f) state.Preparing = false;
        return state;
    }
}
