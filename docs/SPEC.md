# ShiroMamo 現行技術仕様

更新日 2026-12-16 / 版 0.58

## STAFF-01/02 両手杖（試作・検証中）

専用StaffDataは2H/Epic、isStaffによる明示識別、基本攻撃倍率1.5・HP補正0・パッシブなし。ItemDatabaseは既存の後ろへ一度だけ追加しCreatorから試用、自然drop表には未登録。原本tue.fbx/材質/shadergraph/SampleSceneは変更せず、専用StaffVisualとCore/Glow/Shine複製を使用する。

通常左はStaffParticleAttackのエフェクトを1クリック1回Spawn。元Coreの1粒×10回/.05秒Burst、Velocity曲線/寿命2秒を維持し専用複製のloopだけ解除。親を直進させず、実Core粒子位置をsimulationSpaceに従いLocal/Customから世界座標へ変換し、Hostが前位置→現在位置のSphereCast/初期Overlapで判定する。ユーザー指定によりCore子姿勢は元SampleSceneと同じidentityとし、親のLookRotation(aim)だけで視線へ合わせる。独自の110度補正は解除し、元の速度曲線/動きを保持する。YAML moveWithTransform:0は実nativeでLocalと確認済み。発光用Glow/Shineは無damage。プレイヤー等を除外し壁優先、接触粒子をdamage前に消去済みとして記録し、別Core粒子なら同じ敵にも粒子ごとに1回damage。同粒子の再hit/複数Collider重複を防ぐが、発動全体の敵単位制限は設けない。staffParticleDamageMultiplier=1の試用値、基本間隔.5秒に既存速度補正。旧5弾/20度/.4/弾速20の人工散弾設定は通常処理で使用しない。

右はWeaponSecondaryAction.ExplosiveOrb=3、大型球1発・弾速6・寿命5秒・接触半径.4m、敵/壁/床接触で爆風半径3m・通常基準×2を1回、直撃加算なし。寿命切れは消滅。これらはInspectorで変更する試遊仮値。右CD6秒は攻撃速度非連動、通常CDとは独立し移動/jump/dashを維持。既存の実装備変更/死亡などの共通CDリセットを使用する。

Hostが発射/接触/爆風を確定、爆風は同Manager生存敵を個体IDで重複除外し環境遮蔽を確認、自傷なし。会心/Guardianは発射時保存。通常は同発動の会心結果を共用、Host seed/発動ID/経過と消去粒子seed集合を同期し各端末で既存素材を再生。途中参加は現在経過から復元するが、端末ごとの粒子/物理の完全一致は保証せずHostだけでdamageを判定。共有選択停止は粒子simulationと右球の移動/寿命を停止、Creator時間停止中は既存Player武器と同様に使用可能。

PlayerAttack.Staff.csはHasExplosiveOrb/CanStartExplosiveOrb、StaffParticleDamagePreview/StaffParticleDamageMultiplier、ExplosiveOrbDamagePreview/Radius/Speed/Lifetimeを公開。共通HasSecondaryAction/CDへ統合。UIはStaffを本と別分類し、左エフェクト1回再生/発動威力と右爆発球を別表示、右の技能アイコン/役割別比較/設定由来の詳細を表示する。通常詳細の計算済み威力は選択個体が現在の杖個体と同じときだけ表示し、別個体の実値を誤用しない。検証の最終結果はHANDOFFへ記載し、実Unity/IL/RPC/GUI/別PC・Buildは別途確認する。

## EXP-ORB-COLOR-01 EXP玉の色（実装・試遊待ち）

ExpOrbの実amountはHost書込/Everyone読取NV、Spawn前pending・Spawn後Host更新。全端末のSpawn/値変更でMPB色更新、Despawn購読解除。Prefab blueThreshold30/purpleThreshold100、30未満緑/30以上100未満青/100以上紫。色・閾値はPrefab Inspector調整。同保存設定/同版で値のみ同期。共有材質/EXP量/磁石回収/一度のAddExpを維持。通常C#コンパイル/境界8確認のみ成功、Unity/通信未確認。

## WAVE-LATE-01 後半能力・報酬調整（設定済み・試遊待ち）

現W4はHP2.7/攻撃2.3/EXP2.5/速度1.2/drop1.4、W5はHP2.9/攻撃2.6/EXP4/速度1.2/drop1.4。WaveManager初期値とgameplay保存値一致。W1-3と出現・時間・必要EXP式不変。Goblin/自爆通常撃破EXPは25/40、Orc/Witch75/120。Witch弾にも生成時攻撃倍率を適用。自爆20は独立設定で不変、自爆時報酬なし。保存値と算出経路の静的確認のみ、実生成未確認。

## DELIVERY-01/02 砦納品（余剰EXP化・実装済み、試遊待ち）

PlayerEquipment.DeliveryはAwake付与のDeliveryController。EはCollectのみ、砦外接boundsへの3D距離5m近似と実砦Raycastで開設、Host ticket/設定snapshot。IsOpen/IsOpening/IsPending/CanOpenPrompt、GetEligibility/GetEligibleCommonIds/Preview/Submit/LastResult/SessionTicket/PendingRequestId公開。確定は向き再要求せずphase/距離/生存/同砦/所持・装備・favorite再検証。複数ID全検証→全削除→修理と必要な共有EXP、無効混入/重複/上限/不正レートは全拒否、ticket/requestIdで再消費防止。HP判定はbatch開始1回、回復上限まで修理し余剰を共有EXPへ回す。全品の回復量合計H・EXP合計E・実回復Rから余剰EXP=E×(H−R)/H（満HP時はE）を純規則で計算し、武器順序に依存させない。現HP/EXPレート同値では余剰HP相当がそのままEXPとなる。Reward.RepairでもExperience>0を許し、Preview/ResultのActualRepairとExperienceを併記する。Fortress.ServerRepairはHost・生存砦のみ。成功応答はEXP選択再入より先、混合報酬もEXP>0なら消費前に受給者/有限EXP増分を検証する。

Resources/Progression/DeliverySettings.assetで距離5/上限256/HP・EXP各C5R15E40を調整、開設中設定は固定snapshot・HPはlive。Inventory納品modeで本人操作/視点抑止・相棒/時計不変、Esc/閉じる/I/Creator/死亡/Collect終了/共有停止で閉じる。HUD同gridにID複数選択/保護理由/Common一括/修理十字・EXP結晶/HPと見込み・結果。納品中装備/favorite/Drop操作無効、通常mode維持。全現sourceコンパイル/局所数値のみ成功、Unity/RPC未確認。

## INVENTORY-GRID-02 スキル図形と短い比較表（実装・試遊待ち）

InventorySkillIconsはPoison/Pierce/ReflectとGroundSlam/Spinのみ表示、カード最大3種類/+n・同種×数、active金枠。詳細は固有passive/Common/activeを区別、1個分説明をWeaponSkillSettingsから取得し非線形効果を独自合算しない。比較はEquipmentPreview由来の性能/現在/変更後/差分と手・役割別技能新規/喪失/共通。2H右無効/同名別ID/定義同期待ちを区別し異種の単純優劣色なし。

PlayerAttack.GetNormalAttackInterval(ItemData)はnull素手、実serialized fallback/overrideとPlayerStats速度・振り下限を共用。Owner/Host実攻撃も同APIで性能不変。右詳細は比較/効果タブ・独立scroll、カード96×124/縦pitch132/9列で可視行描画。装備枠直下の操作と個体ID・sort/favorite維持。全製品C#コンパイルとmanaged30条件のみ確認、実GUI/RPC未確認。旧グリッド詳細の長文表示は本節で更新。

## INVENTORY-GRID-01 持ち物グリッド（実装・試遊待ち）

HUD持ち物をInventoryGridView支援のIMGUIグリッドへ変更。FHD1760x960/104px pitch・96pxセル/9列/可視行描画、5種図形/レア度枠/装備印/星/選択表示。並順はレア度初期/種類/性能（倍率・盾率・HP）/favorite/新旧、同Playerの開閉で維持。選択はInstanceId、消失時解除、新取得へ自動移動なし。右固定装備/操作とスクロール詳細、2H統合/一括装備、既存ID要求利用。

PlayerEquipment.CurrentEquipmentPreview/TryPreviewEquip(ulong,bool,out EquipmentPreview)。EquipmentProjectionの純投影を実Equip共用、2H解除/左右swap含む副作用なし。EquipmentPreview Left/Right/Hands/UsesTwoHandsと手別素手・倍率、TotalMaxHp（防具込み装備HP補正・本人base除外）/IncomingDamageMultiplier/DamageReductionRate。技能/activeは個体/定義参照し異種倍率だけで優劣を断定しない。

IsFavorite/SetFavoriteはOwner RPC・Host所持検証、Owner読取Server書込NetworkList<ulong>。将来の保護照会に使用可、今回はDrop禁止なし。正式な所持喪失時寿命は未決定、現実装はDrop時リスト削除なし・本人再取得で再表示し得る。PlayerObject単位で保存しファイル永続化なし。全C#通常コンパイル/純managed確認のみ成功、実GUI/RPC未確認。過去の比較表仕様はこの節で更新する。

## WITCH-SHOT-01 ウィッチ弾攻撃（実装・試遊待ち）

WitchAttackControllerのある敵だけ直TakeDamageを専用攻撃へ。既存target/射程15/威力10×wave/攻撃受理から5秒を維持、予告0.8秒で開始時方向固定。準備中停止・knockback優先で時計継続、死亡/Combat終了取消。WitchProjectileは上.6mの発射位置から8m/s/半径.15/寿命3秒、Host Overlap/SphereCastと最短接触で壁床消滅・敵/拾得物/他弾除外、最初の生存Player/砦1回。Player.TakeDamage(raw,source)経由で盾反射、発射元死亡後の弾も存続。Creator/共有停止で準備/弾位置/寿命凍結。専用NetworkPrefab登録、同版新試合。WitchAttackVisualへ同期Preparing/Direction/Remaining/Durationを渡す。コンパイル/数値・参照確認のみ成功、実動作/通信未確認。

## WAVE-05-BURST 現行5ウェーブと集中出現（実装・試遊待ち）

5wave、Combat120/Collect60、最終回収終了勝利・非最終報酬4回。通常間隔[3,2.8,2.5,2.2,2]、各wave2回burst数[5,8,12,16,20]、上限[30,40,50,60,60]。W1-3倍率は従来、W4-5はW3同値。敵重み/開始wave不変。開始時[30,50]/[70,90]秒と外周40度区間を各event抽選固定、安全弧との交差内へ配置。burst FIFO優先・通常込み最大2体/frame、通常期限は見送り繰越なし。6配置試行と最小中心間隔max(.5,半対角和×.6)、失敗時はframe終了。期限切れ/報酬待ち/敗北/切替/Disableで待機と未発生破棄、同Manager/Spawn済/生存を数える。

WaveManager.IsCreatorClockPaused/IsWaveClockPaused/TimeRemainingは同期状態。IsLevelUpPausedは共有選択だけ。CombatElapsed/IsCombatTimeCompleteをSpawnerが使用。Creator停止は敵行動・自爆/波時計/通常・burst生成を凍結、union時計補正で共有停止との二重計上なし。Player操作/技/CD/Time.timeScaleを変更せず、毒・被弾も既存どおり。Creatorメニュー本人抑止は維持。HUDは停止理由を表示。全C#コンパイルと局所数値/保存値確認のみ成功、実Unity/負荷/通信未確認。

## ENEMY-CROWD-01 行列改善（実装・試遊待ち）

4敵Prefab物理rootをEnemy8にしmatrix(8,8)だけOFF。Player/砦/壁床との衝突を維持。MonsterのHost移動中に同Manager生存敵の近隣分散を0.1秒更新、crowdStrength=.35/ExtraRange=.5m/UpdateInterval=.1。水平Collider寸法cacheとID安定横方向を使い速度上限不変、完全分離は強制しない。非割当環境castで壁側操舵を抑制。Suicide砦追跡も同じ操舵を使用、攻撃/準備/knockback分岐優先。MoveKnockback Sweepは敵だけ除外。近接/魔法/範囲検索はEnemy対象維持、ハンマー急降下の個別衝突処理維持。通常C#コンパイル/数値・設定確認のみ成功、Unity物理/実群衆/通信は未確認。3ウェーブ・最大40・性能/出現設定は不変。

## TWOHAND-DROP-01 自然ドロップ（設定済み・試遊待ち）

Goblin/Orc/Witch/SuicideGoblinのdropTableは剣10/本10/盾10/ハンマー1/大剣1（合計32）。武器drop成立時は片手各31.25%、両手各3.125%・合計6.25%。敵のitemDropChanceはGoblin/SuicideGoblin.15、Orc/Witch.5を維持。抽選はdrop有無→種類→個体レア度、両手Epic限定/片手既存C/R/E維持、自爆Despawn報酬なし。重みは4敵資産Inspectorで調整。GUID/保存値のみ確認、実抽選/拾得/通信は試遊待ち。

## GREATSWORD-02 回転斬り（実装・試遊待ち）

WeaponSecondaryAction.Spin=2、HasSecondaryActionで共通CD。大剣右は初hit即時・5秒固定・発動開始CD15秒/速度非連動。中心水平3m/360度/高さ差1.5/壁遮蔽、同tick同敵1回。開始保存通常基準×.3、tick一括会心再抽選、ノックバック0/パッシブなし。現在速度で.3÷倍率・最短.02、進行率更新で大量catchupなし。左右攻撃禁止、移動/jump/multijump/dash維持。死亡/実装備変更/戦闘終了取消、任意cancelなし。全体停止で持続/CD凍結、既承認CDリセット維持。

新PlayerAttack.Spin.cs、公開HasSpinAttack/HasSecondaryAction/IsSpinAttackActive/CanStartSpinAttack、SpinDuration/Range/DamagePreview/HitIntervalは発動中snapshot優先。CurrentSpinAttackは個体/攻撃ID/残秒/期間/循環位相/速度/BaseDamage/Range/BaseHitInterval。WeaponBladeは同期位相で武器のみ回転し終了復元。HUDは回転斬りと共通CD。GreatswordDataのspin*で設定、表示速度360deg/sはダメージ非影響の仮値。コンパイル/数値確認のみ成功、Unity/RPC未確認。

## GREATSWORD-01 大剣通常攻撃（実装・試遊待ち）

Resources/Weapons/GreatswordData.assetとbuki/GreatswordVisual.prefabを追加、元剣資産不変。元剣モデル1.5倍、刃元Y.3/先Y2.1/半径.09・装備scale.55、Host3m検証維持。TwoHanded/Epic/倍率2/HP0/パッシブなし、swingDuration.5/normalAttackIntervalOverride.8、既存攻撃速度補正。ItemData.GetNormalAttackInterval(fallback)はoverride無指定/不正なら従来値、Owner/Host両方へ適用。登録はHammer後の末尾・重複拒否。Creator専用、secondaryAction=Noneで右無効、回転斬り未実装。HUDは固有スキル未実装と案内。コンパイル/参照・計算確認のみ成功、Unity実動作未確認。

## TWOHAND-02 両手Epic限定・固有技CD（実装・試遊待ち）

ItemData.IsEpicOnlyWeapon/AllowsGeneratedRarityで2H新規生成をEpic限定。ItemInstance.Createの抽選はEpic設定のみ、なければ定義固定性能でEpic。非Epic overrideとCreator非Epic指定拒否。1H C/R/E維持、既存個体は書換えない。HammerDataはEpic、倍率1.5/HP0/パッシブなし。

右技CDはsecondaryActionCooldown=6秒、通常攻撃間隔/slamIntervalとは別で攻撃速度非連動。Host受理時からscaled時計、全体停止中凍結。装備中状態とOwner専用個体ID/残秒snapshotで管理。実装備変更/死亡/落下再取得/受渡/新試合でリセット。単なる技中断や保管品Dropでは返却しない。PlayerAttack.SecondaryActionCooldownDuration/SecondaryActionCooldownRemaining/IsSecondaryActionReady、Host専用ResetSecondaryActionCooldown公開。GroundSlamInterval互換名は専用CDを返す。HUDは残秒/CD完了を表示。アクティブはsecondaryAction、個体パッシブとは分離。Unity実生成・物理/通信は未確認、HANDOFF参照。

## HAMMER-VIS-01 攻撃範囲の仮輪郭（2026-12-03実装・試遊待ち）

Hostの叩きつけ確定後、攻撃ID/原点/保存方向/実射程/保存角度をEveryone単発RPCへ送信。発信元PlayerAttackごとのIDで重複拒否しSlamRangeVisual.Showへ入力。地上/空中共通、取消・途中参加で過去表示なし。原点XZをFanMapLayout.GroundHeightへ投影、橙色/0.25秒/線幅0.06m/床上0.025mの扇輪郭。弧32分割、表示射程上限なし。Colliderなし・判定/性能変更なし。遮蔽/高さを考慮した実命中敵の可視化ではない。Roslynコンパイルとガード数値確認のみ成功、実画面/通信/Buildシェーダ取得は未確認。

## HAMMER-03 空中叩きつけ（実装済み・Unity実行未確認）

2026-12-02試遊で急降下が敵接触により停止する不具合を報告。承認修正でDiving相だけOwner Rigidbodyの物理Colliderと同Manager敵Colliderを一時IgnoreCollision、水平/下降Sweepも敵除外。床/壁/味方/溜め/通常移動の接触は維持。終了/中断/死亡/Disable/Despawnと停止中取消で変更ペアだけ元の状態へ復元。新規敵も更新。Host着地判定は維持。Roslynコンパイル成功、実物理解消は試遊待ち。

ItemData/HammerData.assetのairSlamWindup=.3、airSlamFallSpeed=25、airSlamHorizontalFactor=.25。PlayerAttack.HasAirSlam/IsAirSlamActive公開、CurrentGroundSlamへAirborne/Diving/StartHeight/Range/FallSpeed/HorizontalFactor追加。空中準備終了はDivingへ遷移し、その時点では攻撃せずHostが着地確認後に解決。重力/技入力/着地とジャンプ消費の連携はPlayerController3D。HUDは空中対応の有無で右案内を分岐。コンパイルと.NET数値確認のみ成功、Unity物理/RPCは未確認。詳細はHANDOFF参照。

空中右クリックで0.3秒上下停止→25m/s急降下→床着地時に1度攻撃。水平操作通常25%、技中ジャンプ/ダッシュ不可。技の威力/CD/角度90度/ノックバックは地上共通。射程=5m+開始時の足元から地面までの高度、任意上限なし。Host受理位置で高度を測り開始時保存、向き/会心込み威力も開始時保存。床未検出なら開始しない。壁は着地扱いにしない。中断/全体停止/復帰と多段ジャンプ消費は既存仕様を保持。実装完了と実API/確認範囲は後報。地上版はユーザー試遊で動作報告あり。

## HAMMER-02 地上叩きつけ（実装済み、Unity実行未確認）

実APIはPlayerEquipment.HasGroundSlam、PlayerAttack.HasGroundSlam/CanStartGroundSlam/CurrentGroundSlam/GroundSlamDamagePreview/Range/Angle/Interval。専用GroundSlamStateを同期、開始時RollAttackDamage(true)へ専用倍率を適用して保存。右GetAttackは0のままで専用処理。Monster.TryTakeDamageに省略時1のノックバック速度倍率を追加し右技だけ2倍。通常命中/毒/時間設定は維持。HammerData.assetのsecondaryAction/slamRange/slamAngle/slamHeightTolerance/slamDamageMultiplier/slamInterval/slamWindup/slamKnockbackMultiplierで調整。新partialはPlayerAttack.HammerSlam.cs。Roslynコンパイルと.NET範囲確認のみ成功、Netcode IL生成/Unity実動作は未確認（HANDOFF参照）。

追加承認：溜め中の歩行は維持し空中移行で中断。発動時位置/開始時方向。右CDは開始時計、動作中のみ左右排他。全体停止中は凍結して再開後継続。敵中心の水平距離5m/左右45度と高さ差1.5m以内で命中候補を判定。境界値は試作用、未確認を実装検証済みとは扱わない。

2026-12-01ユーザーが試作用仮設定を承認：右クリックで前方90度・射程5m、通常攻撃2倍、基本間隔1.5秒に既存攻撃速度補正、振りかぶり0.3秒後発動、ノックバック速度2倍・時間同じ。左右攻撃の同時発動不可。向き/威力は開始時に保存、装備解除/死亡で中断。Inspector等から調整可能にする。空中版は今回は実装しない。実API/検証範囲は完了報告後に追記する。以下TWOHAND-01はこの段階の変更前の実装を示す。

## TWOHAND-01 両手装備・デカハンマー通常攻撃（実装・局所確認済み、試遊待ち）

ItemData.handedness（OneHanded=0/TwoHanded=1）とUsesTwoHandsで装備占有を指定。PlayerEquipmentはHandEquipmentStateの左右InstanceIdを単一NetworkVariableで更新。2Hは同じ1個体IDで両枠占有、手動装備で元の左右武器を持ち物に保持し解除。1Hへの手動切替では2H解除後に指定側だけ装備、反対素手。一括解除・落とすも1個体。2Hの自動装備は両手空だけ。片手武器の既存ルールを維持。

UsesTwoHandedWeapon/TwoHandedWeaponInstance/IsAttackHandEnabled(bool)公開。2H時GetWeaponInstanceは左右同個体、既存EquipWeapon/DropWeapon要求は維持。効果/モデル/WeaponBladeは一度だけ適用。今回左通常攻撃のみ有効、GetAttack(false)=0、Owner開始とHost RPCで右入力拒否。HUDは両手装備と一括操作を表示し右叩きつけを未実装と明示。

Resources/Weapons/HammerDataをItemDatabase.Awakeで末尾追加、既存index維持・重複登録拒否。自然ドロップ対象外、既存Creator一覧から生成。提供hammer.fbxは原本維持、HammerVisual.prefabで向き/握り原点/寸法を調整。通常攻撃は既存近接軌跡/複数命中/遮蔽/3m検証を流用。試作用固定Common/倍率1.5/HP0/スキルなし、swing0.3、scale0.55、bladeBaseY0.2/TipY1.4、ユーザー承認のbladeRadius0.45。基本攻撃間隔0.5を流用し既存速度補正適用。柄も太いカプセル近似。右叩きつけと空中動作は後段。検証限界はHANDOFF参照。

EQUIP-02は基礎とUIの実装・隔離検証が完了。本人攻撃力×武器倍率、盾の常時軽減、盾バッシュを現行仕様とする。実画面・実入力・通常移動同期込みの戦闘と受け渡し、別PC/Relay/ビルドは未確認。詳細な検証条件はHANDOFF.mdを参照する。

### EQUIP-02の現行HUD

持ち物は攻撃倍率・軽減率・HP列へ切替済み。個体のAttackMultiplierを×0.###、盾のDamageReductionRateを0.#%、MaxHpBonusを+0.#で表示する。非盾はDefinition.IsShieldで軽減0%として表示・ソートする。旧加算攻撃・防御APIはHUDから参照しない。新しい個体値で降順ソートし、同値時のレア度→取得順、選択ID、左右白枠、個体ID装備/ドロップ操作を維持する。

本人状態はレベル・HP・経験値を表示し、本人攻撃力と合成軽減率の行はユーザーの表示簡略化指示により外す。左右の剣・本・素手は「攻撃力」とGetAttackの計算値を小数最大2桁で表示し、倍率や「会心前」の説明を付けない。盾はその個体1枚の軽減率を「防御力 20%」のように表示し、バッシュ攻撃力は左右欄に出さない。空いている左右の手も素手と攻撃力を表示する。表示名の「防御力」は盾軽減率の呼称で、廃止したDefenseや減算防御を復活させない。本人状態欄は実行時720×200・文字26、左下(32,144)、HPバーは(32,288)。シーン保存値は変更していない。

担当のnographics隔離Host試験で合成6個体を用い、個体値表示、倍率/軽減/HPソート・選択保持、20%盾2枚の合成36%、本人12と左盾3・左剣16.2の区別、API装備/ドロップ後の選択解除・右個体保持を検証した。実画面・実クリック・物理拾得とHUDの統合・2人通信表示・ビルドは未確認。実盾登録と受け渡し通信は基礎担当が別の隔離試験で確認している。

個体差実装の基点コミットは`382e965`。過去の調査時点の未コミット情報は履歴に保管している。

開発者向けの実装・保存値・APIの参照先。読み始めは[引き継ぎ](HANDOFF.md)、遊び方とゲーム内容は[ゲーム仕様書](GAME_SPEC.md)、過去の作業と検証ログの詳細は[履歴](CHANGELOG.md)を参照する。

この文書の「実装済み」はコード・シーン・アセットで存在を確認した範囲。実操作・通信での確認状況はHANDOFF.mdに記録する。数値は現在の調整値で、最終バランスを確定したものではない。変更前に対象ファイルの最新状態と照合する。

## MULTIJUMP-01 多段ジャンプと条件付き強化解放（2026-11-26実装・局所確認済み、試遊待ち）

ユーザーが仕様共有後、HUD回数表示を不要と指定し実装承認。ウェーブ報酬の多段ジャンプ取得で本人の最大ジャンプ回数1→2、着地で回復。空中/落下中の新Space押下ごとに地上と同じ上向き初速へ置換し、既存JumpHeight強化を地上/空中へ共用。押しっぱなし連射や空中ダッシュ仕様変更はしない。試合中保持・再戦リセット。

取得済み本人だけレベルアップの「ジャンプ回数+1」候補を解放し、取得ごと最大回数+1。既存7強化/ジャンプ力は維持。ゲーム上の回数上限は設けず、整数の桁あふれ等は安全に扱う。必要能力の取得を候補側に指定し、将来別能力にも使える単純な条件構成にする。提示済みレベル3択は差し替えず、取得後の新規抽選から反映する。ホストの抽選/選択検証と本人移動/位置同期を維持する。

初期ルールは司令塔推奨案（回数表示以外）で進める：能力自体の重複不可/取得後候補除外、新安定ID・初期weight1、追加エフェクト/音なし。足場から歩いて落下したら地上1回分を消費扱いとし追加回数だけ使用可。空中で最大回数が増えたら消費済み回数を維持し増分を使用可。実際の着地なら被ダメージ等の原因に関係なく回復、壁接触/離陸直後の残存接地判定では回復しない。初期/復活は消費リセット。HUDの残数/最大数表示は作らない。選択肢の名前・効果説明だけ整合する。

境界の高さ32mは有限であり、回数無制限と組み合わせた高高度からの場外移動防止は別課題。今回勝手に回数制限や広範囲の境界変更を足さず、必要な対策は司令塔へ報告する。武器/敵/ダメージ/守護者/報酬停止処理の仕様は維持する。

## GUARDIAN-01 守護者（2026-11-26実装・局所確認済み、試遊待ち）

ユーザーが司令塔の初期案を承認。ウェーブ終了報酬で守護者を取得すると、その試合中、砦の外周から水平距離5m以内で本人の攻撃力が25%上昇する。外周は既存Fortress.Radiusを基準、条件に範囲内境界を含む。左右の素手/剣/本/盾バッシュに適用し、近接は振り開始、魔法は発射時、素手は既存の命中確定時に値を保存。範囲外への移動やHP等で既存弾/振りを再計算しない。毒は強化された攻撃を基準にするが、反射は強化しない。

取得は個人別・試合内保持し再戦リセット。同じ守護者の重複取得による効果加算はしない。取得後は本人の抽選候補から守護者を除外し、残候補が1/2件なら既存の不足提示で対応する。テスト候補の重複取得許可は維持。既存テストID1/2/3を守護者に再割当せず、新しい安定IDで実効果候補を追加する。カタログの重み調整と独立成長/停止/選択検証を維持する。

効果距離と上昇率はInspectorで調整可（初期5m/0.25）。ダメージの権威はHost。Ownerの攻撃力表示と実倍率が矛盾しない同期/公開APIを基礎担当が提示し実ファイル化。最小限の発動中/範囲外表示をUIへ追加する。具体APIは未確定。砦や本人が死亡/消滅時の安全な解除と未取得者無効を確認する。その他候補・ダメージ/敵数等のバランスは変更しない。

## WAVE-CHOICE-01 ウェーブ終了時の個人3択（実装・局所確認済み、試遊待ち）

2026-11-26ユーザーが次の初期ルールを承認。最終以外の戦闘終了直後、回収が進む前に各プレイヤーが独立したランダム3択から1つ選択。全員完了までゲームと時計を停止し、完了後に回収時間を開始する。第3波など最終戦闘後は選択しない。初期候補は効果なしのテスト3種類。選択結果は個人別に試合内保持し再戦でリセット、別ウェーブで同候補の再提示/重複取得を許可。守護者等の効果は今回未実装。

専用カタログをInspectorで編集し、有効/無効・安定ID・名前・説明・相対抽選重みを持つ。同一提示内は重複なし。候補追加/重み変更で調整でき、既存LevelUpCatalog/UpgradeStatや武器スキルへ混ぜない。3候補から異なる3択では全候補が出るため重みは並び順に影響、4候補以上なら提示されやすさにも影響することを説明する。候補不足/無効設定はフリーズを避け、有効数に応じた安全な提示/スキップ等の案を基礎が報告する。

Hostが一度だけウェーブ報酬を発行し、Owner限定提示・ticket/index照合・二重/旧要求拒否で個人取得へ記録。レベルアップと同時でも片方完了で勝手に再開しないよう停止理由を集約し、画面の優先順位とカーソル/操作禁止を整合する。既存の経験値/レベル選択/武器/波数/敵/時間数値は変更しない。選択中の切断/途中参加/死亡・最終波・再戦の境界処理は基礎が案を報告し、ユーザー判断が必要な大きな仕様は確定前に実装しない。

UIは独立WaveRewardChoiceUI（仮名）にし、既存の日本語/3ボタン/相棒待ち/誤入力0.35秒連続解放と新規押下の挙動を再利用する。既存LevelUpChoiceUIの同時表示制御だけを必要に応じ変更。基礎がデータ/APIを実ファイル化して司令塔が照合してからUIを実装する。具体APIは未確定。

## 自爆ゴブリン本体と準備演出（2026-11-25実装・局所統合確認済み）

ユーザーは司令塔の仮仕様に「プレイヤーには向かわずに砦のみに向かう」変更を加えて実装承認。通常Goblinは維持し専用敵として追加する。HP30/速度3等の基本性能と撃破報酬は通常Goblinの現在値を初期値として使う。自爆型はプレイヤーを追跡/通常攻撃せず砦のみへ直進、砦への既存攻撃距離に入ると3秒の爆発準備へ入る。

準備中は通常移動/通常攻撃を停止し、ノックバックは受け、押し戻されてもタイマーと点滅を継続。3秒後その時点の自身の位置を中心に半径3m・プレイヤーと砦へ各20の爆発。敵は対象外。同対象の複数Colliderで多重適用しない。壁で遮られた対象には当てない。対象の体積と砦の大きさを考慮した範囲判定と遮蔽で、中心距離だけで砦に届かない不整合を避ける。プレイヤーには既存盾軽減を通し、爆発は反射対象外。

準備中に撃破すれば爆発中断、通常の経験値/装備を落とす。自爆時は報酬なしで消滅。共有レベルアップ停止と制作者の敵停止ではカウント/点滅も停止。初期試遊後、通常ウェーブは第2以降へ登録。専用重み1で既存3種と合計7、約14.3%。Editor/DevelopmentのHost制作者モードからも生成可能。F2の既存権限を維持し、専用敵の安全な生成だけ追加する。

Hostのみ準備/残秒/爆発一回処理を管理。各端末・途中参加へ同期した残秒/全体秒を送り、表示のSetPreparationVisual(bool,float,float)を呼ぶ。表示側は独自カウントなし。赤は初期案、加速点滅の開始/終了周波数・色・赤割合を調整可能。現在の表示部初期値は1→4Hz、赤50%で担当の調整値。元の色/MaterialPropertyBlockを保持し解除/無効化/Despawn時復元。爆発の追加専用エフェクト/音/新モデルは今回含めない。

## BARE-02 両手素手（2026-11-24実装・局所検証済み）

序盤の操作性改善のため、左右とも空の手は対応クリックで既存素手攻撃を行う。片手武器＋逆手素手、両手素手、左右同時/交互入力を許可し、各手の既存クールダウンは独立。両手の正当な別攻撃が同じ敵へ各1回当たることは正常で、同じ手/同じ攻撃IDの再送による二重ダメージとは区別する。

既存右手素手の威力（本人攻撃力×1、既存会心）、射程3・水平正面左右45度・高さ差1.5以内・遮蔽判定・最寄り1体、基本間隔0.5秒と個人攻撃速度補正を左手にも適用。武器装備手の挙動・装備切替・開始時スキル保存・ホスト検証・Owner通知を維持。押しっぱなし連射、素手モデル/演出、素手複数命中、敵数/HP/武器倍率/ドロップ等の調整は追加しない。

左手空を除外する入力/BeginAttack/AttackRpcの3条件を除去し、右手と同じ素手経路を使用する。今回のみ基礎担当へPlayerAttack.csとHUD.csの空手表示部分を割当。HUDのレイアウト・他UI・シーン/プレハブ等は対象外。検証はコンパイルと今回の入力/左右独立/再送拒否/装備切替/可能な小規模通信だけに絞り、実操作はユーザーが確認する。

## MAP-01 扇状マップ試作（実装済み、実操作で調整中）

2026-11-24、ユーザーは司令塔の試作案を承認。初版100度の実装後、ユーザー試遊で戦いやすさと救援の見込みを確認。広げたい希望を受け現在の保存値/コード初期値は120度、半径40m。仮値であり最終バランスではない。

目的は2人が同じ前線を向き左右分担と救援を行い、複数命中・貫通等を生かすこと。平坦な扇形、現在は開き120度・半径40mを調整用仮値とし、水平原点を頂点/砦、前方を+Zにする。プレイヤー初期/復活位置は砦前方6mの左右2m（水平x=-2/+2,z=6）を初期案にし、前方を向いて開始。高さは地面と実Colliderに合わせ、地中/砦内部へ生成しない。

敵は外周の弧全体から角度を均等抽選し、固定3地点や左右偏りは今回追加しない。敵Colliderが境界に埋まらない生成余白を設け、既存散布で扇外へ出さない。出現位置はホスト決定・既存Spawn同期を維持。最近接生存プレイヤー優先→いなければ砦直進のAI、最大40体、出現間隔/ウェーブ時間/倍率、HP1000と勝敗、戦闘/スキル/ドロップ/停止/再戦の既存処理は維持する。

左右・外周・砦後方を単純な仮Colliderで閉じ、左右は密集した森の仮表示を置く。木ごとのColliderや本格装飾・ユーザー制作砦の取込みは今回対象外。現在の仮砦を使い、砦を収める頂点周辺の境界は地形・衝突の整合を優先して配置する。視点は自由で、向きを固定し続けない。

境界は歩行/ジャンプ/ダッシュ/ノックバック抜け、弾/近接/数字の遮蔽への影響、外周撃破のドロップ回収可能性を検証する。プレイヤー位置はOwner同期、敵はHost同期を維持。境界制限の新しいauthority方式やNavMesh、敵の迂回・ターゲット変更は導入しない。具体的な境界高さ/分割/生成余白や初期向き・復活向き処理は担当が現コードと照合して報告し、承認範囲を超える仕様変更は先に司令塔へ相談する。

## 1. 技術構成とゲームシーン

| 項目 | 調査時の値 |
| --- | --- |
| Unity | 6000.0.46f1 |
| 描画 | Universal Render Pipeline 17.0.4 |
| 通信 | Netcode for GameObjects 2.13.3、Unity Transport、Relay |
| サービス | Authentication 3.8.0、Multiplayer Services 1.1.8 |
| 入力 | Input System 1.14.0。GameInputに新旧入力向けの分岐がある |
| ゲーム用シーン | `Assets/Scenes/gameplay.unity` |
| ゲーム用プレハブ | `Assets/Prefab/` |
| 敵データ | `Assets/MonsterDeta/`。現状のディレクトリ名を維持して記載 |
| 武器のデモデータ | `Assets/buki/CrystalSwordData.asset` |

`NetworkManager`が接続とプレイヤー生成を行う。`Menu`に`NetworkStartUI`があり、`GameSystems`にウェーブ、敵生成、ドロップ、アイテム一覧の管理がある。砦には`Fortress`と`NetworkObject`がある。Main Cameraはシーン直下から自分のプレイヤーを追従する。

ビルド設定には`SampleScene`、`gameplay`の順で両方が有効登録されている。配布ビルドの起動先と、利用するBuild Profileの確認が必要。これは設定上の確認事項で、起動失敗を再現したという意味ではない。

PC版の制作・UIの基準はFull HD（1920×1080・16:9）。ユーザーの指定を基礎作りから共有された。ProjectSettings/ProjectSettings.assetの現在値はdefaultScreenWidth=1024、defaultScreenHeight=768、resizableWindow=0。制作基準への設定反映は未着手で、ウィンドウ／フルスクリーン等のモードも未決定。担当と残作業はHANDOFF.mdのDISPLAY-01を参照する。

## 2. 1試合の進行

現行実装は `Lobby → Combat → Collect` を5ウェーブ繰り返し、最後の回収時間の終了で`Victory`になる。砦HPが0になると`Defeat`になる。

- ホストがRelay部屋を作り、参加コードを相手に伝える。
- 相手はコードを入力して参加する。上限はホストを含め2人。ホスト1人でも開始できる。
- ホストがStart Gameを押すと第1ウェーブの戦闘が始まる。
- 各戦闘は120秒、各回収は60秒。停止を除く進行時間は約15分。
- 回収開始時に残存する敵はドロップを出さずに消える。
- 経験値と装備のドロップは戦闘中と回収中に取得できる。
- 次ウェーブの戦闘開始時に敵由来の拾い残しが消える。プレイヤーが落とした武器は残る。
- 砦の最大HPは1,000、敵が攻撃を始める際の砦半径は2.5。
- 勝敗後、ホストのRキーで全員のシーンを読み込み直す処理がある。最新機能を含めた再戦は未確認。

### ウェーブ設定

| Wave | 出現間隔・秒 | HP倍率 | 攻撃倍率 | 速度倍率 | 経験値倍率 | 装備ドロップ率倍率 |
| --- | --- | --- | --- | --- | --- | --- |
| 1 | 3 | 1 | 1 | 1 | 1 | 1 |
| 2 | 2.8 | 1.6 | 1.4 | 1.1 | 1.3 | 1.2 |
| 3 | 2.5 | 2.5 | 2 | 1.2 | 1.6 | 1.4 |
| 4 | 2.2 | 2.7 | 2.3 | 1.2 | 2.5 | 1.4 |
| 5 | 2 | 2.9 | 2.6 | 1.2 | 4 | 1.4 |

通常はFanMapLayout外周全体、大量出現は固定40度区間。上限はwave順30/40/50/60/60。人数別の敵数/HP補正はない。

## 3. 操作と攻撃

| 操作 | 現行の動作 |
| --- | --- |
| WASD・矢印キー | 視点の左右方向を基準に移動 |
| マウス移動 | 一人称の視点操作 |
| Space | 接地中にジャンプ |
| 左右どちらかのShift | 移動キーの入力方向へ水平ブリンク |
| 左クリック | 左手の武器攻撃。空なら素手攻撃 |
| 右クリック | 右手の攻撃。武器がなければ素手攻撃 |
| I | 持ち物画面の開閉 |
| Esc・画面のClose | 持ち物画面を閉じる |
| R | 勝敗後にホストが再戦 |

クリックと手の左右を揃えることはユーザーの決定。現行コードは押した瞬間に1回攻撃を要求する。押しっぱなしの自動連打は行わない。

攻撃は戦闘中かつ生存中に可能。自分の入力をホストへ送り、ホストが攻撃可能状態と左右それぞれのクールダウンを判定する。武器の攻撃方式に応じて近接と球の発射を分岐する。近接武器の再使用間隔は各手0.5秒と武器の振り時間の長い方。魔法と素手は各手0.5秒。空振りでもクールダウンが発生する。

装備した剣はクリック直後に本人の端末で振り始め、カプセル形の刃と前回・今回のワールド姿勢からホストが接触を調べる。姿勢間の位置と回転を補間し、高さを含む刃の軌跡で検出する。壁への接触やプレイヤーから接触地点までの遮蔽物でダメージを遮断する。剣と盾バッシュは一振りで触れた複数の敵へ減衰なし100%ダメージと既存ノックバックを与える。同じ敵には一振り1回まで。

ホストは攻撃ID、装備した個体番号、有効期限、姿勢と進行度の妥当性、握りと刃の両端の受付範囲を確認する。Attack Rangeの3は剣の姿勢受付範囲で、実際の命中範囲は刃の形と振り動作に従う。装備変更、持ち物画面、死亡などでは本人の振りを中断し、Cancel要求でホスト側の攻撃も終了する。素手は水平射程3・正面左右45度の距離判定に、敵の中心との高さの差1.5以内と遮蔽確認を加えている。魔法の球は上下を含む視点方向へ発射する。

### 剣の動作と判定データ

WeaponBladeがPCの振りと表示、MeleeHitResolverが入力方式に依存しない刃の姿勢間の接触検出、PlayerAttackがホストでの検証とダメージ確定を担当する。

CrystalSwordDataの調整用デモ値は、ローカル刃元(0, 0.2, 0)、刃先(0, 1.4, 0)、半径0.06、縮尺0.55、振り時間0.3秒。判定の有効区間は振りの進行度20〜70%。これらは担当が置いた初期値で、ユーザーによる固定値の指定ではない。

以前の自動攻撃は現行の手動攻撃へ置き換わっている。以前の「近づくと倒せた」という試遊報告を、最新のクリック攻撃の確認結果として扱わない。

### 敵への命中時のノックバック

ユーザーは命中したことを分かりやすくするため、ノックバックの追加を指示した。現行実装では、近接命中で生き残った敵をプレイヤーから敵へ向かう水平方向へ、魔法命中では球の進行方向を水平面へ投影した方向へ押し戻す。球が真上・真下へ進む場合は、敵の後方への水平押し戻しを使う。

ホストが敵のRigidbody速度を制御し、既存NetworkTransformで同期する。ノックバック中は追跡・攻撃を一時停止し、線形に減速してからAIを再開する。上下速度と重力は継続する。連続被弾では最後の攻撃方向へ変更して時間を更新し、速度を加算しない。壁や砦などの進路を遮る面の手前0.05mで停止する。致死ダメージでは死亡・ドロップ・消滅を優先する。

敵3種のMonsterDataにKnockback SpeedとKnockback Durationを追加し、担当が置いた調整用初期値は全種8m/s・0.2秒。各敵アセットのInspectorで調整でき、どちらかを0にすると無効となる。実行中に0にした場合も継続中のノックバックを終了する。方向を省略したTakeDamage呼び出しは、従来のダメージ処理だけを行う。

### ジャンプとブリンク

ユーザーはSpaceでジャンプ、Shiftでブリンク、ブリンク方向は入力中の移動キーの方向と指定した。その後、VALORANTのジェットのように経路上を短時間で高速移動する形への改善を指示した。本書ではこの現行方式をダッシュとも呼ぶ。ジャンプの高さ、ブリンク距離、基本ステータスはInspectorで調整できるようにすることもユーザーの指定。

現行実装では、ジャンプは接地中に可能で、空中の追加ジャンプを許可しない。ブリンクはShiftを押した瞬間に開始し、視点の左右方向を基準とした移動キーの方向へ高速移動する。開始時の方向を終了まで維持する。移動キーが無入力の場合は発動せず、斜め方向も設定距離は同じ。空中でも使用でき、上下速度と重力は継続する。

ブリンクは開始時と各物理更新で本体と子のコライダーを含めて進路を調べ、進行を遮る壁や砦などの手前0.05mで停止する。進路に平行な床の接触は除き、トリガーは通過する。死亡中と持ち物画面中のジャンプ・ブリンク入力は破棄し、進行中のダッシュも中断する。移動処理にはフェーズ制限がなく、現行ではロビーと勝敗後も移動・ジャンプ・ブリンクの入力処理が動く。これを今後の固定仕様とするかは未決定。

| PlayerStatsの調整項目 | 現在の初期値 | 決定の根拠 |
| --- | --- | --- |
| Jump Height | 1.5m | 基礎作り担当が置いた調整用初期値 |
| Blink Distance | 4m | 基礎作り担当が置いた調整用初期値 |
| Blink Duration | 0.15秒 | 基礎作り担当が置いた調整用初期値 |
| Blink Cooldown | 1.5秒 | 基礎作り担当が置いた調整用初期値 |

初期値、空中ブリンク、障害物停止の余白は現行実装の記録。ユーザーが数値や詳細挙動まで承認したものとして扱わない。HP・攻撃・移動速度とレベル成長量も、PlayerプレハブのPlayerStatsで調整できる。ジャンプとブリンクは本人の端末で判定する。ダッシュは距離÷移動時間から速度を計算し、Rigidbody.linearVelocityで複数の物理ステップを通って進む。位置は通常のClientNetworkTransformで同期し、終了後は通常移動へ戻る。摩擦や衝突により設定距離と実移動距離には差が生じる。Blink Durationの実行時下限は0.02秒。

## 4. 成長と死亡

以下はPlayerプレハブの設定とPlayerStatsの計算式に基づく。

| 能力 | Lv1 | レベルが1上がるごとの増加 |
| --- | --- | --- |
| 最大HP | 100 | 15 |
| 基礎攻撃力 | 12 | 2 |
| 移動速度 | 6 | 0.1 |

- 次のレベルまでの必要経験値は `30 × 1.4^(現在レベル - 1)`。
- 共有レベルアップ時に生存者のHPは全回復する。戦闘不能者を復活させない。
- 本人攻撃力AttackPowerは基礎12＋レベル補正＋個人の攻撃強化。各手の会心前ダメージGetAttackは本人攻撃力×その手の個体倍率。素手は1倍。武器の加算攻撃力は廃止。
- 最大HPへ装備中の左右のHP補正と個人強化を加算する。所持しているだけの武器のHP・盾軽減は無効。本人の防御力と自動防御成長は廃止。
- 被ダメージは `敵の攻撃力 × (1 - 左盾の軽減率) × (1 - 右盾の軽減率)`。盾以外は軽減0。合成軽減率は1から左右の残ダメージ率の積を引く。20%盾2枚で36%軽減、100ダメージは64。防御減算と最低1ダメージは使わず、0.5ダメージへ20%なら0.4。
- HPが0になると死亡し、3秒後に初期位置へ戻って全回復する。死亡中は移動・攻撃・ドロップ取得ができない。
- 経験値とレベルはチーム共有。持ち物と選択した強化は個人別。永続セーブは現行の調査対象コードにない。

### 共有経験値と各自の3択強化

ホストの試合単位TeamProgressionへ経験値を一度加算し、共有Lv・Exp・選択停止状態を各PlayerStatsへ同じスナップショットで同期する。既存の自動成長は維持する。各レベルアップで各自に重複しない能力種類の3択を提示し、個人の強化値へ適用する。提示した能力と量はスナップショットで固定し、本人のticketと選択番号だけをホストで検証する。古い・二重・範囲外・非所有者の要求は拒否する。

各端末のTime.timeScaleを0にし、全員の全選択が終わるまで待つ。NPC・弾・復活待ち、回収・出現と操作要求も停止し、通信と選択UIは続く。WaveManagerはNetworkTime上の停止時間を補正して時計を保持する。攻撃の待ち時間と受付期限はscaled Time.timeAsDouble基準とする。選択後はTime.timeScaleを1へ戻す。

複数レベル分は順に提示する。死亡中も選択でき、切断者を待ち対象から除外する。途中参加者は共有進捗へ合流し、過去のLv2以降の分を自分で選ぶ。再戦で進捗と個人強化を初期化する。会心率100%の候補は以降除外し、無効なカタログでは有効候補だけを最大3件提示、全候補無効ならログを出してその回をスキップする。これらの境界条件は担当の実装判断。

| 強化 | 標準カタログの仮値 |
| --- | --- |
| 攻撃 | +2 |
| 最大HP | +15 |
| 会心率 | +0.05（5ポイント） |
| 会心倍率 | +0.25 |
| 攻撃速度係数 | +0.1 |
| 移動速度 | +0.5m/s |
| ジャンプ高さ | +0.25m |

会心率の基礎は0、倍率1.5、攻撃速度係数1。ホストが剣・盾バッシュ・素手・本の会心を判定する。攻撃速度は再使用間隔と近接の振り時間に適用し、振り下限0.1秒、その他間隔下限0.02秒。生存中の最大HP選択では増加分のHPも補充する。防御候補ID3を削除し、UpgradeStatの旧値2は欠番にして他のIDを維持する。標準候補は7種類。個人防御の保持・同期・適用は廃止。

カタログは`Assets/Resources/Progression/LevelUpCatalog.asset`。安定ID・表示名・能力種類・量・重みをInspectorで編集する。PlayerStatsのLevel Up Catalogを指定しなければ標準Resourcesを使う。項目追加と並べ替えは安定IDで扱うが、新しい効果種類はUpgradeStat・PlayerUpgradeBonusesとPlayerStats.Progressionの適用・計算を追加する。

公開APIはIsTeamLevelUpPaused、CurrentLevelUpOffer、PendingLevelUps、UpgradeBonuses、UpgradeCatalog、ChooseLevelUp(ulong ticket, int index)、CriticalChance、CriticalMultiplier、AttackSpeedMultiplier、GetAttackDamage(bool)、GetSwingDuration(ItemData)、GetAttackInterval(float, ItemData)。既存Level・Exp・ExpToNextは互換名を維持。LevelUpChoiceUIは独立画面で選択・相棒待ちを表示し、閉じる操作はない。HUDは既存APIから共有Lv/Expを表示するが、個人強化詳細の追加表示は未対応。

### 選択入力の持越し防止（UI-07）

LevelUpChoiceUIは新ticket・表示再開・フォーカス復帰で入力ゲートとGUIの押下・キーフォーカスをリセットする。左右マウスとReturn/KeypadEnter/Spaceをすべて離した状態が連続inputQuietSeconds（初期0.35秒、下限0.1秒）続くまで選択を無効にし、押せば待ち直す。Time.unscaledTimeAsDoubleを使い全体停止中も解除する。解除フレームより後の新しい左MouseDownまたは決定KeyDownを現在ticketへ対応付け、GUI.Button成立と合わせて1回だけChooseLevelUpを送る。古いMouseUp・前ticketの入力・二重送信は拒否する。相棒待ち・無効offerでは受付しない。カーソル位置と基礎RPCは変更しない。新旧InputSystemの分岐は同ファイル内。

隔離nographicsの内部メソッド・合成GUIイベントによる29項目と実選択RPCの検証まで。実連打・実クリック・キーボード操作・2人通信の受入は未確認。旧入力分岐はコンパイルのみ。検証条件とログはHANDOFF.mdを参照。

## 近接複数命中の実装と、承認済み未実装の武器スキル

ユーザーが2026-11-19に仕様を共有し、追加回答で文書更新・近接複数命中を承認。MELEE-02は実装・隔離検証の完了報告を照合済み、実入力・目視は未確認。武器スキル情報・初期3効果は実装・隔離検証報告を照合済み。実操作・目視と別PC通信は未確認。

### 近接複数命中（MELEE-02、実装・隔離検証済み）

剣と盾バッシュは一振りの有効な判定に触れたすべての敵へ、減衰なしの100%ダメージを与える。同じ敵は一振りにつき1回まで。既存の刃形状・軌跡、有効進行区間、遮蔽物による振りの停止と遮蔽、ホストの距離・姿勢・攻撃ID・所有者・装備・時間検証を維持する。敵を貫いて複数命中できるようにし、壁・地形を通しては当てない。素手と魔法は今回変更しない。会心は従来どおり振り開始時の1回抽選結果を保持し、同じ振りで共有する。毒・反射などの追加効果は今回実装しない。


PlayerAttackの左右SwingStateにHitEnemies（NetworkObjectIdのHashSet）とContactsを保持し、新しい振りで命中済みIDをクリアする。SweepAllは全接触を収集し、同じNetworkManagerのSpawn済みサーバー敵だけへ収集後にダメージを適用する。近接専用遮蔽では敵を透過し、環境接触した補間サンプルとそれ以降は不適用、それより前の正当な接触は適用する。Consumedは敵命中では立てない。旧Sweepと素手用IsOccludedは維持する。

担当のUnity6000.0.46f1隔離nographics検証は129 assertionsと同一プロセス2 NetworkManagerのHost/参加者RPCまで。成功ログはLogs/CodexMeleeMultiVerified.log。実入力・目視・ダメージ数字UI・通常移動同期・別PC/Relay/ビルドは未確認。魔法回帰は実生成弾への合成Impactであり実飛翔衝突の再確認ではない。詳細はHANDOFF.md。司令塔は差分・ログ照合のみ。

### 武器スキル（SKILL-01、初期3効果実装済み）

全武器に種類ごとの固定固有スキルを1個付ける。現行の剣は毒、本は貫通、通常盾は反射。共通枠はCommon0・Rare1・Epic2（固有を含む合計1・2・3）。武器の生成時に共通スキルを抽選し、拾い直し・受け渡しでは再抽選しない。同一スキルの重複、固有と共通の同一スキルを許可し、効果は基本加算。スキル性能値は固定で個体抽選しない。武器倍率・HPの既存個体抽選は維持する。武器種類別に共通候補を制限できる設計とする。進化は実装対象外。

候補は吸血、撃破時回復、ノックバック強化、貫通、複数弾発射、爆発、連鎖、毒、鈍足、ダメージ反射、レアドロップ率アップ、経験値アップの12種。ガード強化は除外。候補全種の実装承認ではない。反射・レアドロップ率アップ・経験値アップの専用武器方針はあるが、通常盾にも固有反射を付ける最新回答に合わせ、反射専用盾の差別化は未決定。

### SKILL-01初期実装の仕様（2026-11-20、隔離検証済み）

ユーザーが次の初期案を承認。データ・抽選・同期と毒/貫通/反射の3効果、個体のスキル表示を段階実装する。残り9候補と進化・専用新武器は今回作らない。以下は現在の初期実装。実入力・目視・通常移動同期込み戦闘の受入は未完了。

- 毒：命中した敵へ毎秒その攻撃の10%を3秒間。会心は再抽選しない。毒スキル個数で毎秒ダメージを加算し、再命中は時間更新で攻撃回数による積み増しをしない。
- 貫通：遠距離専用。スキルなし1体、1個3体、2個5体、3個7体。各敵100%ダメージ。同じ弾は同じ敵へ1回まで。壁/地形で停止し、命中数の消費は敵単位。
- 反射：盾専用、敵の直接攻撃を受けた時に自動発動。両手の装備盾の反射個数を合算し、軽減前ダメージの20%×個数を攻撃元へ返す。致死被弾でも発動、反射から再反射は発生させない。盾の通常軽減とバッシュは維持する。
- 最初の共通候補：剣は毒、本は毒/貫通、盾は毒/反射。各枠を等確率で重複可能に抽選。固有は剣=毒、本=貫通、盾=反射。Common/Rare/Epicの共通枠0/1/2、生成時固定、再取得で再抽選しない。
- スキル性能値は固定で個体抽選しないが、毒は攻撃ダメージ比例。武器倍率とHPの従来の個体抽選は維持する。数値は調整可能にする。

格納形式・公開APIは基礎担当が既存のItemInstance同期と照合して提示し、UIへ同名の仮定義を作らせない。ホスト確定個体をドロップ/拾得/装備/受渡し/途中参加/制作者生成へ一貫して通す。毒/反射は追加の毒や反射等を再帰的に誘発しない構造が必要。2026-11-20の追加承認で、下記の効果細部を確定した。通常数字API/書式を保ち、専用色やアイコンは別承認とする。

### 効果本体の追加承認と現行動作（2026-11-20）

ユーザーが提示案に対して「実装しよう」と続行を承認。毒は敵×攻撃者PlayerObject単位で独立し、同一人の左右武器/弾は同じ状態を更新。最新の毒付き攻撃の保存済み会心込みダメージ×10%×毒個数で毎秒値を置換し、弱い攻撃なら毒も弱くなる。毒なし命中では既存毒を更新しない。初回tickは付与1秒後、単独なら1/2/3秒の3回。再命中で期限を更新しても次回tickを先送りしない。

本人死亡中も毒は継続するが、切断によるPlayerObject消滅・戦闘フェーズ終了・敵Despawnでは解除。レベルアップの全体停止中は進行せず、制作者の敵停止では進行する。帰属は付与者を維持し、通常の敵死亡/共有経験値/ドロップ処理へ通す。

毒・反射から追加効果を誘発せず、専用の追加ノックバックなし、数字はIsCritical=falseの通常白。元の毒基準が会心でも再会心/会心表示しない。反射は正当な同Managerの生存Spawn済み攻撃元Monsterへの直接被弾を対象に、被弾前の両装備盾スキル数と軽減前rawDamageを使い1回返す。プレイヤー自身の致死被弾でも発動するが、攻撃元が消滅/死亡済みなら返さない。旧攻撃元なしTakeDamageは反射なしとして互換維持。

その他未決定：残り9スキルの数値・分類・抽選重み、反射専用盾の差別化、経験値/ドロップ効果の適用者、複数弾の発射数/拡散/重複命中/貫通併用。今回の承認で確定扱いしない。

### SKILL-01 実装APIと検証範囲

ItemInstance.SkillsはWeaponSkillLoadout（Innate/CommonFirst/CommonSecond、CommonCount/GetCommon/Count）。WeaponSkillIdはNone0/Poison1/Pierce2/Reflect3。全IDを通信・等値・ハッシュへ含め、生成時だけ抽選する。旧Skills=Noneを読み取りや取得で補完しない。同版新試合が基準で、旧wire混在・永続移行は非対応。

WeaponSkillSettings.CurrentはResources/WeaponSkillSettings.assetを参照し、表示名/説明と実行時の安全な設定値を提供。PlayerEquipment.GetWeaponSkills(bool)、EquippedReflectCountは装備盾だけの反射数を返す。振り/発射時にSkillsを値コピーする。

DamageContextはDirect/Poison/Reflectionを区別。Monster.TryTakeDamage(context, direction)は受理boolを返し、追加効果はDirectだけ。旧TakeDamageは互換維持。MonsterPoisonStateが敵と攻撃者ごとの毒をサーバー管理する。PlayerStats.TakeDamage(rawDamage, Monster source)が反射入口、旧float版は反射しない。魔法はOverlapSphere/SphereCastAllの接触を距離順（同距離は環境優先）に処理し、敵IDで重複防止。正当な敵への接触数は0等のダメージ不受理でも消費し、旧0ダメージ弾停止を維持。

担当ログ：CodexWeaponSkillEffectsFinalVerified2.logの93項目、CodexSkillMeleeRegressionVerified3.logの129項目、CodexSkillEffectsTransportVerified.logの途中参加/実Pickup往復回帰の成功マーカーを司令塔で照合。毒の時刻境界は合成時刻、一部実Play時間で全体停止・復帰と制作者停止中継続を確認した報告。実飛翔貫通・参加者RPC・AI攻撃元・毒致死ドロップ・切断解除も試験。最後の0ダメージ停止修正後に93項目を再実行、回帰2件はその前の正ダメージ/データ経路。

試験はUnity6000.0.46f1隔離nographics、合成個体/姿勢・API/Reflection、移動/NetworkTransform固定、検証NPC Collider置換・参加者NPC無効化、共有static通知等の制約あり。数字の端末別描画・UIとの統合、実入力・目視・通常移動同期・別プロセス/別PC/Relay/ビルド/XRは未確認。司令塔はUnityを再実行していない。UIの旧未実装注意文は削除済み。表示ヘルパーのコンパイルと隔離EditMode文字列30項目の成功報告を照合。実画面・実クリックは未確認。

## 5. 敵とドロップ

| 敵アセット | 初登場Wave | HP | 速度 | 攻撃力 | 攻撃間隔・秒 | 射程 | プレイヤー索敵距離 | 出現重み | 経験値 | 基本装備ドロップ率 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Goblin | 1 | 30 | 3 | 5 | 1.5 | 1.5 | 10 | 3 | 10 | 15% |
| Orc | 2 | 50 | 2 | 7 | 4 | 2 | 3 | 2 | 30 | 50% |
| Witch | 2 | 30 | 1 | 10 | 5 | 15 | 15 | 1 | 30 | 50% |

値はウェーブ倍率適用前。敵は索敵距離内の最も近い生存プレイヤーを優先し、いなければ砦へ直進する。射程に達すると停止して攻撃する。Witchは射程が長いが、現在は弾を飛ばす処理を持たない。

倒した敵は経験値オーブを生成し、確率で装備を1個落とす。敵3種の表に剣・本・盾を重み1対1対1で登録。装備ドロップ確率とウェーブ補正は維持する。シーンItemDatabaseは剣0・本1を維持し盾2を末尾に追加。

ドロップは水平距離で最も近い生存プレイヤーへ吸い寄せられる。武器は取得した本人へ、経験値はチーム共有へ加算する。Pickupクラスの既定値は吸引距離6、速度10、取得距離1.2で、プレハブの保存値が優先される。レベルアップ選択による全体停止中は回収しない。

## 6. 武器・防具・持ち物

### ユーザーが決めた方向

- 左右に1本ずつ持つ二刀流を使えるようにする。
- 様々な性能の武器を落とし、自分の意思で持つ武器を変更したい。
- 拾った武器を持ち物に保管し、画面から左右の手に装備する。
- Crystal Swordは片手剣のデモ版として扱う。
- 追加したbookを魔法用の武器として使い、仮の球を発射できるようにする。

### 現行実装

- Crystal Swordは片手剣。個体の攻撃倍率とHP補正を使い、防御・軽減は付けない。
- Magic Bookは左右どちらにも装備できる片手武器。装備した手のクリックで仮の球を発射し、反対の手に剣を持てる。
- 武器は拾った順に保管し、同じ種類も1本ずつ別の持ち物として保持する。新規取得時に右手が空なら右手へ、右手が装備中で左手が空なら左手へ、その個体を自動装備する。両手とも空なら右手を優先する。両手装備中なら保管のみで既存装備を置換しない。武器の経験値への自動変換は行わない。重複した個体IDは保管・自動装備の前に拒否する。
- Iキーで持ち物一覧を開き、攻撃倍率・軽減率・HP補正・レア度で左右の装備を選ぶ。
- 装備解除後も武器は持ち物に残る。同じ1本を同時に両手へ装備できない。反対の手で装備中の1本を選ぶと、両手の装備が入れ替わる。
- 同種を2本所有していれば同種の二刀流が可能。
- 持ち物画面を開いている本人の移動・視点・攻撃入力は停止する。戦闘時間と敵の行動は進み続ける。
- 武器モデルは自分の画面ではカメラの左右に配置する。相手の近接武器は待機中はキャラクターの左右、振り中は受理されたワールド姿勢に追従する。近接武器の縮尺は本人・相手ともItemData.meleeScaleを使う。実際の手の追跡は行わない。
- 防具の新規制作は保留。旧Armor枠の互換処理は残るが、本人防御の計算は廃止している。
- 持ち物はNetworkList<ItemInstance>で個体のID・レア度・性能を保管。攻撃方式はMelee=0、Projectile=1、ShieldBash=2。IsShieldとIsMeleeAttackで判別する。盾もslot=Weaponで既存の左右装備・自動装備・交換・ドロップ・制作者生成を使う。

### 武器を落として味方へ渡す

持ち物の各行の「落とす」から、装備中・未装備の武器を地面へ戻せる。所有者が個体IDをホストへ送り、ホストが所持・生存・ゲーム終了状態を確認する。現在位置のYから0.5下に同じItemInstanceを生成し、生成成功後に所持一覧から削除する。落とした手を解除し、一覧の後続番号と他の装備を補正してHPを新上限へClampする。削除前の近接攻撃状態は無効化する。

落とした本人は、アイテムとの水平距離がmax(吸引距離, 取得距離)の外へ一度離れるまで回収対象外。味方はすぐ通常の吸引・取得の対象になり、取得時は空き手への自動装備を使う。個体ID・レア度・性能は再抽選せず保持する。プレイヤーが落とした武器は次ウェーブの掃除対象外だが、シーン再起動では消える。投擲・地面への落下演出・永続保存は追加していない。

| API | 用途 |
| --- | --- |
| PlayerEquipment.DropWeapon(ulong instanceId) | 所有する武器を落とす要求 |
| PlayerEquipment.EquipWeapon(ulong instanceId, bool leftHand) | 個体IDで装備要求。RPCも個体IDで照合 |
| PlayerEquipment.EquipWeapon(int inventoryIndex, bool leftHand) | 互換API。送信前に個体IDへ解決。-1は解除 |
| DropManager.TryDropItem(Vector3, ItemInstance, ulong) | 同じ個体の生成成功をboolで返す |
| ItemPickup.InitDropped(ItemInstance, ulong) | 落とした本人の一時除外とウェーブ間保持を設定 |
| Pickup.CanCollect / ClearOnWaveStart | 回収可否と掃除対象の拡張口 |

HUDはLayout時の個体IDを装備・ドロップ要求に使い、一覧削除後の古い行から別個体を操作しないようにする。今回の対象は武器の所持一覧で、防具等の受け渡しは追加していない。

### Magic Bookと仮の球の設定

本のデータは`Assets/buki/BookData.asset`、外見は`Assets/buki/book.prefab`、球は`Assets/Prefab/MagicProjectile.prefab`。個体の倍率とHP補正を使い、軽減率は0。球の仮値は速度20m/s、寿命2秒、半径0.15m。会心と発射時の値の保持、確定ダメージ通知は維持する。

球はプレイヤーの頭付近の左右から視点方向へ発射する。現在の本は固有貫通1個で最大3体（共通分込みなら5/7体）へ命中する。ホストが生成・移動・命中を処理し、NetworkObjectとNetworkTransformで同期する。初期位置の重なりと移動経路を球の半径で検査し、同じ弾は各敵に1回ダメージを与え、発射時の貫通上限に達すると消える。旧スキルなしInitは最大1体。壁・地面などの非トリガー障害物への命中、寿命終了、戦闘フェーズ終了でも消える。自分と相棒のコライダーは除外する。

モデルの大きさ・向きの調整として、担当はbook.prefabを30倍、ローカル位置Y0.5、回転X-50度へ変更したと報告している。元のbook.fbxは変更していないとの報告。モデルがカメラの視野内に入ることは幾何学的に検証されているが、実画面での目視調整は未確認。

### 盾

`Assets/buki/ShieldData.asset`とShield.prefabで実tate.fbxを参照する。元モデル・Importerは変えず、wrapperを50倍・X90度と中心補正で約1×1×0.16mへ調整。装備縮尺0.55、保持位置補正(0,+0.25,-0.05)、突き出し0.65m、振り0.3秒、判定半径0.5（装備時0.275）はデモ値。クリックで前方へ突き出し、小ダメージと既存NPCノックバックを与える。装備中は向きに関係なく常時軽減し、両手盾は順次適用する。盾の実画面の大きさ・向き・視界・突き出しは未確認。

武器スキルの承認済み方針と未決定事項は上記の未実装変更節を参照。両手占有武器、魔法の追加種類や演出、各武器の最終性能は別途決める。持ち物上限、売却・廃棄、永続保存も未決定。

能力拡張の決定事項・候補と未決定事項は[引き継ぎ](HANDOFF.md)を参照する。

### 個体差の承認事項と実装済みデータ契約

攻撃能力はその武器だけ、装備者能力は左右へ適用する方針を維持する。現在は攻撃倍率が使用手だけ、HPは装備中の左右合算、軽減は盾だけを順次乗算する。旧防御は廃止。残りの能力の詳細は後続の設計対象。

以下は完了報告と現行コードを照合したAPI。検証環境と未確認事項は[引き継ぎ](HANDOFF.md)の検証状況を参照する。

| データ・API | 内容 |
| --- | --- |
| ItemInstance | INetworkSerializable・IEquatableの値型。InstanceId(ulong)、DefinitionIndex、Rarity、AttackMultiplier・DamageReductionRate・MaxHpBonusを保持 |
| PlayerEquipment.GetInventoryInstance(index) | 持ち物の個体情報 |
| PlayerEquipment.GetWeaponInstance(leftHand) | 左右に装備した個体情報 |
| ItemPickup.Instance | 地面のドロップの個体情報 |
| GetInventoryWeapon / GetWeapon / LeftWeapon / RightWeapon | 共通ItemDataを返す互換APIを維持。個体の表示値には使わない |
| ItemInstance.IsValid / Definition | 有効性と共通ItemDataへの参照 |
| ItemDatabase.CreateItem(ItemData) | ホストのみ個体を生成 |
| ItemData.GetRarityColor(ItemRarity) | 個体のレア度を渡して色を取得 |

個体データはItemInstance、生成はItemDatabaseとDropManager、取得はItemPickup、所持・装備はPlayerEquipment、ステータス計算はPlayerStatsが担当する。

持ち物比較表は個体のRarity・AttackMultiplier・盾DamageReductionRate・MaxHpBonusを表示し、名前はDefinitionを参照する。戦闘の左右欄は武器ならGetAttackの「攻撃力」、盾なら1枚の率の「防御力%」へ簡略化済み。新文言はC#コンパイルと差分確認までで、旧文言の28項目試験を新表示の実証へ読み替えない。

個体は落とす前にホスト生成し、地面から所持一覧へ同じ値を渡す。取得・装備・解除・交換で再抽選せず、同じIDの重複取得を拒否する。旧AttackBonus/DefenseBonus/Defense等はObsoleteの0返却互換だけを残し、新計算・シリアライズで使用しない。旧加算値を倍率へ読み替えず、再起動後の同バージョンの試合で新規生成する。永続データの変換は追加していない。

### 現在のデモ抽選設定

WeaponRarityRollから重み付きでレア度を選び、倍率を小数3桁、HPを小数1桁でそれぞれ抽選する。盾軽減は同レア度固定で、非盾は生成・装備計算とも0。設定なし等は共通データの固定値へ戻る。

| レア度 | 重み | 剣/本の倍率 | 盾の倍率 | 盾の軽減率 | 全3種のHP補正 |
| --- | --- | --- | --- | --- | --- |
| Common | 70 | 1.2〜1.5 | 0.15〜0.25 | 10% | 5〜15 |
| Rare | 25 | 1.5〜1.8 | 0.20〜0.30 | 20% | 10〜25 |
| Epic | 5 | 1.8〜2.2 | 0.25〜0.35 | 30% | 20〜40 |

上表は担当が置いた調整可能なデモ値であり、最終バランスの承認値ではない。抽選後に共通設定を変更しても、既存個体の数値は保持する。

## 7. 通信とUI

現行の通信はホスト1人と参加側1人。サービスを初期化して匿名ログインし、Relayの参加コードで接続する。ホストがウェーブ、敵、ドロップ、HP、経験値、装備状態と武器の所持一覧を管理する。プレイヤーの移動位置は本人が決め、ClientNetworkTransformで同期する。

持ち物はNetworkList<ItemInstance>、地面の個体はNetworkVariable<ItemInstance>で同期し、左右の装備枠は持ち物内の番号を参照する。装備変更要求は所有者からホストへ送る。装備の見た目は同期された装備情報から各端末で生成する。頭・左右の手を独立追跡して同期するVR用処理は未実装。

近接の動作中はPCの武器姿勢を最大約50Hzでホストへ送り、受理された姿勢をRPCで他端末へ渡す。表示側は装備個体番号の不一致や古い攻撃IDを無視する。2人接続での動作表示と遅延は未確認。ホストの現在位置による判定とクライアント表示の差に対する遅延補償は未検証。

HUDはStart時に既存TMP欄を再配置し、相棒・左右武器・案内・照準・HPバーを補う。シーンのteamTextは未割り当てだが実行時に生成する。CanvasScalerを実行時だけ1920×1080基準、ScaleWithScreenSize、match 0.5にする。ProjectSettingsとシーン保存値は変更していない。

配置は上中央にウェーブと砦HP・バー、右上に時間、左上に相棒、左下に自分の状態・HPバー、下部に左右武器、右下に持ち物案内、中央に照準、中央下に通知、勝敗時に中央へ結果を表示。ロビーとローカルプレイヤー不在時は戦闘HUDを隠し、持ち物表示中・死亡中・勝敗後は照準を隠す。

戦闘欄、持ち物画面、既知の剣・本の名前、レア度、通知・勝敗をHUDで日本語化する。持ち物はOnGUIで描画する。既知英文通知の置換であり、汎用ローカライズ基盤ではない。接続メニューは今回のUI変更範囲に含まれない。

持ち物画面は不透明な比較表、表示窓上限1120×820。最小表示寸法基準でGUI全体を画面内へ縮小する。上に左右装備と解除、固定列見出しは装備・武器名・レア度・攻撃倍率・軽減率・HP。数値は個体のAttackMultiplier・盾DamageReductionRate・MaxHpBonusであり、プレイヤーの最終能力値ではない旨を画面にも記す。中央の一覧だけスクロールし、下に選択個体名と固定の左手装備・右手装備・落とす、最下段に戦闘継続注意とI/Esc案内を置く。

表示用スナップショットだけを並べ替える。初期はエピック→レア→コモン、同レア度は取得順。攻撃倍率・軽減率・HPの見出しクリックで該当する個体値の降順へ変更し、同値はレア度降順、その後は取得順。レア度見出しでレア度順へ戻す。並べ替え列に↓を表示し、クリックでスクロールを先頭に戻し、次Layoutで反映する。NetworkListは並べ替えない。装備中は白枠と左手・右手ラベル、選択中は青灰色の背景で区別する。選択はInstanceIdで維持し、個体がなくなれば解除して隣の個体を自動選択しない。選択なしでは操作ボタンを無効にする。武器名・レア度は白青紫、補正数値は白。個体IDによる装備・ドロップ要求と解除互換APIを維持する。

列名変更と見出しクリックの並べ替えは、担当がC#コンパイルと差分チェックを確認した段階。実画面・クリック・拾得・通信・ビルドは未確認で、以前の14個体検証をこの新操作の確認結果として扱わない。

UI担当はFull HDのGameビュー0.82倍、ローカルStartHostで合成ItemInstanceをAPIから14個投入し、並び順・列揃え・固定欄・スクロールを目視確認したと報告。実マウスで選択、左手装備、装備枠更新、スクロール後の選択保持、落とすによる14→13・左手解除・選択解除・操作無効化を確認。持ち物は検証メニューで開いており、I入力や物理拾得の確認ではない。最後のホバー色補正はコンパイル・静的確認のみ。実戦拾得、右手装備・左右交換・解除の新画面での実クリック、2人通信、他解像度、ビルドは未確認。

時間欄は右上360×80、文字34、折り返しなし・Overflowで表示し、参照がなければ実行時に生成して有効化する。TimeRemainingを非負の分秒として表示する。ユーザーの時間欄消失報告に対し、日本語フォントの行高と省略設定を原因候補として対処したが、実画面での原因確定と修正確認は未実施。

個体のレア度に応じ、コモンは純白、レアは青、エピックは紫で文字を表示する。対象は左右武器HUD、持ち物の武器名・レア度と装備欄、既知の拾得・左右自動装備通知。その他の通知は白へ戻す。青・紫は既存ItemData.GetRarityColorを使い、コモンはHUD側でColor.whiteを使う。左右自動装備通知の日本語化も対応済み。実画面での一致確認は未完了。

日本語フォントは`Assets/Resources/Fonts/NotoSansJP.otf`。Noto Sans CJK JP Regular固定OTFをローカル名で保存し、SIL Open Font License 1.1を同ディレクトリのOFL.txtに同梱する。担当の取得元は[公式フォント](https://raw.githubusercontent.com/notofonts/noto-cjk/main/Sans/OTF/Japanese/NotoSansCJKjp-Regular.otf)と[ライセンス](https://raw.githubusercontent.com/notofonts/noto-cjk/main/Sans/LICENSE)。TMPはResourcesから実行時に動的フォントを生成し複数アトラスを有効にする。OnGUIは描画中だけ専用GUISkinに切り替える。固定OTFのUnityインポートと実表示は未確認。

## 8. PC VRの位置づけ

ユーザーは将来のVR方式としてPC接続型を選択した。現在はマウス・キーボードで操作するPC版を制作している。

現時点のPackages/manifest.jsonにOpenXR、XR Interaction Toolkit、XR Plug-in Managementの登録はない。Unity標準モジュールのVR/XRという名前だけで、VR対応済みとは判断しない。

以下は未決定で、今後の試作前に決める。

- 対象ヘッドセットと実機検証環境。
- PCの通常画面のプレイヤーとVRプレイヤーが同じ部屋で遊べるか。
- VRの移動と旋回方式。
- 剣を振って当てる方式か、トリガーで攻撃する方式か。
- 魔法の狙い方、VR内の装備変更、UIの配置。
- 必要なPC性能、目標フレームレート、対応機器の範囲。

基礎作りから、ユーザーが「VRでは武器の形で命中候補を調べ、ホストがダメージを確定する。入力・武器の動きと戦闘ルールを分ける」という方向を承認したと共有された。PCでの武器の振りと将来のVR追跡姿勢を共通の判定処理へ渡す構成で進める。VR入力やXRパッケージの導入は今回の着手範囲に含めない。

現行コードには外部姿勢用のBeginAttack(bool, Vector3)、SubmitMeleePose(bool, int, Vector3, Quaternion, float)、CancelMeleeAttack(bool, int)がある。攻撃IDを取得して握りのワールド位置・回転・動作進行度を送り、PCの振り開始用RequestAttackとは分けて利用できる。VRの追跡入力、自動スイングの開始条件、振動、実機向け操作は未実装。

## 敵付近のダメージ数字（DAMAGE-01）

承認仕様は、攻撃した本人だけに、ホストが確定した会心込みの攻撃ダメージを表示すること。残HPを超える場合も攻撃の確定値を使う。頭上付近から浮上・フェードし、敵の撃破後も表示を残す。通常白、会心黄色で拡大し、壁越しには見せない。基礎通知・UI単体に加え、ホスト素手命中からOwner RPCと表示状態までの隔離統合検証が完了。実画面と端末別の統合受入は未完了。

PlayerStats.RollAttackDamage(bool)はAttackDamageResultのAmount・IsCriticalを一度抽選し、近接は振り開始、魔法は発射時に保持する。素手は命中時に抽選。GetAttackDamage(bool)はfloat互換ラッパーとして維持する。Monster.TakeDamage(AttackDamageResult, PlayerStats, Vector3)はサーバー上の生存・Spawn済み敵と正の有限ダメージを確認してHPから引き、致死Despawn前に攻撃者へ通知する。旧float版はHP処理を維持するが、攻撃者を捏造して数字を出さない。

頭上基準は敵ルートのXZと非Trigger Collider群の上端Y。ColliderなしはRenderer上端、どちらもなければルート。攻撃者が同じNetworkManagerのサーバー管理下であることを確認し、PlayerStats.NotifyDamageConfirmedからServer invoke限定のOwner RPCを通してDamageFeedback.DamageConfirmedを一度発火する。ホスト本人への別通知は追加しない。魔法の新InitはAttackDamageResultとPlayerStatsを受け、旧float版も維持する。攻撃者が死亡してもPlayerObject存続中は通知でき、切断で消滅していれば通知しない。

左右それぞれの受理済み攻撃IDで再送を拒否し、近接は振りごとのHitEnemiesで敵IDの重複を防ぐ。Consumedは環境接触・キャンセルで振りを打ち切り、魔法はimpactedで重複を防ぐ。無効値や不受理命中ではHPと通知を変更しない。

DamageNumberPresenterがDamageFeedback.DamageConfirmedを購読し、Amount・WorldPosition・IsCriticalだけを使う。自動初期化とsceneLoadedで表示用Canvasを生成、シーン再開始やdisableで旧表示と購読を消す。敵Transform・親子関係・寿命を参照せず、受信位置を保持する。数字ごとのNetworkObjectは作らない。

独立したScreenSpaceOverlay Canvasへワールド位置をローカルカメラで毎フレーム投影する。表示は固定HUDの位置へ貼り付かない。sortingOrderは-10。背面、near/far外、画面外、環境Colliderに遮られた場合は隠す。RaycastAllとカメラ位置のOverlapSphereを使い、敵・プレイヤー・拾得品・魔法弾・Triggerを遮蔽物から除く。横ずらし後の位置も調べる。Colliderのない壁は遮蔽対象にならない。

設定は`Assets/Resources/DamageNumberSettings.asset`。既存のNotoSansJPとライセンスを再利用し、表示用プレハブの追加はない。

| 仮設定 | 現在値 |
| --- | --- |
| 数字の書式 | InvariantCultureの0.#。表示だけ小数1桁まで、末尾0省略 |
| 基準位置への加算 | 上へ0.15m |
| 寿命・上昇・フェード開始 | 0.9秒・0.65m・寿命の30% |
| Full HD基準文字 | 36px、会心1.25倍（45px） |
| 色 | 通常純白、会心純黄 |
| 文字領域 | 240×90 |
| 横ずらし | 40px間隔の5位置 |
| 同時上限 | 96。超過時は最古表示を再利用 |
| 環境Mask・終点余白 | 全レイヤー・0.02m |

Time.deltaTimeで寿命・浮上・フェードを更新し、全体停止中はこれらも停止する。カメラ投影と遮蔽は停止中も更新する。0.05未満等の小さい正値は書式で0と表示される場合があり、将来の微小ダメージ書式は未決定。上限時の最古表示再利用は負荷対策による担当判断で、すべての数字が常に寿命いっぱい残る保証とは区別する。

UI単体のnographics隔離Playは合成イベントのTMP状態・投影・物理遮蔽・寿命・停止復帰を検証。追加の隔離統合試験ではBeginAttackから通常の素手命中・HP減少・Owner RPC・Presenterへ通し、通常17/白36px、残HP5への会心17/黄45pxと敵Despawn後の表示保持を確認したと担当報告。AddExpで実TeamProgressionの停止を発生させ、timeScale0中のage・位置・alpha保持、両者のChooseLevelUp後の寿命終了も確認した。製品8ソースは元ファイルとSHA256一致との報告で、合成Publishは使っていない。

同一プロセスの静的イベントとPresenterを共有する試験なので、参加者画面だけの表示分離を証明するものではない。プレイヤー位置同期は固定し、NPC停止とクライアント敵Collider無効化を使用。実入力・目視、剣/魔法とUIの統合、参加者攻撃の端末分離、実命中時の壁際、通常移動同期、別PC/Relay/ビルド/XRは未確認。

## 制作者モード

検証用の独立画面。Unity EditorまたはDevelopment Buildでホスト本人のPlayerStats生成時にCreatorModeとCreatorModeUIを追加する。F2で開閉、Esc・閉じるでも閉じる。参加クライアントと通常の非Developmentビルドでは使えない。画面を開くと本人の移動・視点・ジャンプ・ダッシュ・攻撃を抑止し、カーソルを解放する。持ち物との同時表示を防ぐ。画面を閉じても敵停止は維持し、再開ボタンまたはモード破棄で解除する。

ホストがチームの共有レベルを1以上の整数へ上げ下げし、経験値を0にする。上げた差分の3択を全員に提示する。下げた場合は未選択キューを消すが、既に選んだ個人強化は検証用として保持する。必要経験値の計算が無効となる値は拒否する。選択・待機中は制作者画面を閉じ、F2と持ち物を開けない。現ホストのLocalClient.PlayerObjectからモードを取得し、再戦後も操作できるようにする。

ItemDatabase登録済みの武器を直接所持品へ追加する。通常抽選・コモン・レア・エピックを選べる。指定時はそのレア度のWeaponRarityRollで抽選し、共通アセットのレア度・重みは書き換えない。該当設定がなければ拒否し、旧固定武器は元レア度のみ許可する。通常ドロップは従来どおり。固有IDと個体同期、空き手への自動装備を利用する。

敵停止はホストの敵Rigidbodyをキネマティックにし、移動・攻撃・ノックバック進行・追加出現と出現待ち時間を止める。停止中に生成した敵も止まる。プレイヤーによる被ダメージ・撃破・ドロップは有効。再開時は元の物理状態・速度を戻す。Time.timeScaleは変更せず、ウェーブ時計と通常フェーズ遷移・回収時の敵撤退は続ける設計。時計と通常遷移を跨ぐ実行検証は未確認。

| API | 用途 |
| --- | --- |
| CreatorMode.Instance / SupportedBuild / CanUse | 有効環境とホスト本人の権限 |
| IsMenuOpen / MonstersPaused / SetMenuOpen(bool) | 画面と敵停止の状態 |
| TrySetLevel(int) / TryGiveWeapon(int, ItemRarity? = null) / SetMonstersPaused(bool) | 検証操作 |
| PlayerStats.TrySetCreatorLevel(int) | モード権限を再確認して本人のレベルを変更 |
| PlayerEquipment.IsControlBlocked | 持ち物・制作者画面による操作抑止 |
| ItemDatabase.Count / CreateItemForCreator(ItemData, ItemRarity) | 登録一覧と権限付きレア度指定生成 |
| Monster.SetCreatorPaused(bool) | 敵の物理・AI停止と復元 |

F2・ホスト専用・有効ビルド・経験値/HP・時計の扱いは担当の実装判断で、ユーザーの個別指定とは区別する。内部APIによる隔離検証は成功報告を受領。F2実操作、日本語UIと既存HUDとの重なり、実ビルド、別PC/Relay、通常ウェーブ遷移は未確認。詳細はHANDOFF.mdを参照する。

## 実ファイルの参照先

| 確認する内容 | 主な参照先 |
| --- | --- |
| シーン内の値と参照 | `Assets/Scenes/gameplay.unity` |
| 接続と人数 | `Assets/Scripts/NetworkStartUI.cs` |
| 進行と勝敗 | `Assets/Scripts/WaveManager.cs`、`Assets/Scripts/Fortress.cs` |
| 操作・攻撃 | `Assets/Scripts/GameInput.cs`、`Assets/Scripts/PlayerController3D.cs`、`Assets/Scripts/CameraFollow.cs`、`Assets/Scripts/PlayerAttack.cs` |
| 成長と装備 | `Assets/Scripts/PlayerStats.cs`、`Assets/Scripts/PlayerEquipment.cs`、`Assets/Scripts/ItemData.cs` |
| 敵とドロップ | `Assets/Scripts/Monster.cs`、`Assets/Scripts/MonsterSpawner.cs`、`Assets/Scripts/MonsterData.cs`、`Assets/Scripts/Pickup.cs`、`Assets/Scripts/DropManager.cs`、`Assets/Scripts/ItemPickup.cs` |
| 画面 | `Assets/Scripts/HUD.cs` |
| 実データ | `Assets/Prefab/Player.prefab`、`Assets/MonsterDeta/*.asset`、`Assets/buki/CrystalSwordData.asset` |
| 魔法武器と球 | `Assets/buki/BookData.asset`、`Assets/buki/book.prefab`、`Assets/Scripts/MagicProjectile.cs`、`Assets/Prefab/MagicProjectile.prefab`、`Assets/DefaultNetworkPrefabs.asset` |
| 剣の動作と接触検出 | `Assets/Scripts/WeaponBlade.cs`、`Assets/Scripts/MeleeHitResolver.cs`、`Assets/Scripts/PlayerAttack.cs`、`Assets/buki/CrystalSwordData.asset` |

MAP-01補足：地形はGameSystemsのFanMapLayoutから起動時生成。砦後方4m/幅8mの基部を持つ凸床、弧40分割と左右/後方の計43境界。境界厚2m/高32m、敵は体幅分の余白を取った有効弧から均等抽選。Playerは左右x±2,z6、サーバーが空き枠を割当し同期後に初期/復活配置。境界専用の摩擦0/Minimum材質で押付け時の空中張付きを局所修正確認。床材質は維持。初版の隔離191項目/スキル93項目と画像確認は実試遊と区別し、120度版の本人実操作/面白さ/別PCは未確認。詳細はHANDOFF。

BARE-02検証：担当のUnity6000.0.46f1隔離コンパイルと局所試験、Logs/CodexBothBareVerified2.log:901のBOTH BARE INDEPENDENT INPUT COOLDOWN REPLAY EQUIPMENT HUD AND OWNER RPC CHECK PASSEDを司令塔で照合。合成同時マウス/左右独立CD/同ID拒否、剣本盾との両側6組合せ・解除・会心・HUD文字列、同プロセス2Managerの参加者左右12ずつ計24/通知2を確認した報告。移動/NetworkTransform固定・停止NPC・参加者NPC Collider無効・共有static通知、武器姿勢/Impactは合成。実クリック/目視/別PC/Relayは未確認。追加大規模試験なし、司令塔は再実行なし。

自爆ゴブリン実装契約：専用SuicideGoblinControllerとExplosionPreparationVisualをSuicideGoblin.prefabへ組込み、DefaultNetworkPrefabsへ追加。データはResources/Monsters/SuicideGoblin.asset。通常Goblinの設定は維持し、gameplayのMonsterSpawner配列へ専用データを追加済み。Monsterの任意フックは既存ノックバック処理後に専用移動へ委譲する。準備開始は砦半径2.5＋攻撃距離1.5＝中心4m。爆発はプレイヤーCollider ClosestPoint、砦は戦闘半径とCollider高さで判定し各対象1回、環境Rayで遮蔽。盾軽減はsourceなしTakeDamageを通し反射しない。波補正は基本性能/撃破報酬へ既存ServerInitで適用、爆発raw20/半径3/準備3秒は専用Prefabの固定調整値。

F2制作者モードの「自爆ゴブリンを1体生成（戦闘中・砦の前方）」で試せる。戦闘中のEditor/Development Hostのみ。砦前方8/10/12/14mの床と空きを検査して1体生成し、空きなしは失敗。新Prefabの登録は同版のHost/参加者が前提。準備同期はPreparing/Remaining/Durationの組をHostだけが更新し、各端末へ表示反映。開始1Hz→終盤4Hz/赤50%は仮値で、見やすさは試遊待ち。

検証：担当のUnity6000.0.46f1隔離コンパイルと短いHost+Client統合20局所確認、Logs/suicide-integration.log:816のSUICIDE GOBLIN LOCAL INTEGRATION PASSEDを司令塔で照合。砦優先/3秒/ノックバック継続/停止復帰/途中参加snapshot/一回爆発/壁遮蔽/各20/自爆EXPなし/致死EXPと通常Goblin維持を確認した報告。移動/NetworkTransform停止・Client敵Collider無効化・Host WaveManager指定の制約。毒はPoison致死入口で自然周期ではない。盾装備軽減/反射除外と装備ドロップ抽選はコード/保存値照合、実装備/抽選試験なし。赤点滅/材質復元・同期の実見た目、実クリック/製品シーン試遊・別PC/Relayは未確認。追加試験・司令塔Unity再実行なし。
自爆型の通常色はオレンジ(1,0.45,0,1)、準備中赤点滅。firstWave2/spawnWeight1とgameplay参照を静的照合済み。敵の総数/間隔/能力と爆発条件は維持。色の視認性・第2波出現の実操作は再試遊待ち。

WAVE-CHOICE-01現行API：TeamPauseReason(LevelUp/WaveReward)をTeamProgressionが合算。PlayerStats.IsGamePaused/PauseReasons/IsLevelUpChoicePaused/IsWaveRewardChoicePausedで表示を分離し、旧IsTeamLevelUpPausedおよびWaveManager.IsLevelUpPausedは総合停止の互換名。非最終戦闘時計0で停止→全選択終了後にCollect60秒開始・敵報酬なし消去。レベルアップを優先する。

CurrentWaveRewardOffer(Ticket/Wave/First/Second/Third ID/GetChoice/IsValid)、RewardCatalog.Find、Owner読取WaveRewardResults(DefinitionId/Wave/Ticketを順序保存)、ChooseWaveReward(ticket,index)を公開。Owner限定RPCで現ticket/index・優先状態を検証。カタログはAssets/Resources/Progression/WaveRewardCatalog.assetのoptions enabled/id/displayName/description/weight、既存IDの変更/再利用はしない。有効0件は警告スキップ、1/2件はその数だけ表示。別波同ID取得可。選択中参加は現波対象、終了後参加へ過去の遡及なし、死亡中も選択可、切断者を待ちから除外。

新WaveRewardChoiceUIをOwner生成時自動追加。正IDの候補と効果なし案内、全員待ちを表示し、入力0.35秒連続解放と新押下/ticket検証を使う。取得履歴は画面内で重複数を集計表示、最後の選択者の画面は直ちに閉じるため次回報酬時にも確認できる。HUD常設表示はなし。LevelUpChoiceUIは表示条件2か所だけをIsLevelUpChoicePausedへ変更。

検証は担当の完成UI込みUnityコンパイル、wave-choice-integrated-ui.log:914の短いHost+Client統合/カタログ28項目とCodexWaveRewardUIVerified2.log:330のUI内部14項目の成功を司令塔で照合。UIはReflection/合成offer履歴、統合は期限短縮、再戦は新Host/PlayerObjectであり実R再読込ではない。0候補全体遷移と移動/戦闘/拾得停止はコード照合まで。実GUI/クリック/文字配置/Inspector操作性・別PC/Relay/Build未確認。全体回帰や画像生成・司令塔Unity再実行なし。守護者等の効果はまだ未実装。
GUARDIAN-01現行契約：BaseAttackPowerを分離しAttackPowerへGuardianAttackMultiplierを1回適用。同Managerの生存砦をHostで照合し、水平中心距離<=Fortress.Radius+取得時OutsideDistance。新PlayerStats.Guardian.cs/効果定義がOwner読取GuardianEffectStateを保持し、HasGuardian/GuardianStatus(Unowned/Active/OutOfRange/Unavailable)/IsGuardianActive/GuardianAttackMultiplier/GuardianDescriptionを公開。攻撃計算時もHost再評価、Ownerは同期状態を参照し距離独自計算なし。状態/パラメータ変化だけ同期。本人死亡/砦死亡消滅は無効、復活で再評価し取得は維持。

設定はAssets/Resources/Progression/WaveRewardCatalog.assetの新安定ID1001。effect=Guardian、guardianOutsideDistance=5、guardianAttackBonus=0.25、weight=1。既存ID1/2/3はNone/繰返し可。提示時の効果/非重複/値をHostがticket付きsnapshot保存し選択へ適用、GetWaveRewardDescription(id)はその説明、未同期は同期中。Noneは任意説明でも効果なし（試験用）prefix。取得値は試合内保存しInspector変更は次提示から反映。取得済みGuardianの同ID/同効果別IDを抽選/RPCで除外し、取得時非重複IDは後の設定変更でも再取得解禁しない。

HUDは取得済みだけ小1行で発動中/範囲外/待機中を表示。選択画面は効果あり/なしの混在案内とsnapshot説明へ変更、既存入力/履歴/配置は維持。検証：guardian-local-check.log:967のGUARDIAN SNAPSHOT DAMAGE OWNER AND CATALOG LOCAL CHECK PASSED（担当の30局所確認）とCodexGuardianUIVerifiedの6件成功を司令塔で照合。基礎+UIコンパイル、境界7.5/7.501・未取得/他人・保存値・Owner同期・抽選除外・毒の保存基準/反射非影響・死亡復活/砦消滅・新Player初期化を確認した報告。API攻撃/座標設定/合成UI状態を用い、自然毒tick/実マウス軌跡/製品R再戦を再確認したものではない。実クリック/画面/距離感/別PC/Relay/Buildは未確認。大規模回帰/画像生成/司令塔Unity再実行なし。
MULTIJUMP-01現行契約：WaveRewardEffect.MultiJump=2、報酬ID1002はweight1/非重複、UpgradeStat.JumpCount=8・レベルID9はamount1/weight1/requiredEffect=MultiJump。LevelUpOption.requiredEffectとPlayerStats.HasWaveRewardEffectで共通条件判定し、UpgradeChoice.RequiredEffectも提示snapshotに含めHost受理時検証。既存IDと7候補/JumpHeightは維持。正整数Amountだけ抽選・受理、取得前の提示は差替えなし。

PlayerStats.MovementAbilitiesがHasMultiJump/MaxJumpCount(ulong)を公開。取得前1、取得後2+個人強化回数、技術的桁あふれのみ飽和。消費数はOwner移動処理で管理し、初期/復活Teleportでリセット。上昇/落下中の新Spaceで同JumpHeight初速、着地で回復、歩き落下は1消費扱い。壁/離陸プローブ残りでは回復させず、低天井でも新しい床支持で回復。既存空中ダッシュは維持、HUD回数表示なし。LevelUIはJumpCount説明1行だけ追加。

担当のUnity6000.0.46f1隔離UI込みコンパイル、Logs/multijump-local-fixed.log:947のMULTIJUMP OWNER CATALOG INPUT PHYSICS LOCAL CHECK PASSED（31局所確認）とCodexMultiJumpUIVerified.txtの説明成功を司令塔で照合。Host取得/Client未取得、候補解放・無効値、ジャンプ初速/入力/接地/低天井/ダッシュ/空中最大増加、技術桁飽和、Teleportリセット等を確認した報告。合成入力・私有局所呼出し・座標設定・一部Physics.Simulateの試験で、実Space/本番scene/通常移動同期/別PC/Relay/Build・参加者本人取得・死亡復活全体/実R再戦は未確認。提示維持/再取得除外の一部はコード照合。32m境界の高高度越えは既知の別課題。追加大規模試験/画像/司令塔Unity再実行なし。
