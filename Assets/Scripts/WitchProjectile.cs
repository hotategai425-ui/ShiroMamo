using Unity.Netcode;
using UnityEngine;

// Enemy-only straight projectile. No physics callbacks or client-side damage.
public sealed class WitchProjectile : NetworkBehaviour
{
    [SerializeField, Min(0.01f)] private float radius = 0.15f;
    private Monster source;
    private Vector3 velocity;
    private float damage, remaining;
    private bool resolved;

    public void Initialize(Monster owner, Vector3 direction, float amount, float speed, float lifetime)
    {
        source = owner; velocity = direction.normalized * speed;
        damage = amount; remaining = lifetime; resolved = false;
    }

    private void FixedUpdate()
    {
        if (!IsServer || !IsSpawned || resolved) return;
        var wave = WaveManager.Instance;
        if (wave == null || wave.NetworkManager != NetworkManager || wave.Phase != GamePhase.Combat || remaining <= 0f)
        { Stop(); return; }
        if (TeamProgression.IsPaused(NetworkManager) || CreatorMode.AreMonstersPaused(NetworkManager)) return;

        Collider closest = null; float nearest = float.PositiveInfinity; bool nearestWall = false;
        // A sphere cast alone does not report starting overlaps. Prefer environment at equal distance.
        foreach (var shape in Physics.OverlapSphere(transform.position, radius, Physics.AllLayers, QueryTriggerInteraction.Ignore))
            Consider(shape, 0f, ref closest, ref nearest, ref nearestWall);
        float stepTime = Mathf.Min(Time.fixedDeltaTime, remaining);
        float distance = velocity.magnitude * stepTime;
        if (distance > 0f)
            foreach (var hit in Physics.SphereCastAll(transform.position, radius, velocity.normalized, distance,
                Physics.AllLayers, QueryTriggerInteraction.Ignore))
                Consider(hit.collider, hit.distance, ref closest, ref nearest, ref nearestWall);
        if (closest != null)
        {
            resolved = true; // Before reflection/death callbacks can re-enter this projectile.
            var player = closest.GetComponentInParent<PlayerStats>();
            var fortress = closest.GetComponentInParent<Fortress>();
            if (player != null) player.TakeDamage(damage, source);
            else if (fortress != null) fortress.TakeDamage(damage);
            Stop(); return;
        }
        transform.position += velocity * stepTime;
        remaining = Mathf.Max(0f, remaining - stepTime);
        if (remaining <= 0f) Stop();
    }

    private void Consider(Collider shape, float distance, ref Collider closest, ref float nearest, ref bool nearestWall)
    {
        if (shape == null || shape.GetComponentInParent<Monster>() != null || shape.GetComponentInParent<Pickup>() != null
            || shape.GetComponentInParent<MagicProjectile>() != null || shape.GetComponentInParent<WitchProjectile>() != null) return;
        var player = shape.GetComponentInParent<PlayerStats>();
        var fortress = shape.GetComponentInParent<Fortress>();
        if (player != null && (!player.IsSpawned || player.IsDead || player.NetworkManager != NetworkManager)) return;
        if (fortress != null && (!fortress.IsSpawned || fortress.CurrentHp <= 0f || fortress.NetworkManager != NetworkManager)) return;
        bool wall = player == null && fortress == null;
        if (!PreferContact(distance, wall, nearest, nearestWall)) return;
        closest = shape; nearest = distance; nearestWall = wall;
    }

    internal static bool PreferContact(float distance, bool wall, float nearest, bool nearestWall)
        => distance < nearest || distance == nearest && wall && !nearestWall;

    private void Stop()
    {
        resolved = true;
        if (IsSpawned) NetworkObject.Despawn(true);
    }
}
