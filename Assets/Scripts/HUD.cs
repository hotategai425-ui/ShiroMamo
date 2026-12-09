using System.Text;
using System.Linq;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 戦闘HUDは既存のTMP参照を使い、Full HD基準の仮配置を実行時に構築する。
// 持ち物画面は従来のOnGUI。装備・戦闘・同期の処理は既存APIに任せる。
public class HUD : MonoBehaviour
{
    [SerializeField] private TMP_Text waveText;
    [SerializeField] private TMP_Text timerText;
    [SerializeField] private TMP_Text fortressText;
    [SerializeField] private TMP_Text playerText;
    [SerializeField] private TMP_Text teamText;
    [SerializeField] private TMP_Text messageText;
    [SerializeField] private TMP_Text resultText;
    [SerializeField] private float messageDuration = 3f;

    private float messageHideTime;
    private readonly StringBuilder sb = new StringBuilder();
    private Vector2 inventoryScroll;
    private Vector2 skillScroll;
    private ulong skillDetailId;
    private ItemInstance[] inventoryItems;
    private PlayerEquipment inventoryOwner;
    private GameObject battleRoot;
    private TMP_Text leftLabel, rightLabel, hint, crosshair, guardianLabel;
    private RectTransform playerBar, fortressBar;
    private Font japaneseFont;
    private TMP_FontAsset japaneseTmpFont;
    private GUISkin japaneseInventorySkin;
    private ulong selectedInventoryId;
    private InventoryGridSort inventorySort = InventoryGridSort.Rarity;
    private InventoryGridMetric inventoryMetric;
    private bool previewLeft = true;
    private ulong pressedInventoryId;
    private readonly System.Collections.Generic.HashSet<ulong> inventoryFavorites = new System.Collections.Generic.HashSet<ulong>();
    private readonly System.Collections.Generic.Dictionary<int, GUIStyle> inventoryLabelStyles = new System.Collections.Generic.Dictionary<int, GUIStyle>();

    private void OnEnable() { GameLog.OnMessage += ShowMessage; }
    private void OnDisable() { GameLog.OnMessage -= ShowMessage; }

    private void Start()
    {
        BuildLayout();
        if (messageText) messageText.text = "";
        if (resultText) resultText.text = "";
        if (teamText) teamText.text = "";
    }

    private void Update()
    {
        var wm = WaveManager.Instance;
        var fort = Fortress.Instance;
        var p = PlayerStats.Local;
        bool visible = p != null && wm != null && wm.Phase != GamePhase.Lobby;
        if (battleRoot) battleRoot.SetActive(visible);
        if (!visible) return;
        if (guardianLabel)
        {
            guardianLabel.text = GuardianStatusLabel(p.GuardianStatus);
            guardianLabel.enabled = p.HasGuardian;
        }
        if (crosshair) crosshair.enabled = !p.IsDead && !p.Equipment.IsInventoryOpen &&
            (wm.Phase == GamePhase.Combat || wm.Phase == GamePhase.Collect);

        if (wm != null)
        {
            if (waveText)
            {
                waveText.text = wm.Phase == GamePhase.Lobby
                    ? "ロビー"
                    : $"ウェーブ {wm.CurrentWave}/{wm.TotalWaves}  ［{PhaseLabel(wm.Phase)}］";
            }
            if (timerText)
            {
                int t = Mathf.Max(0, Mathf.CeilToInt(wm.TimeRemaining));
                timerText.text = wm.Phase == GamePhase.Lobby ? "" : $"残り {t / 60:00}:{t % 60:00}" +
                    WaveClockPauseLabel(wm.IsLevelUpPaused, wm.IsCreatorClockPaused);
            }
            if (resultText)
            {
                string restart = p.IsServer ? "Rキーで再戦" : "ホストの再戦操作を待っています";
                if (wm.Phase == GamePhase.Victory) resultText.text = $"防衛成功！\n{restart}";
                else if (wm.Phase == GamePhase.Defeat) resultText.text = $"防衛失敗\n{restart}";
                else resultText.text = "";
            }
        }

        if (fort != null && fortressText)
            fortressText.text = $"砦のHP {Mathf.CeilToInt(fort.CurrentHp)}/{Mathf.CeilToInt(fort.MaxHp)}";

        if (p != null && playerText)
        {
            playerText.text = PlayerStatusLabel(p);
            if (leftLabel) leftLabel.text = WeaponLabel(p, true);
            if (rightLabel) rightLabel.text = WeaponLabel(p, false);
            if (leftLabel) leftLabel.color = WeaponColor(p.Equipment.GetWeaponInstance(true));
            if (rightLabel) rightLabel.color = WeaponColor(p.Equipment.GetWeaponInstance(false));
            if (hint) hint.text = $"I：持ち物（{p.Equipment.WeaponCount}）";
            SetBar(playerBar, p.CurrentHp, p.MaxHp);
        }
        if (fort != null) SetBar(fortressBar, fort.CurrentHp, fort.MaxHp);

        // 相棒(自分以外のプレイヤー)の状態
        if (teamText)
        {
            sb.Clear();
            foreach (var other in PlayerStats.All)
            {
                if (other == null || other == p) continue;
                sb.Append($"相棒  レベル {other.Level}\nHP {Mathf.CeilToInt(other.CurrentHp)}/{Mathf.CeilToInt(other.MaxHp)}");
                if (other.IsDead) sb.Append("  （戦闘不能）");
                sb.Append('\n');
            }
            teamText.text = sb.ToString();
        }

        if (messageText && messageText.text != "" && Time.unscaledTime > messageHideTime)
            messageText.text = "";
    }

    private void ShowMessage(string msg)
    {
        if (!messageText) return;
        messageText.text = LocalizeMessage(msg);
        messageText.color = Color.white;
        if (msg != null && (msg.StartsWith("Collected: ") || msg.StartsWith("Equipped (Right): ") || msg.StartsWith("Equipped (Left): ")))
        {
            foreach (ItemRarity rarity in System.Enum.GetValues(typeof(ItemRarity)))
                if (msg.Contains($": {rarity} ")) messageText.color = RarityColor(rarity);
        }
        messageHideTime = Time.unscaledTime + messageDuration;
    }

    private void OnGUI()
    {
        var player = PlayerStats.Local;
        if (player == null || !player.Equipment.IsInventoryOpen) return;
        if (japaneseInventorySkin == null)
        {
            japaneseInventorySkin = Instantiate(GUI.skin);
            if (japaneseFont) japaneseInventorySkin.font = japaneseFont;
            japaneseInventorySkin.label.fontSize = 20;
            japaneseInventorySkin.label.wordWrap = true;
            japaneseInventorySkin.label.fixedHeight = 0;
            japaneseInventorySkin.label.alignment = TextAnchor.MiddleLeft;
            japaneseInventorySkin.label.padding = new RectOffset(8, 8, 4, 4);
            japaneseInventorySkin.label.normal.textColor = Color.white;
            japaneseInventorySkin.button.fontSize = 20;
            japaneseInventorySkin.button.wordWrap = false;
        }
        var previousSkin = GUI.skin;
        var previousMatrix = GUI.matrix;
        var previousColor = GUI.color;
        int previousDepth = GUI.depth;
        try
        {
            GUI.skin = japaneseInventorySkin;
            GUI.color = Color.white;
            GUI.depth = -100;
            // 小さい表示でもグリッドと固定詳細を画面内へ縮小する。
            float scale = Mathf.Min(1f, Screen.width / 1800f, Screen.height / 1000f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            DrawInventory(player.Equipment, Screen.width / scale, Screen.height / scale);
        }
        finally
        {
            GUI.skin = previousSkin;
            GUI.matrix = previousMatrix;
            GUI.color = previousColor;
            GUI.depth = previousDepth;
        }
    }

    private void DrawInventory(PlayerEquipment equipment, float screenWidth, float screenHeight)
    {
        if (Event.current.type == EventType.Layout || inventoryItems == null || inventoryOwner != equipment)
            RefreshInventorySnapshot(equipment);
        float width = Mathf.Min(1760, screenWidth - 40);
        float height = Mathf.Min(960, screenHeight - 40);
        float gridWidth = Mathf.Floor(width * .57f);
        float rightX = gridWidth + 40;
        float rightWidth = width - rightX - 20;
        var window = new Rect((screenWidth - width) / 2, (screenHeight - height) / 2, width, height);
        FillRect(window, new Color(.055f, .065f, .085f, 1));
        GUI.BeginGroup(window);
        try
        {
            InventoryLabel(new Rect(20, 12, width - 180, 40), $"持ち物  {inventoryItems.Length}個", 26);
            if (GUI.Button(new Rect(width - 140, 12, 120, 40), "閉じる")) { equipment.CloseInventory(); GUIUtility.ExitGUI(); }
            DrawInventorySort(new Rect(20, 62, gridWidth, 82));
            DrawInventoryGrid(equipment, new Rect(20, 152, gridWidth, height - 220));
            var selected = inventoryItems.FirstOrDefault(item => item.InstanceId == selectedInventoryId);
            DrawInventoryEquipment(equipment, selected, new Rect(rightX, 62, rightWidth, 160));
            InventoryLabel(new Rect(rightX, 230, rightWidth, 44), selected.IsValid
                ? ItemTitle(selected) : "武器を選択してください", 24, selected.IsValid ? RarityColor(selected.Rarity) : Color.white);
            bool twoHands = selected.Definition != null && selected.Definition.UsesTwoHands;
            if (selected.IsValid && !twoHands)
            {
                InventoryLabel(new Rect(rightX, 276, 100, 34), "比較先", 18);
                if (GUI.Toggle(new Rect(rightX + 100, 276, 140, 34), previewLeft, "左手", GUI.skin.button) != previewLeft)
                { previewLeft = true; skillScroll = Vector2.zero; GUIUtility.ExitGUI(); }
                if (GUI.Toggle(new Rect(rightX + 244, 276, 140, 34), !previewLeft, "右手", GUI.skin.button) == previewLeft)
                { previewLeft = false; skillScroll = Vector2.zero; GUIUtility.ExitGUI(); }
            }
            else InventoryLabel(new Rect(rightX, 276, rightWidth, 34), twoHands ? "比較先：両手（左右を置き換え）" : "個体を選ぶと性能と変更後を確認できます。", 18);
            DrawInventoryDetail(equipment, selected, new Rect(rightX, 318, rightWidth, height - 430));
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && selected.IsValid && selected.Definition != null;
            if (GUI.Button(new Rect(rightX, height - 102, 270, 42), equipment.IsFavorite(selected.InstanceId) ? "★ お気に入り解除" : "☆ お気に入り登録"))
            { equipment.SetFavorite(selected.InstanceId, !equipment.IsFavorite(selected.InstanceId)); GUIUtility.ExitGUI(); }
            if (GUI.Button(new Rect(rightX + rightWidth - 180, height - 102, 180, 42), "落とす"))
            { equipment.DropWeapon(selected.InstanceId); GUIUtility.ExitGUI(); }
            GUI.enabled = enabled;
            InventoryLabel(new Rect(20, height - 54, width - 40, 36), "枠：白灰 コモン／青 レア／紫 エピック　　装備印と★お気に入りは別　　背景＋角印：選択中　　I / Esc：閉じる（戦闘は継続）", 18);
        }
        finally { GUI.EndGroup(); }
    }

    private void DrawInventorySort(Rect area)
    {
        string[] sorts = { "レア度", "種類", "性能", "お気に入り", "新取得", "古取得" };
        float w = (area.width - 25) / sorts.Length;
        for (int i = 0; i < sorts.Length; i++)
            if (GUI.Toggle(new Rect(area.x + i * (w + 5), area.y, w, 36), (int)inventorySort == i, sorts[i], GUI.skin.button) && (int)inventorySort != i)
            { inventorySort = (InventoryGridSort)i; inventoryScroll = Vector2.zero; inventoryItems = null; GUIUtility.ExitGUI(); }
        if (inventorySort == InventoryGridSort.Performance)
        {
            string[] metrics = { "攻撃倍率 ↓", "盾軽減率 ↓", "HP補正 ↓" };
            for (int i = 0; i < metrics.Length; i++)
                if (GUI.Toggle(new Rect(area.x + i * 180, area.y + 43, 174, 34), (int)inventoryMetric == i, metrics[i], GUI.skin.button) && (int)inventoryMetric != i)
                { inventoryMetric = (InventoryGridMetric)i; inventoryScroll = Vector2.zero; inventoryItems = null; GUIUtility.ExitGUI(); }
        }
        else InventoryLabel(new Rect(area.x, area.y + 43, area.width, 34), "同値はレア度→取得順。種類の違う武器を総合点で評価しません。", 17);
    }

    private void DrawInventoryGrid(PlayerEquipment equipment, Rect area)
    {
        FillRect(area, new Color(.08f, .095f, .12f));
        int columns = InventoryGridView.Columns(area.width);
        float contentHeight = Mathf.Max(area.height, InventoryGridView.ContentHeight(inventoryItems.Length, columns));
        inventoryScroll.y = Mathf.Clamp(inventoryScroll.y, 0, Mathf.Max(0, contentHeight - area.height));
        inventoryScroll = GUI.BeginScrollView(area, inventoryScroll, new Rect(0, 0, area.width - 22, contentHeight), false, true);
        try
        {
            EventType rawType = Event.current.rawType;
            if (rawType == EventType.MouseDown) pressedInventoryId = 0;
            ulong left = equipment.GetWeaponInstance(true).InstanceId;
            ulong right = equipment.GetWeaponInstance(false).InstanceId;
            int first = InventoryGridView.FirstVisible(inventoryScroll.y, columns);
            int last = InventoryGridView.LastVisible(inventoryScroll.y, area.height, columns, inventoryItems.Length);
            for (int i = first; i < last; i++)
            {
                var item = inventoryItems[i];
                var cell = new Rect((i % columns) * InventoryGridView.CellPitch + 4, (i / columns) * InventoryGridView.CellPitch + 4, 96, 96);
                bool selected = item.InstanceId == selectedInventoryId;
                FillRect(cell, selected ? new Color(.18f, .27f, .35f) : new Color(.105f, .12f, .15f));
                InventoryBorder(cell, RarityColor(item.Rarity), 2);
                if (selected)
                {
                    FillRect(new Rect(cell.x + 5, cell.yMax - 9, 16, 4), new Color(.3f, 1f, .85f));
                    FillRect(new Rect(cell.x + 5, cell.yMax - 21, 4, 16), new Color(.3f, 1f, .85f));
                }
                InventoryGridView.DrawIcon(new Rect(cell.x + 16, cell.y + 8, 64, 64), item.Definition);
                if (inventoryFavorites.Contains(item.InstanceId))
                    InventoryLabel(new Rect(cell.x + 67, cell.y + 1, 28, 28), "★", 22, new Color(1f, .85f, .3f));
                string hand = EquippedHandLabel(item.InstanceId, left, right);
                if (hand.Length > 0)
                {
                    FillRect(new Rect(cell.x + 4, cell.y + 3, 46, 22), new Color(.28f, .35f, .43f));
                    InventoryLabel(new Rect(cell.x + 4, cell.y + 1, 48, 26), hand, 13);
                }
                string value = inventorySort == InventoryGridSort.Performance ? MetricText(item) : InventoryGridView.KindName(item.Definition);
                InventoryLabel(new Rect(cell.x + 6, cell.y + 71, 86, 24), value, 13);
                if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && cell.Contains(Event.current.mousePosition))
                    pressedInventoryId = item.InstanceId;
                if (GUI.Button(cell, new GUIContent("", ItemTitle(item)), GUIStyle.none) && pressedInventoryId == item.InstanceId)
                { selectedInventoryId = item.InstanceId; pressedInventoryId = 0; RefreshSkillDetailSelection(item); GUIUtility.ExitGUI(); }
            }
            if (inventoryItems.Length == 0) InventoryLabel(new Rect(12, 12, area.width - 40, 60), "武器がありません。敵を倒して武器を拾いましょう。", 20);
            if (rawType == EventType.MouseUp) pressedInventoryId = 0;
        }
        finally { GUI.EndScrollView(); }
    }

    private string MetricText(ItemInstance item) => inventoryMetric == InventoryGridMetric.Hp ? "HP" + Signed(item.MaxHpBonus)
        : inventoryMetric == InventoryGridMetric.ShieldReduction ? FormatReduction(DisplayedReduction(item)) : FormatMultiplier(item.AttackMultiplier);

    private void DrawInventoryEquipment(PlayerEquipment equipment, ItemInstance selected, Rect area)
    {
        bool selectedTwo = selected.Definition != null && selected.Definition.UsesTwoHands;
        bool currentTwo = equipment.UsesTwoHandedWeapon;
        if (currentTwo) DrawInventorySlot(equipment, true, new Rect(area.x, area.y, area.width, 104), "両手");
        else
        {
            DrawInventorySlot(equipment, true, new Rect(area.x, area.y, (area.width - 10) / 2, 104), "左手");
            DrawInventorySlot(equipment, false, new Rect(area.x + (area.width + 10) / 2, area.y, (area.width - 10) / 2, 104), "右手");
        }
        bool enabled = GUI.enabled;
        GUI.enabled = enabled && selected.IsValid && selected.Definition != null;
        if (selectedTwo)
        {
            if (GUI.Button(new Rect(area.x, area.y + 112, area.width, 42), "選択中の武器を両手に装備"))
            { equipment.EquipWeapon(selected.InstanceId, true); GUIUtility.ExitGUI(); }
        }
        else
        {
            float half = (area.width - 10) / 2;
            if (GUI.Button(new Rect(area.x, area.y + 112, half, 42), "選択中 → 左手に装備"))
            { equipment.EquipWeapon(selected.InstanceId, true); GUIUtility.ExitGUI(); }
            if (GUI.Button(new Rect(area.x + half + 10, area.y + 112, half, 42), "選択中 → 右手に装備"))
            { equipment.EquipWeapon(selected.InstanceId, false); GUIUtility.ExitGUI(); }
        }
        GUI.enabled = enabled;
    }

    private void DrawInventorySlot(PlayerEquipment equipment, bool left, Rect area, string title)
    {
        var item = equipment.GetWeaponInstance(left);
        FillRect(area, new Color(.1f, .125f, .16f));
        InventoryBorder(area, item.IsValid ? RarityColor(item.Rarity) : new Color(.3f, .33f, .38f), 1);
        InventoryGridView.DrawIcon(new Rect(area.x + 8, area.y + 24, 64, 64), item.Definition);
        InventoryLabel(new Rect(area.x + 8, area.y, area.width - 105, 30), title, 18);
        InventoryLabel(new Rect(area.x + 78, area.y + 30, area.width - 84, 65), item.IsValid ? ItemTitle(item) : "素手", 17);
        bool enabled = GUI.enabled;
        GUI.enabled = enabled && item.IsValid;
        if (GUI.Button(new Rect(area.xMax - 96, area.y + 3, 90, 28), "外す"))
        { equipment.EquipWeapon(-1, left); GUIUtility.ExitGUI(); }
        GUI.enabled = enabled;
    }

    private void DrawInventoryDetail(PlayerEquipment equipment, ItemInstance selected, Rect area)
    {
        RefreshSkillDetailSelection(selected);
        string text = !selected.IsValid ? "左のアイコンを選択してください。新しく拾っても選択は移りません。"
            : selected.Definition == null ? "個体の武器情報を同期しています……"
            : BuildInventoryDetails(equipment, selected);
        FillRect(area, new Color(.08f, .095f, .12f));
        var style = new GUIStyle(GUI.skin.label) { wordWrap = true, fontSize = 18, richText = false };
        float contentWidth = area.width - 26;
        float contentHeight = Mathf.Max(area.height, style.CalcHeight(new GUIContent(text), contentWidth - 4) + 20);
        skillScroll.y = Mathf.Clamp(skillScroll.y, 0, Mathf.Max(0, contentHeight - area.height));
        skillScroll = GUI.BeginScrollView(area, skillScroll, new Rect(0, 0, contentWidth, contentHeight), false, true);
        try { GUI.Label(new Rect(4, 4, contentWidth - 4, contentHeight), text, style); }
        finally { GUI.EndScrollView(); }
    }

    private void RefreshSkillDetailSelection(ItemInstance selected)
    {
        ulong id = selected.IsValid ? selected.InstanceId : 0;
        if (skillDetailId != id) { skillDetailId = id; skillScroll = Vector2.zero; }
    }

    private void RefreshInventorySnapshot(PlayerEquipment equipment)
    {
        if (inventoryOwner != equipment)
        {
            selectedInventoryId = 0;
            inventoryScroll = skillScroll = Vector2.zero;
            skillDetailId = 0;
            inventorySort = InventoryGridSort.Rarity;
        }
        inventoryOwner = equipment;
        var items = Enumerable.Range(0, equipment.WeaponCount).Select(equipment.GetInventoryInstance).ToArray();
        inventoryFavorites.Clear();
        foreach (var item in items) if (item.IsValid && equipment.IsFavorite(item.InstanceId)) inventoryFavorites.Add(item.InstanceId);
        inventoryItems = InventoryGridView.Sort(items, inventorySort, inventoryMetric, inventoryFavorites.Contains);
        if (!inventoryItems.Any(item => item.InstanceId == selectedInventoryId)) selectedInventoryId = 0;
    }

    private string BuildInventoryDetails(PlayerEquipment equipment, ItemInstance selected)
    {
        var definition = selected.Definition;
        var text = new StringBuilder();
        text.Append(InventoryGridView.KindName(definition)).Append(definition.UsesTwoHands ? " ／ 両手占有\n" : " ／ 片手\n");
        text.Append($"攻撃倍率 {FormatMultiplier(selected.AttackMultiplier)}　盾軽減率 {FormatReduction(DisplayedReduction(selected))}　HP補正 {Signed(selected.MaxHpBonus)}\n");
        if (definition.normalAttackIntervalOverride > 0 && !float.IsInfinity(definition.normalAttackIntervalOverride))
            text.Append($"通常の基本間隔 {definition.normalAttackIntervalOverride:0.###}秒（攻撃速度補正前）\n");
        else text.Append("通常攻撃間隔：本人設定に従う\n");
        text.AppendLine(ActiveDescription(definition));
        text.AppendLine();
        if (equipment.TryPreviewEquip(selected.InstanceId, previewLeft, out EquipmentPreview after)
            && PreviewReady(equipment.CurrentEquipmentPreview) && PreviewReady(after))
        {
            var before = equipment.CurrentEquipmentPreview;
            text.Append("装備比較　現在 → 変更後（").Append(definition.UsesTwoHands ? "両手" : previewLeft ? "左手へ" : "右手へ").AppendLine("）");
            if (definition.UsesTwoHands) text.AppendLine("現在の左右装備を解除し、この1個体で両手を占有します。");
            else if (before.UsesTwoHands) text.AppendLine("両手武器を解除し、指定した手のみ装備。反対の手は素手です。");
            else text.AppendLine("反対の手で装備中の個体を指定した場合は、左右の装備を交換します。");
            text.Append($"装備HP補正合計 {Signed(before.TotalMaxHp)} → {Signed(after.TotalMaxHp)}（差 {Signed(after.TotalMaxHp - before.TotalMaxHp)}）\n");
            text.Append($"合成盾軽減率 {FormatReduction(before.DamageReductionRate)} → {FormatReduction(after.DamageReductionRate)}\n");
            text.AppendLine("合計HPは防具を含む装備補正のみ。本人の基礎HPは含みません。");
            text.AppendLine("矢印は変更前→変更後。数値の増減は異種武器の優劣ではありません。");
            AppendHandComparison(text, before, after, true);
            AppendHandComparison(text, before, after, false);
        }
        else text.AppendLine("装備比較を準備中です。所持情報の同期を待ってください。");
        text.AppendLine();
        text.AppendLine("選択個体のパッシブ（保存済みの個体情報）");
        text.Append(WeaponSkillDisplay.Build(selected.Skills));
        return text.ToString();
    }

    private static void AppendHandComparison(StringBuilder text, EquipmentPreview before, EquipmentPreview after, bool left)
    {
        text.AppendLine();
        text.AppendLine(left ? "【左手】" : "【右手】");
        text.Append(PreviewHandName(before, left)).Append(" → ").AppendLine(PreviewHandName(after, left));
        text.Append("攻撃倍率 ").Append(PreviewMultiplier(before, left)).Append(" → ").AppendLine(PreviewMultiplier(after, left));
        text.Append("HP補正 ").Append(PreviewHp(before, left)).Append(" → ").AppendLine(PreviewHp(after, left));
        text.Append("盾軽減率 ").Append(PreviewReduction(before, left)).Append(" → ").AppendLine(PreviewReduction(after, left));
        text.Append("固有技 ").Append(PreviewActive(before, left)).Append(" → ").AppendLine(PreviewActive(after, left));
        text.Append("パッシブ ").Append(PreviewSkills(before, left)).Append(" → ").AppendLine(PreviewSkills(after, left));
    }

    private static bool PreviewReady(EquipmentPreview value) =>
        (value.Hands.LeftInstanceId == 0 || value.Left.IsValid && value.Left.Definition != null)
        && (value.Hands.RightInstanceId == 0 || value.Right.IsValid && value.Right.Definition != null);

    private static string PreviewHandName(EquipmentPreview value, bool left) => !value.IsAttackHandEnabled(left)
        ? "両手武器が占有（補正は左欄に1回）" : value.IsBareHand(left) ? "素手" : ItemTitle(value.GetWeaponInstance(left));
    private static string PreviewMultiplier(EquipmentPreview value, bool left) => value.IsAttackHandEnabled(left)
        ? FormatMultiplier(value.GetAttackMultiplier(left)) : "—";
    private static string PreviewHp(EquipmentPreview value, bool left) => value.IsAttackHandEnabled(left)
        ? Signed(value.GetWeaponInstance(left).MaxHpBonus) : "—";
    private static string PreviewReduction(EquipmentPreview value, bool left) => value.IsAttackHandEnabled(left)
        ? FormatReduction(DisplayedReduction(value.GetWeaponInstance(left))) : "—";
    private static string PreviewActive(EquipmentPreview value, bool left) => value.IsAttackHandEnabled(left)
        ? ActiveName(value.GetWeaponInstance(left).Definition) : "左欄と同じ個体";
    private static string PreviewSkills(EquipmentPreview value, bool left)
    {
        if (!value.IsAttackHandEnabled(left)) return "左欄と同じ個体（加算しない）";
        var item = value.GetWeaponInstance(left);
        if (!item.IsValid) return "なし";
        // 名前と重複数は既存の表示ヘルパーから取得。性能量の独自合算はしない。
        string[] lines = WeaponSkillDisplay.Build(item.Skills).Split('\n');
        return string.Join(" / ", lines.Take(3).Select(line => line.TrimEnd('\r')));
    }

    private static string Signed(float value) => value.ToString("+0.###;-0.###;0", CultureInfo.InvariantCulture);
    private static string ActiveName(ItemData definition) => definition == null ? "なし"
        : definition.HasGroundSlam ? "叩きつけ（地上・空中）" : definition.HasSpinAttack ? "回転斬り" : "なし";
    private static string ActiveDescription(ItemData definition)
    {
        if (definition.HasGroundSlam)
            return $"固有アクティブ：{ActiveName(definition)}\nCD {definition.secondaryActionCooldown:0.##}秒 ／ 地上射程 {definition.slamRange:0.##}m ／ 前方 {definition.slamAngle:0.#}度\n空中は開始高度に応じて射程拡大。";
        if (definition.HasSpinAttack)
            return $"固有アクティブ：回転斬り\n持続 {definition.spinDuration:0.##}秒 ／ CD {definition.secondaryActionCooldown:0.##}秒 ／ 射程 {definition.spinRange:0.##}m";
        return "固有アクティブ：なし";
    }

    private static string ItemTitle(ItemInstance item) => item.Definition != null
        ? ItemName(item.Definition) + " ［" + RarityLabel(item.Rarity) + "］" : "武器情報を同期中……";

    private void InventoryLabel(Rect rect, string text, int size, Color? color = null)
    {
        if (!inventoryLabelStyles.TryGetValue(size, out GUIStyle style))
        {
            style = new GUIStyle(GUI.skin.label) { fontSize = size, wordWrap = true, richText = false, padding = new RectOffset(4, 4, 2, 2) };
            SetLabelColor(style, Color.white);
            inventoryLabelStyles.Add(size, style);
        }
        Color previous = GUI.color;
        try { GUI.color = color ?? Color.white; GUI.Label(rect, text, style); }
        finally { GUI.color = previous; }
    }

    private static void InventoryBorder(Rect rect, Color color, float thickness)
    {
        FillRect(new Rect(rect.x, rect.y, rect.width, thickness), color);
        FillRect(new Rect(rect.x, rect.yMax - thickness, rect.width, thickness), color);
        FillRect(new Rect(rect.x, rect.y, thickness, rect.height), color);
        FillRect(new Rect(rect.xMax - thickness, rect.y, thickness, rect.height), color);
    }

    private static string FormatMultiplier(float value) => "×" + value.ToString("0.###", CultureInfo.InvariantCulture);
    private static string FormatReduction(float value) => (value * 100).ToString("0.#", CultureInfo.InvariantCulture) + "%";
    private static float DisplayedReduction(ItemInstance instance) => instance.Definition != null && instance.Definition.IsShield
        ? instance.DamageReductionRate : 0f;

    private static string PlayerStatusLabel(PlayerStats player) =>
        $"レベル {player.Level}  HP {Mathf.CeilToInt(player.CurrentHp)}/{Mathf.CeilToInt(player.MaxHp)}" +
        (player.IsDead ? " （戦闘不能）" : "") +
        $"\n\n経験値 {Mathf.FloorToInt(player.Exp)}/{Mathf.CeilToInt(player.ExpToNext)}";

    private static void SetLabelColor(GUIStyle style, Color color)
    {
        style.normal.textColor = style.hover.textColor = style.active.textColor = style.focused.textColor = color;
        style.onNormal.textColor = style.onHover.textColor = style.onActive.textColor = style.onFocused.textColor = color;
    }

    private static void FillRect(Rect rect, Color color)
    {
        Color previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = previous;
    }

    private static void DrawWhiteBorder(Rect rect)
    {
        FillRect(new Rect(rect.x, rect.y, rect.width, 2), Color.white);
        FillRect(new Rect(rect.x, rect.yMax - 2, rect.width, 2), Color.white);
        FillRect(new Rect(rect.x, rect.y, 2, rect.height), Color.white);
        FillRect(new Rect(rect.xMax - 2, rect.y, 2, rect.height), Color.white);
    }

    // 仮配置は実行時のみ生成し、シーン保存値・ゲーム設定には触れない。
    private void BuildLayout()
    {
        var canvas = GetComponentInParent<Canvas>();
        if (canvas == null || playerText == null) return;
        japaneseFont = Resources.Load<Font>("Fonts/NotoSansJP");
        if (japaneseFont != null)
        {
            japaneseTmpFont = TMP_FontAsset.CreateFontAsset(japaneseFont);
            if (japaneseTmpFont != null) japaneseTmpFont.isMultiAtlasTexturesEnabled = true;
            else Debug.LogError("日本語UI用のTMPフォントを生成できませんでした。", this);
        }
        else Debug.LogError("日本語UI用フォント Fonts/NotoSansJP が見つかりません。", this);
        canvas.transform.localScale = Vector3.one;
        var scaler = canvas.GetComponent<CanvasScaler>();
        if (scaler != null)
        {
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = .5f;
        }
        battleRoot = new GameObject("Battle HUD", typeof(RectTransform));
        var root = (RectTransform)battleRoot.transform;
        root.SetParent(canvas.transform, false);
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = root.offsetMax = Vector2.zero;
        if (!teamText) teamText = NewText("Team");
        leftLabel = NewText("Left Weapon");
        rightLabel = NewText("Right Weapon");
        hint = NewText("Inventory Hint");
        crosshair = NewText("Crosshair");
        guardianLabel = NewText("Guardian Status");
        Place(waveText, .5f, 1, 0, -24, 600, 40, 28, TextAlignmentOptions.Center);
        Place(fortressText, .5f, 1, 0, -72, 600, 40, 26, TextAlignmentOptions.Center);
        // 日本語フォントの行高を確保。旧44pxでは行全体が省略される場合がある。
        if (!timerText) timerText = NewText("Timer");
        Place(timerText, 1, 1, -32, -24, 360, 80, 34, TextAlignmentOptions.TopRight);
        timerText.textWrappingMode = TextWrappingModes.NoWrap;
        timerText.overflowMode = TextOverflowModes.Overflow;
        timerText.enabled = true;
        timerText.gameObject.SetActive(true);
        Place(teamText, 0, 1, 32, -24, 480, 96, 24, TextAlignmentOptions.TopLeft);
        Place(playerText, 0, 0, 32, 144, 720, 200, 26, TextAlignmentOptions.TopLeft);
        Place(guardianLabel, 0, 0, 32, 150, 600, 40, 24, TextAlignmentOptions.TopLeft);
        Place(leftLabel, 0, 0, 32, 24, 620, 100, 26, TextAlignmentOptions.TopLeft);
        Place(rightLabel, .5f, 0, 0, 24, 620, 100, 26, TextAlignmentOptions.TopLeft);
        Place(hint, 1, 0, -32, 24, 280, 44, 24, TextAlignmentOptions.Right);
        Place(messageText, .5f, 0, 0, 300, 1000, 100, 28, TextAlignmentOptions.Center);
        Place(resultText, .5f, .5f, 0, 0, 1000, 200, 44, TextAlignmentOptions.Center);
        Place(crosshair, .5f, .5f, 0, 0, 24, 24, 24, TextAlignmentOptions.Center);
        crosshair.text = "+";
        playerBar = MakeBar("Player HP", new Vector2(0, 0), new Vector2(32, 288), 400);
        fortressBar = MakeBar("Fortress HP", new Vector2(.5f, 1), new Vector2(0, -124), 480);
        battleRoot.SetActive(false);
    }

    private static string GuardianStatusLabel(GuardianActivationStatus status)
    {
        switch (status)
        {
            case GuardianActivationStatus.Unowned: return "";
            case GuardianActivationStatus.Active: return "守護者：発動中";
            case GuardianActivationStatus.OutOfRange: return "守護者：範囲外";
            default: return "守護者：待機中";
        }
    }

    private TMP_Text NewText(string label)
    {
        var text = new GameObject(label, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI))
            .GetComponent<TextMeshProUGUI>();
        text.font = playerText.font;
        return text;
    }

    private void Place(TMP_Text text, float ax, float ay, float x, float y, float w, float h,
        float size, TextAlignmentOptions alignment)
    {
        if (!text) return;
        var rect = text.rectTransform;
        rect.SetParent(battleRoot.transform, false);
        rect.localScale = Vector3.one;
        rect.localRotation = Quaternion.identity;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(ax, ay);
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(w, h);
        text.fontSize = size;
        if (japaneseTmpFont != null) text.font = japaneseTmpFont;
        text.enableAutoSizing = false;
        text.alignment = alignment;
        text.color = Color.white;
        text.fontStyle = FontStyles.Normal;
        text.margin = Vector4.zero;
        text.overflowMode = TextOverflowModes.Ellipsis;
        text.raycastTarget = false;
        text.text = "";
    }

    private RectTransform MakeBar(string label, Vector2 anchor, Vector2 position, float width)
    {
        var background = new GameObject(label, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        var rect = (RectTransform)background.transform;
        rect.SetParent(battleRoot.transform, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
        rect.anchoredPosition = position;
        rect.sizeDelta = new Vector2(width, 12);
        background.GetComponent<Image>().color = new Color(0, 0, 0, .65f);
        background.GetComponent<Image>().raycastTarget = false;
        var fill = new GameObject("Fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        var fillRect = (RectTransform)fill.transform;
        fillRect.SetParent(rect, false);
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.offsetMin = fillRect.offsetMax = Vector2.zero;
        fill.GetComponent<Image>().color = Color.white;
        fill.GetComponent<Image>().raycastTarget = false;
        return fillRect;
    }

    private static void SetBar(RectTransform fill, float hp, float maxHp)
    {
        if (fill) fill.anchorMax = new Vector2(maxHp > 0 ? Mathf.Clamp01(hp / maxHp) : 0, 1);
    }

    private static string WeaponLabel(PlayerStats player, bool leftHand)
    {
        if (!leftHand)
        {
            var spinAttack = player.GetComponent<PlayerAttack>();
            if (spinAttack != null && spinAttack.HasSpinAttack)
                return "右クリック：回転斬り\n" + SecondaryActionCooldownLabel(spinAttack.SecondaryActionCooldownRemaining);
        }
        if (!leftHand && player.Equipment.HasGroundSlam)
        {
            var attack = player.GetComponent<PlayerAttack>();
            string label = attack != null && attack.HasAirSlam
                ? "右クリック：叩きつけ\n地上・空中に対応"
                : "右クリック：地上叩きつけ\n空中は未実装";
            return attack != null && attack.HasGroundSlam
                ? label + " ／ " + SecondaryActionCooldownLabel(attack.SecondaryActionCooldownRemaining)
                : label;
        }
        if (player.Equipment.UsesTwoHandedWeapon && !player.Equipment.IsAttackHandEnabled(leftHand))
            return "右クリック：固有スキル（未実装）";
        var instance = player.Equipment.GetWeaponInstance(leftHand);
        var definition = instance.Definition;
        string input = leftHand ? "左クリック" : "右クリック";
        if (player.Equipment.UsesTwoHandedWeapon && (!instance.IsValid || definition == null))
            return $"{input}：両手装備の情報を同期中……";
        if (!instance.IsValid || definition == null)
            return $"{input}：素手\n攻撃力 {player.GetAttack(leftHand):0.##}";
        return $"{input}：{ItemName(definition)}{(player.Equipment.UsesTwoHandedWeapon ? "（両手）" : "")} ［{RarityLabel(instance.Rarity)}］\n" +
            (definition.IsShield ? $"防御力 {FormatReduction(DisplayedReduction(instance))}"
                : $"攻撃力 {player.GetAttack(leftHand):0.##}");
    }

    private static string ItemName(ItemData item) => LocalizeWords(item.displayName);

    private static string SecondaryActionCooldownLabel(float remaining) => remaining > 0f
        ? $"あと{remaining:0.0}秒" : "CD完了";

    private static string EquippedHandLabel(ulong instanceId, ulong leftId, ulong rightId) => instanceId == 0 ? ""
        : instanceId == leftId && instanceId == rightId ? "両手"
        : instanceId == leftId ? "左手" : instanceId == rightId ? "右手" : "";

    private static Color RarityColor(ItemRarity rarity) => rarity == ItemRarity.Common
        ? Color.white : ItemData.GetRarityColor(rarity);

    private static Color WeaponColor(ItemInstance instance) => instance.IsValid
        ? RarityColor(instance.Rarity) : Color.white;

    private static string RarityLabel(ItemRarity rarity)
    {
        switch (rarity)
        {
            case ItemRarity.Rare: return "レア";
            case ItemRarity.Epic: return "エピック";
            default: return "コモン";
        }
    }

    // 表示だけを翻訳し、基礎作り担当の通知・RPC契約は変更しない。
    private static string LocalizeWords(string value) => (value ?? "")
        .Replace("Crystal Sword", "クリスタルソード").Replace("Magic Book", "魔法の本").Replace("Shield", "盾")
        .Replace("Common", "コモン").Replace("Rare", "レア").Replace("Epic", "エピック");

    private static string LocalizeMessage(string message)
    {
        string value = LocalizeWords(message);
        if (value.StartsWith("WAVE ") && value.EndsWith(" START!"))
            return "ウェーブ " + value.Substring(5, value.Length - 12) + " 開始！";
        return value.Replace("COLLECT TIME! Pick up drops", "回収時間です。落ちたアイテムを拾いましょう")
            .Replace("Collected: ", "拾得：").Replace(" (I: Inventory)", "（I：持ち物）")
            .Replace("LEVEL UP! Lv ", "レベルアップ！ レベル ")
            .Replace("You were defeated... respawning", "戦闘不能になりました。復活を待っています")
            .Replace("Equipped (Armor): ", "防具を装備：").Replace("Salvaged ", "経験値に変換：")
            .Replace("Equipped (Right): ", "右手に装備：").Replace("Equipped (Left): ", "左手に装備：")
            .Replace(" EXP)", " 経験値）").Replace(" (+", "（+");
    }

    private void OnDestroy()
    {
        if (japaneseInventorySkin) Destroy(japaneseInventorySkin);
        if (japaneseTmpFont)
        {
            foreach (var atlas in japaneseTmpFont.atlasTextures)
                if (atlas) Destroy(atlas);
            if (japaneseTmpFont.material) Destroy(japaneseTmpFont.material);
            Destroy(japaneseTmpFont);
        }
    }

    private static string WaveClockPauseLabel(bool choicePaused, bool creatorPaused) => choicePaused
        ? "\n選択待ちで停止中" : creatorPaused ? "\n制作者停止中" : "";

    private static string PhaseLabel(GamePhase phase)
    {
        switch (phase)
        {
            case GamePhase.Combat: return "戦闘";
            case GamePhase.Collect: return "回収";
            case GamePhase.Victory: return "防衛成功";
            default: return "防衛失敗";
        }
    }
}
