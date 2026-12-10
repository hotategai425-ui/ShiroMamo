using System.Collections.Generic;
using UnityEngine;

// Local interaction only. Network state and all consumption remain on PlayerEquipment.
public sealed class DeliveryController : MonoBehaviour
{
    private PlayerEquipment equipment;
    private PlayerStats player;
    private bool wantsOpen, open;
    private ulong nextOpen, openRequest, nextRequest, pendingRequest, pendingTicket;
    public bool IsOpen => open && equipment != null && equipment.IsInventoryOpen;
    public bool IsOpening => wantsOpen && !open;
    public bool IsPending => IsOpening || pendingRequest != 0;
    public DeliveryStatus OpenStatus { get; private set; } = DeliveryStatus.Closed;
    public DeliveryConfig Config => equipment != null ? equipment.CurrentDeliveryConfig : default;
    public int MaxBatchSize => Config.MaxBatchSize;
    public ulong SessionTicket => equipment != null ? equipment.CurrentDeliverySession.Ticket : 0;
    public ulong PendingRequestId => pendingRequest;
    public DeliveryResult LastResult => equipment != null ? equipment.LastDeliveryResult : default;
    public bool CanOpen => CanOpenPrompt;
    public bool CanOpenPrompt => equipment != null && equipment.IsSpawned && equipment.IsOwner && !IsPending
        && !wantsOpen && !equipment.IsInventoryOpen && !CreatorMode.IsOpenFor(equipment)
        && equipment.DeliveryContext(Fortress.For(equipment.NetworkManager), Config) == DeliveryStatus.Ready
        && SeesFortress(equipment, Fortress.For(equipment.NetworkManager), Config, Aim());

    private void Awake() { equipment = GetComponent<PlayerEquipment>(); player = GetComponent<PlayerStats>(); }
    private Vector3 Aim() => Camera.main != null ? Camera.main.transform.forward : transform.forward;

    private void Update()
    {
        if (equipment == null || !equipment.IsSpawned || !equipment.IsOwner) return;
        if (wantsOpen)
        {
            var session = equipment.CurrentDeliverySession;
            var status = equipment.DeliveryContext(Fortress.For(equipment.NetworkManager), Config);
            if (GameInput.CancelPressed || GameInput.InventoryPressed || player.IsDead || CreatorMode.IsOpenFor(equipment)
                || status != DeliveryStatus.Ready)
            { OpenStatus = status; Close(); return; }
            if (session.OpenRequestId == openRequest)
            {
                if (!session.Active) { OpenStatus = session.Status; Close(); return; }
                open = true; equipment.SetDeliveryInventoryOpen(true);
            }
        }
        if (GameInput.InteractPressed && !GameInput.InventoryPressed && !GameInput.CreatorModePressed && !GameInput.CancelPressed && !wantsOpen)
            TryOpen();
    }

    public bool TryOpen()
    {
        if (!CanOpenPrompt || nextOpen == ulong.MaxValue) return false;
        wantsOpen = true; open = false; openRequest = ++nextOpen;
        OpenStatus = DeliveryStatus.Ready;
        equipment.RequestDeliveryOpen(openRequest, Aim());
        return true;
    }

    public void Close()
    {
        if (!wantsOpen && !open) return;
        wantsOpen = false; open = false;
        if (OpenStatus == DeliveryStatus.Ready) OpenStatus = DeliveryStatus.Closed;
        equipment.SetDeliveryInventoryOpen(false);
        equipment.RequestDeliveryClose(openRequest);
    }
    private void OnDisable() { if (equipment != null) Close(); }

    public DeliveryStatus GetEligibility(ulong instanceId) => equipment.GetDeliveryEligibility(instanceId);
    public ulong[] GetEligibleCommonIds()
    {
        var ids = new List<ulong>();
        for (int i = 0; i < equipment.WeaponCount; i++)
        {
            var item = equipment.GetInventoryInstance(i);
            if (item.Rarity == ItemRarity.Common && GetEligibility(item.InstanceId) == DeliveryStatus.Ready) ids.Add(item.InstanceId);
        }
        return ids.ToArray(); // Never truncate the UI's Common selection to the technical batch limit.
    }

    public DeliveryPreview Preview(IReadOnlyList<ulong> ids) => !IsOpen ? new DeliveryPreview { Status = DeliveryStatus.Closed }
        : equipment.PreviewDelivery(ids, Fortress.For(equipment.NetworkManager), Config);

    public bool Submit(IReadOnlyList<ulong> ids)
    {
        if (!IsOpen || IsPending || nextRequest == ulong.MaxValue || !Preview(ids).CanSubmit) return false;
        var copy = new ulong[ids.Count];
        for (int i = 0; i < copy.Length; i++) copy[i] = ids[i];
        pendingRequest = ++nextRequest; pendingTicket = equipment.CurrentDeliverySession.Ticket;
        equipment.RequestDeliverySubmit(pendingTicket, pendingRequest, copy);
        return true;
    }

    internal void ReceiveResult(DeliveryResult result)
    {
        if (result.RequestId == pendingRequest && result.Ticket == pendingTicket) pendingRequest = 0;
    }

    // Both Owner and Host use the same sight test. Distance itself is checked against fortress bounds.
    internal static bool SeesFortress(PlayerEquipment owner, Fortress fortress, DeliveryConfig config, Vector3 direction)
    {
        if (fortress == null || !(direction.sqrMagnitude > 0f) || float.IsInfinity(direction.sqrMagnitude)) return false;
        Vector3 origin = owner.transform.position + Vector3.up * 0.6f;
        float maximum = config.Distance + fortress.DeliveryBounds.size.magnitude;
        Collider nearest = null; float distance = maximum;
        foreach (var hit in Physics.RaycastAll(origin, direction.normalized, maximum, Physics.AllLayers, QueryTriggerInteraction.Ignore))
        {
            var shape = hit.collider;
            if (shape.GetComponentInParent<PlayerStats>() != null || shape.GetComponentInParent<Monster>() != null
                || shape.GetComponentInParent<Pickup>() != null || shape.GetComponentInParent<MagicProjectile>() != null
                || shape.GetComponentInParent<WitchProjectile>() != null) continue;
            if (hit.distance < distance || hit.distance == distance && shape.GetComponentInParent<Fortress>() != fortress)
            { nearest = shape; distance = hit.distance; }
        }
        return nearest != null && nearest.GetComponentInParent<Fortress>() == fortress;
    }
}
