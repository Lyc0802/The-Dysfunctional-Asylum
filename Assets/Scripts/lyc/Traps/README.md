# Vent Snare

`vent_snare` 是通風管內的可開關機關。開啟時顯示一片方塊並啟用 Trigger；關閉時隱藏方塊並停用 Trigger。預設關閉，開啟後持續有效，能處理多隻敵人，直到控制面板將它關閉。

VR 玩家不受傷，也不會被方塊擋住。AI 與 PC 操控的敵人接觸時呼叫共用 `EnemyDeathRespawn.DieAndRespawn()`，發出死亡事件、清除追擊／通風狀態，立即傳送回出生點並恢復巡邏等待。`onEnemyKilled` 在該次死亡流程後提供受影響的 EnemyDeathRespawn；`onOpened`／`onClosed` 可綁定之後的提示或音效。

## Prefab 與場景位置

- 本機：`Assets/Prefabs/Traps/vent_snare.prefab`，使用 `VentSnare`。
- 連線：`Assets/Prefabs/Network/Traps/vent_snare - Network.prefab`，開關綁定 `NetworkVentSnare`。
- MainScene 的五個通風管各已放置一個連線版 `vent_snare`，全部預設關閉；位於入口傳送後至第一個管內轉折／出口前的直線中段。新版五條 L 型通道均以入口落點與第一個 AI 轉角的中點定位，擋板法線沿行進方向。

根物件以通道地板為定位點。Prefab 方塊／Trigger 預設寬 1.8m、高 2.8m、厚 0.12m，使用既有金屬材質；MainScene 已適配為寬 1.9m、高 2.9m、厚 0.12m，與 2m × 3m 的管內四周各留 5cm。`Install Vent Snares in MainScene` 會重新定位及調整既有擋板，並保留機關與面板的引用。可調整根物件 Scale，一起縮放外觀與判定範圍；選取根物件可看到機關範圍 Gizmo。`Start Open` 決定進入 Play 時是否已開啟。

## 未來控制面板的接口

MainScene 已透過總控制面板接線。其他 UnityEvent 可直接綁定對應元件的方法：

- `Open()`：開啟。
- `Close()`：關閉。
- `Toggle()`：切換。
- `SetOpen(bool)`：套用 Toggle／開關的布林值。

MainScene 使用連線版，請綁定 `NetworkVentSnare` 的方法。該元件向 State Authority 請求開關，並以 Networked IsOpen 在各端呈現；尚未啟動 Runner 的獨立測試可直接本機切換。可在該元件的右上角選單執行 Open Snare／Close Snare／Toggle Snare 測試。

機關開關使用既有同步狀態；連線 AI 與 PC 敵人的死亡僅由 State Authority 判定，客戶端保留機關呈現。

## 碰撞處理

一般碰撞使用 OnTriggerEnter／Stay，並確認目前仍重疊，避免重生後的舊物理事件重複擊殺。現有 AI 在 Vent 狀態直接移動 Transform，所以 `EnemyPatrolBrain.UpdateVent` 另在每次管內移動前掃過 CapsuleCollider 的完整路段，處理高速穿過薄板及開啟時已站在機關內的情況；傳送點的瞬移不會被當成連續移動掃過。沒有啟用機關時不執行物理掃描。

Editor 選單：`Tools > Asylum > Create Vent Snare Prefabs` 建立缺少的 Prefab；`Install Vent Snares in MainScene` 補回缺少的機關，並更新既有機關的位置、朝向與寬高；保留原實例、開關設定及事件綁定。

實作參照 Unity 6000.3 的 [PhysicsScene.CapsuleCast](https://docs.unity.com/en-us/engine/6000.3/script-reference/unityengine/physicsscene/capsulecast)、[Physics.ComputePenetration](https://docs.unity.com/en-us/engine/6000.3/script-reference/unityengine/physics/computepenetration) 與 [OnTrigger events](https://docs.unity.com/en-us/engine/6000.3/manual/physics-section/physics-overview/collision-section/collider-interactions/ontrigger)。

# Vent Fire

`vent_fire` 每次啟動在整條管道播放一輪火焰，持續 3 秒。第 3 秒只對當時仍在該管內的所有怪物與玩家執行死亡／重生；提前離開可避開，期間進入並留到判定時也會中招。噴火期間重複啟動不會重設時間，結束後預設冷卻 10 秒。玩家回到其 PC／VR 出生點，發出 EnemyTarget.onCaptured 死亡事件並恢復存活，不額外扣電。

在 `Room 10 Master Control Panel` 根物件的 `TrapControlPanel > Vent Fire Cooldown Seconds` 可調整冷卻，0 代表不加額外冷卻。各管道獨立計時；修改於下一輪啟動時採用，冷卻中的重複按壓不會延長或縮短既有計時。面板顯示 `COOLDOWN Ns` 倒數，冷卻結束後才可再啟動。獨立未綁面板的 vent_fire 仍預設冷卻 10 秒；連線版以 Networked TickTimer 同步，直接呼叫本機 VentFire.Fire 也會轉交連線版處理。

- 本機 Prefab：`Assets/Prefabs/Traps/vent_fire.prefab`，使用 `VentFire`。
- 連線 Prefab：`Assets/Prefabs/Network/Traps/vent_fire - Network.prefab`，使用 `NetworkVentFire`。
- MainScene 五條管道各已安裝一個連線版，預設未啟動。新版每條 L 型通道都依 `Floor A/B` 與 `Ceiling A/B` 分成兩段傷害範圍與火焰，涵蓋轉角及出口；Vent3 已移除舊版下層直井範圍。各管分開判定，不依所有管道共用的房間 0 判定。

其他 UnityEvent 可綁定 **NetworkVentFire.Fire()**（或 `Open()`、`SetOpen(true)`）。布林開關的 false 不會中止已開始的一輪。沒有 Runner 時可用同一接口在 Play Mode 本機測試；元件右上角也有 `Fire Burst (Play Mode)`。連線時請綁 NetworkVentFire，而非底下的 VentFire，以確保請求與計時經 State Authority 同步。需要計入面板耗電時，應經過 TrapControlPanel.Press，而非直接呼叫機關。

根物件位於管道第一段地面高度。`Regions` 指向子物件的 BoxCollider，定義管內範圍；這些 Collider 刻意停用，不影響通行，也不依賴 Trigger 事件。可以調整其 Transform／Size 以配合管道，粒子的發射範圍會在啟動時跟隨對應 BoxCollider；新增範圍時也要將該物件的 ParticleSystem 加入 `Flames`。根物件 Scale 會同時影響判定與火焰。選取機關可看橘色範圍線。

火焰使用本專案的 URP 粒子 Shader／材質。`onStarted`、`onFinished` 可接提示與音效，onFinished 會在死亡判定後發出。連線版使用 TickTimer，遠端中途加入只呈現剩餘火焰，不重播已結束的傷害；正式玩家與連線 AI 由 State Authority 處理死亡；獨立測試的本機 AI 維持原有死亡重生流程。

Editor 選單 `Tools > Asylum > Create Vent Fire Prefabs` 建立缺少的 Prefab；`Install Vent Fires in MainScene` 依目前管道的地板與天花板重建範圍，會更新既有機關、移除不再使用的區域，保留原機關與面板引用。粒子發射量、起始爆發數量與最大粒子數會依各段體積配置，長通道不再沿用短通道的 600/s 上限。之後改動管道幾何時可重新執行這兩個 Install 選單。

MainScene 的 Room 10 總控制面板已連接全部 8 扇門、6 個落石陷阱與五組擋板／火焰。門拉桿向下關門、向上開門；落石按鈕升起石頭並啟動 10 秒觸發窗口。配置與擴充方式見同目錄 `ControlPanel.md`。

面板接上既有 GameManager 共用電量：每扇面板關閉的門、每片面板啟用的擋板各耗最大電量 0.15%／秒；落石與火焰每次成功面板啟動各扣 2%。設定與落石／火焰各自預設 10 秒的冷卻都集中在面板 Inspector。手動或直接 API 啟動不扣這些費用。電量不足禁止面板啟動；歸零時自動打開面板關閉的門並收起面板啟用的擋板，已付費的一次性機關繼續完成。

## PC 操控角色的陷阱死亡

落石、通風管擋板、門及捕獸夾都能辨識 `PlayerInfo.Device == PC`，不依選擇 Freddy、Glitch 或 Commander 而改變。玩家根物件或其子 Collider 都會找到同一個 `EnemyDeathRespawn`；首次接觸時自動補上此元件，不必重新綁定場景／Prefab。落石先快照指定房間內的 AI 與 PC，才逐一處理死亡；通風管擋板保留實際重疊檢查，門保留貼近地板才擊殺的限制，捕獸夾保留閉合 0.5 秒後擊殺及 DeathCount 防重複判斷。擋板的 `onEnemyKilled` 現在也可能收到 PC 根物件上的 EnemyDeathRespawn。

PC 路徑呼叫現有 `GameManager.TryKillPlayerFromTrap`：發出 `RPC_NotifyTrapDeath`／`EnemyTarget.onCaptured`，傳送至 GameManager 的 PC Spawn Point 並恢復存活。不扣額外電量、不結束回合、不變更角色。沒有可用出生點、已被捕、不同 Runner 或沒有 State Authority 時不執行；AI 保留原本出生點／巡邏重設。

落石、擋板、門與捕獸夾不因這次整合而殺死 VR 玩家。Vent Fire 仍在第 3 秒殺死管內的 PC、VR 與 AI；PC 火焰死亡也更新同一個 DeathCount，避免尚未結算的捕獸夾再次擊殺已重生的角色。

## Bear Trap 回合重設

Begin 成功開始新回合時，GameManager 會重設同一 Runner 的所有 NetworkBearTrapTrigger，以及同物理世界的本機 bear_trap_trigger（包含暫時未啟用的物件）。清除觸發、閉合進度、待處理的接觸、受害者及 0.5 秒延遲擊殺，停止觸發音效，將兩片夾口恢復至最初記錄的 localRotation。連線版的狀態由 State Authority 寫入，既有 CloseProgress 在各端呈現張開姿勢；停止音效以 RPC 通知所有端，不必重綁 Begin 或 Prefab。

重設後可再次觸發；回合進行中重複呼叫 StartGame 仍由既有 Lobby 狀態檢查忽略。舊接觸若在角色已傳送離開後才送達，不會重新觸發。單機版的閉合動畫也改以本次觸發後的經過秒數插值，避免第二回合受累計遊戲時間影響而立即跳角度。

## 門與 PC 角色的接觸擊殺

DoorFloorImpact 現在檢查移動門上的所有已啟用實體 Collider（門板與把手），排除抓取偵測用的 Trigger。原本只用 Door_self 的 BoxCollider 做 OverlapBox，PC 的 CharacterController 會先被把手擋住，因此門板沒有重疊時漏判。控制器與實體表面接觸時，改依 center／height／radius／skinWidth 及世界縮放檢查膠囊，不依賴控制器在物理重疊查詢中的形狀；一般敵人 Collider 仍使用接觸距離篩選。

門底到地板的 killFloorDistance 預設 0.3m 規則保留，門抬高時不殺人。每個角色根物件仍只觸發一次死亡／重生，VR 玩家不受影響；連線門沿用 State Authority 判定與既有死亡、擊殺音效 RPC，不需改綁場景或 Prefab。查詢前同步本幀 Transform，門接觸與地板掃描都使用門所在的 PhysicsScene。Enemy Contact Padding 只是一般 Collider 查詢的候選範圍，不是額外的擊殺半徑。

PC 玩家清單在各門之間共用同幀快照，角色位置／尺寸仍在判定當下讀取。實體門 Collider 在 Awake 快取；編輯模式調整原有 Collider 尺寸或縮放不需要重新接線。

### 熊夾與落石繩子抓取

連線版 Bear_trap 的根物件已補上 Rigidbody、Grabbable、控制器／手部互動元件及獨立 GrabArea。NetworkBearTrapGrab 委派給 SDK GrabFreeTransformer，並透過既有 GrabSync 保留 VR 抓取權；通過授權的移動與旋轉由 State Authority 複製給其他玩家。它取代原本根物件的 NetworkTransform，避免兩套位置更新互相覆蓋。Rigidbody 保持 kinematic、不使用重力、不施加投擲速度；放開後保留放置位置。原本的敵人觸發 Collider、閉合、擊殺及 Begin 重設流程保持。

連線版 Rock_trap 的 rope_grabable 下新增 GrabArea/CapsuleCollider，為獨立 Trigger。Radius 預設 1.5（原本實體繩子的 Radius 約 0.5），抓取半徑增加為三倍；保留原實體 Collider、模型尺寸與 Rock_Fall_Trigger。實際距離會跟隨父物件 Scale；目前 MainScene 六組繩子的抓取半徑為 22.5 或 30 cm。可在該 GrabArea 的 Inspector 繼續調整 Radius。

`Tools > Asylum > Repair Trap Grabs` 可重建上述 Prefab 抓取設定；MainScene 的 4 個熊夾與 6 個落石陷阱透過 Prefab 繼承更新。

熊夾同時支援近距離與 remote grab：`ISDK_DistanceGrabInteraction` 上的 DistanceGrabInteractable／DistanceHandGrabInteractable 共用根 Rigidbody、Grabbable 與 MoveTowardsTargetProvider，將物件拉到手邊。GrabSync 的 Distance Controller Grabs／Distance Hand Grabs 與近距離元件一起管理，依 VR 身分與佔用狀態啟用／停用；未手動指定陣列時會在該 Grabbable 下自動尋找。`Tools > Asylum > Repair Bear Trap Remote Grab` 可只修復熊夾 Prefab 的這些設定。

熊夾的接觸觸發會先排除 VR 玩家：包含 PlayerInfo.Device == VR 的本體／子 Collider，以及獨立本機 VR Rig 下的手部、輪椅或滑板 Collider（透過 Vehicle／RigAnchor 辨識，未綁定玩家時也忽略）。單機 bear_trap_trigger 與連線 NetworkBearTrapTrigger 都在 Layer 判定前過濾，不會因 VR 接觸而閉合或播放觸發音效；AI 與 PC 敵人沿用原觸發及死亡流程。
