using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

public enum InventoryComparisonEvaluation { Neutral, Equal, Favorable, Unfavorable }

public readonly struct InventoryComparisonRow
{
    public readonly string Label, Before, After, Delta;
    public readonly bool Same;
    public readonly InventoryComparisonEvaluation Evaluation;
    public InventoryComparisonRow(string label, string before, string after, string delta, bool same,
        InventoryComparisonEvaluation evaluation = InventoryComparisonEvaluation.Neutral)
    { Label = label; Before = before; After = after; Delta = delta; Same = same; Evaluation = evaluation; }
}

public readonly struct InventorySkillChange
{
    public readonly string Hand;
    public readonly InventorySkillRole Role;
    public readonly InventorySkillBadge Badge;
    public readonly int Before, After;
    public bool Same => Before == After;
    public string State => Before == 0 ? "新規" : After == 0 ? "喪失" : Same ? "共通" : After > Before ? "増加" : "減少";
    public string Delta => Same ? "＝" : (After > Before ? "↑ +" : "↓ ") + (After - Before);
    public InventoryComparisonEvaluation Evaluation => Same ? InventoryComparisonEvaluation.Equal
        : After > Before ? InventoryComparisonEvaluation.Favorable : InventoryComparisonEvaluation.Unfavorable;
    public InventorySkillChange(string hand, InventorySkillRole role, InventorySkillBadge badge, int before, int after)
    { Hand = hand; Role = role; Badge = badge; Before = before; After = after; }
}

// 基礎の投影結果を表示行へ変換するだけ。装備遷移や戦闘式を再実装しない。
public static class InventoryComparisonView
{
    public static InventoryComparisonRow[] Rows(EquipmentPreview before, EquipmentPreview after,
        Func<ItemData, float> interval, Func<ItemInstance, string> name)
    {
        var rows = new List<InventoryComparisonRow>();
        bool comparableTotal = ComparableHand(before, after, true) &&
            (!before.IsAttackHandEnabled(false) && !after.IsAttackHandEnabled(false) || ComparableHand(before, after, false));
        rows.Add(Number("装備HP補正 合計", before.TotalMaxHp, after.TotalMaxHp, comparable: comparableTotal));
        rows.Add(Number("合成盾軽減率", before.DamageReductionRate * 100f, after.DamageReductionRate * 100f, "%", "pt", comparableTotal));
        foreach (bool left in new[] { true, false })
        {
            string hand = left ? "左" : "右";
            string oldName = HandName(before, left, name), newName = HandName(after, left, name);
            bool sameItem = oldName == newName && before.GetWeaponInstance(left).InstanceId == after.GetWeaponInstance(left).InstanceId
                && before.IsAttackHandEnabled(left) == after.IsAttackHandEnabled(left);
            rows.Add(new InventoryComparisonRow(hand + " 装備", oldName, newName, sameItem ? "＝" : oldName == newName ? "別個体" : "変更", sameItem,
                sameItem ? InventoryComparisonEvaluation.Equal : InventoryComparisonEvaluation.Neutral));
            bool comparable = ComparableHand(before, after, left);
            rows.Add(Number(hand + " 攻撃倍率", Value(before, left, 0), Value(after, left, 0), "倍", comparable: comparable));
            rows.Add(Number(hand + " 通常攻撃間隔", Interval(before, left, interval), Interval(after, left, interval), "秒", comparable: comparable, lowerIsBetter: true));
            rows.Add(Number(hand + " HP補正", Value(before, left, 1), Value(after, left, 1), comparable: comparable));
            rows.Add(Number(hand + " 盾軽減率", Value(before, left, 2), Value(after, left, 2), "%", "pt", comparable));
        }
        return rows.ToArray();
    }

    private static bool ComparableHand(EquipmentPreview before, EquipmentPreview after, bool left)
    {
        if (!before.IsAttackHandEnabled(left) || !after.IsAttackHandEnabled(left)) return false;
        return KindsComparable(InventoryGridView.Kind(before.GetWeaponInstance(left).Definition),
            InventoryGridView.Kind(after.GetWeaponInstance(left).Definition), before.IsBareHand(left), after.IsBareHand(left));
    }

    public static bool KindsComparable(InventoryWeaponKind before, InventoryWeaponKind after, bool beforeBare = false, bool afterBare = false)
        => beforeBare || afterBare ? beforeBare && afterBare : before != InventoryWeaponKind.Unknown && before == after;

    public static InventoryComparisonEvaluation Evaluate(float? before, float? after, bool comparable, bool lowerIsBetter = false)
    {
        if (!before.HasValue || !after.HasValue || float.IsNaN(before.Value) || float.IsInfinity(before.Value)
            || float.IsNaN(after.Value) || float.IsInfinity(after.Value)) return InventoryComparisonEvaluation.Neutral;
        if (!comparable) return InventoryComparisonEvaluation.Neutral;
        if (before == after) return InventoryComparisonEvaluation.Equal;
        bool favorable = lowerIsBetter ? after < before : after > before;
        return favorable ? InventoryComparisonEvaluation.Favorable : InventoryComparisonEvaluation.Unfavorable;
    }

    private static string HandName(EquipmentPreview value, bool left, Func<ItemInstance, string> name) => !value.IsAttackHandEnabled(left)
        ? "両手占有（左に集計）" : value.IsBareHand(left) ? "素手" : name(value.GetWeaponInstance(left));
    private static float? Value(EquipmentPreview value, bool left, int metric)
    {
        if (!value.IsAttackHandEnabled(left)) return null;
        var item = value.GetWeaponInstance(left);
        if (metric == 0) return value.GetAttackMultiplier(left);
        if (metric == 1) return item.MaxHpBonus;
        return item.Definition != null && item.Definition.IsShield ? item.DamageReductionRate * 100f : 0f;
    }
    private static float? Interval(EquipmentPreview value, bool left, Func<ItemData, float> interval)
    {
        if (!value.IsAttackHandEnabled(left) || interval == null) return null;
        var item = value.GetWeaponInstance(left);
        if (item.IsValid && item.Definition == null) return null;
        return interval(item.Definition);
    }

    public static InventoryComparisonRow Number(string label, float? before, float? after, string unit = "", string deltaUnit = null,
        bool comparable = false, bool lowerIsBetter = false)
    {
        if (before.HasValue && (float.IsNaN(before.Value) || float.IsInfinity(before.Value))) before = null;
        if (after.HasValue && (float.IsNaN(after.Value) || float.IsInfinity(after.Value))) after = null;
        string a = before.HasValue ? before.Value.ToString("0.###", CultureInfo.InvariantCulture) + unit : "—";
        string b = after.HasValue ? after.Value.ToString("0.###", CultureInfo.InvariantCulture) + unit : "—";
        var evaluation = Evaluate(before, after, comparable, lowerIsBetter);
        bool same = before.HasValue && after.HasValue && before == after;
        string delta = same ? "＝" : !before.HasValue && !after.HasValue ? "—" : !before.HasValue || !after.HasValue ? "変更"
            : (after > before ? "↑ " : "↓ ") + (after.Value - before.Value).ToString("+0.###;-0.###;0", CultureInfo.InvariantCulture) + (deltaUnit ?? unit);
        return new InventoryComparisonRow(label, a, b, delta, same, evaluation);
    }

    public static InventorySkillChange[] Skills(EquipmentPreview before, EquipmentPreview after)
    {
        var rows = new List<InventorySkillChange>();
        foreach (bool left in new[] { true, false })
        {
            var oldItem = before.GetWeaponInstance(left); var newItem = after.GetWeaponInstance(left);
            bool oldEnabled = before.IsAttackHandEnabled(left), newEnabled = after.IsAttackHandEnabled(left);
            rows.AddRange(CompareSkills(oldEnabled ? oldItem.Skills : default, newEnabled ? newItem.Skills : default,
                oldEnabled ? InventorySkillIcons.Action(oldItem.Definition) : WeaponSecondaryAction.None,
                newEnabled ? InventorySkillIcons.Action(newItem.Definition) : WeaponSecondaryAction.None, left ? "左" : "右"));
        }
        return rows.ToArray();
    }

    public static InventorySkillChange[] CompareSkills(WeaponSkillLoadout before, WeaponSkillLoadout after,
        WeaponSecondaryAction oldAction, WeaponSecondaryAction newAction, string hand = "")
    {
        var changes = new List<InventorySkillChange>();
        foreach (var role in new[] { InventorySkillRole.Innate, InventorySkillRole.Common, InventorySkillRole.Active })
        {
            var oldList = role == InventorySkillRole.Active ? Active(oldAction) : InventorySkillIcons.Passives(before, role);
            var newList = role == InventorySkillRole.Active ? Active(newAction) : InventorySkillIcons.Passives(after, role);
            foreach (var badge in oldList.Concat(newList).GroupBy(x => x.Key).Select(group => group.First()))
                changes.Add(new InventorySkillChange(hand, role, badge, oldList.Where(x => x.Key == badge.Key).Sum(x => x.Count),
                    newList.Where(x => x.Key == badge.Key).Sum(x => x.Count)));
        }
        return changes.ToArray();
    }
    private static InventorySkillBadge[] Active(WeaponSecondaryAction action) => action == WeaponSecondaryAction.GroundSlam || action == WeaponSecondaryAction.Spin
        ? new[] { new InventorySkillBadge(action) } : new InventorySkillBadge[0];
    public static string RoleName(InventorySkillRole role) => role == InventorySkillRole.Innate ? "固有パッシブ"
        : role == InventorySkillRole.Common ? "共通パッシブ" : "アクティブ";
}
