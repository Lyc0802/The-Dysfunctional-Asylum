PU 跑道材質（URP/Lit）

把 M_PUTrack_BrickRed.mat 拖到跑道物件的 Mesh Renderer / Materials。
底圖：1024 x 1024，磚紅色 #A63A2B 附近，週期性橡膠顆粒。
法線：1024 x 1024，已指定 Normal Map 匯入、關閉 sRGB。
Repeat、Mip Maps 已開啟，Aniso Level 8。
材質：Tiling 8 x 8、Normal Strength 1、Smoothness 0.2、Metallic 0。
紅色已包含於底圖，因此 Base Color 保持白色。

實際顆粒大小由模型 UV 與 Tiling 決定。預設每個 UV 0–1 方向約有
640 顆顆粒（80 顆 x 8 次）。若模型長寬不同，可分別調整 X / Y。
例如 10 公尺平面約為 15.625 mm / 顆；100 公尺則需提高 Tiling。

白線 / 數字：M_PUTrack_WhiteLine.mat 是獨立、不透明的 URP/Lit 材質，
供已切成標線或數字形狀的獨立 Mesh 使用。沿表面法線上移約 0.002 m，
並關閉該 Mesh 的 Cast Shadows，避免重疊閃爍與多餘陰影。
本材質不是透明貼花 Shader；若使用有透明背景的標記圖，需另做 Decal。
本次只建立材質與貼圖，未更動場景、模型或放置標線。

generate.cjs 使用 Node.js 內建模組重建貼圖與材質，會保留現有 GUID。
在 Assets 目錄執行 node texture/PUTrack/generate.cjs 可重新生成。
重新生成會覆寫這兩個材質的參數。
