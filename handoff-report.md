# 螢幕保護程式套件 — 交付報告（2026-12-23）

## 1. 審視清單（最多 12 個高影響問題）
| # | 檔案／位置 | 嚴重度 | 問題 | 修正 |
|---|---|---|---|---|
| 1 | `Launcher.cs`（舊版） | 高 | 主題描述 `Describe(name)` 硬編碼、固定 470×430、無參數／無設定／無預覽，加新 saver 要改 code | 全新 K11 MUSEA 控制台；manifest 動態掃描（`Launcher.cs:655 ScanThemes`、`:833 BuildRows`）；無 manifest 舊 saver 照列出可啟動 |
| 2 | `Launcher.cs`（舊版開 .scr 方式） | 高 | 用 ShellExecute 開 `.scr`，Windows 註冊動詞係 `"%1" /S`，會強制全螢幕、`/p` 預覽變全螢幕 | 改 `UseShellExecute=false` 直接 CreateProcess（`Launcher.cs:1084`）；已驗證真正 /p 嵌入 |
| 3 | 舊 3 個 saver | 高 | 全部參數 hard-code，冇設定讀取 | `SuiteSettings.cs`（共用 source）＋各 saver `Cfg.Load`（`Stickman.cs:28`、`CoalSoot.cs:275`、`Watercolor.cs`、`StarWars3D.cs:41`） |
| 4 | `StarWars.cs`（舊） | 高 | 只係 GDI+ 2D 偽 3D＋橫紋土星 | WPF 真正 3D：`Viewport3D`／`MeshGeometry3D`／`PerspectiveCamera`／`Material`／`Light`（`StarWarsScene.cs:298` 起）；ElementHost WinForms 外殼（`StarWars.cs`） |
| 5 | `StarWars.cs`（舊） | 中 | 爆炸時畫面震動 | 新 3D 版本完全冇 shake code；固定關閉 |
| 6 | `Stickman.cs` / `CoalSoot.cs` | 中 | 用 `DateTime.Now` 計 dt（非單調，時鐘調整／睡眠喚醒可能跳） | 改用 `Stopwatch` 單調時鐘＋dt clamp（`Stickman.cs:3854`、`CoalSoot.cs:2850`） |
| 7 | `install.ps1`（舊） | 高 | 有檔案被佔用時只 skip 並繼續 → 可造成半新半舊 suite | 複製前先獨佔開啟檢查所有目標檔；有任何 lock 即列出並中止，唔複製任何檔（`install.ps1:56`） |
| 8 | `install.ps1`（舊） | 中 | 只編譯舊 3 個 saver，無 WPF 參考、無 manifest／縮圖／預覽複製 | 更新編譯清單（StarWars 4 個 source＋WPF 參考）、複製 manifest／previews／thumbs／README；建立新版捷徑 |
| 9 | `CoalSoot.cs`（舊） | 中 | 毛髮放射硬刺、眼過大、怒樣多、無 squash／落地影／碎屑 | 多層絨毛＋毛尖延遲、細眼高光、好奇／呆滯／得意／滿足／困倦為主、squash/stretch、落地影、碎屑、腳印 |
| 10 | `Stickman.cs`（舊） | 中 | 步態較機械，缺骨盆／肩胯反向／起停緩衝 | 骨架關節、重心轉移、肩胯反向、前傾、起停轉向緩衝、跳躍屈伸、合作抬走對齊 |
| 11 | 控制台（舊） | 低 | 主題列表只有檔名，無縮圖／簡介 | 16:9 縮圖＋manifest 簡介＋選中金色 indicator；`launcher-window.png` |
| 12 | 套件 | 中 | 缺第四主題、無 K11 MUSEA 介面 | 新增 `Watercolor.cs`→`幾何水彩.scr`；全新墨綠黑／象牙白／香檳金控制台 |

## 2. 改動／新增檔案
- 新增：`Watercolor.cs`、`SuiteSettings.cs`、`StarWars3D.cs`、`StarWarsScene.cs`、`StarWarsSim.cs`、4 個 `*.saver.xml`、3 個 `*-thumb.png`、`watercolor-preview*.png`、`launcher-window.png`、`install.ps1`（重寫）、`README.md`（重寫）。
- 重寫：`Launcher.cs`（K11 MUSEA、manifest 驅動、/p 預覽、sliders、設定、debounce）。
- 升級：`Stickman.cs`、`CoalSoot.cs`（參數、質感、步態、單調時鐘）。
- 星球大戰：`StarWars.cs` 新 3D 外殼（WinForms＋ElementHost＋CLI＋/shot）；舊版保存 `StarWars2D.cs.bak`。
- 重新編譯並安裝：`C:\Users\fung2\Screensavers`（4 個 .scr＋控制台 exe＋manifest／預覽／縮圖／README）。

## 3. 測試證據（實際跑過）
- **編譯**：`install.ps1` 用 csc.exe 編譯 4 個 saver＋launcher，全部 exit 0（只有 unused field 警告）。
- **/shot（經 UseShellExecute=false 直接 CreateProcess）**：煤炭屎鬼 1606ms、火柴人 287ms、星球大戰 3607ms、幾何水彩 1226ms，全部 exit 0 並寫出 1440×860 PNG（已用圖像工具檢視）；水彩另出 `watercolor-preview-2.png`（harbour／seed 42）。無效輸出目標（C:\Windows）四個全部 exit=1 且 3.6 秒內返回。
- **全螢幕退出**（實際 /s）：煤炭屎鬼 1005ms、火柴人 1042ms、幾何水彩 1073ms、星球大戰（3D）滑鼠 1186ms、星球大戰鍵盤 1192ms；全部落 0.7–1.3 秒。
- **控制台**：manifest 列出 4 主題；Win32 選取切換 /p 子程序：火柴人 → 幾何水彩 → 星球大戰 → 煤炭屎鬼，全部嵌入預覽（464×261）；滑鼠喺預覽區移動後子程序仍生存；關閉控制台後 0 個殘留 `.scr`。控制台截圖 `launcher-window.png`（水彩 live）、`launcher-live-print-2.png`（星球大戰 live）、`launcher-live-print-1.png`（煤炭屎鬼 live）已檢視。
- **設定**：`SettingsCheck`：save→load、clamp、missing default、壞檔→`.bak`＋回預設、reset、per-theme 獨立，全部 True。實際運行期間 settings.xml 亦出現由控制台寫入嘅水彩設定（wine、墨黑、strength 18、speed 1.6）；用同一 settings 重跑 /shot 出到酒紅夜幕圖（參數＋持久化生效）。
- **參數生效**：改 settings.xml 後 /shot：火柴人／煤炭屎鬼／水彩 default vs extreme hash 全部不同（輸出有明顯視覺差異）。
- **穩定性**：煤炭屎鬼全螢幕 181s 完成（peak RAM 77MB、平均 CPU 8.2%、滑鼠退出 1024ms）。火柴人 82s、幾何水彩 68s、星球大戰 3s 被滑鼠活動中斷（再證 >6px 即退）；其後 36s 控制測試火柴人亦 12s 內被外部滑鼠移動中斷。控制台＋/p 連續 86s（launcher 峰值 69.8MB、水彩預覽峰值 149.3MB）後被關閉。3 分鐘×4 全螢幕未全部完成；10 分鐘穩定性未測。

## 4. 使用方式
- 雙擊桌面「螢幕保護程式」→ 控制台；左選主題、中睇即時預覽、右調參數（基本／進階）；底「立即全螢幕」、「套用為預設 saver」（寫 HKCU Control Panel\Desktop + SystemParametersInfo）、「還原本主題預設」、「Windows 設定」。
- 等候分鐘改完要按「套用為預設 saver」才會寫入 Windows timeout。
- 設定檔：`%LOCALAPPDATA%\ScreensaverSuite\settings.xml`；壞檔會留 `settings.xml.bak`。
- 安裝位置：`C:\Users\fung2\Screensavers`；交接 zip：`C:\Users\fung2\Desktop\螢幕保護程式-交接.zip`。

## 5. 未測／限制（誠實）
- 未完成 4 個主題各 3 分鐘全螢幕＋10 分鐘全螢幕穩定性（被滑鼠活動中斷；煤炭屎鬼完成 181s）。已改做控制台＋/p 預覽長跑（86s 後被關閉）。
- 未直接量 fps／frame time（WPF 3D `/bench` 只量到 scene CPU 更新 ~0.1 ms/step，未量實際 composited fps）；CPU／RAM 以 Process 計數器量度。
- 未喺 125%／150% DPI 及多螢幕實機測試（僅保留 DPI aware、VirtualScreen 設計）。
- 未用 UI 自動化逐個拖 slider／按還原／套用；以 `SettingsCheck`＋`/shot` 驗證設定 pipeline；Win32 層驗證主題切換。
- `/c` 說明視窗未逐個 UI 截圖驗證（code 保留 MessageBox）。
- 星球大戰 3D 已達到真 3D、可運行、30fps 目標未直接量測；極端低階 GPU 未測。
- 水彩 quality（慳電／平衡／高）已接線但未逐檔位量 fps。


## 6. 2026-12-23 動畫改善（已於 Windows 11 驗證＋修正）

### 已修改（ChatGPT 交付）
- `Stickman.cs`：低頻率頑皮假動作（`PrankCooldown`；步行時 36% 機會轉身以較快步速短衝，沿用原有轉身路徑）。
- `CoalSoot.cs`、`煤炭屎鬼.saver.xml`：預設 cute 75→88、speed 0.85→1.05、mischief 40→55（code／manifest 一致）。
- `StarWarsSim.cs`：攻擊階段僚機交錯跟隊（接近敵人時解除隊形）；同隊集中攻擊懲罰 44→22。
- `Watercolor.cs`：三條流動顏料曲線（每 frame 只畫 6 條 bezier，唔重建逐像素紋理）。
- `README.md`、`NEXT-STEPS.md`、manifest 同步。

### 本輪 Windows 11 驗證（2026-12-23 18:55）
- 編譯：`install.ps1` 4 個 saver＋launcher 全部 exit 0（原有 unused-field 警告）。
- /shot（直接 CreateProcess）：煤炭 1.93s、火柴人 0.59s、星戰 3.76s、水彩 1.59s，全部 exit 0；無效目標全部 exit 1。
- 全螢幕滑鼠退出：1009 / 1050 / 1082 / 1165 ms。
- 控制台 /p 主題切換（火柴人→水彩→星戰→煤炭）成功、關閉後零殘留。
- 星戰 AI 模擬（180s、18 機、seed 20261222）：kills 37→40；avgAttack 7.2→6.5；avgTargets 14.7→13.6；maxOnOne 2.0→2.2；rmsSpread 48.6→49.5。ships 6：9→10 殺；ships 24：47→51 殺；4 seeds×150s：舊 33/35/36/31 → 新 34/25/27/33 殺。冇結隊或停戰；集火略升、擊殺大致相若。
- 火柴人 headless 180s：pranks 40（seed 12345）／31（seed 777）；NaN 0；maxSpeed 221/227；取樣見到步行中 dir 反轉。
- 煤炭新預設已重出 preview／moods；現有使用者 settings 值保留。
- 水彩 ribbons（本輪修正）：跟 palette roles {0,2,4}；alpha × alphaMul × Flow；振幅跟 Drift；Flow=0 唔畫。strength 0 → 只有紙；18 → 同整體一齊淡；45 → 預設；100 → 較強。
- 已重出 6 張 preview＋4 個 thumbs。

### 本輪修正（測試後另改，唔係 ChatGPT 原稿）
- `Watercolor.cs` `DrawAnimatedPigmentRibbons`：原稿固定金/青/粉、alpha 唔跟 strength、flow=0 仍畫 → 已改 palette-aware＋strength/flow/drift-aware。
- `Stickman.cs` prank 條件加 `!m.Stopping`。

### 仲未測
fps／frame time、3 分鐘×4＋10 分鐘全螢幕穩定性、125%／150% DPI、多螢幕、`/c`、UI 逐粒自動化、水彩 quality 三檔 fps、星戰 6/18/24 機實時 fps。
