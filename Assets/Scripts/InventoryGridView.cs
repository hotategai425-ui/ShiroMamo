using System;
using System.Linq;
using UnityEngine;

// 表示順と図形のみ。装備投影・抽選・個体性能の計算は行わない。
public enum InventoryGridSort { Rarity, Kind, Performance, Favorite, Newest, Oldest }
public enum InventoryGridMetric { AttackMultiplier, ShieldReduction, Hp }
public enum InventoryWeaponKind { Sword, Book, Shield, Greatsword, Hammer, Unknown, Staff }

public static class InventoryGridView
{
    public const float CellPitch = 104f;
    public const float RowPitch = 132f;

    public static InventoryWeaponKind Kind(ItemData item)
    {
        if (item == null) return InventoryWeaponKind.Unknown;
        if (item.IsStaff) return InventoryWeaponKind.Staff;
        if (item.IsShield) return InventoryWeaponKind.Shield;
        if (item.attackType == WeaponAttackType.Projectile) return InventoryWeaponKind.Book;
        if (item.UsesTwoHands) return item.HasGroundSlam ? InventoryWeaponKind.Hammer : InventoryWeaponKind.Greatsword;
        return item.IsMeleeAttack ? InventoryWeaponKind.Sword : InventoryWeaponKind.Unknown;
    }

    public static string KindName(ItemData item)
    {
        switch (Kind(item))
        {
            case InventoryWeaponKind.Sword: return "剣";
            case InventoryWeaponKind.Book: return "本";
            case InventoryWeaponKind.Shield: return "盾";
            case InventoryWeaponKind.Greatsword: return "大剣";
            case InventoryWeaponKind.Hammer: return "ハンマー";
            case InventoryWeaponKind.Staff: return "杖";
            default: return "同期中／不明";
        }
    }

    public static float Metric(ItemInstance item, InventoryGridMetric metric) => metric == InventoryGridMetric.Hp ? item.MaxHpBonus
        : metric == InventoryGridMetric.ShieldReduction ? item.Definition != null && item.Definition.IsShield ? item.DamageReductionRate : 0f
        : item.AttackMultiplier;

    public static ItemInstance[] Sort(ItemInstance[] items, InventoryGridSort sort, InventoryGridMetric metric, Func<ulong, bool> favorite)
    {
        var valid = items.Where(item => item.IsValid);
        if (sort == InventoryGridSort.Newest) return valid.Reverse().ToArray();
        if (sort == InventoryGridSort.Oldest) return valid.ToArray();
        var ordered = sort == InventoryGridSort.Kind ? valid.OrderBy(item => (float)Kind(item.Definition))
            : valid.OrderByDescending(item => sort == InventoryGridSort.Performance ? Metric(item, metric)
                : sort == InventoryGridSort.Favorite ? favorite != null && favorite(item.InstanceId) ? 1f : 0f : (int)item.Rarity);
        return ordered.ThenByDescending(item => item.Rarity).ToArray();
    }

    public static int Columns(float width) => Mathf.Max(1, Mathf.FloorToInt((width - 20f) / CellPitch));
    public static float ContentHeight(int count, int columns) => Mathf.CeilToInt(count / (float)Mathf.Max(1, columns)) * RowPitch;
    public static int FirstVisible(float scroll, int columns) => Mathf.Max(0, Mathf.FloorToInt(scroll / RowPitch)) * Mathf.Max(1, columns);
    public static int LastVisible(float scroll, float height, int columns, int count) => Mathf.Min(count,
        (Mathf.Max(0, Mathf.FloorToInt((scroll + height) / RowPitch)) + 1) * Mathf.Max(1, columns));

    public static void DrawIcon(Rect area, ItemData definition)
    {
        if (Event.current.type != EventType.Repaint) return;
        Color previous = GUI.color;
        GUI.color = new Color(.9f, .92f, .96f);
        var kind = Kind(definition);
        if (kind == InventoryWeaponKind.Sword || kind == InventoryWeaponKind.Greatsword)
        {
            float blade = kind == InventoryWeaponKind.Greatsword ? .19f : .09f;
            Box(area, .5f - blade / 2, .09f, blade, .55f);
            Line(area, .32f, .67f, .68f, .67f, .065f);
            Line(area, .5f, .65f, .5f, .91f, .075f);
            Box(area, .43f, .9f, .14f, .055f);
            if (kind == InventoryWeaponKind.Greatsword) Box(area, .36f, .18f, .28f, .12f);
        }
        else if (kind == InventoryWeaponKind.Hammer)
        {
            Line(area, .5f, .28f, .5f, .92f, .09f);
            Box(area, .16f, .14f, .68f, .29f);
            Box(area, .12f, .1f, .11f, .37f);
            Box(area, .77f, .1f, .11f, .37f);
        }
        else if (kind == InventoryWeaponKind.Staff)
        {
            Line(area, .5f, .32f, .5f, .94f, .065f);
            Line(area, .28f, .15f, .5f, .04f, .06f);
            Line(area, .5f, .04f, .72f, .15f, .06f);
            Line(area, .72f, .15f, .5f, .36f, .06f);
            Line(area, .5f, .36f, .28f, .15f, .06f);
            Box(area, .44f, .14f, .12f, .12f);
            Box(area, .39f, .61f, .22f, .045f);
        }
        else if (kind == InventoryWeaponKind.Book)
        {
            Box(area, .12f, .24f, .34f, .55f);
            Box(area, .54f, .24f, .34f, .55f);
            Line(area, .5f, .19f, .5f, .88f, .05f);
            GUI.color = new Color(.15f, .18f, .24f);
            for (int i = 0; i < 3; i++) { Box(area, .19f, .36f + i * .12f, .21f, .025f); Box(area, .6f, .36f + i * .12f, .21f, .025f); }
        }
        else if (kind == InventoryWeaponKind.Shield)
        {
            Box(area, .2f, .13f, .6f, .39f);
            for (int i = 0; i < 12; i++) Box(area, .2f + .025f * i, .52f + i * .033f, .6f - .05f * i, .036f);
            GUI.color = new Color(.18f, .21f, .28f);
            Box(area, .46f, .24f, .08f, .46f);
            Box(area, .32f, .39f, .36f, .08f);
        }
        else
        {
            Line(area, .25f, .25f, .75f, .75f, .06f);
            Line(area, .75f, .25f, .25f, .75f, .06f);
        }
        GUI.color = previous;
    }

    private static void Box(Rect a, float x, float y, float w, float h) => GUI.DrawTexture(
        new Rect(a.x + x * a.width, a.y + y * a.height, w * a.width, h * a.height), Texture2D.whiteTexture);

    private static void Line(Rect a, float x1, float y1, float x2, float y2, float width)
    {
        var from = new Vector2(a.x + x1 * a.width, a.y + y1 * a.height);
        var to = new Vector2(a.x + x2 * a.width, a.y + y2 * a.height);
        Matrix4x4 previous = GUI.matrix;
        GUIUtility.RotateAroundPivot(Mathf.Atan2(to.y - from.y, to.x - from.x) * Mathf.Rad2Deg, from);
        GUI.DrawTexture(new Rect(from.x, from.y - width * a.height / 2f, (to - from).magnitude, width * a.height), Texture2D.whiteTexture);
        GUI.matrix = previous;
    }
}
