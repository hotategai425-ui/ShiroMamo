using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

// The Core particles themselves are the authoritative projectile trajectories.
public sealed class StaffParticleAttack : NetworkBehaviour
{
    [SerializeField] private ParticleSystem core;
    private NetworkVariable<uint> seed = new();
    private NetworkVariable<int> activationId = new();
    private NetworkVariable<float> elapsed = new();
    private NetworkList<uint> killed;
    private readonly HashSet<uint> killedSeeds = new();
    private readonly Dictionary<uint, Vector3> previous = new();
    private ParticleSystem[] systems;
    private ParticleSystem.Particle[] particles;
    private PlayerStats source;
    private AttackDamageResult damage;
    private uint pendingSeed;
    private int pendingId;
    private float simulated;
    private bool diagnosticCount, diagnosticContact;

    [System.Diagnostics.Conditional("UNITY_EDITOR"), System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
    private void Trace(string message) => Debug.Log($"[StaffDiag] effect={NetworkObjectId} server={IsServer} activation={activationId.Value} {message}", this);

    private void Awake()
    {
        killed = new NetworkList<uint>();
        systems = GetComponentsInChildren<ParticleSystem>();
        int capacity = 1;
        foreach (var system in systems)
        {
            capacity = Mathf.Max(capacity, system.main.maxParticles);
            // Keep the source curves, but evaluate their axis in the dedicated aim-alignment transform.
            var velocity = system.velocityOverLifetime;
            velocity.space = ParticleSystemSimulationSpace.Local;
        }
        particles = new ParticleSystem.Particle[capacity];
    }

    public void Init(PlayerStats owner, AttackDamageResult attack, uint randomSeed, int attackId)
    { source = owner; damage = attack; pendingSeed = randomSeed; pendingId = attackId; }

    public override void OnNetworkSpawn()
    {
        if (IsServer) { seed.Value = pendingSeed; activationId.Value = pendingId; elapsed.Value = 0; }
        killedSeeds.Clear(); previous.Clear();
        foreach (var value in killed) killedSeeds.Add(value);
        killed.OnListChanged += OnKilled;
        simulated = elapsed.Value;
        diagnosticCount = diagnosticContact = false;
        Trace($"Spawn core={core} systems={systems.Length} seed={seed.Value} elapsed={simulated} position={transform.position} forward={transform.forward}");
        foreach (var system in systems)
        {
            system.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            system.useAutoRandomSeed = false; system.randomSeed = seed.Value;
            // Manual simulation makes shared pause freeze both the authoritative path and decoration.
            // Initialize emission explicitly: playOnAwake is disabled on the dedicated prefab.
            system.Play(false);
            system.Simulate(simulated, false, false, false);
            system.Pause(false);
            Trace($"Init system={system.name} count={system.particleCount} emission={system.emission.enabled} bursts={system.emission.burstCount} loop={system.main.loop} duration={system.main.duration} lifetime={system.main.startLifetime.constantMax} space={system.main.simulationSpace} velocitySpace={system.velocityOverLifetime.space} euler={system.transform.eulerAngles} scale={system.transform.lossyScale} stopped={system.isStopped} paused={system.isPaused}");
        }
        ApplyKilled();
    }

    public override void OnNetworkDespawn()
    {
        killed.OnListChanged -= OnKilled;
        foreach (var system in systems) system.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
    }
    private void OnKilled(NetworkListEvent<uint> change)
    { if (change.Type == NetworkListEvent<uint>.EventType.Add) killedSeeds.Add(change.Value); }

    private void LateUpdate()
    {
        if (!IsSpawned) return;
        var wave = WaveManager.Instance;
        if (IsServer && (wave == null || wave.Phase != GamePhase.Combat)) { NetworkObject.Despawn(true); return; }
        if (Time.timeScale == 0f || TeamProgression.IsPaused(NetworkManager)) return;
        float dt = Time.deltaTime;
        foreach (var system in systems) system.Simulate(dt, false, false, false);
        simulated += dt;
        TraceFirstCount();
        if (IsServer)
        {
            TraceCore();
            if (simulated - elapsed.Value >= 0.1f) elapsed.Value = simulated;
        }
        ApplyKilled();
        if (IsServer && simulated >= core.main.duration)
        {
            bool alive = false;
            foreach (var system in systems) if (system.IsAlive(false)) { alive = true; break; }
            if (!alive) NetworkObject.Despawn(true);
        }
    }

    private void TraceCore()
    {
        int count = core.GetParticles(particles);
        for (int i = 0; i < count; i++)
        {
            var particle = particles[i]; uint id = particle.randomSeed;
            if (killedSeeds.Contains(id)) continue;
            Vector3 end = ParticleWorldPosition(particle.position);
            Vector3 start = previous.TryGetValue(id, out var old) ? old : core.transform.position;
            float size = particle.GetCurrentSize(core);
            float radius = Mathf.Max(0.005f, size * Mathf.Max(Mathf.Abs(core.transform.lossyScale.x),
                Mathf.Abs(core.transform.lossyScale.y), Mathf.Abs(core.transform.lossyScale.z)) * 0.5f);
            Collider nearest = null; float distance = float.PositiveInfinity; bool wall = false;
            foreach (var shape in Physics.OverlapSphere(start, radius, Physics.AllLayers, QueryTriggerInteraction.Ignore))
                Consider(shape, 0, ref nearest, ref distance, ref wall);
            Vector3 line = end - start;
            if (line.sqrMagnitude > 0f)
                foreach (var contact in Physics.SphereCastAll(start, radius, line.normalized, line.magnitude, Physics.AllLayers, QueryTriggerInteraction.Ignore))
                    Consider(contact.collider, contact.distance, ref nearest, ref distance, ref wall);
            if (nearest != null)
            {
                TraceFirstContact(nearest, start, end, radius);
                // Each particle disappears on first contact and can damage the same enemy independently.
                killedSeeds.Add(id); killed.Add(id); previous.Remove(id);
                var enemy = nearest.GetComponentInParent<Monster>();
                if (enemy != null)
                    enemy.TryTakeDamage(DamageContext.Direct(damage, source), line.sqrMagnitude > 0 ? line : transform.forward);
            }
            else previous[id] = end;
        }
    }

    [System.Diagnostics.Conditional("UNITY_EDITOR"), System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
    private void TraceFirstCount()
    {
        if (diagnosticCount || simulated < 0.15f) return;
        diagnosticCount = true;
        var renderer = core.GetComponent<Renderer>();
        int count = core.GetParticles(particles);
        var camera = Camera.main;
        Vector3 point = count > 0 ? ParticleWorldPosition(particles[0].position) : core.transform.position;
        Vector3 viewport = camera != null ? camera.WorldToViewportPoint(point) : Vector3.zero;
        Trace($"FirstCount time={simulated} coreCount={count} killed={killedSeeds.Count} firstWorld={point} camera={camera} viewport={viewport} stopped={core.isStopped} paused={core.isPaused} alive={core.IsAlive(false)} renderer={renderer != null && renderer.enabled} material={(renderer != null ? renderer.sharedMaterial : null)}");
    }

    private Vector3 ParticleWorldPosition(Vector3 position)
    {
        var main = core.main;
        if (main.simulationSpace == ParticleSystemSimulationSpace.World) return position;
        var frame = main.simulationSpace == ParticleSystemSimulationSpace.Custom ? main.customSimulationSpace : core.transform;
        return frame != null ? frame.TransformPoint(position) : position;
    }

    [System.Diagnostics.Conditional("UNITY_EDITOR"), System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
    private void TraceFirstContact(Collider hit, Vector3 from, Vector3 to, float radius)
    {
        if (diagnosticContact) return;
        diagnosticContact = true;
        Trace($"FirstContact collider={hit.name} parent={hit.transform.parent} layer={hit.gameObject.layer} monster={hit.GetComponentInParent<Monster>()} from={from} to={to} radius={radius}");
    }

    private void Consider(Collider shape, float distance, ref Collider nearest, ref float best, ref bool nearestWall)
    {
        if (shape == null || shape.GetComponentInParent<PlayerStats>() != null || shape.GetComponentInParent<Pickup>() != null
            || shape.GetComponentInParent<MagicProjectile>() != null || shape.GetComponentInParent<StaffExplosiveOrb>() != null
            || shape.GetComponentInParent<WitchProjectile>() != null) return;
        var enemy = shape.GetComponentInParent<Monster>();
        if (enemy != null && (!enemy.IsAlive || !enemy.IsServer || enemy.NetworkManager != NetworkManager)) return;
        bool wall = enemy == null;
        if (!PreferContact(distance, wall, best, nearestWall)) return;
        nearest = shape; best = distance; nearestWall = wall;
    }
    internal static bool PreferContact(float distance, bool wall, float best, bool bestWall)
        => distance < best || distance == best && wall && !bestWall;

    private void ApplyKilled()
    {
        if (killedSeeds.Count == 0) return;
        foreach (var system in systems)
        {
            int count = system.GetParticles(particles); bool changed = false;
            for (int i = 0; i < count; i++)
                if (killedSeeds.Contains(particles[i].randomSeed)) { particles[i].remainingLifetime = 0; changed = true; }
            if (changed) system.SetParticles(particles, count);
        }
    }
}
