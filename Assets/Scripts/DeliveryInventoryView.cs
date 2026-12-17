using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// 納品画面の一時選択と図形のみ。保護・報酬・消費の判断は基礎APIへ渡す。
public sealed class DeliveryInventoryView
{
    private readonly HashSet<ulong> selected = new HashSet<ulong>();
    private double releasedAt = -1;
    private int armedFrame = -1;
    private bool gesture;
    public bool InputReady { get; private set; }
    public int Count => selected.Count;
    public ulong[] SelectedIds => selected.OrderBy(id => id).ToArray();
    public bool Contains(ulong id) => selected.Contains(id);
    public void Clear() => selected.Clear();
    public void SelectIds(IEnumerable<ulong> ids) { Clear(); foreach (ulong id in ids) if (id != 0) selected.Add(id); }
    public void ResetSession() { Clear(); releasedAt = -1; armedFrame = -1; gesture = false; InputReady = false; }

    public void Toggle(ulong id, bool eligible)
    {
        if (id == 0 || !eligible) { selected.Remove(id); return; }
        if (!selected.Remove(id)) selected.Add(id);
    }

    public void Reconcile(IEnumerable<ItemInstance> items, Func<ItemInstance, bool> eligible)
    {
        var allowed = new HashSet<ulong>(items.Where(item => item.IsValid && eligible(item)).Select(item => item.InstanceId));
        selected.RemoveWhere(id => !allowed.Contains(id));
    }

    public void SelectCommon(IEnumerable<ItemInstance> items, Func<ItemInstance, bool> eligible)
    {
        Clear();
        foreach (var item in items) if (item.IsValid && item.Rarity == ItemRarity.Common && eligible(item)) selected.Add(item.InstanceId);
    }

    public void AdvanceInputGate(bool held, bool focused, double now, int frame)
    {
        if (!focused) { releasedAt = -1; InputReady = false; gesture = false; return; }
        if (InputReady) return;
        if (held) { releasedAt = -1; return; }
        if (releasedAt < 0) releasedAt = now;
        if (now - releasedAt < .35d) return;
        InputReady = true; armedFrame = frame;
    }
    public void ObserveMouseDown(int frame)
    {
        gesture = InputReady && frame > armedFrame;
        if (!gesture) { releasedAt = -1; InputReady = false; }
    }
    public bool CanConfirm => InputReady && gesture;
    public void EndGesture() => gesture = false;
    public void LockConfirmation() { InputReady = false; gesture = false; releasedAt = -1; }

    public static bool InputHeld()
    {
#if ENABLE_INPUT_SYSTEM
        var mouse = Mouse.current; var keyboard = Keyboard.current;
        return mouse != null && (mouse.leftButton.isPressed || mouse.rightButton.isPressed)
            || keyboard != null && (keyboard.eKey.isPressed || keyboard.enterKey.isPressed || keyboard.numpadEnterKey.isPressed || keyboard.spaceKey.isPressed);
#else
        return Input.GetMouseButton(0) || Input.GetMouseButton(1) || Input.GetKey(KeyCode.E)
            || Input.GetKey(KeyCode.Return) || Input.GetKey(KeyCode.KeypadEnter) || Input.GetKey(KeyCode.Space);
#endif
    }

    public static string StatusText(DeliveryStatus status, int maximum = 0)
    {
        switch (status)
        {
            case DeliveryStatus.Ready: return "確定時に所持・保護・砦HPを再確認します。";
            case DeliveryStatus.Success: return "納品が完了しました。";
            case DeliveryStatus.Empty: return "納品する武器を選択してください。";
            case DeliveryStatus.TooMany: return $"1回の上限{maximum}個を超えています。選択を減らしてください。";
            case DeliveryStatus.Equipped: return "装備中の武器は納品できません。";
            case DeliveryStatus.Favorite: return "お気に入りの武器は納品できません。";
            case DeliveryStatus.NotOwned: return "所持品が変わりました。選択を確認してください。";
            case DeliveryStatus.DuplicateId: return "選択が重複しています。選び直してください。";
            case DeliveryStatus.NotCollect: return "回収時間が終了しました。";
            case DeliveryStatus.Paused: return "全員の選択待ちで納品を中断しました。";
            case DeliveryStatus.Dead: return "戦闘不能中は納品できません。";
            case DeliveryStatus.TooFar: return "砦から離れたため納品できません。";
            case DeliveryStatus.NotLooking: return "砦を向いてください。";
            case DeliveryStatus.NoFortress: return "砦を確認できません。";
            case DeliveryStatus.InvalidSettings: return "納品設定を確認できません。";
            case DeliveryStatus.InvalidSession: return "納品状態が変わりました。閉じて開き直してください。";
            case DeliveryStatus.Busy: return "納品処理を待っています。";
            default: return "納品画面を閉じました。";
        }
    }

    public static string Forecast(DeliveryPreview preview, int maximum) => !preview.CanSubmit ? StatusText(preview.Status, maximum)
        : RewardText(preview.ActualRepair, preview.Experience);

    private static string RewardText(float repair, float experience) => repair > 0
        ? $"砦を修理 +{repair:0.##} HP" + (experience > 0 ? $" ＋ 共有経験値 +{experience:0.##} EXP" : "")
        : $"共有経験値 +{experience:0.##} EXP";

    public static string ResultText(DeliveryResult result, int maximum) => result.Status != DeliveryStatus.Success
        ? StatusText(result.Status, maximum) : $"納品完了：{result.ConsumedCount}個を消費／" +
            RewardText(result.ActualRepair, result.Experience);

    public static void DrawSelection(Rect area, bool selected, bool eligible)
    {
        if (Event.current.type != EventType.Repaint) return;
        Color previous = GUI.color;
        var matrix = GUI.matrix;
        try
        {
            GUI.color = eligible ? selected ? new Color(.3f, 1f, .7f) : new Color(.65f, .7f, .75f) : new Color(.75f, .6f, .4f);
            if (!eligible)
            {
                Box(area, .12f, .4f, .76f, .55f); Box(area, .2f, .05f, .12f, .4f);
                Box(area, .68f, .05f, .12f, .4f); Box(area, .25f, .02f, .5f, .12f);
            }
            else
            {
                Box(area, 0, 0, 1, .1f); Box(area, 0, .9f, 1, .1f); Box(area, 0, 0, .1f, 1); Box(area, .9f, 0, .1f, 1);
                if (selected) { Line(area, .2f, .5f, .43f, .74f, .12f); Line(area, .43f, .74f, .84f, .25f, .12f); }
            }
        }
        finally { GUI.color = previous; GUI.matrix = matrix; }
    }

    public static void DrawReward(Rect area, bool repair)
    {
        if (Event.current.type != EventType.Repaint) return;
        Color previous = GUI.color;
        var matrix = GUI.matrix;
        try
        {
            GUI.color = repair ? new Color(.4f, 1f, .65f) : new Color(.65f, .7f, 1f);
            if (repair)
            {
                Box(area, .08f, .38f, .84f, .25f); Box(area, .38f, .08f, .25f, .84f);
            }
            else
            {
                var center = area.center;
                GUIUtility.RotateAroundPivot(45, center);
                GUI.DrawTexture(new Rect(center.x - area.width * .27f, center.y - area.height * .27f, area.width * .54f, area.height * .54f), Texture2D.whiteTexture);
            }
        }
        finally { GUI.color = previous; GUI.matrix = matrix; }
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
