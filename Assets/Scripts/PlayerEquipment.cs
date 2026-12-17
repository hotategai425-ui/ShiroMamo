using Unity.Netcode;
using UnityEngine;
using System.Collections.Generic;

public struct HandEquipmentState : INetworkSerializable, System.IEquatable<HandEquipmentState>
{
    public ulong LeftInstanceId, RightInstanceId;
    public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
    { serializer.SerializeValue(ref LeftInstanceId); serializer.SerializeValue(ref RightInstanceId); }
    public bool Equals(HandEquipmentState other) => LeftInstanceId == other.LeftInstanceId && RightInstanceId == other.RightInstanceId;
}

// Both occupied hands are committed and synchronized as one instance-ID pair.
public class PlayerEquipment : NetworkBehaviour
{
    private NetworkList<ItemInstance> weapons;
    private NetworkList<ulong> favorites;
    private NetworkVariable<HandEquipmentState> hands = new();
    private NetworkVariable<int> armorIndex = new NetworkVariable<int>(-1);
    private NetworkVariable<DeliveryConfig> deliveryConfig = new(default, NetworkVariableReadPermission.Owner);
    private NetworkVariable<DeliverySession> deliverySession = new(default, NetworkVariableReadPermission.Owner);
    private ulong nextDeliveryTicket, lastDeliveryOpen, lastDeliveryRequest;
    private bool processingDelivery;
    private DeliveryResult lastDeliveryResult;
    public DeliveryController Delivery { get; private set; }
    public DeliverySession CurrentDeliverySession => deliverySession.Value;
    public DeliveryConfig CurrentDeliveryConfig => deliverySession.Value.Active ? deliverySession.Value.Config : deliveryConfig.Value;
    public DeliveryResult LastDeliveryResult => lastDeliveryResult;

    private GameObject leftVisual;
    private GameObject rightVisual;
    private ItemData displayedLeft;
    private ItemData displayedRight;
    private Transform visualParent;

    public bool IsInventoryOpen { get; private set; }
    public bool IsControlBlocked => IsInventoryOpen || deliverySession.Value.Active || Delivery != null && Delivery.IsOpening || CreatorMode.IsOpenFor(this)
        || GetComponent<PlayerStats>().IsTeamLevelUpPaused;
    public int WeaponCount => weapons == null ? 0 : weapons.Count;
    public ItemData RightWeapon => GetInventoryWeapon(GetEquippedWeaponIndex(false));
    public ItemData LeftWeapon => GetInventoryWeapon(GetEquippedWeaponIndex(true));
    public bool UsesTwoHandedWeapon => EquipmentProjection.UsesTwoHands(hands.Value);
    public ItemInstance TwoHandedWeaponInstance => UsesTwoHandedWeapon ? GetWeaponInstance(true) : default;
    public bool IsAttackHandEnabled(bool leftHand) => !UsesTwoHandedWeapon || leftHand;
    public bool HasGroundSlam => UsesTwoHandedWeapon && TwoHandedWeaponInstance.Definition != null
        && TwoHandedWeaponInstance.Definition.HasGroundSlam;
    public ItemData Armor => ItemDatabase.Get(armorIndex.Value);

    public ItemData GetWeapon(bool leftHand) => leftHand ? LeftWeapon : RightWeapon;
    public WeaponBlade GetWeaponBlade(bool leftHand)
    {
        GameObject visual = leftHand ? leftVisual : rightVisual;
        return visual != null ? visual.GetComponent<WeaponBlade>() : null;
    }
    public ItemInstance GetWeaponInstance(bool leftHand) => GetInventoryInstance(GetEquippedWeaponIndex(leftHand));
    [System.Obsolete("加算攻撃は廃止。GetWeaponAttackMultiplierを使用してください。")]
    public float GetWeaponAttackBonus(bool leftHand) => 0f;
    [System.Obsolete("防御力は廃止。IncomingDamageMultiplierを使用してください。")]
    public float TotalDefense => 0f;
    public float GetWeaponAttackMultiplier(bool leftHand) => CurrentEquipmentPreview.GetAttackMultiplier(leftHand);
    public float IncomingDamageMultiplier => CurrentEquipmentPreview.IncomingDamageMultiplier;
    public float TotalMaxHp => CurrentEquipmentPreview.TotalMaxHp;
    public EquipmentPreview CurrentEquipmentPreview => BuildEquipmentPreview(hands.Value);

    public bool TryPreviewEquip(ulong instanceId, bool leftHand, out EquipmentPreview preview)
    {
        preview = default;
        int index = instanceId == 0 ? -1 : FindWeapon(instanceId);
        if (instanceId != 0 && index < 0) return false;
        var definition = GetInventoryWeapon(index);
        if (instanceId != 0 && definition == null) return false;
        var projected = EquipmentProjection.Equip(hands.Value, instanceId, definition != null && definition.UsesTwoHands, leftHand);
        preview = BuildEquipmentPreview(projected);
        return true;
    }

    private EquipmentPreview BuildEquipmentPreview(HandEquipmentState state)
    {
        var left = GetInventoryInstance(FindWeapon(state.LeftInstanceId));
        var right = GetInventoryInstance(FindWeapon(state.RightInstanceId));
        return new EquipmentPreview(state, left, right, left.Definition != null && left.Definition.IsShield,
            right.Definition != null && right.Definition.IsShield, Armor?.maxHpBonus ?? 0f);
    }

    private void Awake()
    {
        weapons = new NetworkList<ItemInstance>();
        favorites = new NetworkList<ulong>(null, NetworkVariableReadPermission.Owner, NetworkVariableWritePermission.Server);
        Delivery = GetComponent<DeliveryController>();
        if (Delivery == null) Delivery = gameObject.AddComponent<DeliveryController>();
    }

    private void Update()
    {
        if (IsSpawned && IsServer) UpdateDeliveryServer();
        if (!IsSpawned || !IsOwner) return;
        if (GetComponent<PlayerStats>().IsTeamLevelUpPaused) { CloseInventory(); return; }
        if (Delivery.IsOpen || Delivery.IsOpening)
        {
            if (GameInput.InventoryPressed || GameInput.CancelPressed || GetComponent<PlayerStats>().IsDead) CloseInventory();
            return;
        }
        if (GameInput.InventoryPressed && !CreatorMode.IsOpenFor(this)) IsInventoryOpen = !IsInventoryOpen;
        if (GameInput.CancelPressed || GetComponent<PlayerStats>().IsDead) CloseInventory();
    }

    public void CloseInventory() { IsInventoryOpen = false; if (Delivery != null) Delivery.Close(); }
    internal void SetDeliveryInventoryOpen(bool open) => IsInventoryOpen = open;

    public int GetEquippedWeaponIndex(bool leftHand) => FindWeapon(leftHand ? hands.Value.LeftInstanceId : hands.Value.RightInstanceId);

    public ItemData GetInventoryWeapon(int index)
    {
        return GetInventoryInstance(index).Definition;
    }

    public ItemInstance GetInventoryInstance(int index)
    {
        if (index < 0 || index >= WeaponCount) return default;
        return weapons[index];
    }

    public WeaponSkillLoadout GetWeaponSkills(bool leftHand) => IsAttackHandEnabled(leftHand) ? GetWeaponInstance(leftHand).Skills : default;
    public int EquippedReflectCount => GetEquippedReflectCount(true) + GetEquippedReflectCount(false);

    private int GetEquippedReflectCount(bool leftHand)
    {
        if (!IsAttackHandEnabled(leftHand)) return 0;
        var item = GetWeaponInstance(leftHand);
        return item.Definition != null && item.Definition.IsShield ? item.Skills.Count(WeaponSkillId.Reflect) : 0;
    }

    public void EquipWeapon(int inventoryIndex, bool leftHand)
    {
        if (!IsSpawned || !IsOwner) return;
        if (inventoryIndex == -1) EquipWeaponRpc(0, leftHand);
        else EquipWeapon(GetInventoryInstance(inventoryIndex).InstanceId, leftHand);
    }

    public void EquipWeapon(ulong instanceId, bool leftHand)
    {
        if (!IsSpawned || !IsOwner || instanceId == 0) return;
        EquipWeaponRpc(instanceId, leftHand);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void EquipWeaponRpc(ulong instanceId, bool leftHand)
    {
        if (GetComponent<PlayerStats>().IsTeamLevelUpPaused) return;
        int inventoryIndex = instanceId == 0 ? -1 : FindWeapon(instanceId);
        if (instanceId != 0 && inventoryIndex < 0) return;

        var definition = GetInventoryWeapon(inventoryIndex);
        if (instanceId != 0 && definition == null) return;
        var state = EquipmentProjection.Equip(hands.Value, instanceId, definition != null && definition.UsesTwoHands, leftHand);
        if (state.Equals(hands.Value)) return;
        GetComponent<PlayerAttack>()?.CancelEquipmentAttacks();
        hands.Value = state;
        GetComponent<PlayerAttack>()?.ResetSecondaryActionCooldown();
        GetComponent<PlayerStats>().ClampHp();
    }

    private int FindWeapon(ulong instanceId)
    {
        if (instanceId == 0) return -1;
        for (int i = 0; i < WeaponCount; i++)
            if (weapons[i].InstanceId == instanceId) return i;
        return -1;
    }

    // Host can reuse this check for future item-protection rules. Other clients cannot read this list.
    public bool IsFavorite(ulong instanceId) => IsSpawned && (IsServer || IsOwner)
        && FindWeapon(instanceId) >= 0 && favorites.Contains(instanceId);

    public void SetFavorite(ulong instanceId, bool favorite)
    {
        if (!IsSpawned || !IsOwner || FindWeapon(instanceId) < 0) return;
        SetFavoriteRpc(instanceId, favorite);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void SetFavoriteRpc(ulong instanceId, bool favorite)
    {
        if (!IsServer || !IsSpawned || FindWeapon(instanceId) < 0) return;
        bool current = favorites.Contains(instanceId);
        if (current == favorite) return;
        if (favorite) favorites.Add(instanceId); else favorites.Remove(instanceId);
    }

    public void DropWeapon(ulong instanceId)
    {
        if (!IsSpawned || !IsOwner || instanceId == 0) return;
        DropWeaponRpc(instanceId);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void DropWeaponRpc(ulong instanceId)
    {
        var stats = GetComponent<PlayerStats>();
        int index = FindWeapon(instanceId);
        if (index < 0 || stats.IsDead || stats.IsTeamLevelUpPaused || DropManager.Instance == null) return;
        if (WaveManager.Instance != null && WaveManager.Instance.IsFinished) return;
        // 足元へ置き、壁の向こうへの生成を避ける。
        Vector3 position = transform.position - Vector3.up * 0.5f;
        if (!DropManager.Instance.TryDropItem(position, weapons[index], OwnerClientId)) return;

        GetComponent<PlayerAttack>()?.CancelEquipmentAttacks();
        var state = hands.Value;
        if (state.LeftInstanceId == instanceId) state.LeftInstanceId = 0;
        if (state.RightInstanceId == instanceId) state.RightInstanceId = 0;
        bool equipmentChanged = !state.Equals(hands.Value);
        hands.Value = state;
        if (equipmentChanged) GetComponent<PlayerAttack>()?.ResetSecondaryActionCooldown();
        weapons.RemoveAt(index);
        stats.ClampHp();
    }

    // ホストだけが呼ぶ(ItemPickup から)
    public void ReceiveItem(ItemData item)
    {
        if (!IsServer || item == null || ItemDatabase.Instance == null) return;
        ReceiveItem(ItemDatabase.Instance.CreateItem(item));
    }

    public void ReceiveItem(ItemInstance instance)
    {
        if (!IsServer || !instance.IsValid) return;
        ItemData item = instance.Definition;
        if (item == null) return;

        var stats = GetComponent<PlayerStats>();
        int index = instance.DefinitionIndex;

        if (item.slot == ItemSlot.Weapon)
        {
            for (int i = 0; i < weapons.Count; i++)
                if (weapons[i].InstanceId == instance.InstanceId) return;
            weapons.Add(instance);
            bool bothEmpty = hands.Value.LeftInstanceId == 0 && hands.Value.RightInstanceId == 0;
            if (item.UsesTwoHands ? bothEmpty : RightWeapon == null || LeftWeapon == null)
            {
                bool equipLeft = RightWeapon != null;
                var state = hands.Value;
                if (item.UsesTwoHands) state = new HandEquipmentState { LeftInstanceId = instance.InstanceId, RightInstanceId = instance.InstanceId };
                else if (equipLeft) state.LeftInstanceId = instance.InstanceId;
                else state.RightInstanceId = instance.InstanceId;
                hands.Value = state;
                GetComponent<PlayerAttack>()?.ResetSecondaryActionCooldown();
                stats.ClampHp();
                stats.Notify($"Equipped ({(equipLeft ? "Left" : "Right")}): {instance.Rarity} {item.displayName}");
                return;
            }
            stats.Notify($"Collected: {instance.Rarity} {item.displayName} (I: Inventory)");
            return;
        }

        ItemData current = Armor;

        if (index >= 0 && (current == null || item.Score > current.Score))
        {
            armorIndex.Value = index;
            stats.ClampHp();
            stats.Notify($"Equipped (Armor): {item.displayName}");
        }
        else
        {
            stats.AddExp(item.salvageExp);
            stats.Notify($"Salvaged {item.displayName} (+{item.salvageExp:0} EXP)");
        }
    }

    private void LateUpdate()
    {
        if (!IsSpawned) return;

        Transform parent = transform;
        if (IsOwner)
        {
            Camera camera = Camera.main;
            if (camera == null) return;
            parent = camera.transform;
        }

        ItemData left = LeftWeapon;
        ItemData right = UsesTwoHandedWeapon ? null : RightWeapon;
        if (visualParent != parent || displayedLeft != left)
        {
            RemoveVisual(ref leftVisual);
            leftVisual = CreateWeaponVisual(left, parent, -1f);
            displayedLeft = left;
        }
        if (visualParent != parent || displayedRight != right)
        {
            RemoveVisual(ref rightVisual);
            rightVisual = CreateWeaponVisual(right, parent, 1f);
            displayedRight = right;
        }
        visualParent = parent;
    }

    public override void OnNetworkDespawn()
    {
        CloseInventory();
        RemoveVisual(ref leftVisual);
        RemoveVisual(ref rightVisual);
        visualParent = null;
    }

    private void UpdateDeliveryServer()
    {
        var settings = DeliverySettings.Load();
        var config = settings != null ? settings.Snapshot() : default;
        if (!config.Equals(deliveryConfig.Value)) deliveryConfig.Value = config;
        var session = deliverySession.Value;
        if (!session.Active) return;
        var fortress = Fortress.For(NetworkManager);
        var status = DeliveryContext(fortress, session.Config);
        if (status == DeliveryStatus.Ready && fortress.NetworkObjectId != session.FortressId) status = DeliveryStatus.NoFortress;
        if (status != DeliveryStatus.Ready) { session.Active = false; session.Status = status; deliverySession.Value = session; }
    }

    internal DeliveryStatus DeliveryContext(Fortress fortress, DeliveryConfig config)
    {
        var player = GetComponent<PlayerStats>(); var wave = WaveManager.Instance;
        if (!IsSpawned || !player.IsSpawned || player.NetworkManager != NetworkManager || player.IsDead) return DeliveryStatus.Dead;
        if (wave == null || wave.NetworkManager != NetworkManager || wave.Phase != GamePhase.Collect) return DeliveryStatus.NotCollect;
        if (player.IsGamePaused) return DeliveryStatus.Paused;
        if (fortress == null || !fortress.IsSpawned || fortress.CurrentHp <= 0 || fortress.NetworkManager != NetworkManager) return DeliveryStatus.NoFortress;
        if (!config.IsValid) return DeliveryStatus.InvalidSettings;
        return fortress.DeliveryDistance(transform.position) <= config.Distance ? DeliveryStatus.Ready : DeliveryStatus.TooFar;
    }

    public DeliveryStatus GetDeliveryEligibility(ulong id) => DeliveryRules.Protection(FindWeapon(id) >= 0,
        hands.Value.LeftInstanceId == id || hands.Value.RightInstanceId == id, IsFavorite(id));

    internal DeliveryPreview PreviewDelivery(IReadOnlyList<ulong> ids, Fortress fortress, DeliveryConfig config)
    {
        var status = DeliveryContext(fortress, config);
        if (status != DeliveryStatus.Ready) return new DeliveryPreview { Status = status };
        status = DeliveryRules.ValidateIds(ids, config.MaxBatchSize, GetDeliveryEligibility);
        if (status != DeliveryStatus.Ready) return new DeliveryPreview { Status = status, Count = ids != null ? ids.Count : 0 };
        float hp = fortress.CurrentHp, maximum = fortress.MaxHp;
        double offeredHp = 0, offeredExp = 0;
        foreach (var id in ids)
        {
            var rarity = GetInventoryInstance(FindWeapon(id)).Rarity;
            offeredHp += config.Rate(rarity, true);
            offeredExp += config.Rate(rarity, false);
        }
        var preview = DeliveryRules.Reward(hp, maximum, offeredHp, offeredExp, ids.Count);
        if (preview.CanSubmit && preview.Experience > 0f
            && !DeliveryRules.CanAddExperience(GetComponent<PlayerStats>().Exp, preview.Experience))
            preview.Status = DeliveryStatus.InvalidSettings;
        return preview;
    }

    internal void RequestDeliveryOpen(ulong openId, Vector3 direction)
    { if (IsSpawned && IsOwner) OpenDeliveryRpc(openId, direction); }
    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void OpenDeliveryRpc(ulong openId, Vector3 direction)
    {
        if (openId == 0 || openId <= lastDeliveryOpen) return;
        lastDeliveryOpen = openId;
        var config = deliveryConfig.Value; var fortress = Fortress.For(NetworkManager);
        var status = DeliveryContext(fortress, config);
        if (status == DeliveryStatus.Ready && !DeliveryController.SeesFortress(this, fortress, config, direction)) status = DeliveryStatus.NotLooking;
        if (status == DeliveryStatus.Ready && (CreatorMode.IsOpenFor(this) || nextDeliveryTicket == ulong.MaxValue)) status = DeliveryStatus.Busy;
        deliverySession.Value = new DeliverySession { Active = status == DeliveryStatus.Ready, Status = status,
            OpenRequestId = openId, Ticket = status == DeliveryStatus.Ready ? ++nextDeliveryTicket : 0,
            FortressId = fortress != null ? fortress.NetworkObjectId : 0, Config = config };
    }
    internal void RequestDeliveryClose(ulong openId)
    { if (IsSpawned && IsOwner) CloseDeliveryRpc(openId); }
    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void CloseDeliveryRpc(ulong openId)
    {
        if (openId > lastDeliveryOpen) lastDeliveryOpen = openId;
        var session = deliverySession.Value;
        if (session.OpenRequestId != openId) return;
        session.Active = false; session.Status = DeliveryStatus.Closed; deliverySession.Value = session;
    }

    internal void RequestDeliverySubmit(ulong ticket, ulong requestId, ulong[] ids)
    { if (IsSpawned && IsOwner) SubmitDeliveryRpc(ticket, requestId, ids); }
    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void SubmitDeliveryRpc(ulong ticket, ulong requestId, ulong[] ids)
    {
        if (!DeliveryRules.IsNewRequest(requestId, lastDeliveryRequest))
        {
            DeliveryResultRpc(lastDeliveryResult.RequestId == requestId && lastDeliveryResult.Ticket == ticket
                ? lastDeliveryResult : new DeliveryResult { Ticket = ticket, RequestId = requestId, Status = DeliveryStatus.InvalidSession });
            return;
        }
        lastDeliveryRequest = requestId;
        var result = new DeliveryResult { Ticket = ticket, RequestId = requestId, Status = DeliveryStatus.InvalidSession };
        var session = deliverySession.Value;
        if (processingDelivery) result.Status = DeliveryStatus.Busy;
        else if (session.Active && session.Ticket == ticket)
        {
            var fortress = Fortress.For(NetworkManager);
            if (fortress != null && fortress.NetworkObjectId == session.FortressId)
            {
                var preview = PreviewDelivery(ids, fortress, session.Config);
                // Spawned server PlayerStats registered with TeamProgression in OnNetworkSpawn.
                // Check its current shared EXP against the same finite-sum guard used by AddExperience.
                var recipient = GetComponent<PlayerStats>();
                if (preview.CanSubmit && preview.Experience > 0f
                    && (!recipient.IsServer || !recipient.IsSpawned || recipient.NetworkManager != NetworkManager
                        || !DeliveryRules.CanAddExperience(recipient.Exp, preview.Experience)))
                    preview.Status = DeliveryStatus.InvalidSettings;
                result.Status = preview.Status;
                if (preview.CanSubmit)
                {
                    processingDelivery = true;
                    try
                    {
                        var indices = new int[ids.Length];
                        for (int i = 0; i < ids.Length; i++) indices[i] = FindWeapon(ids[i]);
                        System.Array.Sort(indices);
                        for (int i = indices.Length - 1; i >= 0; i--) weapons.RemoveAt(indices[i]);
                        result.Status = DeliveryStatus.Success; result.Reward = preview.Reward; result.ConsumedCount = ids.Length;
                        result.ActualRepair = preview.Reward == DeliveryReward.Repair ? fortress.ServerRepair(preview.OfferedValue) : 0f;
                        result.Experience = preview.Experience;
                        // Publish success before EXP can open a shared level choice and close the session.
                        lastDeliveryResult = result; DeliveryResultRpc(result);
                        if (result.Experience > 0f) recipient.AddExp(result.Experience);
                        return;
                    }
                    finally { processingDelivery = false; }
                }
            }
        }
        lastDeliveryResult = result; DeliveryResultRpc(result);
    }
    [Rpc(SendTo.Owner)]
    private void DeliveryResultRpc(DeliveryResult result)
    {
        if (result.RequestId >= lastDeliveryResult.RequestId) lastDeliveryResult = result;
        if (Delivery != null) Delivery.ReceiveResult(result);
    }

    private GameObject CreateWeaponVisual(ItemData weapon, Transform parent, float side)
    {
        if (weapon == null || weapon.pickupVisualPrefab == null) return null;

        var anchor = new GameObject(side < 0f ? "Left Weapon" : "Right Weapon");
        anchor.transform.SetParent(parent, false);
        anchor.transform.localPosition = IsOwner
            ? new Vector3(weapon.UsesTwoHands ? 0f : side * 0.38f, -0.56f, 0.85f) + weapon.heldPositionOffset
            : new Vector3(weapon.UsesTwoHands ? 0f : side * 0.65f, -0.45f, 0.32f);
        anchor.transform.localRotation = Quaternion.Euler(20f, 0f, -side * 12f);
        bool melee = weapon.IsMeleeAttack;
        anchor.transform.localScale = Vector3.one * (melee ? Mathf.Max(0.1f, weapon.meleeScale) : (IsOwner ? 0.55f : 1f));
        Instantiate(weapon.pickupVisualPrefab, anchor.transform, false);
        if (melee)
            anchor.AddComponent<WeaponBlade>().Initialize(this, side < 0f, weapon);
        return anchor;
    }

    private static void RemoveVisual(ref GameObject visual)
    {
        if (visual != null)
        {
            visual.SetActive(false);
            Destroy(visual);
        }
        visual = null;
    }
}
