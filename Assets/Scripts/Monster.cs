using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

// モンスター本体。動きと戦闘はホストだけが計算し、位置は NetworkTransform で全員に同期される。
// 近くにいる(生きている)プレイヤーのうち一番近い人を優先して狙い、いなければ砦を狙う。
[RequireComponent(typeof(Rigidbody))]
public class Monster : NetworkBehaviour
{
    public static readonly List<Monster> All = new List<Monster>();

    // 色の同期。アルファ0 は「色を変えない」の意味
    private NetworkVariable<Color> tint = new NetworkVariable<Color>(new Color(0f, 0f, 0f, 0f));

    private MonsterData data;
    private Rigidbody rb;
    private SuicideGoblinController suicideGoblin;
    private WitchAttackController witchAttack;
    private float hp;
    private float damage;
    private float speed;
    private float expReward;
    private float dropChance;
    private float attackTimer;
    private bool dead;
    public bool IsAlive => IsSpawned && !dead && hp > 0f;
    private bool creatorPaused;
    private bool wasKinematic;
    private Vector3 pausedVelocity;
    private Vector3 pausedAngularVelocity;
    private Vector3 knockbackDirection;
    private float knockbackRemaining;
    private float knockbackMultiplier = 1f;
    private Color pendingTint = new Color(0f, 0f, 0f, 0f);
    [Header("弱い群衆操舵（移動中のみ）")]
    [SerializeField, Range(0f, 0.5f)] private float crowdStrength = 0.35f;
    [SerializeField, Min(0f)] private float crowdExtraRange = 0.5f;
    [SerializeField, Min(0.02f)] private float crowdUpdateInterval = 0.1f;
    private float crowdRadius = 0.5f;
    private float nextCrowdUpdate, crowdLateral;
    private readonly RaycastHit[] crowdWallHits = new RaycastHit[16];

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        suicideGoblin = GetComponent<SuicideGoblinController>();
        witchAttack = GetComponent<WitchAttackController>();
        rb.constraints = RigidbodyConstraints.FreezeRotation;
    }

    private void OnEnable() { All.Add(this); }
    private void OnDisable() { All.Remove(this); }

    // ホストが Spawn する「前」に呼ぶ。ウェーブ補正を反映
    public void ServerInit(MonsterData d, WaveManager.WaveSetting wave)
    {
        data = d;
        hp = d.maxHp * wave.hpMultiplier;
        damage = d.attackDamage * wave.damageMultiplier;
        speed = d.moveSpeed * wave.speedMultiplier;
        expReward = d.expReward * wave.expMultiplier;
        dropChance = d.itemDropChance * wave.dropRateMultiplier;

        transform.localScale *= d.scale;
        pendingTint = d.applyTint ? d.tintColor : new Color(0f, 0f, 0f, 0f);
    }

    public override void OnNetworkSpawn()
    {
        if (IsServer)
        {
            CacheCrowdDimensions();
            tint.Value = pendingTint;
            SetCreatorPaused(CreatorMode.AreMonstersPaused(NetworkManager));
        }
        else
        {
            // 参加者側では物理を動かさず、同期された位置に従うだけ
            rb.isKinematic = true;
        }

        ApplyTint(tint.Value);
        tint.OnValueChanged += OnTintChanged;
    }

    public override void OnNetworkDespawn()
    {
        GetComponent<MonsterPoisonState>()?.Clear();
        tint.OnValueChanged -= OnTintChanged;
    }

    private void OnTintChanged(Color previous, Color current)
    {
        ApplyTint(current);
    }

    private void ApplyTint(Color c)
    {
        if (c.a <= 0f) return;
        var r = GetComponentInChildren<Renderer>();
        if (r != null) r.material.color = c;
    }

    private void FixedUpdate()
    {
        if (!IsServer || !IsSpawned || data == null || dead) return;
        if (creatorPaused) return;
        // Witch's five-second interval starts at acceptance, including its telegraph/knockback time.
        if (witchAttack != null) attackTimer -= Time.fixedDeltaTime;

        if (knockbackRemaining > 0f && data.knockbackSpeed > 0f && data.knockbackDuration > 0f)
        {
            MoveKnockback();
            return;
        }
        knockbackRemaining = 0f;
        if (witchAttack != null && witchAttack.IsPreparing)
        {
            rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
            return;
        }

        if (suicideGoblin != null)
        {
            suicideGoblin.MoveTowardsFortress(speed, data.attackRange);
            return;
        }

        // 狙う相手を決める(近くの生きているプレイヤー優先 / いなければ砦)
        PlayerStats targetPlayer = null;
        float best = data.aggroRange;
        foreach (var p in PlayerStats.All)
        {
            if (p == null || p.IsDead) continue;
            float d = Flat(p.transform.position - transform.position).magnitude;
            if (d <= best)
            {
                best = d;
                targetPlayer = p;
            }
        }

        Vector3 targetPos;
        float targetRadius;
        if (targetPlayer != null)
        {
            targetPos = targetPlayer.transform.position;
            targetRadius = 0.5f;
        }
        else if (Fortress.Instance != null)
        {
            targetPos = Fortress.Instance.transform.position;
            targetRadius = Fortress.Instance.Radius;
        }
        else return;

        Vector3 to = Flat(targetPos - transform.position);
        float dist = to.magnitude - targetRadius;
        Vector3 vel = rb.linearVelocity;

        if (dist > data.attackRange)
        {
            // 移動
            Vector3 dir = GetCrowdMoveDirection(to.normalized);
            rb.linearVelocity = new Vector3(dir.x * speed, vel.y, dir.z * speed);
            if (dir.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), 10f * Time.fixedDeltaTime);
        }
        else
        {
            // 攻撃
            rb.linearVelocity = new Vector3(0f, vel.y, 0f);
            if (witchAttack == null) attackTimer -= Time.fixedDeltaTime;
            if (attackTimer <= 0f)
            {
                attackTimer = data.attackInterval;
                if (witchAttack != null)
                    witchAttack.BeginAttack(targetPlayer != null ? targetPos + Vector3.up * 0.4f : targetPos, damage);
                else if (targetPlayer != null) targetPlayer.TakeDamage(damage, this);
                else Fortress.Instance.TakeDamage(damage);
            }
        }
    }

    // 制作者モードの停止はホストの物理にも適用する。
    public void SetCreatorPaused(bool paused)
    {
        if (!IsServer || !IsSpawned || creatorPaused == paused) return;
        creatorPaused = paused;
        if (paused)
        {
            wasKinematic = rb.isKinematic;
            pausedVelocity = rb.linearVelocity;
            pausedAngularVelocity = rb.angularVelocity;
            rb.isKinematic = true;
        }
        else
        {
            rb.isKinematic = wasKinematic;
            if (!wasKinematic)
            {
                rb.linearVelocity = pausedVelocity;
                rb.angularVelocity = pausedAngularVelocity;
            }
        }
    }

    // 停止中もダメージと撃破を受け付ける。
    public void TakeDamage(float amount, Vector3 hitDirection = default)
        => TakeDamage(new AttackDamageResult { Amount = amount }, null, hitDirection);

    public void TakeDamage(AttackDamageResult attack, PlayerStats attacker, Vector3 hitDirection = default)
        => TryTakeDamage(DamageContext.Direct(attack, attacker), hitDirection);

    public bool TryTakeDamage(DamageContext context, Vector3 hitDirection = default, float knockbackSpeedMultiplier = 1f)
    {
        var attack = context.Damage;
        float amount = attack.Amount;
        if (!IsServer || !IsAlive || !(amount > 0f) || float.IsInfinity(amount)) return false;
        if (context.Kind != DamageKind.Direct) attack.IsCritical = false;
        var attacker = context.Attacker;
        Vector3 feedbackPosition = GetDamageFeedbackPosition();
        hp -= amount;
        if (attacker != null && attacker.IsServer && attacker.NetworkManager == NetworkManager)
            attacker.NotifyDamageConfirmed(attack, feedbackPosition);
        if (hp <= 0f)
        {
            Die();
            return true;
        }

        if (context.Kind != DamageKind.Direct) return true;
        MonsterPoisonState.Apply(this, context);

        Vector3 direction = Flat(hitDirection);
        if (amount <= 0f || data == null || data.knockbackSpeed <= 0f || data.knockbackDuration <= 0f
            || !(direction.sqrMagnitude > 0f) || float.IsInfinity(direction.sqrMagnitude)) return true;

        // 重ねて被弾した場合は、最後の攻撃方向へ押し戻す。速度は加算しない。
        knockbackDirection = direction.normalized;
        knockbackMultiplier = float.IsNaN(knockbackSpeedMultiplier) || float.IsInfinity(knockbackSpeedMultiplier)
            ? 1f : Mathf.Max(0f, knockbackSpeedMultiplier);
        knockbackRemaining = knockbackMultiplier > 0f ? data.knockbackDuration : 0f;
        return true;
    }

    private Vector3 GetDamageFeedbackPosition()
    {
        Vector3 position = transform.position;
        bool found = false;
        foreach (var shape in GetComponentsInChildren<Collider>())
        {
            if (!shape.enabled || shape.isTrigger) continue;
            position.y = found ? Mathf.Max(position.y, shape.bounds.max.y) : shape.bounds.max.y;
            found = true;
        }
        if (!found)
        {
            foreach (var visual in GetComponentsInChildren<Renderer>())
            {
                position.y = found ? Mathf.Max(position.y, visual.bounds.max.y) : visual.bounds.max.y;
                found = true;
            }
        }
        return position;
    }

    private void MoveKnockback()
    {
        float stepTime = Mathf.Min(Time.fixedDeltaTime, knockbackRemaining);
        float speed = data.knockbackSpeed * knockbackMultiplier * Mathf.Clamp01(knockbackRemaining / data.knockbackDuration);
        float distance = speed * stepTime;
        var hits = rb.SweepTestAll(knockbackDirection, distance + 0.05f, QueryTriggerInteraction.Ignore);
        foreach (var hit in hits)
        {
            if (hit.collider.GetComponentInParent<Monster>() != null) continue;
            // 床への平行な接触は除き、壁や砦など進路を遮る面で止める。
            if (Vector3.Dot(knockbackDirection, hit.normal) < -0.01f)
                distance = Mathf.Min(distance, Mathf.Max(0f, hit.distance - 0.05f));
        }

        Vector3 velocity = knockbackDirection * (distance / Time.fixedDeltaTime);
        rb.linearVelocity = new Vector3(velocity.x, rb.linearVelocity.y, velocity.z);
        knockbackRemaining = Mathf.Max(0f, knockbackRemaining - stepTime);
    }

    private void Die()
    {
        dead = true;

        if (DropManager.Instance != null)
        {
            DropManager.Instance.SpawnExp(transform.position, expReward);

            if (Random.value < dropChance)
            {
                ItemData item = data.RollDrop();
                if (item != null) DropManager.Instance.SpawnItem(transform.position, item);
            }
        }

        if (IsSpawned) NetworkObject.Despawn(true);
    }

    public static void DespawnAll()
    {
        foreach (var m in All.ToArray())
        {
            if (m != null && m.IsSpawned && m.IsServer) m.NetworkObject.Despawn(true);
        }
    }

    private static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v;
    }

    private void CacheCrowdDimensions()
    {
        // Once per spawn, after ServerInit applied the actual root scale. No per-tick component arrays.
        crowdRadius = 0.1f;
        foreach (var shape in GetComponentsInChildren<Collider>())
        {
            if (!shape.enabled || shape.isTrigger || shape.attachedRigidbody != rb) continue;
            float radius;
            if (shape is BoxCollider box)
            {
                Vector3 scaled = Vector3.Scale(box.size, box.transform.lossyScale) * 0.5f;
                radius = new Vector2(scaled.x, scaled.z).magnitude
                    + Flat(box.transform.TransformPoint(box.center) - transform.position).magnitude;
            }
            else
            {
                Bounds bounds = shape.bounds;
                radius = new Vector2(bounds.extents.x, bounds.extents.z).magnitude
                    + Flat(bounds.center - transform.position).magnitude;
            }
            crowdRadius = Mathf.Max(crowdRadius, radius);
        }
        nextCrowdUpdate = 0f;
        crowdLateral = 0f;
    }

    // Shared by ordinary enemies and the fortress-only suicide enemy. Call only while AI is moving.
    internal Vector3 GetCrowdMoveDirection(Vector3 desired)
    {
        if (!IsServer || !IsAlive || desired.sqrMagnitude < 0.001f) return desired;
        desired = Flat(desired).normalized;
        Vector3 right = new Vector3(desired.z, 0f, -desired.x);
        if (Time.fixedTime >= nextCrowdUpdate)
        {
            nextCrowdUpdate = Time.fixedTime + Mathf.Max(0.02f, crowdUpdateInterval);
            float lateral = 0f;
            Vector3 position = transform.position;
            for (int i = 0; i < All.Count; i++)
            {
                var other = All[i];
                if (other == null || other == this || !other.IsAlive || other.NetworkManager != NetworkManager) continue;
                Vector3 away = Flat(position - other.transform.position);
                if (Mathf.Abs(position.y - other.transform.position.y) > crowdRadius + other.crowdRadius) continue;
                float range = crowdRadius + other.crowdRadius + Mathf.Max(0f, crowdExtraRange);
                float distance = away.magnitude;
                if (distance >= range) continue;
                float weight = 1f - distance / range;
                if (distance < 0.001f) away = CrowdOverlapDirection(NetworkObjectId, other.NetworkObjectId);
                else away /= distance;
                float side = Vector3.Dot(away, right);
                if (distance < 0.001f && Mathf.Abs(side) < 0.25f)
                    side = NetworkObjectId < other.NetworkObjectId ? 0.5f : -0.5f;
                // A centered blocker gets a stable side rather than a frame-dependent near-zero sign.
                if (Mathf.Abs(side) < 0.25f && Vector3.Dot(-away, desired) > 0f)
                    side = (NetworkObjectId & 1UL) == 0 ? 0.5f : -0.5f;
                lateral += side * weight;
            }
            float target = Mathf.Clamp(lateral, -1f, 1f) * Mathf.Clamp(crowdStrength, 0f, 0.5f);
            float smoothed = Mathf.Lerp(crowdLateral, target, 0.5f);
            Vector3 candidate = CrowdSteeringDirection(desired, smoothed);
            if (CrowdEnvironmentBlocked(candidate))
            {
                // Try the opposite small sidestep; if both meet walls, retain forward movement.
                smoothed = CrowdEnvironmentBlocked(CrowdSteeringDirection(desired, -smoothed)) ? 0f : -smoothed;
            }
            crowdLateral = smoothed;
        }
        return CrowdSteeringDirection(desired, crowdLateral);
    }

    internal static Vector3 CrowdSteeringDirection(Vector3 desired, float lateral)
        => (desired + new Vector3(desired.z, 0f, -desired.x) * Mathf.Clamp(lateral, -0.5f, 0.5f)).normalized;

    internal static Vector3 CrowdOverlapDirection(ulong self, ulong other)
    {
        // Pair-symmetric hash: exactly overlapping enemies choose opposite, stable world directions.
        ulong low = self < other ? self : other, high = self < other ? other : self;
        uint hash = unchecked((uint)(low * 73856093UL ^ high * 19349663UL));
        float angle = (hash % 1024) * (Mathf.PI * 2f / 1024f);
        Vector3 direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
        return self < other ? direction : -direction;
    }

    private bool CrowdEnvironmentBlocked(Vector3 direction)
    {
        int count = Physics.SphereCastNonAlloc(rb.worldCenterOfMass, 0.15f, direction, crowdWallHits,
            crowdRadius + 0.5f, Physics.AllLayers, QueryTriggerInteraction.Ignore);
        if (count == crowdWallHits.Length) return true;
        for (int i = 0; i < count; i++)
        {
            var hit = crowdWallHits[i];
            if (hit.collider.GetComponentInParent<Monster>() != null || hit.collider.GetComponentInParent<PlayerStats>() != null) continue;
            if (Vector3.Dot(direction, hit.normal) < -0.01f) return true;
        }
        return false;
    }
}
