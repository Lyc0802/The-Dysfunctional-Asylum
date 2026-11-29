# 髒污恐怖版材質（Hospital Dirty）

和乾淨版放在同一個資料夾，乾淨版的檔案完全沒動。Shader 選單在 Art Shader/Hospital Dirty/。

| 髒污版材質 | 對應的 FBX 材質 | 效果 |
|---|---|---|
| M_PHD_Floor_CheckerDirty | PH_Floor_CheckerClean | 發黃磁磚、黑縫、污漬、積水反光、破磁磚 |
| M_PHD_Floor_TileDirty | PH_Floor_TileWhite | 同上，小磁磚 |
| M_PHD_Wall_RoomDirty | PH_Wall_MintCream | 發黃的漆、牆腳污垢、水漬鏽痕、霉斑、剝落、暗紅污痕 |
| M_PHD_Wall_CorridorDirty | PH_Wall_Corridor | 同上，走廊配色 |
| M_PHD_Glass_Dirty | PH_Glass_OneWay | 灰塵手印，髒處較不透明 |
| M_PHD_Ceiling_Panel_Flicker | PH_Ceiling_Panel | 燈管會閃 |
| M_PHD_Lamp_Warm_Flicker | PH_Lamp_Warm | 檯燈偶爾閃 |
| M_PHD_Screen_Flicker | PH_Screen | 螢幕閃 + 掃描線 |
| M_PHD_LED_Red_Flicker / M_PHD_LED_Green_Flicker | PH_LED_Red / PH_LED_Green | LED 閃 |

每個效果在材質 Inspector 都有「量」的滑桿（Dirt Amount、Mold Amount、Stain Amount 等），拉到 0 就關掉。
閃爍只影響發光面，場景裡真正的 Light 不會跟著閃，要燈光一起閃需要另外的腳本。
