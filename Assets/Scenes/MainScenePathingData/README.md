# MainScene 敵人路網

MainScene 的 `Enemy Pathing` 根物件保存 `EnemyPatrolNetwork`，其 `Points` 已按 ID 1～15 排列。

Temporary Enemy Test Spawner 已支援 Fusion：連線時由主機在 InGame 生成，客戶端只接收位置／動作／動畫與狀態，返回 Lobby 時清除。直接從 MainScene Play 仍可本機測試。AI 進入辦公室的既有勝利 Trigger 或抵達終點 10 時，沿用 PC 隊伍的 EndGame 流程。
`Patrol Points` 保存各點位、權重、等待秒數；`Room Volumes` 保存實際房間範圍；`Main Map Vent Portals` 保存主地圖入口、出口落點及回入口落點。

點位 1～10 的房間 ID 等於點位 ID；通道之間是房間 0。模型原本的 Room 名稱保留，對照如下。

| AI 房間／點位 | Map/Rooms 下的物件 |
|---|---|
| 1 | Room 8 |
| 2 | Room 7 |
| 3 | Room 6 |
| 4 | Room 3 |
| 5 | Room 4 |
| 6 | Room 0 |
| 7 | Room 5 |
| 8 | Room 1 |
| 9 | Room 2 |
| 10 | Main Room |

## 通風管配對

| 點位 | 管道物件 | 主地圖入口房間 | 主地圖出口房間 | 入口等待秒數 |
|---|---|---|---|---|
| 11 | Vent/Vent4 | 1 | 5 | 0 |
| 12 | Vent/Vent0 | 2 | 7 | 0 |
| 13 | Vent/Vent2 | 7 | 10 | 5 |
| 14 | Vent/Vent3 | 9 | 10 | 5 |
| 15 | Vent/Vent1 | 6 | 10 | 5 |

使用最後確認的連線表與等待值。11／12 的點位基礎等待是 0，其餘通風點是 5 秒。所有傳送點另有至少 1 秒的連續靜止要求；AI 在入口的點位等待可同時計入這 1 秒，出口也須靜止滿 1 秒才傳出。

- 主地圖 `Entrance` 的 `VentTeleportPoint.Destination` 指向原有管道入口下的 `Destination` 子物件，進管後與入口 Trigger 保持 3 公尺距離。
- 管道入口 `Vent Teleport Point` 的 Destination 指向主地圖入口下的 `Return Landing`，供玩家退回入口；落點在主地圖 Trigger 後方 2 公尺，避免立刻再次傳送。
- 管道終點 `Vent Teleport Point (1)` 的 Destination 指向主地圖的 `Exit Landing`。出口是落點，沒有反向進管 Trigger，維持單向出口。
- `EnemyPatrolPoint.Entrance Portal` 引用主地圖入口，`Exit Portal` 引用管道內終點。AI 自行執行傳送，Collider 傳送腳本會略過 AI，避免兩套位移同時執行。
- 原有十個管道傳送點及其 Destination 子物件的位置、旋轉、縮放保持不變。Vent3 具有上下平台，點位 14 另有兩個 `Vent Route` 轉折點，讓 AI 抵達平台邊緣後才下降。
- 傳送點沿用 Prefab 的允許 Layer：Player、Enemy、Ignore Raycast。新增敵人時確認根物件 Layer 也在允許清單內。

`VentTeleportPoint.Stationary Seconds` 預設 1 秒，`Stationary Position Tolerance` 預設 0.02 公尺。角色腳底須位於 Trigger 範圍內，根位置累積位移超過容許值或離開範圍會重新計時，轉頭不重算。多個身體 Collider 共用同一角色的計時，單一 Collider 離開不會誤清除其他接觸；Collider 停用、角色停用和傳送點停用均清除／重算。玩家沿用 State Authority 執行傳送；AI 由腦部執行同樣的靜止等待，Trigger 腳本略過 AI，避免重複傳送。

Vent3 出口原傳送點的根位置低於下層地板，已增加 `AI Standing Position` 子物件，作為 `AI Standing Point`，腳底在下層地板上方約 0.02 公尺。原傳送點及 Destination 的位置不變。管內移動只旋轉角色的水平朝向，下降時維持碰撞體直立，避免整個膠囊橫躺進後牆。

目前五條管道淨寬約 2 公尺，上層／直管淨高約 3 公尺；三種 AI 碰撞體均為直徑 0.7、高 1.8 公尺。現有外觀包圍盒約為 Freddy 1.835×1.8、Glitch 0.9×1.8、Commander 1.026×1.8 公尺（寬×高）。Freddy 側邊餘裕最少。已檢查管內路線的 4,941 個膠囊位置，並實測三種 AI 各通過五條管道。AI 管內使用既定轉折路線，不會自動繞過後續新增的障礙。

## 導航與調整

`Map` 的 NavMeshSurface 使用目前 Map 階層內的 Physics Colliders 烘焙，資料為 `MainMapNavMesh.asset`；獨立管道不需要 NavMesh，AI 在 Vent 狀態依路徑與 ventSpeed 移動，出口回到主地圖 NavMesh。

自主 AI 使用這 15 個場景點位作為 `EnemyPatrolBrain.Points`，並指定所需 Spawn Point。下面的臨時測試物件會自動接線；正式生成流程仍需另外接入 Fusion 權威與同步。不要使用玩家操控版 Freddy 作為 AI。

移動房間或牆壁後，在 Map 的 NavMeshSurface 重新 Bake，並一起檢查 Room Volumes 和傳送落點。移動通風入口時，同步移動對應巡邏點；調整出口時修改 `Exit Landing`，保留其在正確房間內且可銜接 NavMesh。權重與等待秒數可直接在各點位 Inspector 修改。

Inspector 內的權重是基礎值；選下一點時所有 AI 共用有效 AI Level 的倍率：F 乘 `1 + AI/40`，V 乘 `ventWeight × (1 + AI/20)`，B 乘 `1 + max(0, 1 - AI/10)`，S 不變。有效 AI 包含 Commander 的暫時 +2；既有權重 0 保持 0，已選定的目的地不因倍率改變而重抽。

## 臨時敵人測試控制

在 MainScene 選取 `Temporary Enemy Test Spawner`，以 Inspector 的 `Groups` 調整測試敵人。預設為 1 隻 Freddy，從點位 1 出生；Glitch、Commander 各有一組，Count 預設為 0，需要測試時增加數量。

- `Enemy Prefab`：選擇敵人種類。`Assets/Prefabs/Enemies/` 內已有 `FreddyEnemy.prefab`、`GlitchEnemy.prefab`、`CommanderEnemy.prefab`；以後新增帶有 EnemyPatrolBrain 的 AI Prefab 也可直接放入。
- `Character`：對應 MainScene 的 ENEMY SETUP 面板 的敵人種類；現有三組已指定 Freddy／Glitch／Commander。
- `Count`：該組數量，0 不生成；`Enabled` 可暫停該組。新增多組即可混合不同敵人與設定。
- `Spawn Point`：該組出生點，可選路網中的 1～9；留空使用點位 1。10 是離場點，11～15 是通風點，不作為測試出生點。
- `Override Settings`：開啟時套用下方 Settings 的速度、通風權重、AI Level、aggression、視距／視角、捕獲距離、搜索及導航參數；關閉時保留 Prefab 原有參數。aggression 目前仍為保留值。
- `Spawn On Play`：進入 Play 時自動生成。生成物件位於此控制物件下的 `Spawned Test Enemies`，並自動接好 Network 的 Points 與各組出生點。
- `Use Menu Settings`：有 MainScene 的 ENEMY SETUP 面板 的設定時，以選單的 Count 與 AI Level（0～20）覆蓋該組的這兩項值。其他設定仍沿用此物件；沒有選單資料或關閉此選項時，沿用 Inspector 的 Count／Enabled／Settings。

在 Play 中修改 Inspector 後，使用元件右上角選單的 **Respawn Test Enemies (Play Mode)** 重新套用；舊測試敵人會先停用並清除。AI Level 於新實例 Start 時重新取樣。**Clear Test Enemies (Play Mode)** 只清除此控制物件生成的敵人；停用此元件也會清除。Play 中的 Inspector 調整遵循 Unity 原有規則，停止 Play 後不保存，需保留的數值請在非 Play 狀態設定。

控制物件現已移除 `EditorOnly`，可在 Player 中生成選單指定的敵人。若刪掉後還要重建，可使用 **Tools > Asylum > Add Temporary Enemy Test Spawner**。VR 選單配置經 GameManager 同步，各端沿用相同的種類、數量與等級；AI 本身的位置／動畫仍是本機流程，並非 Fusion 網路敵人。

Glitch／Commander 的技能設定在各自 AI Prefab 的 `GlitchBackstabAction`／`CommanderRallyAction` 元件上；測試物件的 Settings 仍負責一般 AI 參數。Commander 預設讓所有 AI 暫時 +2 級、持續 10 秒；相同增益不疊加，再次施放刷新時間。技能規則詳見 `Assets/Scripts/lyc/Enemy/README.md`。

Glitch 的 `Proximity Kill Distance` 預設為 1 公尺，可直接在 `GlitchEnemy.prefab` 調整；此範圍內不需繞到背後或抽中點位技能，即可立即捕獲玩家，仍保留遮擋檢查。設為 0 可關閉這個近距離保底機制。

## 通風管傳送音效

通風管傳送已加上隨機 ladder_climb 音效：玩家本人聽 2D，其他端在主地圖對應入口／出口聽 3D；巡路 AI 進出也在主地圖管口播放 3D。設定在 `Assets/Resources/Audio/VentTransitionAudio.asset`，詳細位置與調整方式見 `Assets/Scripts/lyc/Enemy/VentTransitionAudio.md`。

管內有玩家或敵人時，兩個主地圖管口會再播放同一段循環 vent_walk 音效。每條管道在第一人進入時抽選，最後一人離開才停止；有人加入或部分離開不重抽。設定在 `Assets/Resources/Audio/VentFootstepAudio.asset`，規則見 `Assets/Scripts/lyc/Enemy/VentFootstepLoop.md`。

## 通風管機關 vent_snare

MainScene 的五條管道各有一個預設關閉的 `vent_snare`，使用連線 Prefab，放在管內直線中段；Vent3 位於上層。開啟時顯示方塊，怪物碰到後走既有死亡／回出生點流程，玩家可通過。已接上 Room 10 總控面板；其他事件也可綁定 `NetworkVentSnare.Open`／`Close`／`Toggle`／`SetOpen(bool)`。操作與 Prefab 接法見 `Assets/Scripts/lyc/Traps/README.md`。

## 通風管機關 vent_fire

五條管道各有一個預設未啟動的連線版 `vent_fire`，覆蓋各自的管內空間，包含 Vent3 的下層直井。控制面板可綁定 `NetworkVentFire.Fire()`：噴火 3 秒，第 3 秒殺死當下仍在該管內的怪物與 PC／VR 玩家並重生；之後預設冷卻 10 秒，可在總控制面板的 `Vent Fire Cooldown Seconds` 調整，各管道獨立計時。範圍使用停用的 BoxCollider 作定義，不阻擋通行。詳見 `Assets/Scripts/lyc/Traps/README.md`。

## Room 10 總控制面板

主場景根物件 `Room 10 Master Control Panel` 已放在 Room 10 南側後牆，約 `(-7, 1.25, 103.37)`，朝向房內。四區合計 24 格：8 支門拉桿、6 顆落石按鈕、5 支通風管擋板拉桿、5 顆火焰按鈕，全部已接線。門編號是 4-1、6-1／6-2、7-1、8-1／8-2、9-1／9-2；向下關門並保持，向上開門。落石使用實際房間 3～8 的編號，按下升起石頭並啟動 10 秒窗口，碰撞或到期時落下；落地後預設冷卻 10 秒，改在面板的 Rock Cooldown Seconds 統一調整。通風管控制對應 11～15。實際狀態由各機關同步，尚未啟動 Runner 時也可本機操作。面板啟用的門／擋板每個耗電 0.15%／秒，落石／火焰每次成功啟動扣 2%，皆以最大共用電量計算，參數集中於面板 Inspector。手動啟動不扣這些費用；不足禁止啟動，歸零時開啟面板關閉的門、收起面板啟用的擋板。編號、擴充方式及互動說明見 `Assets/Scripts/lyc/Traps/ControlPanel.md`。
