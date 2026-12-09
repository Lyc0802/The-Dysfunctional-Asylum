# 通風管佔用循環音效

MainScene 的 5 條通風管各自管理一輪佔用期間。第一個玩家或敵人進入後，從 `Assets/SFX/vent_footsteps` 的 5 個 vent_walk 音效隨機選一個，在**主地圖的入口和出口**用兩個 3D 音源循環播放同一片段。角色站著不動也會繼續播放。

只要仍有人在管內就維持同一段：新角色加入、部分角色離開及音效播完一輪都不重新抽選。最後一個角色離開後立即停止兩端音源；下一輪重新有人進入才重新抽選。隨機抽選仍可能抽中上一輪相同的片段。

玩家使用目前的位置與存活狀態判斷，包含連線玩家同步過來的位置；AI 使用本機角色目前的位置判斷。死亡重生、離開、停用或移除角色都能釋放佔用，不依賴 OnTriggerExit 計數。各端依該端角色狀態管理音效，每條管道在該端的兩個音源共用同一次抽選。

## 設定

在 Project 選取 `Assets/Resources/Audio/VentFootstepAudio.asset`：

- `Clips`：5 個原始 OGG 音效。
- `Volume`：音量，預設 0.8。
- `Min Distance`／`Max Distance`：3D 線性衰減距離，預設 1／15 公尺。

每輪開始時採用設定，正在播放時不更換片段。兩端沿用 VentTeleportPoint 的 `Exterior Audio Point`，未指定時使用主地圖入口與出口落點。這組循環聲只有 3D，不新增本人 2D 音源，也不新增 AI 感知用的 NoiseSource。

EnemyPatrolPoint 在 Play 時自動替 ID 11～15、具有入口和出口的點位加上 VentFootstepLoop，不需要變更 MainScene。管內範圍由對應獨立管道的靜態 Collider 建立，包含 Vent3 下層直井，排除 Trigger 與連線陷阱。每 0.1 秒更新佔用；同幀的角色查詢由 5 條管道共用。無實體管殼的簡易測試路線改用管內路線端點範圍。

入口與出口使用相同 [AudioSource.PlayScheduled](https://docs.unity.com/en-us/engine/6000.3/script-reference/unityengine/audiosource/playscheduled) 開始時間。元件停用會停止兩端聲音；原本進出時的 ladder_climb 單次音效仍獨立運作。
