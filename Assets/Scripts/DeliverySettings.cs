using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public enum DeliveryStatus { Ready, Closed, NotCollect, Dead, Paused, NoFortress, TooFar, NotLooking,
    Empty, TooMany, DuplicateId, NotOwned, Equipped, Favorite, InvalidSettings, InvalidSession, Busy, Success }
public enum DeliveryReward { Repair, Experience }

[CreateAssetMenu(menuName = "TD/Delivery Settings")]
public sealed class DeliverySettings : ScriptableObject
{
    [Min(0.1f)] public float distance = 5f;
    [Min(1)] public int maxBatchSize = 256;
    [Min(0.01f)] public float commonHp = 5, rareHp = 15, epicHp = 40;
    [Min(0.01f)] public float commonExp = 5, rareExp = 15, epicExp = 40;
    private static DeliverySettings cached;
    public static DeliverySettings Load() => cached != null ? cached : cached = Resources.Load<DeliverySettings>("Progression/DeliverySettings");
    public DeliveryConfig Snapshot() => new DeliveryConfig { Distance = distance, MaxBatchSize = maxBatchSize,
        CommonHp = commonHp, RareHp = rareHp, EpicHp = epicHp, CommonExp = commonExp, RareExp = rareExp, EpicExp = epicExp };
}

public struct DeliveryConfig : INetworkSerializable, IEquatable<DeliveryConfig>
{
    public float Distance, CommonHp, RareHp, EpicHp, CommonExp, RareExp, EpicExp;
    public int MaxBatchSize;
    public bool IsValid => Distance > 0 && Finite(Distance) && MaxBatchSize > 0
        && ValidRate(CommonHp) && ValidRate(RareHp) && ValidRate(EpicHp)
        && ValidRate(CommonExp) && ValidRate(RareExp) && ValidRate(EpicExp);
    private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    private static bool ValidRate(float value) => value > 0 && Finite(value);
    public float Rate(ItemRarity rarity, bool hp) => rarity == ItemRarity.Common ? (hp ? CommonHp : CommonExp)
        : rarity == ItemRarity.Rare ? (hp ? RareHp : RareExp) : rarity == ItemRarity.Epic ? (hp ? EpicHp : EpicExp) : float.NaN;
    public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
    {
        s.SerializeValue(ref Distance); s.SerializeValue(ref MaxBatchSize);
        s.SerializeValue(ref CommonHp); s.SerializeValue(ref RareHp); s.SerializeValue(ref EpicHp);
        s.SerializeValue(ref CommonExp); s.SerializeValue(ref RareExp); s.SerializeValue(ref EpicExp);
    }
    public bool Equals(DeliveryConfig o) => Distance.Equals(o.Distance) && MaxBatchSize == o.MaxBatchSize
        && CommonHp.Equals(o.CommonHp) && RareHp.Equals(o.RareHp) && EpicHp.Equals(o.EpicHp)
        && CommonExp.Equals(o.CommonExp) && RareExp.Equals(o.RareExp) && EpicExp.Equals(o.EpicExp);
}

public struct DeliverySession : INetworkSerializable, IEquatable<DeliverySession>
{
    public bool Active;
    public ulong Ticket, OpenRequestId, FortressId;
    public DeliveryStatus Status;
    public DeliveryConfig Config;
    public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
    {
        s.SerializeValue(ref Active); s.SerializeValue(ref Ticket); s.SerializeValue(ref OpenRequestId);
        s.SerializeValue(ref FortressId); s.SerializeValue(ref Status); s.SerializeValue(ref Config);
    }
    public bool Equals(DeliverySession o) => Active == o.Active && Ticket == o.Ticket && OpenRequestId == o.OpenRequestId
        && FortressId == o.FortressId && Status == o.Status && Config.Equals(o.Config);
}

public struct DeliveryPreview
{
    public DeliveryStatus Status;
    public DeliveryReward Reward;
    public int Count;
    // Repair can include Experience: unused HP value is converted using the batch EXP ratio.
    public float FortressHp, FortressMaxHp, OfferedValue, ActualRepair, Experience;
    public float Excess => Reward == DeliveryReward.Repair ? Math.Max(0, OfferedValue - ActualRepair) : 0f;
    public bool CanSubmit => Status == DeliveryStatus.Ready;
}

public struct DeliveryResult : INetworkSerializable, IEquatable<DeliveryResult>
{
    public ulong Ticket, RequestId;
    public DeliveryStatus Status;
    public DeliveryReward Reward;
    public int ConsumedCount;
    public float ActualRepair, Experience;
    public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
    {
        s.SerializeValue(ref Ticket); s.SerializeValue(ref RequestId); s.SerializeValue(ref Status);
        s.SerializeValue(ref Reward); s.SerializeValue(ref ConsumedCount); s.SerializeValue(ref ActualRepair); s.SerializeValue(ref Experience);
    }
    public bool Equals(DeliveryResult o) => Ticket == o.Ticket && RequestId == o.RequestId && Status == o.Status
        && Reward == o.Reward && ConsumedCount == o.ConsumedCount && ActualRepair.Equals(o.ActualRepair) && Experience.Equals(o.Experience);
}

internal static class DeliveryRules
{
    internal static bool CanAddExperience(float current, float amount) => current >= 0f && amount > 0f
        && !float.IsNaN(current) && !float.IsInfinity(current) && !float.IsInfinity(amount)
        && !float.IsInfinity(current + amount) && current + amount > current;
    internal static bool IsNewRequest(ulong request, ulong last) => request != 0 && request > last;
    internal static DeliveryStatus ValidateIds(IReadOnlyList<ulong> ids, int maximum, Func<ulong, DeliveryStatus> eligibility)
    {
        if (ids == null || ids.Count == 0) return DeliveryStatus.Empty;
        if (ids.Count > maximum) return DeliveryStatus.TooMany;
        var unique = new HashSet<ulong>();
        foreach (var id in ids)
        {
            if (!unique.Add(id)) return DeliveryStatus.DuplicateId;
            var status = eligibility(id);
            if (status != DeliveryStatus.Ready) return status;
        }
        return DeliveryStatus.Ready;
    }
    internal static DeliveryStatus Protection(bool owned, bool equipped, bool favorite)
        => !owned ? DeliveryStatus.NotOwned : equipped ? DeliveryStatus.Equipped : favorite ? DeliveryStatus.Favorite : DeliveryStatus.Ready;
    internal static DeliveryPreview Reward(float hp, float maxHp, double offeredHp, double offeredExp, int count)
    {
        if (!(hp > 0 && maxHp > 0 && hp <= maxHp) || float.IsInfinity(hp) || float.IsInfinity(maxHp)
            || !(offeredHp > 0 && offeredHp <= float.MaxValue) || !(offeredExp > 0 && offeredExp <= float.MaxValue))
            return new DeliveryPreview { Status = DeliveryStatus.InvalidSettings };
        bool repair = hp < maxHp;
        float actualRepair = repair ? Fortress.RepairedHp(hp, maxHp, (float)offeredHp) - hp : 0f;
        if (repair && actualRepair <= 0f) return new DeliveryPreview { Status = DeliveryStatus.InvalidSettings };
        // Use both batch totals, independent of item order and independently configurable HP/EXP rates.
        // Float HP rounding can make the observed repair slightly exceed the offered value.
        double unusedFraction = Math.Max(0d, Math.Min(1d, (offeredHp - actualRepair) / offeredHp));
        double experience = offeredExp * unusedFraction;
        if (experience > 0d && (float)experience <= 0f)
            return new DeliveryPreview { Status = DeliveryStatus.InvalidSettings };
        return new DeliveryPreview { Status = DeliveryStatus.Ready, Reward = repair ? DeliveryReward.Repair : DeliveryReward.Experience,
            Count = count, FortressHp = hp, FortressMaxHp = maxHp, OfferedValue = (float)(repair ? offeredHp : offeredExp),
            ActualRepair = actualRepair, Experience = (float)experience };
    }
}
