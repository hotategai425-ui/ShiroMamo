using Unity.Netcode;
using UnityEngine;

// カプセル(Rigidbody)の移動。一人称視点で、向いている方向が基準。
// 自分のプレイヤーだけを操作し、位置は ClientNetworkTransform で全員に同期される。
[RequireComponent(typeof(Rigidbody), typeof(PlayerStats), typeof(CapsuleCollider))]
public class PlayerController3D : NetworkBehaviour
{
    private Rigidbody rb;
    private PlayerStats stats;
    private CameraFollow cam;
    private CapsuleCollider capsule;
    private bool jumpRequested;
    private bool blinkRequested;
    private Vector2 blinkInput;
    private float nextBlinkTime;
    private Vector3 blinkDirection;
    private float blinkRemainingDistance;
    private float blinkSpeed;
    private ulong usedJumps;
    private bool awaitingGroundSeparation;
    private float jumpedAtFixedTime;
    private float supportedAtFixedTime = float.NegativeInfinity;
    private bool controllingAirSlam, savedAirGravity, airSlamLanded, airLandingSent;
    private int controlledSlamId;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        stats = GetComponent<PlayerStats>();
        capsule = GetComponent<CapsuleCollider>();
        rb.constraints = RigidbodyConstraints.FreezeRotation;
    }

    public override void OnNetworkSpawn()
    {
        jumpRequested = false;
        blinkRequested = false;
        nextBlinkTime = 0f;
        blinkRemainingDistance = 0f;
        ResetJumpConsumption();
        if (IsOwner)
        {
            rb.interpolation = RigidbodyInterpolation.Interpolate;
        }
        else
        {
            // 相手のプレイヤーは物理を動かさず、同期された位置に従うだけ
            rb.isKinematic = true;
            rb.interpolation = RigidbodyInterpolation.None;
        }
    }

    private void Update()
    {
        if (!IsSpawned || !IsOwner) return;
        if (GetComponent<PlayerAttack>().IsAirSlamActive)
        { jumpRequested = false; blinkRequested = false; return; }
        if (stats.IsDead || stats.Equipment.IsControlBlocked)
        {
            jumpRequested = false;
            blinkRequested = false;
            return;
        }

        // フレーム間の短い入力も、次の物理更新で1回だけ処理する。
        jumpRequested |= GameInput.JumpPressed;
        if (GameInput.BlinkPressed)
        {
            blinkRequested = true;
            blinkInput = GameInput.Move;
        }
    }

    private void FixedUpdate()
    {
        if (!IsSpawned || !IsOwner) return;

        var attack = GetComponent<PlayerAttack>();
        var slam = attack.CurrentGroundSlam;
        bool airActive = slam.Active && slam.Airborne && !stats.IsDead && stats.Equipment.HasGroundSlam
            && stats.Equipment.TwoHandedWeaponInstance.InstanceId == slam.InstanceId;
        if (controllingAirSlam && (!airActive || controlledSlamId != slam.AttackId)) ExitAirSlamControl();
        if (airActive) { StepAirSlam(attack, slam); return; }

        Vector3 vel = rb.linearVelocity;

        if (stats.IsDead || stats.Equipment.IsControlBlocked)
        {
            jumpRequested = false;
            blinkRequested = false;
            blinkRemainingDistance = 0f;
            rb.linearVelocity = new Vector3(0f, vel.y, 0f);
            return;
        }

        if (cam == null && Camera.main != null) cam = Camera.main.GetComponent<CameraFollow>();

        float yaw = cam != null ? cam.Yaw : transform.eulerAngles.y;
        Quaternion facing = Quaternion.Euler(0f, yaw, 0f);
        Vector3 forward = facing * Vector3.forward;
        Vector3 right = facing * Vector3.right;

        Vector2 input = GameInput.Move;
        Vector3 dir = forward * input.y + right * input.x;

        bool contact = IsGrounded();
        if (awaitingGroundSeparation && (!contact || supportedAtFixedTime > jumpedAtFixedTime && vel.y <= 0.1f))
            awaitingGroundSeparation = false;
        bool grounded = contact && vel.y <= 0.1f && !awaitingGroundSeparation;
        if (grounded) usedJumps = 0;
        else if (!contact && usedJumps == 0) usedJumps = 1; // Walking off uses the ground jump.
        if (jumpRequested && usedJumps < stats.MaxJumpCount && (grounded || stats.HasMultiJump))
        {
            float jumpSpeed = Mathf.Sqrt(2f * Mathf.Max(0f, -Physics.gravity.y) * stats.JumpHeight);
            if (jumpSpeed > 0f)
            {
                vel.y = jumpSpeed;
                usedJumps++;
                awaitingGroundSeparation = true;
                jumpedAtFixedTime = Time.fixedTime;
            }
        }
        jumpRequested = false;

        // 一人称: 体は常にカメラの向き(左右)に合わせる
        transform.rotation = facing;

        if (blinkRequested) TryBlink(forward * blinkInput.y + right * blinkInput.x);
        blinkRequested = false;

        Vector3 horizontalVelocity = blinkRemainingDistance > 0f ? StepBlink() : dir * stats.MoveSpeed;
        rb.linearVelocity = new Vector3(horizontalVelocity.x, vel.y, horizontalVelocity.z);
    }

    public bool IsGroundedForAttack => !awaitingGroundSeparation && rb.linearVelocity.y <= 0.1f && IsGrounded();

    public bool HasSlamFloorSupport
    {
        get
        {
            Bounds bounds = capsule.bounds;
            float radius = Mathf.Min(bounds.extents.x, bounds.extents.z) * 0.9f;
            foreach (var hit in Physics.SphereCastAll(bounds.center, radius, Vector3.down,
                bounds.extents.y - radius + 0.08f, ~0, QueryTriggerInteraction.Ignore))
                if (IsSlamFloor(hit.collider, hit.normal)) return true;
            return false;
        }
    }

    public bool TryGetSlamStartHeight(out float height)
    {
        height = 0f;
        float nearest = float.PositiveInfinity;
        Vector3 foot = capsule.bounds.center - Vector3.up * capsule.bounds.extents.y;
        foreach (var hit in Physics.RaycastAll(foot + Vector3.up * 0.05f, Vector3.down, Mathf.Infinity, ~0, QueryTriggerInteraction.Ignore))
        {
            if (!IsSlamFloor(hit.collider, hit.normal) || hit.distance >= nearest) continue;
            float measured = Mathf.Max(0f, foot.y - hit.point.y);
            if (float.IsNaN(measured) || float.IsInfinity(measured)) continue;
            nearest = hit.distance;
            height = measured;
        }
        return !float.IsPositiveInfinity(nearest);
    }

    private static bool IsSlamFloor(Collider shape, Vector3 normal) => normal.y >= 0.5f
        && shape.GetComponentInParent<PlayerStats>() == null && shape.GetComponentInParent<Monster>() == null
        && shape.GetComponentInParent<Pickup>() == null && shape.GetComponentInParent<MagicProjectile>() == null;

    private void StepAirSlam(PlayerAttack attack, GroundSlamState slam)
    {
        if (!controllingAirSlam)
        {
            controllingAirSlam = true;
            controlledSlamId = slam.AttackId;
            savedAirGravity = rb.useGravity;
            rb.useGravity = false;
            airSlamLanded = airLandingSent = false;
            if (usedJumps == 0) usedJumps = 1;
        }
        jumpRequested = blinkRequested = false;
        blinkRemainingDistance = 0f;
        if (stats.IsGamePaused || Time.timeScale == 0f) return;
        if (cam == null && Camera.main != null) cam = Camera.main.GetComponent<CameraFollow>();
        float yaw = cam != null ? cam.Yaw : transform.eulerAngles.y;
        Quaternion facing = Quaternion.Euler(0f, yaw, 0f);
        transform.rotation = facing;
        Vector2 input = stats.Equipment.IsControlBlocked ? Vector2.zero : GameInput.Move;
        Vector3 horizontal = facing * new Vector3(input.x, 0f, input.y) * (stats.MoveSpeed * slam.HorizontalFactor);
        float stepTime = Time.fixedDeltaTime;
        float horizontalDistance = horizontal.magnitude * stepTime;
        if (horizontalDistance > 0f)
            foreach (var hit in rb.SweepTestAll(horizontal.normalized, horizontalDistance + 0.02f, QueryTriggerInteraction.Ignore))
                if (Vector3.Dot(horizontal.normalized, hit.normal) < -0.01f)
                    horizontalDistance = Mathf.Min(horizontalDistance, Mathf.Max(0f, hit.distance - 0.02f));
        horizontal = horizontal.normalized * (horizontalDistance / stepTime);
        float downward = 0f;
        if (slam.Diving)
        {
            bool support = HasSlamFloorSupport;
            if (airSlamLanded && !support) airSlamLanded = false;
            if (support) airSlamLanded = true;
            if (!airSlamLanded)
            {
                float distance = slam.FallSpeed * stepTime;
                float nearest = distance + 0.02f;
                bool floor = false;
                foreach (var hit in rb.SweepTestAll(Vector3.down, nearest, QueryTriggerInteraction.Ignore))
                {
                    if (hit.normal.y < 0.01f || hit.distance > nearest) continue;
                    nearest = hit.distance;
                    floor = IsSlamFloor(hit.collider, hit.normal);
                }
                downward = Mathf.Min(distance, Mathf.Max(0f, nearest - 0.02f)) / stepTime;
                if (floor) airSlamLanded = true;
            }
            if (airSlamLanded)
            {
                ResetJumpConsumption(); // Only a swept/observed environment floor replenishes jumps.
                if (!airLandingSent)
                {
                    airLandingSent = true;
                    attack.ReportAirSlamLanding(slam.AttackId, slam.InstanceId);
                }
            }
        }
        rb.linearVelocity = new Vector3(horizontal.x, -downward, horizontal.z);
    }

    private void ExitAirSlamControl()
    {
        if (controllingAirSlam && rb != null) rb.useGravity = savedAirGravity;
        controllingAirSlam = false;
        airSlamLanded = airLandingSent = false;
        jumpRequested = blinkRequested = false;
    }

    public override void OnNetworkDespawn()
    {
        ExitAirSlamControl();
        base.OnNetworkDespawn();
    }

    private void OnDisable() => ExitAirSlamControl();

    private bool IsGrounded()
    {
        Bounds bounds = capsule.bounds;
        float radius = Mathf.Min(bounds.extents.x, bounds.extents.z) * 0.9f;
        float distance = bounds.extents.y - radius + 0.08f;
        var hits = Physics.SphereCastAll(bounds.center, radius, Vector3.down, distance, Physics.AllLayers, QueryTriggerInteraction.Ignore);
        foreach (var hit in hits)
        {
            if (hit.rigidbody != rb && hit.normal.y >= 0.5f) return true;
        }
        return false;
    }

    // Spawn/respawn only; changing maximum count in flight preserves consumption.
    public void ResetJumpConsumption()
    {
        usedJumps = 0;
        jumpRequested = false;
        awaitingGroundSeparation = false;
        supportedAtFixedTime = float.NegativeInfinity;
    }

    private void OnCollisionStay(Collision collision)
    {
        if (!IsSpawned || !IsOwner) return;
        foreach (var contact in collision.contacts)
            if (contact.normal.y >= 0.5f) { supportedAtFixedTime = Time.fixedTime; break; }
    }

    private void TryBlink(Vector3 direction)
    {
        if (direction.sqrMagnitude < 0.001f || Time.time < nextBlinkTime || blinkRemainingDistance > 0f) return;

        direction.Normalize();
        float distance = BlinkClearance(direction, stats.BlinkDistance);
        if (distance <= 0.01f) return;

        blinkDirection = direction;
        blinkRemainingDistance = distance;
        blinkSpeed = stats.BlinkDistance / stats.BlinkDuration;
        nextBlinkTime = Time.time + stats.BlinkCooldown;
    }

    private Vector3 StepBlink()
    {
        float distance = Mathf.Min(blinkSpeed * Time.fixedDeltaTime, blinkRemainingDistance);
        // 移動中に進路へ入ってきた障害物も、各物理更新で確認する。
        float clearance = BlinkClearance(blinkDirection, distance);
        if (clearance < distance)
        {
            distance = clearance;
            blinkRemainingDistance = 0f;
        }
        else
        {
            blinkRemainingDistance = Mathf.Max(0f, blinkRemainingDistance - distance);
        }
        return blinkDirection * (distance / Time.fixedDeltaTime);
    }

    private float BlinkClearance(Vector3 direction, float distance)
    {
        var hits = rb.SweepTestAll(direction, distance + 0.05f, QueryTriggerInteraction.Ignore);
        foreach (var hit in hits)
        {
            // 接地中の床など、進行方向を遮らない接触は除く。
            if (Vector3.Dot(direction, hit.normal) < -0.01f)
                distance = Mathf.Min(distance, Mathf.Max(0f, hit.distance - 0.05f));
        }
        return distance;
    }
}
