# NEXT-STEPS — 交畀下一位開發者／ChatGPT 嘅接手清單

呢個 repo 係「螢幕保護程式套件」v2（2026-12-23）；火柴人已喺當晚升級為 **2.0「搗蛋火柴人」**（日系 2D 卡通）。細節見 `README.md`、`handoff-report.md` §7。
全部改動前請先讀 `README.md`、`install.ps1`、`SuiteSettings.cs` 同四個 `*.saver.xml`；火柴人另有 `StickmanAct.cs`／`StickmanArt.cs`／`StickmanStory.cs`。

## 現況（已做）
- K11 MUSEA 風格控制台（`Launcher.cs`）：manifest 驅動主題列表（縮圖＋簡介）、16:9 `/p` **真正嵌入**即時預覽、基本／進階 slider、下拉、seed「換一個構圖」、等候分鐘、立即全螢幕、套用為預設 saver、還原本主題預設、Windows 設定入口。
- 共用設定 `SuiteSettings.cs` → `%LOCALAPPDATA%\ScreensaverSuite\settings.xml`（schemaVersion=1、clamp、missing=default、壞檔→`.bak` 回預設、per-theme 獨立）。
- 四主題：`搗蛋火柴人`（2.0，`Stickman*.cs`）、`煤炭屎鬼`、`星球大戰`（WPF Viewport3D 真 3D）、`幾何水彩`。各有 manifest + `/s /c /p /shot`。
- 已測：編譯 0 error、/shot（1440×860）、/shot 失敗 exit 1、滑鼠退出 ~1.0s、主題切換 /p、關閉控制台無殘留、SettingsCheck（save/load/clamp/corrupt/reset/independent）、參數改動 → /shot 圖像有變、煤炭全螢幕 181s（舊）。**火柴人 2.0** 今輪：/sheet、/shot 尺寸參數、/c 開窗→關窗 exit 0、3 分鐘＋10 分鐘全螢幕、headless 導演統計、offline GDI+ frame benchmark（見 README／handoff §7）。
- 限制／未測：見下面 TODO。

## 建置（Windows 11，唔使管理員、無 NuGet）
```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\install.ps1
```
- 需要 Windows 內建 `.NET Framework 4` 的 `csc.exe`（`%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe`）。
- `install.ps1` 以 `$PSScriptRoot` 為來源，裝到 `%USERPROFILE%\Screensavers`，並建立桌面「螢幕保護程式」捷徑。
- 選用：`StarWars2D.cs.bak` 係舊 2D 版本備份，唔會編譯。
- 編譯器係 C# 5：**唔可以用** 字串插值 `$""`、`?.`、expression-bodied、`nameof`、`out var`、tuple、`MathF`、`Math.Clamp`。

## ⚠️ 測試 /shot 同 /p 嘅重要陷阱
Windows 對 `.scr` 嘅 shell 動詞係 `"%1" /S`。用 Explorer 雙擊、PowerShell 5 `Start-Process` 開 `.scr` 會自動加 `/S`，會**強制全螢幕**，你傳嘅 `/shot ...` 只會變成多餘參數（唔會出 PNG）。
要測 `/shot`／`/p`，用 `UseShellExecute=false` 直接 CreateProcess：
```powershell
$psi = [Diagnostics.ProcessStartInfo]::new()
$psi.FileName = "$env:USERPROFILE\Screensavers\幾何水彩.scr"; $psi.UseShellExecute = $false; $psi.CreateNoWindow = $true
$psi.Arguments = '/shot "C:\temp\wc.png"'
$p = [Diagnostics.Process]::Start($psi); $p.WaitForExit(); $p.ExitCode
```
（`Launcher.cs` 內部就係咁樣開 `/p`；`install.ps1` 唔會幫你測 /shot。）
備註：`/shot` 用目前 settings.xml 嘅設定（watercolor 亦可 `/shot out.png palette seed background time`）。想用預設請先清空 `%LOCALAPPDATA%\ScreensaverSuite\settings.xml` 或按「還原本主題預設」。

## 本輪動畫修改（2026-12-23；已於 Windows 11 驗證）
- 火柴人：低頻率回頭假動作＋反方向短衝。已 headless 180s×2 seeds 驗證：pranks 40/31、NaN 0；另加 `!Stopping` 守衛。仍待：長時間肉眼觀感、合作抬走中狀態互動。
- 煤炭屎鬼：預設 cute 88／speed 1.05／mischief 55；已重出 preview／moods；/shot OK。仍待：長時間節奏觀感、24 機以上流暢度。
- 星球大戰：僚機交錯跟隊＋接近敵人時解除隊形；6/18/24 機模擬有交火、冇結隊；kills 約 -12%～+8%，maxOnOne 2.0→2.2。仍待：實時 GPU fps、長時間片段觀感。
- 幾何水彩：三條流動顏料帶（已修正為 palette／Strength／Flow／Drift-aware）。已用 /shot 對比 strength 0/18/45/100、emerald、white、flow=0。仍待：長時間循環觀感、quality 三檔 fps。
- 詳細數字見 `handoff-report.md` §6。

## 高優先 TODO（未完成）
1. **長時間穩定性**：未完整做 4 主題各 ≥3 分鐘全螢幕 + 10 分鐘穩定性（只煤炭完成 181s；其餘被使用者滑鼠干擾中斷）。建議搵一部唔用嘅機／VM／第二個 Windows desktop 自動跑，記錄 peak RAM、CPU、crash、exit latency、GDI/USER handle。
2. **fps／frame time**：未有可信 measurement。星球大戰 `/bench w h frames` 只量到 `Scene.Step()` CPU 更新（~0.1ms/step），唔係 composited GPU fps。量度：由 `CompositionTarget.Rendering` 或 WPF render frame counter 記錄每 frame interval（1440×860 同 1920×1080 都要），亦要量水彩 quality 三檔（慳電／平衡／高）。唔好虛報。
3. **DPI／多螢幕**：125%／150% DPI 同多顯示器（延伸、唔同解像度、負座標）未實機測。控制台用 `DeviceDpi/96` 手動 scale＋min 1040×680，請喺 125%/150% 檢查 slider overlapping、字 truncation、預覽 16:9 尺寸；`/s` 用 `SystemInformation.VirtualScreen`，要確認 WPF 3D 喺跨屏尺寸正確。
4. **UI 自動化**：slider 拖動→250–350ms debounce→重啟 /p、基本／進階切換、還原預設、套用為預設 saver（registry + SystemParametersInfo + Windows timeout 分鐘）、換一個構圖、立即全螢幕、Windows 設定入口——未逐個 UI 自動化測。SettingsCheck 已 cover 設定核心；Win32 LB message 已 cover 主題切換。
5. **/c**：四個 saver 嘅說明 MessageBox 未逐個截圖／關窗測。
6. 代碼清理：`Launcher.cs` 有 CS0649（`ParamRow.Updating` 從未設 true）；`Watercolor.cs` 有 3 個 unused field 警告。

## 中優先 / 可打磨
- 星戰 3D：已達真 3D＋無 shake、可運行、AI 追／脫離／重戰；可再調 metallic roughness、行星邊光、explosion 層次、bloom 克制、命中護盾局部弧；確認 `ships` 6–24、火焰/爆炸上限、24 機時 30fps。
- 水彩：確認 60–120s 循環無縫、長時間顏料累積唔會變濁；seed 重現；`strength` 只影響不透明度／圖層存在感（唔好綁 speed/colour/density）；quality 三檔 fps。
- 火柴人：`gait` 0–100 要明顯分到（0 機械、100 完整重心）；`damageCap` 硬上限 15%；合作抬走同洞唔重疊。
- 煤炭：`cute`／`fuzzy`／`coverCap` 效果；大隻慢、細隻快；逃走 expression 只短暫；全局覆蓋硬上限。
- 主題 manifest schema 可加 version/back-compat 測試（舊 settings、未知 parameter 被忽略）。
- `/shot` 時可否加 `--defaults` 選項？依家靠刪 settings.xml；可考慮加 `/shot <png> defaults` 或 docs 講清楚。

## 唔可以破壞嘅 constraint
- C# 5 + .NET Framework 4.x + 內建 csc；WPF 只用 framework assemblies（PresentationCore/PresentationFramework/WindowsBase/WindowsFormsIntegration/System.Xaml）；無 NuGet／SDK／網絡／管理員；除 Launcher 寫 Windows saver 設定（HKCU）外，唔寫 registry。
- Four `.scr`：無參數/`/s` 全螢幕、`/c` 說明、`/p [hwnd]` 容器預覽（唔受控制台滑鼠／鍵盤影響、parent 關閉自動退）、`/shot <png>` 離線 PNG。
- `/s`：滑鼠 >6px／click／任何鍵 → 0.7–1.3 秒自然退（星戰 hyperspace，其他 panic/fade）；`/p` 永不因控制台操作退出；切換／關控制台要清理子程序。
- 保留 damage/coverage 硬上限；唔好黑晒個 screen；`/shot` 不得用真實桌面截圖；預覽圖亦不能含真實桌面。
- 星戰：真 3D、無 screen shake、爆炸唔係大片白、laser 幼短、鏡頭慢漂移。
- 設定 schema：未知參數忽略、missing=default、超界 clamp、壞檔 `.bak` 回預設、per-theme 獨立。
- README／manifest／縮圖／預覽／install.ps1 要跟改動更新。

## 有用檔案
- `handoff-report.md`：審視清單、改動、實測數字、限制。
- `README.md`：功能、CLI、全部參數、建置、測試。
- `launcher-window.png`、`*-preview*.png`、`*-thumb.png`、`coal-moods.png`。
- `install.ps1`（可攜）、`SuiteSettings.cs`、4 個 `*.saver.xml`。
- 原始開發機路徑：`C:\Users\fung2\Documents\deepseek-harness\default-workspace\screensaver-suite` → 已改為 repo root；zip 備份曾於桌面。


## 火柴人 2.0（2026-12-23 晚間完成）
- 新角色：日系 2D 墨水大頭火柴人，15 表情（10 主＋5 額外），眼／眉／嘴獨立，紅圍巾／呆毛／腮紅／圓手。
- 新 code：`StickmanAct.cs`（Actor 狀態機＋idle 腦＋Pose/Fx/Mark）、`StickmanArt.cs`（角色、表情、墨線、FX、墨跡、`/sheet`）、`StickmanStory.cs`（beat 劇本導演：偷襲／偷看／跣低／無聊→鬼主意；目擊者；墨跡）。
- 設定 id 全部保留，語義：`gait`→卡通彈性、`doodle`→惡作劇傾向、`splat`→笑料意外頻率、`coop`→群體互動、`damageCap`→墨跡面積上限。
- 新 CLI：`/sheet <png>`、`/shot <png> [秒數] [seed] [寬] [高]`（預設 15.2s／seed 20261223）、`/shot <png> panic`；`STICKMAN_TRACE=1` 開發 trace。
- 新資產：`stickman-preview.png`／`stickman-thumb.png`／`stickman-expressions.png`／`stickman-storyboard.png`；manifest 3.0；`uninstall.ps1`。
- 測試／數字見 README「火柴人 2.0」一節與 `handoff-report.md` §7。

### 火柴人 2.0 仍可打磨（非阻塞）
1. 125%／150% DPI、多螢幕實機（今輪只做等比例 /shot 模擬）。
2. 預覽 `/p`（4 隻）長時間觀感、縮放後表情可讀性（現有 464×261 截圖 OK）。
3. 24 隻密度：現時 4 層 6 隻／層，偏擠；可再自動縮細或改 5 層。
4. 更多故事變體（例如拍肩、遞香蕉皮、多人圍觀竊笑、偷看被反嚇）；目前 4 種劇本＋3 段結局＋目擊者已夠日常。
5. damageCap 想更易見效：可於低值（1–2%）示範，或加「墨跡密度」選項；預設保持克制。
6. 多螢幕下 `/s` 用 VirtualScreen 一張大 bitmap（1920×1080 實測 ~13ms/frame；4K 可能 40–60ms → 可考慮只畫主屏或減 count）。
7. idle 腦可再加配音效感（而家只有 ♪ 視覺 note）；唇形（Whistle）可再明顯啲。
8. `Cfg` 既有 user settings：id 相同所以照用；`lineWidth` 舊版可能未用過，現在有效。

### 追加：四方八面入場（2026-12-23 晚間，用戶 feedback「唔好兩排平排」）
- `Scene` 新 entrance 編排：`UpdateEntrances`／`StartEntrance`；`Actor.EnterKind` 0=撕開桌布（`Mode.Emerge`＋`TearArt`）、1=側邊行入（`WalkTo`）、2=由頂跌落（`Mode.DropIn`）、3=鬼祟爬入（`SneakTo`）。全部角色開場 `Gone/Busy`，0.25s 起逐隻出場；14 隻 = 4 tear／6 walk／2 drop／2 crawl。
- Layout：2–4 層 depth band（y 0.455–0.87H）＋每層隨機 x＋鬆弛 pass；`BandCount`；`PickPair` 只配同層（唔再跨層 fallback）。story pair 要同層；witness 可跨層。
- 窿（`Tear`）唔會自動消失（最多 12）；`stickman-entrances.png` 新 preview；`/shot` 預設改 15.2s。
- 仍有得玩：由 taskbar／視窗邊「爬出」、窿慢慢修復、入場速度曲線、其它入場方式（吊住上邊、反轉跌下）、多一個「入場密度」setting。
