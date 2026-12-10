using UnityEngine;
using Unity.Netcode;

// 誰が拾っても、チームの共有経験値へ1回だけ加算する。
public class ExpOrb : Pickup
{
    [SerializeField] private float blueThreshold = 30f;
    [SerializeField] private float purpleThreshold = 100f;
    [SerializeField] private Color greenColor = new Color(0.2f, 0.9f, 0.3f);
    [SerializeField] private Color blueColor = new Color(0.2f, 0.5f, 1f);
    [SerializeField] private Color purpleColor = new Color(0.7f, 0.3f, 1f);
    private NetworkVariable<float> amount = new(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
    private float pendingAmount;
    private Renderer body;
    private MaterialPropertyBlock properties;

    // ホストが Spawn する前に呼ぶ
    public void Init(float value)
    {
        pendingAmount = value;
        if (IsSpawned && IsServer) amount.Value = value;
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (IsServer) amount.Value = pendingAmount;
        amount.OnValueChanged += OnAmountChanged;
        ApplyColor(); // Initial sync and late join both use the current replicated amount.
    }

    public override void OnNetworkDespawn()
    {
        amount.OnValueChanged -= OnAmountChanged;
        base.OnNetworkDespawn();
    }

    private void OnAmountChanged(float previous, float current) => ApplyColor();
    private void OnValidate() { if (Application.isPlaying && IsSpawned) ApplyColor(); }
    internal static int ColorBand(float value, float blue, float purple) => value >= purple ? 2 : value >= blue ? 1 : 0;

    private void ApplyColor()
    {
        if (body == null) body = GetComponentInChildren<Renderer>();
        if (body == null) return;
        properties ??= new MaterialPropertyBlock();
        body.GetPropertyBlock(properties);
        int band = ColorBand(amount.Value, blueThreshold, purpleThreshold);
        Color color = band == 2 ? purpleColor : band == 1 ? blueColor : greenColor;
        properties.SetColor("_BaseColor", color);
        properties.SetColor("_Color", color);
        body.SetPropertyBlock(properties);
    }

    protected override void OnCollectedServer(PlayerStats player)
    {
        player.AddExp(amount.Value);
    }
}
