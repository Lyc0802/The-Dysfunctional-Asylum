# Room 10 總控制面板

MainScene 根物件 `Room 10 Master Control Panel` 位於 Room 10 南側內牆，世界位置約 `(-7, 1.25, 103.37)`，朝向房內。該牆面背對敵人預設出生點（點位 1）。面板避開房間中央，控制中心高度約 0.69～1.47m，可沿牆移動輪椅操作各區。

## 配置與編號

| 分區 | 控制 | 編號 | 目前功能 |
|---|---|---|---|
| DOORS | 8 支拉桿 | 4-1、6-1、6-2、7-1、8-1、8-2、9-1、9-2 | 向下關門並保持，向上開門 |
| ROCKFALL | 6 顆按鈕 | 3-1、4-1、5-1、6-1、7-1、8-1 | 升起石頭並啟動 10 秒觸發窗口 |
| VENT SNARE | 5 支拉桿 | 11～15 | 開／關對應通風管擋板 |
| VENT FIRE | 5 顆按鈕 | 11～15 | 噴火 3 秒，結束後預設冷卻 10 秒，可於面板 Inspector 調整 |

一般機關編號是「房間－機關序號」。通風管沿用巡路點編號，面板也標示入口／出口房間：11 是 1→5；12 是 2→7；13 是 7→10；14 是 9→10；15 是 6→10。這些編號與場景 Vent0～4 的物件名稱不同。

目前共 24 格，面板寬度 5.5m。門依鄰近房間分組，同房間由靠近 Room 10 的門開始編號；6-1／8-1 是原本 Room 10 的兩個入口。落石編號使用實際場景位置（3～8），已同步設定各陷阱的 RockTrapRoom.Room Id。編號是標示文字，實際目標以 Inspector 引用為準。

編號在每個開關上方。狀態文字：`NOT WIRED`（未接線，琥珀色燈）、`OFF`／`ON`（擋板開關，開啟為綠燈）、`READY`／`FIRING`（火焰待命／釋放中，釋放為橙紅燈）；有 Runner 但目標還沒註冊時顯示 `OFFLINE`。待命機關的電量不足時顯示 `NO POWER`（琥珀色燈）。

門另顯示 `OPEN`／`OPENING`／`CLOSED`／`CLOSING`。落石顯示 `ARMED Ns`、`FALLING`、`COOLDOWN` 或 `IN USE`；可再次使用時顯示 `READY`。

火焰的冷卻在總控制面板根物件的 `TrapControlPanel > Vent Fire Cooldown Seconds` 調整，預設 10 秒，設為 0 可取消額外冷卻。五條管道共用這個設定，各自計時：一條在冷卻時，其他待命管道仍可使用。噴火期間顯示 `FIRING`，結束後顯示 `COOLDOWN Ns`，冷卻結束才回到 `READY`。每輪啟動時採用當下設定，修改不會改變已在進行的冷卻。連線時以 State Authority 的設定與計時為準。

## 門與落石

門由 NetworkDoorSlide 的 `SetPanelClosed(bool)` 接收命令，使用 `Panel Slide Speed` 移動（預設 2m/s）。面板關門優先於原有自動回升，直到拉桿上推開門。開到頂後解除面板移動模式，原有雙把手手動操作與 AutoReturn 設定仍可使用。每扇門的 DoorFloorImpact 已指定實際地板，避免門框被誤認為地板而擋住下降；原有觸地音效與接觸敵人死亡處理仍保留。

落石時間在面板根元件 `Rock Trigger Seconds` 設定，Prefab 預設 10 秒，目前 MainScene 覆寫為 5 秒。按鈕會以「秒數 ÷ Seconds Per Lifted Meter × Panel Lift Height Multiplier」求出相對原點高度，再受 Max Lift Height 與繩長限制；比例為 0 時使用最大拉起高度。連線版落石 Prefab 的高度上限已由 2m 提高至 4m，面板高度倍率預設為 2；主場景的 Seconds Per Lifted Meter 為 10，因此 5 秒按鈕抬升高度由 0.5m 提高至 1m，設為 10 秒則由 1m 提高至 2m。即使高度受限，面板觸發窗口仍使用設定的秒數，不會永久更改陷阱本身的時間／高度比例或高度上限。手動拉繩的高度上限同為 4m，每次拉繩的位移比例維持原設定。

觸發窗口中，有外部 Collider 進入原有 Trigger 就提早落下；到期沒有碰撞也會自動落下。沿用原有房間內敵人死亡／重生與落地後冷卻。倒數、落下、冷卻或有人抓繩時，重複按壓不會重設時間或強搶繩子。之後正常手拉繩子仍依原本的高度／時間比例計算。

落石在落地後預設冷卻 10 秒，在面板根元件 `Rock Cooldown Seconds` 統一調整，0 可取消冷卻。各陷阱獨立計時，面板啟動與手動放繩都採用此設定；冷卻期間也不能手動拉起。啟動／放繩時記錄當下冷卻設定，之後修改只影響下一輪。未綁面板的連線版 Prefab 使用自己的 `Cooldown Seconds`，預設同為 10 秒。

## 電力

使用現有 `GameManager.currentBattery` 共用電量，由 State Authority 扣除；以下單位皆為最大電量的百分比。設定集中在總控面板根物件 `TrapControlPanel` 的 Power 區域。

| Inspector 設定 | 預設 | 扣電時機 |
|---|---|---|
| Door Drain Percent Per Second | 0.15 | 每扇由面板關閉的門，每秒扣電（包含下降中） |
| Vent Snare Drain Percent Per Second | 0.15 | 每片由面板啟用的擋板，每秒扣電 |
| Rock Activation Cost Percent | 2 | 每次面板成功升起並啟動落石時扣一次 |
| Vent Fire Activation Cost Percent | 2 | 每次面板成功開始噴火時扣一次 |

同時啟用多個機關會累加耗電。重複開啟已開啟的拉桿不會重複計費；落石／火焰忙碌、冷卻或啟動失敗時不扣電。手動抓繩、手動拉門、直接呼叫機關 API 都不計入面板耗電；已由面板啟動並持續運轉的門／擋板則持續扣電到關閉為止。

電量不足以支付單次費用時拒絕啟動落石／火焰；門／擋板需要剩餘電量大於 0 才能啟用。開門、收起擋板不需電量。電量歸零（包括由其他系統扣至零）時，面板會自動打開自己關閉的門、收起自己啟用的擋板；手動啟用的機關不受這個流程影響。已付費的落石倒數／落下與三秒火焰仍正常完成。停用面板也會釋放其持續耗電機關。

沒有 Runner／GameManager 的獨立 Play Mode 可免費測試機關；連線面板尚未取得有效共用電量時禁止啟動。面板不另建獨立電池。

## 互動與同步

- 拉桿使用 Meta Interaction SDK 的 Grabbable、GrabInteractable 與 HandGrabInteractable，支援控制器近距離抓取／手部抓取。抓住綠色握柄上下撥動，僅繞固定局部 X 軸 ±35 度旋轉；跨過中間區域才切換。放開後停在實際開關狀態的位置。
- 按鈕沿用 `Assets/Prefabs/PokeButton.prefab`，按壓達到 Select 時觸發一次，持續按住不重複觸發。火焰忙碌期間再次按壓不會延長時間。
- `TrapControlPanel` 掛在場景 NetworkObject 上，玩家操作透過 RPC 請求 State Authority 執行，各機關元件負責自己的同步狀態。面板跟隨實際狀態顯示，沒有另一份門開關狀態。
- 尚未啟動 Runner 時，相同面板可在 Play Mode 本機操作；門與落石的網路元件也提供本機面板流程，啟動 Runner 後由權威端接管。

## 調整與擴充

Prefab：`Assets/Prefabs/Traps/ControlPanel/Room10ControlPanel.prefab`。模板本身沒有場景中的機關引用，MainScene 實例已全部接好；複製至其他場景後需重新指派。

各格的 `TrapPanelControl` 保存 Kind、Number、Index、Door／Rock／Snare／Fire 引用與顯示元件。要調整擺放位置，移動該格的根物件即可；可以整體移動／旋轉面板，拉桿仍使用局部軸。未來新增控制格時，同時加入 TrapControlPanel.Controls，並令 Index 等於其陣列索引；目前上限 32 格。

狀態燈、標示和抓取程式分開；新增其他機關種類時可擴充 TrapControlPanel 的命令分支及 TrapPanelControl 的狀態顯示，不需改寫現有通風管機關。

Editor 選單 `Tools > Asylum > Install Room 10 Control Panel` 可建立缺少的 Prefab 並安裝到主場景；已存在的面板不重建。材質與專用字型副本集中在 ControlPanel 資料夾。

`Tools > Asylum > Connect Panel Doors and Rockfalls` 會將舊版面板補成 8 支門拉桿，依主場景位置接上門與落石，並指定地板與落石房間。若之後移動房間／改變門的數量，先檢查編號與目標引用再使用此工具。
