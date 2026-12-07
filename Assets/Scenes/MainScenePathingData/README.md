# MainScene 敵人路網

MainScene 的 `Enemy Pathing` 根物件保存 `EnemyPatrolNetwork`，其 `Points` 已按 ID 1～15 排列。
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

使用最後確認的連線表與等待值。11／12 的等待是 0，其餘通風點是 5 秒。

- 主地圖 `Entrance` 的 `VentTeleportPoint.Destination` 指向原有管道入口下的 `Destination` 子物件，進管後與入口 Trigger 保持 3 公尺距離。
- 管道入口 `Vent Teleport Point` 的 Destination 指向主地圖入口下的 `Return Landing`，供玩家退回入口；落點在主地圖 Trigger 後方 2 公尺，避免立刻再次傳送。
- 管道終點 `Vent Teleport Point (1)` 的 Destination 指向主地圖的 `Exit Landing`。出口是落點，沒有反向進管 Trigger，維持單向出口。
- `EnemyPatrolPoint.Entrance Portal` 引用主地圖入口，`Exit Portal` 引用管道內終點。AI 自行執行傳送，Collider 傳送腳本會略過 AI，避免兩套位移同時執行。
- 原有十個管道傳送點及其 Destination 子物件的位置、旋轉、縮放保持不變。Vent3 具有上下平台，點位 14 另有兩個 `Vent Route` 轉折點，讓 AI 抵達平台邊緣後才下降。
- 傳送點沿用 Prefab 的允許 Layer：Player、Enemy、Ignore Raycast。新增敵人時確認根物件 Layer 也在允許清單內。

## 導航與調整

`Map` 的 NavMeshSurface 使用目前 Map 階層內的 Physics Colliders 烘焙，資料為 `MainMapNavMesh.asset`；獨立管道不需要 NavMesh，AI 在 Vent 狀態依路徑與 ventSpeed 移動，出口回到主地圖 NavMesh。

自主 AI 使用這 15 個場景點位作為 `EnemyPatrolBrain.Points`，並指定所需 Spawn Point。下面的臨時測試物件會自動接線；正式生成流程仍需另外接入 Fusion 權威與同步。不要使用玩家操控版 Freddy 作為 AI。

移動房間或牆壁後，在 Map 的 NavMeshSurface 重新 Bake，並一起檢查 Room Volumes 和傳送落點。移動通風入口時，同步移動對應巡邏點；調整出口時修改 `Exit Landing`，保留其在正確房間內且可銜接 NavMesh。權重與等待秒數可直接在各點位 Inspector 修改。

## 臨時敵人測試控制

在 MainScene 選取 `Temporary Enemy Test Spawner`，以 Inspector 的 `Groups` 調整測試敵人。預設為 1 隻 Freddy，從點位 1 出生。

- `Enemy Prefab`：選擇敵人種類。目前已有的自主 AI 是 `Assets/Prefabs/Enemies/FreddyEnemy.prefab`；以後新增帶有 EnemyPatrolBrain 的 AI Prefab 也可直接放入。
- `Count`：該組數量，0 不生成；`Enabled` 可暫停該組。新增多組即可混合不同敵人與設定。
- `Spawn Point`：該組出生點，可選路網中的 1～9；留空使用點位 1。10 是離場點，11～15 是通風點，不作為測試出生點。
- `Override Settings`：開啟時套用下方 Settings 的速度、通風權重、AI Level、aggression、視距／視角、捕獲距離、搜索及導航參數；關閉時保留 Prefab 原有參數。aggression 目前仍為保留值。
- `Spawn On Play`：進入 Play 時自動生成。生成物件位於此控制物件下的 `Spawned Test Enemies`，並自動接好 Network 的 Points 與各組出生點。

在 Play 中修改 Inspector 後，使用元件右上角選單的 **Respawn Test Enemies (Play Mode)** 重新套用；舊測試敵人會先停用並清除。AI Level 於新實例 Start 時重新取樣。**Clear Test Enemies (Play Mode)** 只清除此控制物件生成的敵人；停用此元件也會清除。Play 中的 Inspector 調整遵循 Unity 原有規則，停止 Play 後不保存，需保留的數值請在非 Play 狀態設定。

控制物件標記為 `EditorOnly`，不會包含在遊戲 Build。若刪掉後還要重建，可使用 **Tools > Asylum > Add Temporary Enemy Test Spawner**。這是 Editor 內的本機 AI 測試工具，並非多人遊戲的網路生成器。
