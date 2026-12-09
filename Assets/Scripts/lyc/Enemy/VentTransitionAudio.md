# 通風管傳送音效

每次玩家或巡路 AI **成功傳送**進入／離開通風管時，從 `Assets/SFX/ladder_enter` 的三個 ladder_climb 音效隨機選一個。等待靜止一秒、離開 Trigger、被拒絕或 Warp 失敗都不播放；不因同一角色有多個 Collider 而重複播放。

3D 音效固定在主地圖上：入口使用 entrancePortal 的位置；管內出口使用 exitPortal.destination 的主地圖落點。若模型開口與落點不同，可在 VentTeleportPoint 的 `Exterior Audio Point` 指定發聲 Transform；不指定時從既有巡路點關係自動判定。

玩家的傳送由 State Authority 隨機選片段，再透過 PlayerInfo 的 RPC 傳給各端。本人（Input Authority）只建立一個 2D 音源；其他端只建立一個位於該管口的 3D 音源，使用相同片段，避免本人同時收到兩份聲音。巡路 AI 沿用目前各端本機 AI 的傳送流程，成功進出時各播放一個 3D 音效，沒有另加一份網路 AI 音效。

## 調整

選取 Project 的 `Assets/Resources/Audio/VentTransitionAudio.asset`，可在 Inspector 調整：

- `Clips`：隨機音效清單，預設三個原始 OGG。
- `World Volume`／`Traveler Volume`：3D／本人 2D 音量，預設各 0.8。
- `Min Distance`／`Max Distance`：3D 距離，預設 1／15 公尺，使用線性衰減。

各音效有獨立的短期 AudioSource，能重疊播放，播完自行釋放。音效不新增 AI 感知用的 NoiseSource，也不更動聲音或環境 Mixer。原始檔保留其聲道，不變更既有音效匯入設定。

入口與出口由既有 `EnemyPatrolPoint` 引用辨識，不需改動 MainScene 的場景序列化資料。其他沒有巡路點關係的傳送點，可用 Exterior Audio Point 手動指定。

使用 Unity 6000.3 [AudioSource.spatialBlend](https://docs.unity.com/en-us/engine/6000.3/script-reference/unityengine/audiosource/spatialblend) 與 [AudioSource.Play](https://docs.unity.com/en-us/engine/6000.3/script-reference/unityengine/audiosource/play) 播放。
