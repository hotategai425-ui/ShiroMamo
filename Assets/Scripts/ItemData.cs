using System;
using UnityEngine;

public enum ItemSlot { Weapon, Armor }
public enum ItemRarity { Common, Rare, Epic }
public enum WeaponAttackType { Melee = 0, Projectile = 1, ShieldBash = 2 }
public enum WeaponHandedness { OneHanded = 0, TwoHanded = 1 }
public enum WeaponSecondaryAction { None = 0, GroundSlam = 1, Spin = 2, ExplosiveOrb = 3 }

[Serializable]
public class WeaponRarityRoll
{
    public ItemRarity rarity;
    [Min(0f)] public float weight = 1f;
    [Tooltip("本人の攻撃力へ掛ける倍率の範囲。旧加算値とは別の設定です。")]
    public Vector2 attackMultiplierRange = Vector2.one;
    public Vector2 maxHpBonusRange;
    [Range(0f, 1f)] public float damageReductionRate;

    public float Weight => float.IsNaN(weight) || float.IsInfinity(weight) ? 0f : Mathf.Max(0f, weight);

}

// Project ウィンドウで Create > TD > Item Data から作成
[CreateAssetMenu(menuName = "TD/Item Data", fileName = "ItemData")]
public class ItemData : ScriptableObject
{
    public string displayName = "Item";
    public ItemSlot slot = ItemSlot.Weapon;
    public ItemRarity rarity = ItemRarity.Common;
    [Tooltip("ドロップ時と武器装備時に使う表示用プレハブ。空ならドロップ時だけ仮モデルを使います。")]
    public GameObject pickupVisualPrefab;

    [Header("武器の攻撃方式")]
    public WeaponAttackType attackType = WeaponAttackType.Melee;
    public WeaponHandedness handedness;
    public bool isStaff;
    public bool IsStaff => isStaff && slot == ItemSlot.Weapon;
    public StaffParticleAttack staffParticlePrefab;
    [Min(0f)] public float staffParticleDamageMultiplier = 1f;
    [Header("杖の通常散弾と爆発球（試作用調整値）")]
    [Range(1, 64)] public int staffPelletCount = 5;
    [Range(0f, 180f)] public float staffSpreadAngle = 20f;
    [Min(0f)] public float staffPelletDamageMultiplier = 0.4f;
    public StaffExplosiveOrb explosiveOrbPrefab;
    [Min(0.1f)] public float explosiveOrbSpeed = 6f;
    [Min(0.1f)] public float explosiveOrbLifetime = 5f;
    [Min(0.01f)] public float explosiveOrbRadius = 3f;
    [Min(0f)] public float explosiveOrbDamageMultiplier = 2f;
    public bool HasExplosiveOrb => IsStaff && UsesTwoHands && attackType == WeaponAttackType.Projectile
        && secondaryAction == WeaponSecondaryAction.ExplosiveOrb;
    public bool UsesTwoHands => handedness == WeaponHandedness.TwoHanded;
    public bool IsEpicOnlyWeapon => slot == ItemSlot.Weapon && UsesTwoHands;
    public bool AllowsGeneratedRarity(ItemRarity value) => IsAllowedGeneratedRarity(IsEpicOnlyWeapon, value);
    internal static bool IsAllowedGeneratedRarity(bool epicOnly, ItemRarity value)
        => Enum.IsDefined(typeof(ItemRarity), value) && (!epicOnly || value == ItemRarity.Epic);
    [Header("両手武器の右クリック技")]
    public WeaponSecondaryAction secondaryAction;
    [Tooltip("右固有アクションの専用CD。攻撃速度では短縮しません。"), Min(0.01f)]
    public float secondaryActionCooldown = 6f;
    public bool HasGroundSlam => UsesTwoHands && IsMeleeAttack && secondaryAction == WeaponSecondaryAction.GroundSlam;
    public bool HasSpinAttack => UsesTwoHands && IsMeleeAttack && secondaryAction == WeaponSecondaryAction.Spin;
    public bool HasSecondaryAction => HasGroundSlam || HasSpinAttack || HasExplosiveOrb;
    [Header("回転斬り")]
    [Min(0.01f)] public float spinDuration = 5f;
    [Min(0.01f)] public float spinRange = 3f;
    [Min(0f)] public float spinHeightTolerance = 1.5f;
    [Min(0.02f)] public float spinHitInterval = 0.3f;
    [Min(0f)] public float spinDamageMultiplier = 0.3f;
    [Tooltip("表示専用の基本回転速度。命中頻度とは独立。"), Min(0f)]
    public float spinRotationDegreesPerSecond = 360f;
    [Min(0.01f)] public float slamRange = 5f;
    [Range(0f, 360f)] public float slamAngle = 90f;
    [Min(0f)] public float slamHeightTolerance = 1.5f;
    [Min(0f)] public float slamDamageMultiplier = 2f;
    [Min(0.02f)] public float slamInterval = 1.5f;
    [Min(0.01f)] public float slamWindup = 0.3f;
    [Min(0f)] public float slamKnockbackMultiplier = 2f;
    [Header("空中叩きつけ")]
    [Min(0.01f)] public float airSlamWindup = 0.3f;
    [Min(0.01f)] public float airSlamFallSpeed = 25f;
    [Range(0f, 1f)] public float airSlamHorizontalFactor = 0.25f;
    public bool IsShield => attackType == WeaponAttackType.ShieldBash;
    public bool IsMeleeAttack => attackType == WeaponAttackType.Melee || IsShield;
    public MagicProjectile projectilePrefab;
    [Min(0.1f)] public float projectileSpeed = 20f;
    [Min(0.1f)] public float projectileLifetime = 2f;

    [Header("近接武器の形と動作 (武器のローカル座標)")]
    public Vector3 bladeBase = new Vector3(0f, 0.2f, 0f);
    public Vector3 bladeTip = new Vector3(0f, 1.4f, 0f);
    [Min(0.01f)] public float bladeRadius = 0.06f;
    [Min(0.1f)] public float swingDuration = 0.3f;
    [Tooltip("0はプレイヤー側の既存通常攻撃間隔を使用。正の有限値だけ武器別に上書きします。"), Min(0f)]
    public float normalAttackIntervalOverride;
    public float GetNormalAttackInterval(float fallback) => ResolveNormalAttackInterval(normalAttackIntervalOverride, fallback);
    internal static float ResolveNormalAttackInterval(float value, float fallback)
        => value > 0f && !float.IsInfinity(value) ? value : fallback;
    [Min(0.1f)] public float meleeScale = 0.55f;
    [Tooltip("本人のカメラ基準の持ち位置へ加算する調整値。")]
    public Vector3 heldPositionOffset;
    [Min(0f)] public float shieldThrustDistance = 0.65f;

    [Header("攻撃倍率・装備補正")]
    [Min(0f)] public float attackMultiplier = 1f;
    [Range(0f, 1f)] public float damageReductionRate;
    public float maxHpBonus;

    [Header("武器の個体抽選 (空なら上記の固定性能を使います)")]
    public WeaponRarityRoll[] weaponRarityRolls;

    [Header("生成時に個体へ固定する武器スキル")]
    public WeaponSkillId innateSkill;
    public WeaponSkillId[] commonSkillCandidates;

    public bool AllowsSkill(WeaponSkillId skill) => slot == ItemSlot.Weapon
        && (skill == WeaponSkillId.Poison
            || skill == WeaponSkillId.Pierce && attackType == WeaponAttackType.Projectile
            || skill == WeaponSkillId.Reflect && IsShield);

    [Header("装備しなかった場合に経験値へ変換される量")]
    public float salvageExp = 5f;

    // 装備比較用の総合スコア
    public float Score => maxHpBonus * 0.2f;

    public Color RarityColor => GetRarityColor(rarity);

    public static Color GetRarityColor(ItemRarity rarity)
    {
        switch (rarity)
        {
            case ItemRarity.Rare: return new Color(0.3f, 0.5f, 1f);
            case ItemRarity.Epic: return new Color(0.7f, 0.3f, 1f);
            default: return new Color(0.85f, 0.85f, 0.85f);
        }
    }
}
