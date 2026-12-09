# 敵人 AI 第一版

## MainScene 的敵人設定

MainScene 的 **Begin 右側**新增 **ENEMY SETUP**，MainMenu-VR 的舊面板已移除。Freddy、Glitch、Commander 各自可用 `-`／`+` 調整數量（0～99）；Count 為 0 不生成該種類。玩家可修改的 AI 參數只有 **AI Level（0～20）**，點選數字開啟 VR 數字鍵盤，也可用左右按鈕調整。AI Level 0 仍會生成並運作，是否生成由 Count 決定。

修改立即保存於本次執行的 `EnemySpawnSession`，按 DONE 關閉面板，再按旁邊的 Begin。RESET 恢復 1 隻 Freddy、0 隻 Glitch／Commander，AI Level 均為 1。設定可跨場景使用，重新啟動遊戲／下一次 Play 時重設；不寫入 PlayerPrefs。面板與 Begin 共用 MainScene 的 Canvas；開啟設定時，遮罩會阻擋後方 Begin 的點擊。

MainScene 沿用 `Temporary Enemy Test Spawner`。`Use Menu Settings` 開啟時，讀取每組的 Character 對應數量及 AI Level；速度、視距、權重、出生點等仍依原本 Inspector／Prefab 設定。面板初次開啟場景時初始化預設配置；關閉 Use Menu Settings 可強制使用 Inspector 測試值。此物件已移除 EditorOnly 標記，生成方法亦可在 Player 執行。

連線時由第一位 VR 玩家透過自己的 PlayerInfo Input Authority RPC 提交場景內的配置，之後的面板修改也會重新提交，GameManager 的 State Authority 接受並同步完整配置；其餘 VR 玩家無法覆寫該位玩家的配置，PC 玩家無法提交。各端生成器收到新配置會重新生成，資料沒有變動時不重複生成。這次同步的是種類、數量與 AI Level，敵人位置／動畫仍沿用現有的本機 AI，未改成 Fusion NetworkObject。

UI 沿用現有 world-space uGUI／TextMesh Pro 與 MainScene 的 EventSystem，為 Begin 的 Canvas 補上 Meta Canvas Ray Interactable 與兩個按鈕共用的互動範圍。互動 Collider 使用 Trigger，不形成實體障礙。可用 `Tools > Asylum > Add VR Enemy Setup Menu` 補回 UI 及場景接線；已有面板時保留既有元件。

## 獨立測試場景

開啟 `Assets/Scenes/EnemyPatrolTest.unity`，按 Play。
此場景已保存簡化房間、走廊、牆壁、15 個點位、5 條通風管路徑與烘焙好的 NavMesh；開啟即可查看，按 Play 開始運作。建構元件仍保留從空場景建立配置的能力。這是依約定連線建立的功能測試地圖，不是正式關卡的尺寸重建。

- WASD／方向鍵：移動玩家替身（須讓 Game 視窗取得焦點）。
- R：將玩家放回起點並恢復可被追擊狀態。
- 敵人從房間 1 出發，玩家位於房間 3。
- 選取 `Enemy (select to inspect action)`，Inspector 可查看 Action／Current Room。Scene 視窗選點位可看連線 Gizmos。
- 捕獲後玩家 `alive` 變為 false，敵人回到出生點。死亡畫面／攻擊動畫未製作。
- 抵達點位 10 觸發 `onDeparted`，預設停用敵人物件，表示離場。

想在 Edit Mode 編輯完整測試場景，使用 `Tools > Asylum > Create Enemy Patrol Test Scene`。它會提醒保存目前場景，再建立完整場景、保存 NavMesh 並檢查各普通巡邏連線可達性。成功時 Console 顯示 `ENEMY_PATROL_VERIFY_PASS`。重新建立會重建測試場景，因此請先另存自行修改的版本。原有 NavMesh 資產不會被刪除。

## 正式關卡接法

1. 烘焙符合敵人尺寸的 NavMesh；地面、牆與關閉的門應納入導航／遮擋設定。
2. 建立 15 個物件並掛 `EnemyPatrolPoint`。1～10 代表房間，11～15 是通風口。點位應位於可行走地面。
3. 使用 `EnemyPatrolNetwork`，依 ID 順序拖入 15 個點位，從元件選單執行 `Apply agreed 15-point graph and waiting times`。此操作會覆寫連線與基礎等待時間。
4. 每個房間建立 `EnemyRoomVolume`，指定該房間的 BoxCollider（Is Trigger），填入房間編號。範圍不要重疊，走廊留在房間範圍外。判定使用座標包含檢查，無須玩家或敵人提供 Rigidbody 來觸發事件。非矩形房間可用數個相同 ID 的範圍組成。
5. 每條通風管放置兩個 `Vent Teleport Point`。房間入口的 Destination 指向走廊起點，走廊盡頭的 Destination 指向出口房間的 NavMesh。把兩者拖入巡邏點的 Entrance Portal 和 Exit Portal。在兩個 Allowed Layers 中勾選角色根物件的 Layer。Vent Route 只需依序填入走廊轉彎點，直走可留空。目的地應放在下一個觸發區外。
6. 敵人掛 NavMeshAgent、EnemyPatrolBrain，指定 points、spawnPoint、eye。若有 Rigidbody，必須使用 Kinematic。模型原點以腳底為基準。
7. 每個可追擊玩家掛 EnemyTarget，sightPoint 指定頭或上半身，角色根位置需位於相應房間範圍內。尋路與捕獲使用腳底位置：有 CharacterController 時自動推算；其他角色可指定 navigationPoint 為腳底／地面追蹤點，否則使用本體 Collider 的底部或角色根位置。支援多個目標，選擇可見且最近的玩家。
8. obstructionMask 只包含牆壁與會遮擋視線的物件；排除敵人與玩家自身的 Collider。測試場景的幾何使用 Default，角色使用 Ignore Raycast。
9. onCaptured（玩家）、onCapture（敵人）、onDeparted（敵人）留給死亡／捕獲／離場效果。Glitch 已接上共用死亡／重生流程並自動恢復 alive；其他捕獲效果仍由遊戲邏輯處理。

## 行為與參數

- 移動和等待時都可偵測同房或相鄰房間內的玩家，還需滿足視距、視角與無遮擋。
- 房間鄰接讀取普通房間點位的所有普通房間連線，包含權重 0；通風管不授予跨管視野。
- 看見玩家持續更新最後目擊位置；沒看見玩家時可追蹤最近的可聽聲源。失去訊號後前往最後目擊／聽見位置，抵達後原地搜索 3～5 秒並左右掃視，再返回房間巡邏點。不可達／卡住時在目前可站位置搜索後返回。
- 追擊失敗返回目前實際房間的點位，走廊則選路徑距離最近的可達普通點位；不依原本巡邏來源或目標判斷。
- 進管後 CurrentRoom=0，Action=Vent，清除舊追擊目標並停止偵測；出管後更新房間、恢復偵測、步行前往出口房間的點位。
- 入口 11、12 等待 0 秒；13、14、15 基礎等待 5 秒。其他時間照清單。
- 傳送點要求連續靜止 1 秒，與 AI 入口原本的點位等待同時計算；出口抵達後也會停留 1 秒。入口基礎等待 0 不會略過這項限制。移動超過 Stationary Position Tolerance（預設 0.02m）會重算，Commander 的等待倍率不縮短這個 1 秒。玩家須腳底進入 Trigger 且靜止才傳送；轉頭不重算。
- 管內沿轉折點移動，角色根物件保持直立、只改水平朝向。Exit Portal 的 AI Standing Point 可指定安全腳底落點，未指定時用傳送點本身。MainScene 的 Vent3 已配置地板上的出口停留位置，避免站在低於地板的 Trigger 根座標。
- 10 號不抽下一點，不使用自我迴圈。零權重不會被難度解鎖，也不是找不到路時的備用選項。
- 隨機到達位置需同時位於 NavMesh、目標房間且路徑完整；取樣失敗退回點位中心。
- 基礎 AI level 開始時取樣一次；加上 Commander 的暫時增益後為有效 level。速度倍率 `min(maximumSpeedMultiplier, 1 + level * 0.08)`、等待倍率 `1 / (1 + level * 0.15)`。正等待時間受 minimumWait 限制；0 秒保持 0。
- 每次選擇下一點時，依有效 level 計算連線最終權重：F = `基礎權重 × (1 + level / 40)`；V = `基礎權重 × ventWeight × (1 + level / 20)`；B = `基礎權重 × (1 + max(0, 1 - level / 10))`；S = `基礎權重`。新 F 公式取代舊的 `1 + level * 0.15`，不重複相乘。
- 例如 level 0／5／10／12 的 F 倍率分別為 1／1.125／1.25／1.3，V 倍率為 1／1.25／1.5／1.6（另乘敵人種類的 ventWeight），B 倍率為 2／1.5／1／1，S 恆為 1。原始 0 權重及 ventWeight=0 的通風入口不會因此解鎖。walkSpeed／ventSpeed 保存敵人種類基礎值。
- aggression 保留數值，目前不影響任何行為。
- Commander 的暫時技能加成獨立於上述起始 AI level，規則見下方「其他敵人與點位技能」。
- 捕獲流程結束後直接 Warp 傳送到出生點，重設房間與朝向，開始出生點等待後恢復巡邏；不沿路走回。
- 無連線時可直接本機測試；連線時使用 Fusion 的主機權威 AI、NetworkTransform 位置同步及 NetworkMecanimAnimator 同步已有的動畫控制器。客戶端不執行巡路、追擊或技能邏輯。詳見 `NETWORKING.md`。

## 驗證

純選路權重回歸測試（需 .NET 10）：

```powershell
dotnet run --project Tests/EnemyPatrol/PatrolWeightChecks.csproj
```

檢查零權重、全無效連線、邊界抽樣、F／V／B／S 在 level 0、5、10、12 的倍率、種類 ventWeight 及固定種子的 400,000 次分布。
Editor 建立工具另檢查房間判定、通風管出口與普通連線 NavMesh 可達性。2026-11-12 已通過 111 項場景檢查與實際 Play Mode 自動流程測試，包含巡邏、追擊、返回、捕獲、五條通風管及離場；詳見 Tests/EnemyPatrol/VERIFICATION.md。

## Freddy 敵人與額外 Action

- Prefab：`Assets/Prefabs/Enemies/FreddyEnemy.prefab`
- 測試場景：`Assets/Scenes/FreddyEnemyTest.unity`
- Editor 選單：`Tools > Asylum > Create Freddy Enemy Test Scene`

FreddyEnemy 使用現有 Freddy 模型與 Animator Controller，將模型標準化為約 1.8 公尺、原點放在腳底。NavMeshAgent 負責移動，Kinematic Rigidbody／CapsuleCollider 負責碰撞；Animator Root Motion 關閉，`move` bool 跟隨實際移動。此 Prefab 不包含玩家控制版的 Freddy、CharacterController 或攝影機；原本 MultiModePlayer 與 Freddy.cs 保留原用途。

此分支的舊 Prefab 曾指向已不存在的模型 GUID，現已重新接上 `Assets/Models/Monsters/freddy-fazbear.fbx`，保留腦部、碰撞體與技能設定，並重新指定模型 Animator。當前來源的 Rig 是 Generic；本次已恢復可見外觀與檢查通行尺寸，Humanoid 動畫對應與爬行演出需另外確認。

場景已接好 15 點與出生點。拖入正式關卡時，仍需在 EnemyPatrolBrain 指定該關卡的 points、spawnPoint 與正確的 obstructionMask。Freddy 預設 walkSpeed=3，其他難度與通風管設定由通用 AI 管理。

捕獲時先標記玩家被捕獲並發出事件，再進入 `FreddyCaptureAction`（ID `Attack`），停止導航並觸發 `attack` 動畫。它與 Glitch 共用驚嚇、扣除最大電量 10% 及 VR 出生點重生流程；受害者畫面使用 Freddy 模型與既有 2D jumpscare 音效。AI 至少等待完整的共用 CaptureDuration，再直接傳送回自己的出生點並恢復巡邏等待。繼承的 duration 是最短動作停留時間，不能縮短玩家驚嚇流程。

### 新增 Action 不必修改原有 enum 或巡邏流程

原本 EnemyAction 的序號保持不變，末尾增加 Custom。內建巡邏、追擊、通風管等流程繼續使用原狀態；額外行為以 EnemyActionState 元件管理，`CurrentActionId`／Inspector 的 customActionId 可辨識目前的實際名稱，例如 Attack。

簡單等待或播放動畫：

1. 在敵人根物件新增 EnemyTimedAction。
2. 設定唯一的 Action Id（例如 Stunned）、duration、可選的 Animator trigger，以及開始／結束事件。
3. 呼叫 `brain.TryStartAction("Stunned")`。方法回傳是否成功開始。
4. 結束後會回到實際所在房間的巡邏點；可用 `brain.CancelAction()` 提前取消。

需要額外邏輯時，建立新的 EnemyActionState 子類並掛在敵人根物件，實作：

```csharp
public override void Enter(EnemyPatrolBrain brain) { /* 開始一次 */ }
public override bool Tick(EnemyPatrolBrain brain, float deltaTime)
{
    // 每幀執行；true 表示完成，false 表示繼續。
    return finished;
}
public override void Exit(EnemyPatrolBrain brain, bool cancelled)
{
    // 完成／取消／停用時清理。
}
```

上例為接口示意，`finished` 由你的子類自行定義。Action 需要尋路時可呼叫 `TryMoveDuringAction(position)`，並透過 `ActionDestinationReached` 判斷抵達；不必直接操作 Agent 的停止／啟用狀態。進入額外 action 後，一般視覺追擊暫停，避免自訂行為每幀被覆蓋；自己的 Tick 負責決定何時結束。

約束：

- 同一時間只能有一個額外 action；同名多個啟用元件會拒絕啟動。
- action 必須掛在同一敵人根物件，且元件啟用。
- 通風管、離場、回出生點期間不接受外部 action；捕獲用的 captureAction 由內部流程接管。
- 捕獲 action 結束或取消後直接傳送回出生點；一般 action 則返回巡邏點。
- 腦部停用時會取消目前 action 並呼叫 Exit，重新啟用後恢復相應的返回流程。

### 自動驗證

`Asylum.Enemies.Editor.EnemyPatrolPlayVerification.RunFreddy` 會建立 Freddy 測試場景並進入 Play Mode。2026-11-26 已通過 111 項路網檢查及巡邏、實際追擊、捕獲後 Attack 停留、回出生點、五條通風管與離場測試；另驗證臨時新增 action 的完成、取消、停用／重新啟用及通風管期間拒絕插入 action。成功標記為 `FREDDY_CUSTOM_ACTION_VERIFY_PASS` 與 `ENEMY_PLAY_VERIFY_PASS`。

這仍是本機 AI 整合；未加入 Photon Fusion 的權威端 AI 或動畫／位置同步。

## 移動噪音、記憶與左右搜索

`PlayerMovementNoise` 提供 AI 聽覺訊號。輪椅預設 1 公尺，電動滑板預設 5 公尺，可在元件的 Wheelchair Radius／Scooter Radius 調整。範圍使用世界距離，不做遮擋射線檢查，也不受房間相鄰清單限制。

噪音由角色根物件的實際水平移動或原地轉向產生；站立、垂直貼地修正、頭部追蹤本身不產生載具噪音。停下後預設保留 0.15 秒訊號以平滑網路更新間隔；大幅瞬移不計為移動聲音。被捕獲的 EnemyTarget 不再發聲。

正式玩家 Prefab `Assets/Prefabs/Network/MultiModePlayer.prefab` 已加入 PlayerMovementNoise 與 EnemyTarget。PlayerInfo 會依已同步的 UsingMotor 切換噪音類型，只有 VR 載具玩家會啟用噪音與感知目標；PC 的 Freddy／Glitch 等角色不會因此變成怪物的玩家目標。使用監視器時暫停載具噪音。這個接線不等於已完成 AI 的網路權威或死亡同步。

測試場景：WASD／方向鍵移動，1 選輪椅噪音，2 選電動滑板噪音，R 重置玩家。1／2 在這裡只切換噪音規格，玩家外觀仍是測試膠囊。

感知順序：

1. 看得見玩家：Chase，持續更新 LastSeenPosition，聲音不改變目的地。
2. 看不見玩家但聽得見聲音：NoiseChase，選擇範圍內距離最近的聲源，持續更新 LastHeardPosition；可切換至更近的聲源。
3. 視線與聲音都消失：LastSeen／LastHeard，前往最後已知位置。
4. 抵達可站立的 NavMesh 位置後：Searching，清除移動速度、原地左右轉向；隨機等待 3～5 秒後返回目前房間點位。
5. 搜索中重新看見玩家立即轉入 Chase；無視覺目標時，新噪音會轉入 NoiseChase。
6. Vent、Attack 等自訂 action 與離場期間保留各自的流程，不被噪音打斷。捕獲仍需視覺確認，不會隔牆只憑聲音直接捕獲。

EnemyPatrolBrain 的可調參數：

- Field Of View：140 度。
- Sight Distance：45 公尺；視覺仍保留同房／相鄰房間、視角與遮擋條件。
- Minimum／Maximum Search Seconds：3／5 秒。
- Search Turn Angle：左右各 60 度。
- Search Turn Speed：90 度／秒。

搜索結束或被感知打斷時，會恢復 NavMeshAgent 的旋轉控制。通風管期間不更新聲音記憶，也不觸發搜尋或聲源追擊。

導航實作參照專案套件文件 `Documentation~/NavMoveToDestination.md`；新增狀態附加於原本 enum 末尾，保留既有場景序號。

## 其他敵人與點位技能

`Assets/Prefabs/Enemies/GlitchEnemy.prefab`、`CommanderEnemy.prefab` 已接上同一套通用 AI。Glitch 使用 `Resources/CharacterModels` 指定的 MXES 模型（目前高度 2.4m），Commander 保留 `okk_test/prefab` 的測試外觀。敵人沒有玩家操作、攝影機與 UI，使用腳底為原點的 NavMeshAgent、Kinematic Rigidbody 與單一 CapsuleCollider 控制。Runner 不在本次範圍內。

`EnemyPatrolBrain.arrivalAction` 指定抵達技能，使用既有 `Custom` action，無須新增 enum。每次實際走到巡邏點（也包含返回點位及通風入口）抽一次：

```text
施放機率 = Clamp01((有效 AI Level + 5) / 40)
有效 AI Level = 開始時取樣的基礎 AI Level + Commander 的暫時增益
```

基礎 AI Level 範圍為 0～20。0 級為 12.5%、1 級為 15%、10 級為 37.5%、20 級為 62.5%；20 級受 +2 增益時為 22 級、67.5%。機率上限為 100%。增益可暫時超過基礎 Inspector 的 20 級上限；原本 maximumSpeedMultiplier 仍限制速度倍率。`aggression` 仍不參與計算。

出生、捕獲／死亡後直接傳送回出生點、技能結束後原地恢復等待，不算新抵達，不重抽；10 號點優先離場。通風入口可以在進管前施放，管內 Vent 動作不施放。技能執行期間沿用 Custom 的感知暫停規則；施放完成從原點位開始等待，之後恢復一般感知、選路與進管。自訂 action 可覆寫 `CanEnter` 檢查目標、冷卻等使用條件，抽到機率仍需技能可用才會施放。

### Glitch

- `GlitchBackstabAction` 預設距離 3 公尺、玩家身後總角度 120 度、冷卻 10 秒、起手 0.3 秒，可在 Prefab 調整。
- `Proximity Kill Distance` 預設 1 公尺：每幀檢查腳底位置的三維距離，範圍內立即走捕獲流程，不受自身視角、玩家背後角度、點位機率或背刺冷卻／起手限制；設為 0 可關閉近距離保底。走廊（房間 0）也適用，不需先走到點位。
- 近距離保底仍要求目標存活且中間無遮擋，並排除使用監視器中的網路玩家。通風、離場、停用及其他自訂 action／Attack 期間不觸發；自己正在背刺起手時可直接轉入捕獲，不重複呼叫擊殺事件。
- 點位背刺僅選擇仍存活、同房／相鄰房且中間無遮擋的目標；使用監視器中的網路玩家不符合背刺條件。施放期間再次確認距離、背後角度與遮擋，目標逃離則本次失敗。
- 一般追擊捕獲、點位背刺、近距離保底均使用 `GlitchCaptureAction`：AI 捕獲事件 → 共用背刺驚嚇（轉頭 2.2 秒、貼臉 1.2 秒）→ 額外 0.2 秒後扣除最大電量 10%、玩家回 VR 出生點、AI 直接傳送回自己的出生點。驚嚇時間、扣電比例與是否重生共用 `GlitchBackstabSkill` 設定，不會結束遊戲。
- 網路玩家只接受 State Authority 的捕獲，主機廣播攻擊位置／方向；被害玩家本機以 MXES 替身播放驚嚇，不需要把本機 AI 當成 NetworkObject 傳送，也不移動真正的導航角色。`EnemyCaptured` 同步死亡狀態，重生後恢復 `EnemyTarget.alive`。同一受害者不會重複扣電，不同受害者可各自處理。
- 玩家復原由常駐共用服務執行；攻擊中的 Glitch 被陷阱殺死、重生或停用，不會取消玩家復原。無網路的測試目標會在相同延遲後回到首次啟用的位置並恢復 alive；目標底下有 Camera 時也可測試驚嚇。獨立測試沒有 GameManager 時不會扣電。
- 所有 Glitch 捕獲入口都排除監視器使用中的網路玩家。
- 可在 `Tools > Asylum > Update Glitch AI to Current Character Settings` 重新套用 CharacterModels 的 Glitch 模型及 Attack 元件；保留 Prefab 的巡路、技能機率、碰撞與視線設定。MXES 實測外觀範圍約 1.42 × 2.40 × 1.48m，根碰撞仍為直徑 0.7m／高度 1.8m；五條現有通風管已完成實際穿越測試。模型與玩家版同為靜態外觀，未新增爬行動畫。
- `GlitchEnemyVisibility` 沿用本機 VR 玩家只有監視器中可見的規則；AI 背刺／Attack 期間現形。PC 及無網路玩家的 Editor 測試可直接看見。只恢復此元件隱藏的 Renderer。

### Commander

- `CommanderRallyAction` 預設施法停留 1 秒，讓所有 AI 敵人（含自己、通風中的敵人及增益期間新生成的敵人）在 10 秒內 +2 AI Level。可調整 Level Bonus、Boost Seconds、Cast Seconds，`onCast` 可接特效。
- 使用 `EnemyAILevelBoost` 的共享計時，同類效果不逐隻累加，重放刷新持續時間；施法者死亡不提前取消已施放的增益。每次開始 Play 都會重設。
- 加成影響移動／通風速度、F／V／B 選路權重、等待倍率及抵達技能機率；等待中的剩餘時間按倍率調整。到期回到各自開始時取樣的基礎設定，不改動 aiLevel 或 Prefab。
- 這是 AI 版技能；玩家操作版 Commander 的戰術地圖保留。

三種 AI Prefab 均已加入 Fusion 網路元件。連線時，Temporary Enemy Test Spawner 只在主機的 GameManager.State 為 InGame 時生成，回到 Lobby 時清除；客戶端的 SpawnedEnemies 清單由收到的網路物件更新，不會自行 Instantiate。直接開 MainScene、沒有網路會話時仍按原設定本機生成。Glitch 的驚嚇／扣電／重生保持既有權威流程。

主機同步房間、動作、目前／目標點位、基礎／有效 AI Level、移動及死亡次數。Proxy 的 Brain 和 NavMeshAgent 停用，保留狀態供模型顯示及管道音效使用；新增 EnemyActionState 仍由主機執行，ActionId 會傳給其他端。重生與進出管道使用 NetworkTransform.Teleport，不沿兩地之間補間移動。AI 進出管道的單次音效也會廣播給各端。

AI 進入原 OfficeTrigger，或抵達終點 10，都會呼叫既有 `GameManager.EndGame(WinningTeam.PC)`；只接受同一 Runner 的權威 AI。OfficeTrigger 執行時會納入 Enemy／Ignore Raycast 層，保留原本 PC 玩家勝利路徑。未連線測試沒有有效 GameManager 時仍沿用終點離場。

若重建 AI Prefab，執行 `Tools > Asylum > Upgrade Enemy Network Prefabs` 補上／保留網路元件與模型 Animator 引用。工具透過 Unity Prefab API 處理，不需要重接 MainScene 的 Prefab 引用。

## Rock_trap 房間擊殺與重生

Rock_trap 根物件新增 RockTrapRoom：設定 Room Id 為陷阱所屬房間（1～10）。0 代表未設定，不執行房間傷害。Test_traps 場景的本機陷阱與 `Assets/Prefabs/Network/Traps/Rock_trap - Network.prefab` 都已加入；請依正式關卡配置填寫實際編號。

Collider 提前觸發與倒數到期自動落石，都在開始落石時呼叫同一個房間死亡流程。時間到自動觸發原本就存在，保留原有計時、落下與落地後冷卻規則。Network 版僅由 State Authority 呼叫房間效果，避免各連線端重複執行。

每次啟動會先按實際房間範圍拍下當下受影響的所有啟用中 EnemyPatrolBrain；不依賴可能尚未更新的 CurrentRoom、巡邏目標或 Collider 數量。通風管中的怪物與已離場／停用的怪物不在房間受擊名單內。

EnemyDeathRespawn 提供 onDeath／onRespawn 事件。現在的實際流程為發出死亡事件 → 取消 Attack／自訂 action、清除視覺與聲音記憶 → 立即傳送出生點、重設房間與朝向、恢復出生點等待 → 發出重生事件。未加入死亡動畫延遲；可將特效掛到事件，請勿在事件中 Destroy 怪物根物件。此流程處理 AI 怪物，不會將玩家目標的 alive 欄位改成死亡。

房間擊殺僅在每次開始落石時執行一次；重生在同房間也不會因同一次下落反覆死亡。重新拉繩並再次觸發則是另一次陷阱啟動。

### 敵人移動音效

`EnemyMovementAudio` 已綁在 FreddyEnemy、CommanderEnemy、GlitchEnemy 及 MultiModePlayer。AI 依實際平移／NavMeshAgent 移動播放；網路客戶端使用既有的 Moving 同步狀態，允許 Brain 停用的 proxy 正常發聲。玩家操控的 PC 角色依複製後的位置及 character 切換。Freddy／Commander 在等待、原地轉向及傳送時停止；Glitch 站立、轉向或移動時都會持續發聲。停用、離場及被捕時停止；進管使用既有管道音效，不疊加一般腳步聲。音效只在本機呈現，不新增 RPC，也不影響 AI 感知用的噪音範圍。

在 `Assets/Resources/Audio/EnemyMovementAudio.asset` 調整音量、`Gain Decibels` 增益、一般敵人的可聽距離及 Glitch 的三段距離。增益預設 +5 dB（振幅乘以約 1.778），設為 0 可還原原音量；由同一音源上的音訊濾波器套用，不修改原始音檔，AI 與玩家操控版本共用。預設 Freddy、Commander 最遠 15m；Glitch 為 close `[0,3)`、mid `[3,8)`、far `[8,18)`，18m 起停止。距離以敵人音源到本機有效 AudioListener 計算，採用單一循環 3D AudioSource，換段先停止舊片段，無交叉淡化或三個並行音源。三段共用衰減曲線，邊界不會因各段獨立衰減而歸零；Inspector 會維持三個界線遞增。

五個音檔由提供的 enemy_footsteps 資料夾原樣複製，對應 freddy_walk、better_wheel_chair、close／mid／far。重新建立敵人 prefab 後，可執行 `Tools > Asylum > Set Up Enemy Movement Audio` 補綁；已有音效設定資產時保留自訂值，並依目前音檔路徑修復遺失的音檔引用。也可單獨執行 `Tools > Asylum > Repair Enemy Movement Audio Clips`，只補回遺失音檔，保留有效的自訂音檔、+5 dB 增益及距離設定。

### 遊戲事件 2D 音效

`Assets/Resources/Audio/GameEventAudio.asset` 可調整 jumpscare／powerdown 的音檔與各自音量（預設 0.8）。來源為提供的 `Mapbot_jumpscare.ogg` 與 `powerdown.wav`，原樣複製到 `Assets/SFX/GameEvents`。`Tools > Asylum > Set Up Game Event Audio` 可建立缺少的設定資產，不覆蓋既有自訂值。

PC 與 AI Glitch 共用的本機 Jumpscare 協程，在轉頭結束、開始貼臉驚嚇時播放一次 Mapbot 音效。既有 `HasInputAuthority` 與本機 VR Rig 檢查保證只有受害玩家執行；旁觀者／攻擊者不會播放這個 2D 音效。獨立測試攝影機也沿用同一協程。

電量的正常寫入集中在 `GameManager.SetBattery`／`AddBattery`。主機將電量由正值改成零時，以 StateAuthority → All RPC 讓每端播放一次 powerdown；維持零、繼續扣電、正常充電或重設回合電量不會重播，充電後再次耗盡才再觸發。RPC 不重播給事後加入的玩家。兩種聲音都是本機單次 2D AudioSource，不隨距離衰減、不送入 3D 空間化／Reverb Zone，播放後自行清除。

### Commander 忽略玩家

Commander Prefab 的 `EnemyPatrolBrain.ignorePlayers` 已開啟；CommanderRallyAction.Awake 也會補設此值，涵蓋舊場景內的 Commander。該模式不以視線或噪音改變巡邏、不追擊、不搜尋最後目擊／聽見位置，也拒絕透過額外 action 的捕獲接口傷害玩家。原本的點位權重、等待、通風管、終點離場、陷阱死亡及 Rally 增益維持。

`Tools > Asylum > Update Enemy Capture Rules` 只更新 Freddy 的 capture action 與 Commander 的 ignorePlayers 設定，保留原有 Animator、Attack 事件、巡邏參數與技能。Freddy／其他敵人生成工具建立新 Prefab 時也採用上述規則。玩家鍵鼠操控的 FreddyAttackSkill 與 Glitch 背刺入口未在此變更。
