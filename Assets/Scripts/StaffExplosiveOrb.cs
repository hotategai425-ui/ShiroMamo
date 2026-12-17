using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

// Player-owned damage attribution, Host-only motion/contact/explosion. No direct-hit damage.
public sealed class StaffExplosiveOrb : NetworkBehaviour
{
    [SerializeField, Min(0.01f)] private float collisionRadius = 0.4f;
    [SerializeField] private GameObject explosionVisual;
    [SerializeField, Min(0.01f)] private float explosionVisualDuration = 0.35f;
    private PlayerStats source;
    private Vector3 velocity;
    private AttackDamageResult damage;
    private float remaining, radius;
    private bool resolved;

    public void Init(PlayerStats owner, Vector3 direction, AttackDamageResult attack, float speed, float lifetime, float blastRadius)
    { source = owner; velocity = direction.normalized * speed; damage = attack; remaining = lifetime; radius = blastRadius; resolved = false; }

    private void FixedUpdate()
    {
        if (!IsServer || !IsSpawned || resolved) return;
        var wave = WaveManager.Instance;
        if (wave == null || wave.Phase != GamePhase.Combat || remaining <= 0) { Stop(); return; }
        if (Time.timeScale == 0f || TeamProgression.IsPaused(NetworkManager)) return;
        Collider nearest = null; float distance = float.PositiveInfinity;
        foreach (var shape in Physics.OverlapSphere(transform.position, collisionRadius, Physics.AllLayers, QueryTriggerInteraction.Ignore))
            if (Relevant(shape)) { nearest = shape; distance = 0; break; }
        float dt = Mathf.Min(Time.fixedDeltaTime, remaining), travel = velocity.magnitude * dt;
        foreach (var hit in Physics.SphereCastAll(transform.position, collisionRadius, velocity.normalized, travel, Physics.AllLayers, QueryTriggerInteraction.Ignore))
            if (Relevant(hit.collider) && hit.distance < distance) { nearest = hit.collider; distance = hit.distance; }
        if (nearest != null)
        {
            transform.position += velocity.normalized * distance;
            Explode(); return;
        }
        transform.position += velocity * dt; remaining -= dt;
        if (remaining <= 0) Stop(); // Lifetime expiry is not an explosion trigger.
    }

    private bool Relevant(Collider shape)
    {
        if (shape == null || shape.GetComponentInParent<PlayerStats>() != null || shape.GetComponentInParent<Pickup>() != null
            || shape.GetComponentInParent<MagicProjectile>() != null || shape.GetComponentInParent<StaffExplosiveOrb>() != null
            || shape.GetComponentInParent<WitchProjectile>() != null) return false;
        var enemy = shape.GetComponentInParent<Monster>();
        return enemy == null || enemy.IsAlive && enemy.IsServer && enemy.NetworkManager == NetworkManager;
    }

    private void Explode()
    {
        if (resolved) return;
        resolved = true;
        Vector3 origin = transform.position;
        var seen = new HashSet<ulong>();
        foreach (var enemy in Monster.All.ToArray())
        {
            if (enemy == null || !enemy.IsAlive || !enemy.IsServer || enemy.NetworkManager != NetworkManager || !seen.Add(enemy.NetworkObjectId)) continue;
            var shape = enemy.GetComponent<Collider>();
            Vector3 point = shape != null ? shape.ClosestPoint(origin) : enemy.transform.position;
            if ((point - origin).sqrMagnitude > radius * radius) continue;
            bool blocked = false; Vector3 line = point - origin;
            foreach (var hit in Physics.RaycastAll(origin, line.normalized, line.magnitude, Physics.AllLayers, QueryTriggerInteraction.Ignore))
                if (Relevant(hit.collider) && hit.collider.GetComponentInParent<Monster>() == null) { blocked = true; break; }
            if (!blocked) enemy.TryTakeDamage(DamageContext.Direct(damage, source), enemy.transform.position - origin);
        }
        ExplosionVisualRpc(origin, radius);
        Stop();
    }

    [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
    private void ExplosionVisualRpc(Vector3 origin, float scale)
    {
        if (explosionVisual == null) return;
        var visual = Instantiate(explosionVisual, origin, Quaternion.identity);
        visual.transform.localScale = Vector3.one * scale * 2f;
        Destroy(visual, explosionVisualDuration);
    }
    private void Stop() { resolved = true; if (IsSpawned) NetworkObject.Despawn(true); }
}
