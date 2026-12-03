using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

// Host-only scheduling. Combat elapsed time freezes for either wave-clock pause reason.
public class MonsterSpawner : MonoBehaviour
{
    [SerializeField] private MonsterData[] monsterTypes;
    [SerializeField] private Transform[] spawnPoints;
    [SerializeField] private Monster defaultMonsterPrefab;
    [SerializeField] private int maxAlive = 40; // Fallback for an unconfigured wave.
    [SerializeField] private float spawnScatter = 1.5f;
    [SerializeField] private FanMapLayout fanMap;
    [SerializeField] private Vector2 firstBurstWindow = new Vector2(30f, 50f);
    [SerializeField] private Vector2 secondBurstWindow = new Vector2(70f, 90f);
    [SerializeField, Range(1f, 120f)] private float burstArcWidth = 40f;
    [SerializeField, Min(1)] private int maxBurstSpawnsPerFrame = 2;
    [SerializeField, Min(1)] private int placementAttempts = 6;
    [Tooltip("1は水平半対角の和だけ離す。0.6は群れの軽い重なりを許容し、同一点集中を避ける仮値。")]
    [SerializeField, Range(0.1f, 1f)] private float spawnSeparationFactor = 0.6f;

    internal sealed class BurstEvent
    {
        public float At, MinimumAngle, MaximumAngle;
        public int Remaining;
    }
    private readonly Queue<BurstEvent> bursts = new Queue<BurstEvent>(2);
    private readonly BurstEvent[] schedule = new BurstEvent[2];
    private int activeWave, nextBurst;
    private float nextNormalAt;
    private NetworkManager activeNetwork;
    private bool warned;

    // Host diagnostics only; no extra HUD/network traffic for queue contents.
    public int PendingBurstCount
    {
        get { int count = 0; foreach (var item in bursts) count += item.Remaining; return count; }
    }
    public int AliveCount => CountAlive(NetworkManager.Singleton);
    public int CurrentMaxAlive => WaveManager.Instance != null ? Mathf.Max(1, WaveManager.Instance.CurrentSetting.maxAlive) : maxAlive;

    private void Update()
    {
        var nm = NetworkManager.Singleton;
        if (nm == null || !nm.IsServer) { ResetSchedule(); return; }
        var wm = WaveManager.Instance;
        // Discard even when Combat remains set during a shared reward selection pause.
        if (wm == null || !wm.IsSpawned || wm.NetworkManager != nm || wm.IsCombatTimeComplete)
        { ResetSchedule(); return; }
        if (activeNetwork != nm || activeWave != wm.CurrentWave) BeginWave(nm, wm);
        if (wm.IsWaveClockPaused || TeamProgression.IsPaused(nm) || CreatorMode.AreMonstersPaused(nm)) return;

        float elapsed = wm.CombatElapsed;
        QueueDueBursts(schedule, ref nextBurst, bursts, elapsed);
        bool normalDue = elapsed >= nextNormalAt;
        if (normalDue) nextNormalAt = elapsed + Mathf.Max(0.02f, wm.CurrentSetting.spawnInterval);
        int alive = CountAlive(nm);
        int cap = wm.CurrentSetting.maxAlive > 0 ? wm.CurrentSetting.maxAlive : maxAlive;
        int budget = SpawnBudget(alive, cap, Mathf.Max(1, maxBurstSpawnsPerFrame));
        while (bursts.Count > 0 && budget > 0)
        {
            var item = bursts.Peek();
            if (!Spawn(wm.CurrentWave, wm.CurrentSetting, nm, item)) break; // Finite attempts; keep this FIFO event for later.
            alive++; budget--; ConsumeBurst(bursts);
        }
        // The normal clock always advances; a full cap or higher-priority burst never accumulates normal debt.
        if (normalDue && bursts.Count == 0 && budget > 0 && alive < cap)
            Spawn(wm.CurrentWave, wm.CurrentSetting, nm, null);
    }

    internal static int SpawnBudget(int alive, int cap, int perFrame) => System.Math.Max(0, System.Math.Min(cap - alive, perFrame));

    internal static void QueueDueBursts(BurstEvent[] events, ref int next, Queue<BurstEvent> queue, float elapsed)
    {
        while (next < events.Length && elapsed >= events[next].At)
        {
            var item = events[next++];
            if (item.Remaining > 0) queue.Enqueue(item);
        }
    }

    internal static void ConsumeBurst(Queue<BurstEvent> queue)
    {
        if (--queue.Peek().Remaining <= 0) queue.Dequeue();
    }

    private static int CountAlive(NetworkManager nm)
    {
        if (nm == null) return 0;
        int count = 0;
        foreach (var enemy in Monster.All)
            if (enemy != null && enemy.IsSpawned && enemy.IsAlive && enemy.NetworkManager == nm) count++;
        return count;
    }

    private void BeginWave(NetworkManager nm, WaveManager wm)
    {
        ResetSchedule(); activeNetwork = nm; activeWave = wm.CurrentWave;
        float half = fanMap != null ? fanMap.openingAngle * 0.5f : 60f;
        float width = Mathf.Clamp(burstArcWidth, 1f, half * 2f);
        for (int i = 0; i < schedule.Length; i++)
        {
            Vector2 window = i == 0 ? firstBurstWindow : secondBurstWindow;
            float center = Random.Range(-half + width * 0.5f, half - width * 0.5f);
            schedule[i] = new BurstEvent { At = Random.Range(window.x, window.y), Remaining = wm.CurrentSetting.burstCount,
                MinimumAngle = center - width * 0.5f, MaximumAngle = center + width * 0.5f };
        }
    }

    private void ResetSchedule()
    {
        bursts.Clear(); activeWave = 0; nextBurst = 0; nextNormalAt = 0f; activeNetwork = null;
    }
    private void OnDisable() => ResetSchedule();

    private bool Spawn(int wave, WaveManager.WaveSetting setting, NetworkManager nm, BurstEvent burst)
    {
        if (fanMap == null && (burst != null || spawnPoints == null || spawnPoints.Length == 0)) return false;
        MonsterData data = PickMonster(wave);
        if (data == null) return false;
        Monster prefab = data.prefab != null ? data.prefab : defaultMonsterPrefab;
        if (prefab == null)
        {
            if (!warned) { Debug.LogError("MonsterSpawner: Default Monster Prefab is missing"); warned = true; }
            return false;
        }
        Monster monster = Instantiate(prefab, Vector3.zero, Quaternion.identity);
        monster.ServerInit(data, setting);
        Physics.SyncTransforms();
        Bounds bounds = new Bounds(); bool found = false;
        foreach (var shape in monster.GetComponentsInChildren<Collider>())
        {
            if (!shape.enabled || shape.isTrigger) continue;
            if (!found) { bounds = shape.bounds; found = true; } else bounds.Encapsulate(shape.bounds);
        }
        Vector3 center = monster.transform.position;
        float x = found ? Mathf.Max(Mathf.Abs(bounds.min.x - center.x), Mathf.Abs(bounds.max.x - center.x)) : 0.5f;
        float z = found ? Mathf.Max(Mathf.Abs(bounds.min.z - center.z), Mathf.Abs(bounds.max.z - center.z)) : 0.5f;
        float footprint = Mathf.Sqrt(x * x + z * z), bottom = found ? center.y - bounds.min.y : 0.5f;
        bool placed = false;
        for (int attempt = 0; attempt < Mathf.Max(1, placementAttempts); attempt++)
        {
            Vector3 position;
            if (fanMap != null)
            {
                float half = fanMap.openingAngle * 0.5f;
                if (!fanMap.TryGetSpawnInArc(footprint, bottom, spawnScatter,
                    burst != null ? burst.MinimumAngle : -half, burst != null ? burst.MaximumAngle : half,
                    Random.value, Random.value, out position)) break;
            }
            else
            {
                var point = spawnPoints[Random.Range(0, spawnPoints.Length)];
                if (point == null) continue;
                Vector2 scatter = Random.insideUnitCircle * spawnScatter;
                position = point.position + new Vector3(scatter.x, 1f, scatter.y);
            }
            if (SpawnCrowded(position, footprint, nm)) continue;
            monster.transform.position = position; placed = true; break;
        }
        if (!placed) { Destroy(monster.gameObject); return false; }
        monster.NetworkObject.Spawn(true);
        return true;
    }

    private bool SpawnCrowded(Vector3 position, float footprint, NetworkManager nm)
    {
        foreach (var other in Monster.All)
        {
            if (other == null || !other.IsSpawned || !other.IsAlive || other.NetworkManager != nm) continue;
            // Current four prefabs all use one physical root BoxCollider; no query depends on Enemy collision filtering.
            var shape = other.GetComponent<Collider>();
            Vector3 extents = shape != null ? shape.bounds.extents : Vector3.one * 0.5f;
            float radius = Mathf.Sqrt(extents.x * extents.x + extents.z * extents.z);
            float minimum = Mathf.Max(0.5f, (footprint + radius) * spawnSeparationFactor);
            Vector3 delta = position - other.transform.position; delta.y = 0f;
            if (delta.sqrMagnitude < minimum * minimum) return true;
        }
        return false;
    }

    // Keep the existing type weights/firstWave eligibility unchanged.
    private MonsterData PickMonster(int wave)
    {
        float total = 0f;
        foreach (var m in monsterTypes)
            if (m != null && m.firstWave <= wave) total += m.spawnWeight;
        if (total <= 0f) return null;
        float r = Random.value * total;
        MonsterData last = null;
        foreach (var m in monsterTypes)
        {
            if (m == null || m.firstWave > wave) continue;
            last = m; r -= m.spawnWeight;
            if (r <= 0f) return m;
        }
        return last;
    }

    private void OnDrawGizmos()
    {
        if (spawnPoints == null) return;
        Gizmos.color = Color.red;
        foreach (var p in spawnPoints) if (p != null) Gizmos.DrawWireSphere(p.position, 1f);
    }
}
