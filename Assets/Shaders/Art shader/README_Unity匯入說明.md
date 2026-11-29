# 乾淨精神病院場景：Unity 匯入說明

給 Unity 6、URP 17.3、Quest VR 用。

## 檔案

- `PsychHospital_Clean_Unity.fbx`：整個場景，包含模型、標示牌文字和 34 盞燈。不含攝影機。
- `lights_list.json`：每盞燈的名字、種類、顏色、Blender 瓦特數、尺寸，以及換算好的 Unity 座標。燈要重建或對照時用。

## 匯出時已經處理好的

- **單位**：公尺，縮放 1。已套用 Apply Scale (FBX All) 和 Apply Transform，所以 Unity 裡不會多出 -90° 旋轉或 100 倍縮放。
- **座標**：照原本 Map.prefab 對齊，放在 (0,0,0) 就會和素模重疊。
- **UV**：每個方塊都已加上 UV（方塊投影，1 格 UV = 3 公尺），可以貼磁磚、牆面貼圖。
- **標示牌文字**：已轉成網格。

## 匯入 Unity 後要做的

1. **Model 分頁**
   - Scale Factor 保持 1，Convert Units 打勾。
   - 勾 **Generate Lightmap UVs**，烘焙光照要用。
   - 需要碰撞的話，勾 **Generate Colliders**；或之後只在牆和地板加 Box Collider，VR 比較省效能。
2. **Materials 分頁**
   - 按 Extract Materials 拿出材質，再把 Shader 改成 **Universal Render Pipeline/Lit**。顏色有帶過去。
   - `PH_Glass_OneWay`：Surface Type 改成 **Transparent**，Alpha 約 0.35。
   - 發光材質要打開 **Emission**，顏色照下面填，強度自己調：
     - `PH_Ceiling_Panel`：白
     - `PH_Lamp_Warm`：暖黃
     - `PH_Screen`：淡藍
     - `PH_LED_Red`：紅
     - `PH_LED_Green`：綠
   - 棋盤地板（`PH_Floor_CheckerClean`、`PH_Floor_TileWhite`）和牆面上白下綠的護牆板（`PH_Wall_MintCream`、`PH_Wall_Corridor`）是 Blender 節點做的，到 Unity 只剩單色。之後用 Shader Graph 或貼圖重做。
3. **燈光**
   - Blender 的燈是用瓦特算的，Unity 讀進來亮度不準，要重調。
   - 原本 32 盞面光，匯入後可能會變成點光，位置和顏色都對，種類可以對照 `lights_list.json` 換回去。
   - Quest 撐不住 34 盞即時燈。建議全部設成 **Baked**，在 Lighting 視窗烘焙光照貼圖，再加 Light Probe Group 讓玩家和角色也有受光。
   - 只有要閃爍或劇情用的燈，才保留成 Realtime 或 Mixed。
   - 參考亮度（URP，Baked）：
     - 天花板燈：Area 或 Point，Intensity 約 1 到 3，Range 約 10 到 15
     - 檯燈：Point，Intensity 約 0.5 到 1，Range 約 3
4. **Static**：把整個場景勾 Static，靜態合併可以減少繪製次數。

場景約有 3.9 萬個三角面、271 個網格、37 個材質，Quest 跑得動。
