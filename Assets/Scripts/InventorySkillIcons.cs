using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public enum InventorySkillRole { Innate, Common, Active }

public readonly struct InventorySkillBadge
{
    public readonly WeaponSkillId Passive;
    public readonly WeaponSecondaryAction Active;
    public readonly int Count;
    public bool IsActive => Active != WeaponSecondaryAction.None;
    public int Key => IsActive ? 1000 + (int)Active : (int)Passive;
    public InventorySkillBadge(WeaponSkillId passive, int count) { Passive = passive; Active = WeaponSecondaryAction.None; Count = count; }
    public InventorySkillBadge(WeaponSecondaryAction active) { Passive = WeaponSkillId.None; Active = active; Count = 1; }
}

// 個体の保存済みスキルの個数と図形。効果量は計算しない。
public static class InventorySkillIcons
{
    public static WeaponSecondaryAction Action(ItemData item) => item == null ? WeaponSecondaryAction.None
        : item.HasExplosiveOrb ? WeaponSecondaryAction.ExplosiveOrb : item.HasGroundSlam ? WeaponSecondaryAction.GroundSlam : item.HasSpinAttack ? WeaponSecondaryAction.Spin : WeaponSecondaryAction.None;

    public static InventorySkillBadge[] Passives(WeaponSkillLoadout skills, InventorySkillRole? role = null)
    {
        IEnumerable<WeaponSkillId> ids = role == InventorySkillRole.Innate ? new[] { skills.Innate }
            : role == InventorySkillRole.Common ? new[] { skills.CommonFirst, skills.CommonSecond }
            : new[] { skills.Innate, skills.CommonFirst, skills.CommonSecond };
        return ids.Where(id => id != WeaponSkillId.None).GroupBy(id => id)
            .Select(group => new InventorySkillBadge(group.Key, group.Count())).ToArray();
    }

    public static InventorySkillBadge[] Card(WeaponSkillLoadout skills, WeaponSecondaryAction active)
    {
        var result = new List<InventorySkillBadge>();
        if (SupportedActive(active)) result.Add(new InventorySkillBadge(active));
        result.AddRange(Passives(skills));
        return result.ToArray();
    }

    public static string Name(InventorySkillBadge badge) => badge.IsActive
        ? badge.Active == WeaponSecondaryAction.ExplosiveOrb ? "爆発球" : badge.Active == WeaponSecondaryAction.GroundSlam ? "叩きつけ" : badge.Active == WeaponSecondaryAction.Spin ? "回転斬り" : "未対応アクティブ"
        : badge.Passive == WeaponSkillId.Poison || badge.Passive == WeaponSkillId.Pierce || badge.Passive == WeaponSkillId.Reflect
            ? WeaponSkillSettings.GetDisplayName(badge.Passive) : $"未対応 ID{(int)badge.Passive}";

    public static bool SupportedActive(WeaponSecondaryAction action) => action == WeaponSecondaryAction.GroundSlam
        || action == WeaponSecondaryAction.Spin || action == WeaponSecondaryAction.ExplosiveOrb;

    public static string Description(InventorySkillBadge badge) => badge.Passive == WeaponSkillId.Poison
        || badge.Passive == WeaponSkillId.Pierce || badge.Passive == WeaponSkillId.Reflect
        ? WeaponSkillSettings.GetDescription(badge.Passive) : "このスキルの説明は表示できません。";

    public static void Draw(Rect rect, InventorySkillBadge badge)
    {
        if (Event.current.type != EventType.Repaint) return;
        Color previous = GUI.color;
        try
        {
            GUI.color = badge.IsActive ? new Color(1f, .76f, .32f) : badge.Passive == WeaponSkillId.Poison
                ? new Color(.45f, 1f, .55f) : badge.Passive == WeaponSkillId.Pierce ? new Color(.4f, .86f, 1f) : new Color(.85f, .65f, 1f);
            if (badge.IsActive && badge.Active == WeaponSecondaryAction.ExplosiveOrb)
            {
                Box(rect, .32f, .32f, .36f, .36f);
                Line(rect, .15f, .15f, .27f, .27f, .07f); Line(rect, .73f, .73f, .88f, .88f, .07f);
                Line(rect, .15f, .85f, .27f, .73f, .07f); Line(rect, .73f, .27f, .88f, .12f, .07f);
                Line(rect, .5f, .02f, .5f, .22f, .07f); Line(rect, .5f, .78f, .5f, .98f, .07f);
            }
            else if (badge.IsActive && badge.Active == WeaponSecondaryAction.GroundSlam)
            {
                Box(rect, .27f, .12f, .5f, .22f); Line(rect, .5f, .3f, .5f, .63f, .1f);
                Line(rect, .18f, .8f, .37f, .65f, .07f); Line(rect, .63f, .65f, .83f, .8f, .07f); Box(rect, .18f, .87f, .66f, .06f);
            }
            else if (badge.IsActive && badge.Active == WeaponSecondaryAction.Spin)
            {
                Line(rect, .25f, .76f, .71f, .2f, .12f); Line(rect, .19f, .58f, .43f, .79f, .07f);
                Line(rect, .16f, .34f, .26f, .17f, .07f); Line(rect, .26f, .17f, .52f, .1f, .07f);
                Line(rect, .82f, .52f, .76f, .77f, .07f); Line(rect, .76f, .77f, .52f, .87f, .07f);
                Line(rect, .52f, .87f, .65f, .65f, .06f);
            }
            else if (badge.Passive == WeaponSkillId.Poison)
            {
                for (int i = 0; i < 10; i++) Box(rect, .5f - i * .025f, .12f + i * .045f, .05f + i * .05f, .05f);
                Box(rect, .24f, .55f, .52f, .23f); Box(rect, .33f, .78f, .34f, .08f);
            }
            else if (badge.Passive == WeaponSkillId.Pierce)
            {
                Box(rect, .34f, .22f, .055f, .56f); Box(rect, .57f, .22f, .055f, .56f);
                Line(rect, .1f, .5f, .89f, .5f, .09f);
                Line(rect, .7f, .3f, .9f, .5f, .09f); Line(rect, .9f, .5f, .7f, .7f, .09f);
            }
            else if (badge.Passive == WeaponSkillId.Reflect)
            {
                Box(rect, .16f, .17f, .46f, .4f); Line(rect, .18f, .57f, .39f, .81f, .1f); Line(rect, .39f, .81f, .6f, .57f, .1f);
                Line(rect, .9f, .36f, .49f, .36f, .08f); Line(rect, .49f, .36f, .69f, .19f, .08f);
            }
            else { Line(rect, .2f, .2f, .8f, .8f, .07f); Line(rect, .8f, .2f, .2f, .8f, .07f); }
        }
        finally { GUI.color = previous; }
    }

    private static void Box(Rect a, float x, float y, float w, float h) => GUI.DrawTexture(
        new Rect(a.x + x * a.width, a.y + y * a.height, w * a.width, h * a.height), Texture2D.whiteTexture);
    private static void Line(Rect a, float x1, float y1, float x2, float y2, float thickness)
    {
        var from = new Vector2(a.x + x1 * a.width, a.y + y1 * a.height);
        var to = new Vector2(a.x + x2 * a.width, a.y + y2 * a.height);
        var previous = GUI.matrix;
        try
        {
            GUIUtility.RotateAroundPivot(Mathf.Atan2(to.y - from.y, to.x - from.x) * Mathf.Rad2Deg, from);
            GUI.DrawTexture(new Rect(from.x, from.y - thickness * a.height / 2, (to - from).magnitude, thickness * a.height), Texture2D.whiteTexture);
        }
        finally { GUI.matrix = previous; }
    }
}
