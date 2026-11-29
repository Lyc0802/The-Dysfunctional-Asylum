# Art Shader：乾淨精神病院場景材質

給 Unity 6、URP 17、Quest VR 用。圖案全部用世界座標算，模型不需要 UV。

## Shader（選單在 Art Shader/Hospital/）

| Shader | 用途 | 主要參數 |
|---|---|---|
| World Checker Floor | 棋盤格地板 | 兩個格子顏色、每格大小（公尺）、格線位移 |
| Wainscot Wall | 上白下綠的護牆板牆面 | 上下顏色、色帶顏色、護牆頂端高度（世界 Y）、色帶寬 |
| Glass | 單向鏡、玻璃 | 顏色、不透明度、光滑度 |
| Emissive | 燈板、檯燈、螢幕、LED | 底色、HDR 發光顏色 |

## 材質對照（換掉 FBX 裡同名的 PH_ 材質）

| 這個資料夾的材質 | 換掉 FBX 裡的 |
|---|---|
| M_PH_Floor_CheckerClean | PH_Floor_CheckerClean（主廳地板，每格 1.875 m） |
| M_PH_Floor_TileWhite | PH_Floor_TileWhite（Room 4、Room 7，每格 0.75 m） |
| M_PH_Wall_MintCream | PH_Wall_MintCream（房間牆） |
| M_PH_Wall_Corridor | PH_Wall_Corridor（走廊牆） |
| M_PH_Glass_OneWay | PH_Glass_OneWay |
| M_PH_Ceiling_Panel | PH_Ceiling_Panel |
| M_PH_Lamp_Warm | PH_Lamp_Warm |
| M_PH_Screen | PH_Screen |
| M_PH_LED_Red / M_PH_LED_Green | PH_LED_Red / PH_LED_Green |

其他材質（金屬、木頭、床單等）用 URP/Lit 就夠了。

## 注意

- 護牆高度 4.3 是世界座標：地板頂面在 Y = 1，加上 1.1 m × 3（場景放大 3 倍）。場景如果不是放在原點 (0,0,0)，要改 Wainscot Height。
- 棋盤格對不齊牆邊時，調 Grid Offset。
- 發光材質已設成 Baked Emissive，烘焙光照時會算進去。
