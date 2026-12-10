using Unity.Netcode;
using UnityEngine;

// 中心の砦。HPが0になるとゲームオーバー(HPはホストが管理し、全員に同期)
// 砦のオブジェクトに NetworkObject も付けること
public class Fortress : NetworkBehaviour
{
    public static Fortress Instance { get; private set; }

    [SerializeField] private float maxHp = 1000f;
    [Tooltip("砦の半径。モンスターはこの外周で攻撃を始める")]
    [SerializeField] private float radius = 2.5f;

    private NetworkVariable<float> hp = new NetworkVariable<float>(0f);
    private Collider[] deliveryColliders;

    public float MaxHp => maxHp;
    public float CurrentHp => hp.Value;
    public float Radius => radius;

    private void Awake()
    {
        Instance = this;
        deliveryColliders = GetComponentsInChildren<Collider>();
    }

    public override void OnNetworkSpawn()
    {
        if (IsServer) hp.Value = maxHp;
    }

    // モンスターから呼ばれる(ホストのみ有効)
    public void TakeDamage(float amount)
    {
        if (!IsServer || hp.Value <= 0f) return;

        hp.Value = Mathf.Max(0f, hp.Value - amount);
        if (hp.Value <= 0f && WaveManager.Instance != null)
            WaveManager.Instance.Defeat();
    }

    public static Fortress For(NetworkManager manager)
    {
        if (manager == null || manager.SpawnManager == null) return null;
        foreach (var item in manager.SpawnManager.SpawnedObjectsList)
        {
            var fortress = item.GetComponent<Fortress>();
            if (fortress != null && fortress.IsSpawned && fortress.CurrentHp > 0 && fortress.NetworkManager == manager) return fortress;
        }
        return null;
    }

    public Bounds DeliveryBounds
    {
        get
        {
            Bounds bounds = new Bounds(transform.position, Vector3.zero); bool found = false;
            foreach (var shape in deliveryColliders)
            {
                if (shape == null || !shape.enabled || shape.isTrigger) continue;
                if (!found) { bounds = shape.bounds; found = true; } else bounds.Encapsulate(shape.bounds);
            }
            return bounds;
        }
    }

    // 3D distance to the fortress's enclosing bounds, not the exact cylindrical mesh surface.
    public float DeliveryDistance(Vector3 position) => Vector3.Distance(position, DeliveryBounds.ClosestPoint(position));

    public float ServerRepair(float amount)
    {
        if (!IsServer || !IsSpawned) return 0f;
        float before = hp.Value;
        hp.Value = RepairedHp(before, maxHp, amount);
        return hp.Value - before;
    }

    internal static float RepairedHp(float current, float maximum, float amount)
    {
        if (!(current > 0f && maximum > 0f && amount > 0f) || float.IsInfinity(current)
            || float.IsInfinity(maximum) || float.IsInfinity(amount)) return current;
        return (float)System.Math.Max(current, System.Math.Min(maximum, (double)current + amount));
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, radius);
    }
}
