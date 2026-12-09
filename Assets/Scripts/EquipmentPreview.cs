using System;

// Read-only equipment result. No player stats, network writes, or inventory mutation.
public readonly struct EquipmentPreview
{
    public HandEquipmentState Hands { get; }
    public ItemInstance Left { get; }
    public ItemInstance Right { get; }
    private readonly bool leftShield, rightShield;
    private readonly float armorHp;
    public bool UsesTwoHands => EquipmentProjection.UsesTwoHands(Hands);
    public ItemInstance GetWeaponInstance(bool leftHand) => leftHand ? Left : Right;
    public bool IsAttackHandEnabled(bool leftHand) => !UsesTwoHands || leftHand;
    public bool IsBareHand(bool leftHand) => IsAttackHandEnabled(leftHand) && !GetWeaponInstance(leftHand).IsValid;
    // Equipment HP bonus total, including armor; excludes the player's base/level/upgrade HP.
    public float TotalMaxHp => Left.MaxHpBonus + (UsesTwoHands ? 0f : Right.MaxHpBonus) + armorHp;
    public float IncomingDamageMultiplier => (1f - ShieldReduction(true)) * (1f - ShieldReduction(false));
    public float DamageReductionRate => 1f - IncomingDamageMultiplier;

    internal EquipmentPreview(HandEquipmentState hands, ItemInstance left, ItemInstance right,
        bool isLeftShield, bool isRightShield, float armorMaxHp)
    {
        Hands = hands; Left = left; Right = right;
        leftShield = isLeftShield; rightShield = isRightShield; armorHp = armorMaxHp;
    }

    public float GetAttackMultiplier(bool leftHand)
    {
        if (!IsAttackHandEnabled(leftHand)) return 0f;
        var item = GetWeaponInstance(leftHand);
        if (!item.IsValid) return 1f;
        return float.IsNaN(item.AttackMultiplier) || float.IsInfinity(item.AttackMultiplier)
            ? 0f : Math.Max(0f, item.AttackMultiplier);
    }

    private float ShieldReduction(bool leftHand)
    {
        if (!IsAttackHandEnabled(leftHand) || !(leftHand ? leftShield : rightShield)) return 0f;
        return ItemInstance.SanitizeRate(GetWeaponInstance(leftHand).DamageReductionRate);
    }
}

internal static class EquipmentProjection
{
    internal static bool UsesTwoHands(HandEquipmentState hands)
        => hands.LeftInstanceId != 0 && hands.LeftInstanceId == hands.RightInstanceId;

    // Actual manual equip and UI prediction share this exact ID transition.
    internal static HandEquipmentState Equip(HandEquipmentState current, ulong selectedId, bool selectedUsesTwoHands, bool leftHand)
    {
        if (selectedId != 0 && selectedUsesTwoHands)
            return new HandEquipmentState { LeftInstanceId = selectedId, RightInstanceId = selectedId };
        if (UsesTwoHands(current)) current = default;
        ulong previous = leftHand ? current.LeftInstanceId : current.RightInstanceId;
        if (selectedId != 0 && (leftHand ? current.RightInstanceId : current.LeftInstanceId) == selectedId)
        {
            if (leftHand) current.RightInstanceId = previous; else current.LeftInstanceId = previous;
        }
        if (leftHand) current.LeftInstanceId = selectedId; else current.RightInstanceId = selectedId;
        return current;
    }
}
