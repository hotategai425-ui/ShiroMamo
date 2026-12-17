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
    private Vector2 comparisonScroll;
    private bool showInventoryEffects;
    private readonly DeliveryInventoryView deliverySelection = new DeliveryInventoryView();
    private bool deliveryMode;
    private ulong deliveryFocusId;
    private PlayerEquipment deliveryOwner;
    private ulong deliveryTicket, deliveryResultTicket, deliveryResultRequest;
    private bool clearDeliveryGuiInput, deliveryOpening;
    private string deliveryResultMessage = "";
    private ulong skillDetailId;
    private ItemInstance[] inventoryItems;
    private PlayerEquipment inventoryOwner;
    private GameObject battleRoot;
    private TMP_Text leftLabel, rightLabel, hint, crosshair, guardianLabel, deliveryHint;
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
        RefreshDeliveryState(p);
        bool visible = p != null && wm != null && wm.Phase != GamePhase.Lobby;
        if (battleRoot) battleRoot.SetActive(visible);
        if (!visible) return;
        if (deliveryHint)
        {
            deliveryHint.text = "E：武器を納品";
            deliveryHint.enabled = p.Equipment.Delivery != null && p.Equipment.Delivery.CanOpenPrompt;
        }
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
        RefreshDeliveryState(player);
        if (player == null || !player.Equipment.IsInventoryOpen) return;
        if (clearDeliveryGuiInput)
        {
            GUIUtility.hotControl = GUIUtility.keyboardControl = 0;
            clearDeliveryGuiInput = false;
        }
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

    private void RefreshDeliveryState(PlayerStats player)
    {
        var equipment = player != null ? player.Equipment : null;
        var delivery = equipment != null ? equipment.Delivery : null;
        bool ownerChanged = deliveryOwner != equipment;
        if (ownerChanged)
        {
            deliveryOwner = equipment;
            deliveryResultMessage = "";
            deliveryResultTicket = delivery != null ? delivery.LastResult.Ticket : 0;
            deliveryResultRequest = delivery != null ? delivery.LastResult.RequestId : 0;
        }
        if (delivery != null)
        {
            var result = delivery.LastResult;
            if (result.RequestId != 0 && (result.Ticket != deliveryResultTicket || result.RequestId != deliveryResultRequest))
            {
                deliveryResultTicket = result.Ticket;
                deliveryResultRequest = result.RequestId;
                deliveryResultMessage = DeliveryInventoryView.ResultText(result, delivery.MaxBatchSize);
                if (result.Status == DeliveryStatus.Success && result.Ticket == deliveryTicket) deliverySelection.Clear();
                deliverySelection.LockConfirmation();
                // 共有レベル選択で画面が直ちに閉じる場合にも、Host確定結果を残す。
                ShowMessage(deliveryResultMessage);
            }
        }
        bool open = delivery != null && delivery.IsOpen;
        ulong ticket = equipment != null ? equipment.CurrentDeliverySession.Ticket : 0;
        if (ownerChanged || deliveryMode != open || open && deliveryTicket != ticket)
        {
            deliverySelection.ResetSession();
            deliveryFocusId = 0;
            pressedInventoryId = 0;
            clearDeliveryGuiInput = true;
            skillDetailId = 0;
            skillScroll = comparisonScroll = Vector2.zero;
            if (open) deliveryResultMessage = "";
        }
        if (deliveryOpening && delivery != null && !delivery.IsOpening && !open
            && delivery.OpenStatus != DeliveryStatus.Ready && delivery.OpenStatus != DeliveryStatus.Closed)
            ShowMessage(DeliveryInventoryView.StatusText(delivery.OpenStatus, delivery.MaxBatchSize));
        deliveryOpening = delivery != null && delivery.IsOpening;
        deliveryMode = open;
        deliveryTicket = ticket;
        if (!open) return;
        var items = Enumerable.Range(0, equipment.WeaponCount).Select(equipment.GetInventoryInstance).ToArray();
        deliverySelection.Reconcile(items, item => delivery.GetEligibility(item.InstanceId) == DeliveryStatus.Ready);
        if (!items.Any(item => item.InstanceId == deliveryFocusId)) deliveryFocusId = 0;
        if (!delivery.IsPending)
            deliverySelection.AdvanceInputGate(DeliveryInventoryView.InputHeld(), Application.isFocused, Time.unscaledTimeAsDouble, Time.frameCount);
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
            InventoryLabel(new Rect(20, 12, width - 180, 40), $"{(deliveryMode ? "砦への武器納品" : "持ち物")}  {inventoryItems.Length}個", 26);
            if (GUI.Button(new Rect(width - 140, 12, 120, 40), "閉じる")) { equipment.CloseInventory(); GUIUtility.ExitGUI(); }
            DrawInventorySort(new Rect(20, 62, gridWidth, 82));
            DrawInventoryGrid(equipment, new Rect(20, 152, gridWidth, height - (deliveryMode ? 420 : 220)));
            if (deliveryMode) DrawDeliveryControls(equipment, new Rect(20, height - 260, gridWidth, 192));
            var selected = inventoryItems.FirstOrDefault(item => item.InstanceId == (deliveryMode ? deliveryFocusId : selectedInventoryId));
            bool equipmentControlsEnabled = GUI.enabled;
            try
            {
                GUI.enabled = equipmentControlsEnabled && !deliveryMode;
                DrawInventoryEquipment(equipment, selected, new Rect(rightX, 62, rightWidth, 160));
            }
            finally { GUI.enabled = equipmentControlsEnabled; }
            InventoryLabel(new Rect(rightX, 230, rightWidth - (deliveryMode ? 220 : 0), 44), selected.IsValid
                ? ItemTitle(selected) : "武器を選択してください", 24, selected.IsValid ? RarityColor(selected.Rarity) : Color.white);
            if (deliveryMode && selected.IsValid)
            {
                var eligibility = equipment.Delivery.GetEligibility(selected.InstanceId);
                string protection = eligibility == DeliveryStatus.Ready ? deliverySelection.Contains(selected.InstanceId) ? "納品対象" : "納品候補"
                    : eligibility == DeliveryStatus.Equipped ? "装備中：納品不可" : eligibility == DeliveryStatus.Favorite ? "★：納品不可" : "所持情報を確認中";
                InventoryLabel(new Rect(rightX + rightWidth - 216, 237, 216, 32), protection, 16);
            }
            bool twoHands = selected.Definition != null && selected.Definition.UsesTwoHands;
            if (selected.IsValid && !twoHands)
            {
                InventoryLabel(new Rect(rightX, 276, 100, 34), "比較先", 18);
                if (GUI.Toggle(new Rect(rightX + 100, 276, 140, 34), previewLeft, "左手", GUI.skin.button) != previewLeft)
                { previewLeft = true; comparisonScroll = Vector2.zero; GUIUtility.ExitGUI(); }
                if (GUI.Toggle(new Rect(rightX + 244, 276, 140, 34), !previewLeft, "右手", GUI.skin.button) == previewLeft)
                { previewLeft = false; comparisonScroll = Vector2.zero; GUIUtility.ExitGUI(); }
            }
            else InventoryLabel(new Rect(rightX, 276, rightWidth, 34), twoHands ? "比較先：両手（左右を置き換え）" : "個体を選ぶと性能と変更後を確認できます。", 18);
            DrawInventoryDetail(equipment, selected, new Rect(rightX, 318, rightWidth, height - 430));
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && !deliveryMode && selected.IsValid && selected.Definition != null;
            if (GUI.Button(new Rect(rightX, height - 102, 270, 42), equipment.IsFavorite(selected.InstanceId) ? "★ お気に入り解除" : "☆ お気に入り登録"))
            { equipment.SetFavorite(selected.InstanceId, !equipment.IsFavorite(selected.InstanceId)); GUIUtility.ExitGUI(); }
            if (GUI.Button(new Rect(rightX + rightWidth - 180, height - 102, 180, 42), "落とす"))
            { equipment.DropWeapon(selected.InstanceId); GUIUtility.ExitGUI(); }
            GUI.enabled = enabled;
            InventoryLabel(new Rect(20, height - 54, width - 40, 36), deliveryMode
                ? "チェック：納品対象／角印：詳細　　錠印：装備中・お気に入り等で納品不可　　装備・星変更・落とすは通常モードで操作　　Esc：閉じる（時計は継続）"
                : "枠：白灰 コモン／青 レア／紫 エピック　　装備印と★お気に入りは別　　背景＋角印：選択中　　I / Esc：閉じる（戦闘は継続）", 18);
        }
        finally { GUI.EndGroup(); }
    }

    // 文字列と可否は基礎プレビュー/結果から受け取る。ここでは報酬を計算しない。
    private void DrawDeliveryControls(PlayerEquipment equipment, Rect area)
    {
        var delivery = equipment.Delivery;
        if (delivery == null) return;
        var ids = deliverySelection.SelectedIds;
        var preview = delivery.Preview(ids);
        var fortress = Fortress.For(equipment.NetworkManager);
        string hp = fortress != null ? $"砦HP {fortress.CurrentHp:0.##} / {fortress.MaxHp:0.##}" : "砦HPを同期しています……";
        string warning = !preview.CanSubmit ? $"1回の上限 {delivery.MaxBatchSize}個。選択は自動で切り捨てません。"
            : $"選択{preview.Count}個をすべて消費。砦修理を優先し、余剰は共有EXPへ。確定時に再計算。";
        string status = string.IsNullOrEmpty(deliveryResultMessage) ? DeliveryInventoryView.StatusText(preview.Status, delivery.MaxBatchSize) : deliveryResultMessage;
        if (DrawDeliveryPanel(area, delivery.IsPending, preview.CanSubmit, preview.ActualRepair > 0, preview.Experience > 0,
            delivery.IsPending ? "ホストの確定結果を待っています。" : DeliveryInventoryView.Forecast(preview, delivery.MaxBatchSize), hp, warning, status,
            () => deliverySelection.SelectIds(delivery.GetEligibleCommonIds()), deliverySelection.Clear))
        {
            deliverySelection.LockConfirmation();
            if (!delivery.Submit(ids)) deliveryResultMessage = "受付条件が変わりました。選択と砦の状態を確認してください。";
            RefreshDeliveryState(PlayerStats.Local);
            GUIUtility.ExitGUI();
        }
    }

    private bool DrawDeliveryPanel(Rect area, bool pending, bool validPreview, bool repair, bool experience, string forecast, string fortressHp,
        string warning, string result, System.Action selectCommon, System.Action clear)
    {
        FillRect(area, new Color(.08f, .13f, .14f));
        InventoryBorder(area, new Color(.2f, .5f, .45f), 1);
        bool enabled = GUI.enabled;
        EventType rawType = Event.current.rawType;
        bool requested = false;
        var buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 18, padding = new RectOffset(4, 4, 1, 1) };
        try
        {
            GUI.enabled = enabled && !pending && deliverySelection.InputReady;
            if (GUI.Button(new Rect(area.x + 8, area.y + 6, 340, 34), "非保護コモンを一括選択", buttonStyle)) { selectCommon(); GUIUtility.ExitGUI(); }
            if (GUI.Button(new Rect(area.x + 356, area.y + 6, 116, 34), "全解除", buttonStyle)) { clear(); GUIUtility.ExitGUI(); }
            GUI.enabled = enabled;
            InventoryLabel(new Rect(area.x + 484, area.y + 6, area.width - 496, 36), $"納品対象：{deliverySelection.Count}個", 21);
            if (validPreview)
            {
                if (repair && experience)
                {
                    DeliveryInventoryView.DrawReward(new Rect(area.x + 20, area.y + 48, 28, 28), true);
                    DeliveryInventoryView.DrawReward(new Rect(area.x + 20, area.y + 78, 28, 28), false);
                }
                else DeliveryInventoryView.DrawReward(new Rect(area.x + 14, area.y + 51, 42, 42), repair);
            }
            InventoryLabel(new Rect(area.x + 66, area.y + 44, area.width - 82, 36), (pending ? "送信状態：" : "現在の見込み：") + forecast, 19);
            InventoryLabel(new Rect(area.x + 66, area.y + 80, area.width - 82, 32), fortressHp, 18);
            InventoryLabel(new Rect(area.x + 12, area.y + 113, area.width - 24, 30), warning, 16);
            var confirmRect = new Rect(area.xMax - 204, area.y + 148, 192, 36);
            GUI.enabled = enabled && !pending && validPreview && deliverySelection.Count > 0 && deliverySelection.InputReady;
            if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && confirmRect.Contains(Event.current.mousePosition))
                deliverySelection.ObserveMouseDown(Time.frameCount);
            if (GUI.Button(confirmRect, pending ? "処理中……" : "選択した武器を納品", buttonStyle) && deliverySelection.CanConfirm)
                requested = true;
            GUI.enabled = enabled;
            string status = pending ? "納品を処理中です。再送せず結果を待っています。" : !deliverySelection.InputReady
                ? "誤操作防止：クリック・E・決定キーを離して少し待ってください。" : result;
            InventoryLabel(new Rect(area.x + 12, area.y + 147, area.width - 230, 42), status, 15);
        }
        finally
        {
            GUI.enabled = enabled;
            if (rawType == EventType.MouseUp && !requested) deliverySelection.EndGesture();
        }
        return requested;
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
                var cell = new Rect((i % columns) * InventoryGridView.CellPitch + 4, (i / columns) * InventoryGridView.RowPitch + 4, 96, 124);
                bool selected = item.InstanceId == (deliveryMode ? deliveryFocusId : selectedInventoryId);
                FillRect(cell, selected ? new Color(.18f, .27f, .35f) : new Color(.105f, .12f, .15f));
                InventoryBorder(cell, RarityColor(item.Rarity), 2);
                if (selected)
                {
                    FillRect(new Rect(cell.x + 5, cell.y + 32, 12, 4), new Color(.3f, 1f, .85f));
                    FillRect(new Rect(cell.x + 5, cell.y + 32, 4, 16), new Color(.3f, 1f, .85f));
                }
                InventoryGridView.DrawIcon(new Rect(cell.x + 16, cell.y + 23, 64, 44), item.Definition);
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
                DrawCardSkills(item, new Rect(cell.x + 5, cell.y + 96, 86, 23));
                DeliveryStatus eligibility = deliveryMode && equipment.Delivery != null ? equipment.Delivery.GetEligibility(item.InstanceId) : DeliveryStatus.Ready;
                if (deliveryMode) DeliveryInventoryView.DrawSelection(new Rect(cell.x + 73, cell.y + 33, 18, 18),
                    deliverySelection.Contains(item.InstanceId), eligibility == DeliveryStatus.Ready);
                if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && cell.Contains(Event.current.mousePosition))
                    pressedInventoryId = item.InstanceId;
                if (GUI.Button(cell, new GUIContent("", ItemTitle(item)), GUIStyle.none) && pressedInventoryId == item.InstanceId)
                {
                    if (deliveryMode)
                    {
                        deliveryFocusId = item.InstanceId;
                        if (equipment.Delivery != null && !equipment.Delivery.IsPending && deliverySelection.InputReady)
                            deliverySelection.Toggle(item.InstanceId, eligibility == DeliveryStatus.Ready);
                    }
                    else selectedInventoryId = item.InstanceId;
                    pressedInventoryId = 0; RefreshSkillDetailSelection(item); GUIUtility.ExitGUI();
                }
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
        InventoryLabel(new Rect(area.x + 8, area.y, area.width - 105, 34), title, 18);
        InventoryLabel(new Rect(area.x + 78, area.y + 30, area.width - 84, 65), item.IsValid ? ItemTitle(item) : "素手", 17);
        bool enabled = GUI.enabled;
        GUI.enabled = enabled && item.IsValid;
        var unequipStyle = new GUIStyle(GUI.skin.button) { fontSize = 16, padding = new RectOffset(4, 4, 1, 1) };
        if (GUI.Button(new Rect(area.xMax - 96, area.y + 3, 90, 32), "外す", unequipStyle))
        { equipment.EquipWeapon(-1, left); GUIUtility.ExitGUI(); }
        GUI.enabled = enabled;
    }

    private void DrawCardSkills(ItemInstance item, Rect area)
    {
        var badges = InventorySkillIcons.Card(item.Skills, InventorySkillIcons.Action(item.Definition));
        int count = Mathf.Min(3, badges.Length);
        float badgeWidth = (area.width - (badges.Length > 3 ? 17 : 0)) / Mathf.Max(1, count);
        for (int i = 0; i < count; i++)
        {
            var badge = badges[i];
            var rect = new Rect(area.x + i * badgeWidth, area.y, badgeWidth - 1, area.height);
            if (badge.IsActive) InventoryBorder(rect, new Color(.8f, .55f, .2f), 1);
            InventorySkillIcons.Draw(new Rect(rect.x + 1, rect.y + 1, 18, 18), badge);
            if (badge.Count > 1) InventoryLabel(new Rect(rect.x, rect.y + 7, rect.width, 16), "×" + badge.Count, 10);
        }
        if (badges.Length > 3) InventoryLabel(new Rect(area.xMax - 18, area.y + 1, 22, 22), "+" + (badges.Length - 3), 11);
    }

    private void DrawInventoryDetail(PlayerEquipment equipment, ItemInstance selected, Rect area)
    {
        RefreshSkillDetailSelection(selected);
        float half = (area.width - 6) / 2;
        if (GUI.Toggle(new Rect(area.x, area.y, half, 38), !showInventoryEffects, "性能・技能比較", GUI.skin.button) && showInventoryEffects)
        { showInventoryEffects = false; GUIUtility.ExitGUI(); }
        if (GUI.Toggle(new Rect(area.x + half + 6, area.y, half, 38), showInventoryEffects, "効果の詳細", GUI.skin.button) && !showInventoryEffects)
        { showInventoryEffects = true; GUIUtility.ExitGUI(); }
        var viewport = new Rect(area.x, area.y + 46, area.width, area.height - 46);
        FillRect(viewport, new Color(.08f, .095f, .12f));
        if (!selected.IsValid || selected.Definition == null)
        {
            InventoryLabel(new Rect(viewport.x + 10, viewport.y + 10, viewport.width - 20, 70), selected.IsValid
                ? "個体の武器情報を同期しています……" : "左の武器を選択してください。", 20);
            return;
        }
        float width = viewport.width - 26;
        if (showInventoryEffects)
        {
            float contentHeight = DrawInventoryEffects(selected, width, false);
            skillScroll.y = Mathf.Clamp(skillScroll.y, 0, Mathf.Max(0, contentHeight - viewport.height));
            skillScroll = GUI.BeginScrollView(viewport, skillScroll, new Rect(0, 0, width, Mathf.Max(viewport.height, contentHeight)), false, true);
            try { DrawInventoryEffects(selected, width, true); }
            finally { GUI.EndScrollView(); }
            return;
        }
        if (!equipment.TryPreviewEquip(selected.InstanceId, previewLeft, out EquipmentPreview after)
            || !PreviewReady(equipment.CurrentEquipmentPreview) || !PreviewReady(after))
        {
            InventoryLabel(new Rect(viewport.x + 10, viewport.y + 10, width, 70), "装備比較を準備中です。所持情報の同期を待ってください。", 20);
            return;
        }
        var before = equipment.CurrentEquipmentPreview;
        var attack = equipment.GetComponent<PlayerAttack>();
        System.Func<ItemData, float> interval = attack != null ? attack.GetNormalAttackInterval : (System.Func<ItemData, float>)null;
        var rows = InventoryComparisonView.Rows(before, after, interval, ItemTitle);
        var skills = InventoryComparisonView.Skills(before, after);
        string transition = selected.Definition.UsesTwoHands ? "両手へ装備：現在の左右を解除。1個体で両枠を占有。"
            : before.UsesTwoHands ? (previewLeft ? "左手" : "右手") + "へ装備：両手武器を解除し、反対は素手。"
            : (previewLeft ? "左手" : "右手") + "へ装備：反対で装備中の個体なら左右交換。";
        float height = DrawInventoryComparison(width, rows, skills, transition, false);
        comparisonScroll.y = Mathf.Clamp(comparisonScroll.y, 0, Mathf.Max(0, height - viewport.height));
        comparisonScroll = GUI.BeginScrollView(viewport, comparisonScroll, new Rect(0, 0, width, Mathf.Max(viewport.height, height)), false, true);
        try { DrawInventoryComparison(width, rows, skills, transition, true); }
        finally { GUI.EndScrollView(); }
    }

    private float DrawInventoryComparison(float width, InventoryComparisonRow[] rows, InventorySkillChange[] skills, string transition, bool draw)
    {
        float y = 6;
        float transitionHeight = WrappedInventoryHeight(transition, width - 16, 17, 32);
        if (draw) InventoryLabel(new Rect(8, y, width - 16, transitionHeight), transition, 17);
        y += transitionHeight + 6;
        string[] headers = { "性能", "現在", "変更後", "増減" };
        float[] columns = { .29f, .22f, .22f, .27f };
        DrawComparisonCells(width, y, 32, headers, columns, new Color(.75f, .85f, 1f), draw);
        y += 34;
        foreach (var row in rows)
        {
            string[] values = { row.Label, row.Before, row.After, row.Delta };
            float h = ComparisonRowHeight(width, values, columns);
            DrawComparisonCells(width, y, h, values, columns, row.Same ? new Color(.6f, .65f, .7f) : Color.white, draw, evaluation: row.Evaluation);
            y += h + 2;
        }
        string note = "緑：同種で有利／赤：同種で不利／灰・＝：同値／白：中立。間隔は短い方が有利。↑↓は数値の方向です。HP合計は防具込み装備補正。通常間隔は現在速度を反映。—は占有または照会待ち。異種は優劣を付けません。";
        float noteHeight = WrappedInventoryHeight(note, width - 16, 15, 40);
        if (draw) InventoryLabel(new Rect(8, y, width - 16, noteHeight), note, 15);
        y += noteHeight + 6;
        if (draw) InventoryLabel(new Rect(8, y, width - 16, 36), "技能比較：手と役割ごとの個数", 20);
        y += 40;
        string skillNote = "技能の緑：新規・増加／赤：喪失・減少／灰・＝：共通。同じ効果でも固有と共通は別枠。アクティブの入替は得る・失うを示し、強弱の順位ではありません。両手は左に1回だけ集計。";
        float skillNoteHeight = WrappedInventoryHeight(skillNote, width - 16, 15, 32);
        if (draw) InventoryLabel(new Rect(8, y, width - 16, skillNoteHeight), skillNote, 15);
        y += skillNoteHeight + 6;
        if (skills.Length == 0)
        {
            if (draw) InventoryLabel(new Rect(8, y, width - 16, 32), "両側ともパッシブ・アクティブなし", 17);
            return y + 44;
        }
        foreach (var change in skills)
        {
            string label = change.Hand + "／" + InventoryComparisonView.RoleName(change.Role) + "\n" + InventorySkillIcons.Name(change.Badge);
            string[] values = { label, change.Before == 0 ? "—" : "×" + change.Before, change.After == 0 ? "—" : "×" + change.After, change.State + "\n" + change.Delta };
            float h = Mathf.Max(56, ComparisonRowHeight(width, values, columns, true));
            DrawComparisonCells(width, y, h, values, columns, change.Same ? new Color(.6f, .65f, .7f) : Color.white, draw, true, change.Evaluation);
            if (draw) InventorySkillIcons.Draw(new Rect(7, y + 14, 26, 26), change.Badge);
            y += h + 4;
        }
        string ending = "個数の比較です。実際の効果量は「効果の詳細」で確認してください。";
        float endingHeight = WrappedInventoryHeight(ending, width - 16, 15, 36);
        if (draw) InventoryLabel(new Rect(8, y, width - 16, endingHeight), ending, 15);
        return y + endingHeight + 8;
    }

    private float WrappedInventoryHeight(string text, float width, int size, float minimum) =>
        Mathf.Max(minimum, InventoryStyle(size).CalcHeight(new GUIContent(text), width) + 6);

    private float ComparisonRowHeight(float width, string[] values, float[] columns, bool skill = false)
    {
        float height = 32;
        for (int i = 0; i < values.Length; i++)
            height = Mathf.Max(height, WrappedInventoryHeight(values[i], (width - 8) * columns[i] - (skill && i == 0 ? 32 : 0), skill && i == 0 ? 14 : 17, 32));
        return height;
    }

    private static Color ComparisonEvaluationColor(InventoryComparisonEvaluation evaluation) => evaluation == InventoryComparisonEvaluation.Favorable
        ? new Color(.45f, .95f, .55f) : evaluation == InventoryComparisonEvaluation.Unfavorable ? new Color(1f, .45f, .4f)
        : evaluation == InventoryComparisonEvaluation.Equal ? new Color(.6f, .65f, .7f) : Color.white;

    private void DrawComparisonCells(float width, float y, float height, string[] values, float[] columns, Color color, bool draw, bool skill = false,
        InventoryComparisonEvaluation? evaluation = null)
    {
        if (!draw) return;
        FillRect(new Rect(4, y, width - 8, height), new Color(.105f, .12f, .15f));
        float x = 4;
        for (int i = 0; i < values.Length; i++)
        {
            float w = (width - 8) * columns[i];
            float inset = skill && i == 0 ? 32 : 0;
            InventoryLabel(new Rect(x + inset, y, w - inset, height), values[i], skill && i == 0 ? 14 : 17,
                i >= 2 && evaluation.HasValue ? ComparisonEvaluationColor(evaluation.Value) : color);
            x += w;
        }
    }

    private float DrawInventoryEffects(ItemInstance selected, float width, bool draw)
    {
        var definition = selected.Definition;
        WeaponSecondaryAction action = InventorySkillIcons.Action(definition);
        float y = 8;
        if (definition.IsStaff)
        {
            var attack = inventoryOwner != null ? inventoryOwner.GetComponent<PlayerAttack>() : null;
            bool equipped = inventoryOwner != null && inventoryOwner.TwoHandedWeaponInstance.InstanceId == selected.InstanceId;
            string damage = attack != null && equipped ? $"1粒の攻撃力 {attack.StaffParticleDamagePreview:0.##}" : "1粒の攻撃力は装備後に確認できます。";
            if (draw) InventoryLabel(new Rect(12, y, width - 24, 94), "通常（左クリック）：小球エフェクト\n1クリックで1回再生\n" + damage, 18);
            y += 102;
        }
        float activeHeight = action == WeaponSecondaryAction.None ? 76 : action == WeaponSecondaryAction.ExplosiveOrb ? 184 : 152;
        if (draw)
        {
            var panel = new Rect(6, y, width - 12, activeHeight);
            FillRect(panel, new Color(.17f, .135f, .09f));
            InventoryBorder(panel, new Color(.7f, .48f, .22f), 1);
            InventoryLabel(new Rect(12, y + 4, width - 24, 34), "アクティブ（右クリック）", 19);
            if (action == WeaponSecondaryAction.None) InventoryLabel(new Rect(12, y + 40, width - 24, 32), "なし", 18);
            else
            {
                var badge = new InventorySkillBadge(action);
                InventorySkillIcons.Draw(new Rect(14, y + 48, 44, 44), badge);
                InventoryLabel(new Rect(66, y + 40, width - 78, 34), InventorySkillIcons.Name(badge), 21);
                string text = action == WeaponSecondaryAction.GroundSlam
                    ? $"CD {definition.secondaryActionCooldown:0.##}秒 ／ 前方 {definition.slamAngle:0.#}度\n地上射程 {definition.slamRange:0.##}m（空中は開始高度で拡大）"
                    : action == WeaponSecondaryAction.ExplosiveOrb
                        ? $"大型球1発 ／ CD {definition.secondaryActionCooldown:0.##}秒 ／ 爆発半径 {definition.explosiveOrbRadius:0.##}m\n速度 {definition.explosiveOrbSpeed:0.##}m/s ／ 最大寿命 {definition.explosiveOrbLifetime:0.##}秒\n敵・壁・地面との接触で爆発"
                        : $"持続 {definition.spinDuration:0.##}秒 ／ CD {definition.secondaryActionCooldown:0.##}秒\n射程 {definition.spinRange:0.##}m";
                InventoryLabel(new Rect(66, y + 80, width - 78, activeHeight - 86), text, 17);
            }
        }
        y += activeHeight + 12;
        string passiveNote = "同じ効果は ×個数。説明は1個分です。固有と共通の内訳を分けて表示します。";
        float passiveNoteHeight = WrappedInventoryHeight(passiveNote, width - 16, 16, 36);
        if (draw) InventoryLabel(new Rect(8, y, width - 16, passiveNoteHeight), passiveNote, 16);
        y += passiveNoteHeight + 6;
        foreach (var role in new[] { InventorySkillRole.Innate, InventorySkillRole.Common })
        {
            if (draw) InventoryLabel(new Rect(8, y, width - 16, 36), InventoryComparisonView.RoleName(role)
                + (role == InventorySkillRole.Common ? "（" + selected.Skills.CommonCount + "枠）" : ""), 20);
            y += 40;
            var badges = InventorySkillIcons.Passives(selected.Skills, role);
            if (badges.Length == 0)
            {
                if (draw) InventoryLabel(new Rect(12, y, width - 24, 30), "なし／未設定", 17);
                y += 34;
            }
            foreach (var badge in badges)
            {
                string description = InventorySkillIcons.Description(badge);
                float descriptionHeight = InventoryStyle(17).CalcHeight(new GUIContent(description), width - 82) + 10;
                float h = Mathf.Max(84, 40 + descriptionHeight);
                if (draw)
                {
                    FillRect(new Rect(6, y, width - 12, h), new Color(.105f, .125f, .15f));
                    InventorySkillIcons.Draw(new Rect(14, y + 12, 40, 40), badge);
                    InventoryLabel(new Rect(64, y, width - 76, 36), InventorySkillIcons.Name(badge) + " ×" + badge.Count, 20);
                    InventoryLabel(new Rect(64, y + 40, width - 76, descriptionHeight), description, 17);
                }
                y += h + 6;
            }
            y += 8;
        }
        return y + 12;
    }

    private void RefreshSkillDetailSelection(ItemInstance selected)
    {
        ulong id = selected.IsValid ? selected.InstanceId : 0;
        if (skillDetailId != id) { skillDetailId = id; skillScroll = comparisonScroll = Vector2.zero; }
    }

    private void RefreshInventorySnapshot(PlayerEquipment equipment)
    {
        if (inventoryOwner != equipment)
        {
            selectedInventoryId = 0;
            inventoryScroll = skillScroll = comparisonScroll = Vector2.zero;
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

    private static bool PreviewReady(EquipmentPreview value) =>
        (value.Hands.LeftInstanceId == 0 || value.Left.IsValid && value.Left.Definition != null)
        && (value.Hands.RightInstanceId == 0 || value.Right.IsValid && value.Right.Definition != null);

    private static string Signed(float value) => value.ToString("+0.###;-0.###;0", CultureInfo.InvariantCulture);

    private static string ItemTitle(ItemInstance item) => item.Definition != null
        ? ItemName(item.Definition) + " ［" + RarityLabel(item.Rarity) + "］" : "武器情報を同期中……";

    private void InventoryLabel(Rect rect, string text, int size, Color? color = null)
    {
        var style = InventoryStyle(size);
        Color previous = GUI.color;
        try { GUI.color = color ?? Color.white; GUI.Label(rect, text, style); }
        finally { GUI.color = previous; }
    }

    private GUIStyle InventoryStyle(int size)
    {
        if (!inventoryLabelStyles.TryGetValue(size, out GUIStyle style))
        {
            style = new GUIStyle(GUI.skin.label) { fontSize = size, wordWrap = size != 10, richText = false,
                padding = size == 10 ? new RectOffset(0, 0, 0, 0) : new RectOffset(4, 4, 2, 2) };
            if (size == 10) style.alignment = TextAnchor.LowerRight;
            SetLabelColor(style, Color.white);
            inventoryLabelStyles.Add(size, style);
        }
        return style;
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
        deliveryHint = NewText("Delivery Hint");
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
        Place(deliveryHint, .5f, .5f, 0, -44, 520, 46, 24, TextAlignmentOptions.Center);
        deliveryHint.enabled = false;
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
        var staffAttack = player.GetComponent<PlayerAttack>();
        if (!leftHand && staffAttack != null && staffAttack.HasExplosiveOrb)
            return "右クリック：爆発球\n" + SecondaryActionCooldownLabel(staffAttack.SecondaryActionCooldownRemaining);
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
        if (leftHand && definition.IsStaff)
            return "左クリック：小球エフェクト（1回再生）\n" +
                (staffAttack != null ? $"1粒の攻撃力 {staffAttack.StaffParticleDamagePreview:0.##}" : "攻撃力を確認中……");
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
