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

## 7. 2026-12-23 晚間 — 火柴人 2.0 完整重寫（日系 2D 卡通「搗蛋火柴人」）

### 要求
用戶要求將原本「純線條、無五官」嘅火柴人整個重新設計成日系 2D 卡通角色：大頭、手繪墨線、獨立五官、≥10 表情、squash/stretch、anticipation、follow-through、overlapping action、ease in/out、secondary motion；要係有性格嘅「搗蛋火柴人」；要 state-driven 小故事（有因果，唔係隨機 clip）；行為 A–F；保留 Launcher／設定／CLI／exit & safety；效能；測試；更新 preview／thumb／README／handoff-report／NEXT-STEPS；清舊 code；推 GitHub；出 ZIP。直接改 GitHub 專案。

### 改動
- **重寫** `Stickman.cs`（CLI／Cfg／Scene 導演＆粒子墨跡／ScreensaverForm／合成桌面 backdrop 供 `/shot`、`/p` 用）。新增 `StickmanAct.cs`（Actor 狀態機、idle 腦、Pose／Fx／Mark）、`StickmanArt.cs`（角色本體、五官、墨線、FX、墨跡、`/sheet` 表情表）、`StickmanStory.cs`（beat 劇本＋導演）。
- 舊 Stickman 約 3,500 行「純線條無五官＋塗鴉＋合作抬畫面」code 已完全移除（舊版備份只留喺 workspace `_backup`，唔入 repo）。
- `火柴人.saver.xml`：`name` → **搗蛋火柴人**、version **3.0**、新 description／preview／thumb；9 個 parameter **id 全部保留**（count／speed／lineWidth／gait／saturation／doodle／splat／coop／damageCap）→ 舊 settings 直接沿用，只需語義更新；面板分組／slider 照舊。
- `install.ps1`：火柴人 compile 改為 4 個 source＋`SuiteSettings.cs`；payload 加 `stickman-expressions.png`、`stickman-storyboard.png`、`uninstall.ps1`。新增 `uninstall.ps1`（可攜 `-InstallDir`、`-RemoveSettings`、`-KeepShortcut`）。
- 新 preview：`stickman-preview.png`（/shot 預設 15.2s：偷襲→衝擊＋撕裂／行入／跌落同時發生）、`stickman-thumb.png`、`stickman-expressions.png`（10 表情設定圖）、`stickman-storyboard.png`（偷看／失手／偷襲／扮無辜）。
- 保留：Launcher 免改（讀 manifest）、`SuiteSettings.cs` schema 不變、全部 CLI（`/s /c /p /shot`）、單調時鐘、exit 安全機制（mouse >6px／click／key 0.7–1.3s）、`/p` 唔受控制台輸入影響、背景截圖先畫後角色。

### 參數語義（id 保留；UI label 已更新）
| id | 舊 | 新 |
|---|---|---|
| count | 數量 | 角色數量 4–24（14） |
| speed | 速度 | 動作速度 0.4–1.6（1.0x） |
| lineWidth | — | 線條粗幼 2–10（6） |
| gait | 寫實步態 | **卡通彈性** 0–100（80%）：squash/stretch、bob、sway、lean、頭部擺動 |
| saturation | 色彩飽和 | 色彩飽和（70%）：圍巾、腮紅、汗珠、金色閃光 |
| doodle | 塗鴉強度 | **惡作劇傾向** 0–100（55%）：偷襲／無聊→鬼主意／偷看 權重 |
| splat | 潑墨量 | **笑料意外頻率** 0–100（40%）：跣低／撞到＋旁觀反應 |
| coop | 合作抬畫面 | **群體互動** 0–100（35%）：偷看／目擊者 |
| damageCap | 破壞上限 | **畫面墨跡上限** 0–15%（12%，硬 cap） |

### 演出／架構
- **角色**：大頭（頭高 ≈ 身長 0.72）、米白紙感身、粗幼不一手繪墨線＋紙暈、豆豆眉、獨立左右眼／眉／嘴、紅圍巾（2 條尾）、呆毛、腮紅、圓手、布鞋、落地影。
- **15 表情**：Relaxed／Peek／Smug／Innocent／Guilty／Surprised／Proud／Panic／Disdain／Sleepy＋Laugh／Bored／Dazed／Angry／Yawn；眼／眉／嘴分開 draw，可任意疊加（偷看＋奸笑、驚訝＋汗珠、無辜＋望天）。
- **動畫**：gait→Bob／Sway／Squash／Lean／HeadRot；跑跳 stretch、落地 squash；Push 有 anticipation→lunge（實際向前 0.16Hc）→follow-through；圍巾延遲、呆毛、眨眼、瞳孔注視、汗珠、火花、暈眩星等 overlap／secondary motion；idle 腦有 11 種小動作＋避開人嘅漫步。
- **導演**：beat-based（Enter／Tick／Until／MinTime／HardCap）。故事：A 偷襲（含 bored→idea 加長版）、B 偷看、C 跣低／撞到；同一 row 揀距離 1.5–4.3Hc、避開身後企位嘅 pair（scoring）；最多同時 2 套故事（預覽 1）；第一個故事強制係偷襲（或按設定）；約 60/25/15% 三段結局（踉蹌／受害人跣低／推人者自己跣低）；目擊者反應；墨跡 6 款、慢淡出、受 damageCap 硬限。
- **排位**：2–4 層 depth band（0.86×–1.0×）、每層 x 隨機＋鬆弛 pass；入場後全畫面四散；4–24 隻自動縮放；預覽 4 隻。
- **QA 工具**：`/shot <png> [秒數] [seed] [寬] [高]`、`/sheet <png>`、`/shot <png> panic`；env `STICKMAN_TRACE=1` 會寫 `stickman-trace.log`（story start/done、push hit、slip、actor layout）。headless probe（workspace scripts/S2Probe.cs，唔入 repo）跑導演統計／效能。

### 測試（2026-12-23 晚間實測；第一版 layout，最終版見 §8）
- **編譯**：`install.ps1` csc.exe 4 個 saver＋launcher exit 0；火柴人 4 個 source **0 warning 0 error**（C# 5）。
- **/shot**（最終 installed `火柴人.scr`，UseShellExecute=false）：**448ms**、exit 0、1440×860、同 `stickman-preview.png` byte-identical；同 seed 連跑兩次 hash 相同；無效路徑 `C:\Windows` → **exit 1**（303ms，寫 error log）；`/sheet` exit 0（1440×900，235KB）。
- **/shot 尺寸**：1800×1075、2160×1290、3840×1080 全部 exit 0、正常 render（等比例 125%／150%／超闊**模擬**；唔係實機 DPI 測試）。
- **/c**：`test-c.ps1` → 開 `/c` → 窗口「搗蛋火柴人 · 火柴人 2.0」→ WM_CLOSE → exit 0。
- **/s 退出**：滑鼠 >6px → **1007ms**（另 1014、1048、1057、1059ms），exit 0。
- **/p（Launcher）**：`test-launcher5.ps1`：預設選中「搗蛋火柴人」、preview 子程序 title「搗蛋火柴人」；切換 水彩→星戰→煤炭 子程序有換；關 launcher 後 leftover=[]；`launcher-window.png` 已換成 Stickman 2.0 live 截圖（1196×799 PrintWindow）。
- **參數**：count=4／24、speed=1.5+saturation=20、doodle=coop=splat=0 嘅 `/shot` 全部 exit 0、hash 各不同；count=4（4 隻大頭）／24（24 隻細）有圖檢視；三個傾向 0 只 idle、唔 crash；測完 settings 還原（hash 相同）。
- **導演 headless**（S2Probe，`Scene.Update` 1/30s，無 UI）：
  - seed 4242 300s：kind0 14／kind1 7／kind2 7／kind3 4；max story 33.9s；maxBusy 6；maxMarks 3；maxParticles 11；NaN 0、OOB 0；maxZeroStoryGap 0.9s。
  - seed 777 300s：kind0 12／kind1 7／kind2 6／kind3 6；max story 32.5s；maxMarks 2；NaN 0、OOB 0。
  - seed 20261223 **600s／10 分鐘邏輯 soak**：kind0 22／kind1 13／kind2 15／kind3 11；max story 32.5s；maxBusy 6；maxMarks 4；maxParticles 14；NaN 0、OOB 0；maxZeroStoryGap 0.4s；最後 0.5s 仍有故事運行。
- **效能 benchmark**（offscreen GDI+，Update+Draw，300 frames，含背景；**唔係**上屏 composited fps）：
  - 14 隻：1440×860 **11.4ms（88.0fps）**；1920×1080 **13.2ms（75.5fps）**；1280×720 10.5ms（95.3fps）。
  - 24 隻：1440×860 17.5ms（57.1fps）；1920×1080 19.8ms（50.6fps）；1280×720 16.4ms（60.9fps）。
  - 動畫 timer interval 30ms（≈33fps）；繪圖成本低過 frame budget。
- **穩定性（全螢幕 /s，1920×1080）**：- **穩定性（全螢幕 /s，1920×1080）**：
  - 方法：真實 1920×1080 全螢幕 `/s` 放喺獨立 Win32 desktop（`HiddenDesk.cs` QA 工具，唔入 repo）跑，用 `PrintWindow` 影 1920×1080 畫面確認真係畫緊，避開真實桌面嘅滑鼠干擾。
  - **3 分鐘**：180s 完成（181.0s）、alive、samples 90、平均 **0.415 核 CPU**、WS 63.3→63.1MB（peak 71.9MB）、handles ≤503、WM_CLOSE → **exit 0**（27ms）。
  - **10 分鐘**：600s 完成（601.3s）、alive、samples 299、平均 **0.394 核 CPU**、WS 71.0→63.5MB（peak 71.9MB）、handles ≤505、WM_CLOSE → **exit 0**（23ms）；冇 crash／hang、memory 冇升勢。
  - 真實桌面 `/s` 長測：兩次 3 分鐘嘗試分別 173s、44s 後被使用者滑鼠移動中止（trace：`panic: mousemove` → exit 0，約 1.0s）；兩次 10 分鐘嘗試 2s 內被滑鼠中止。全部係安全退出（唔係 crash）。受控 24s 監察 `TopMost` 一直保持（ex-style 0x10008）；亦見過一次長測期間被 Explorer 蓋過（當時有人操作），原因未 100% 確定。
- **安裝／解除安裝**：temp install 24 檔 → `uninstall.ps1 -InstallDir … -KeepShortcut` 清空 temp、shortcut 保留；真 uninstall → 移除 24 檔＋資料夾＋桌面捷徑（settings hash 不變）；再 install → 24 檔＋捷徑＋registry `SCRNSAVE.EXE …\火柴人.scr`／timeout 300／Active 1；settings 前後 hash 相同（`681E9EC487C4…`）。
- **`STICKMAN_TRACE`**（env）開發 trace：story start/done、push hit、slip、actor layout、panic 原因（例如 `panic: mousemove`）→ 寫 `stickman-trace.log`（已 gitignore）。

### 今輪搵到／修好嘅問題
- 排版：初版 14 隻 3 排會前後疊柱 → 改兩排錯位＋鬆弛 pass；pair 揀位加入「身後／staging 有冇人」scoring；加 idle 漫步避人；適合截圖位置。`Push` 改為真向前衝；`approach` 0.93→0.90Hc；impact 移低＋縮細（唔遮受害人塊面）。
- 遮擋：`/s` 原本用 CreateProcess 起嘅情況下未必上到最頂（實際雙擊/Start-Process 就 OK）；已加 `TopMost=true`＋`SetWindowPos(HWND_TOPMOST)` 保險。
- 故事太長（20–35s → 收短結尾 walk 距離、限制 bump 只喺近邊緣、staging 提早）；開場第一個 story 強制；`innocent ending` 由「行返去 B 隔籬」改為「由邊緣行入少少」。
- 墨跡太少（240s 只有 3–4 個）→ 保持少量（唔遮桌面），文件講清楚 damageCap 係硬上限。
- 效能：見 §8 benchmark（最新：14 隻 13.3／16.1ms；24 隻 19.3／22.4ms）。

### 未測／限制（見 README「未完成／限制」）
- 125%／150% DPI、多螢幕實機未測（只做 1800×1075、2160×1290、3840×1080 等比例 /shot 模擬）。
- 其他三個主題（煤炭／水彩／星戰）今輪冇重跑 3 分鐘／10 分鐘（只重編譯＋launcher 主題切換／/p 預覽）。
- UI 逐粒自動化未做；`/c` 只做咗實際開啟→標題檢查→WM_CLOSE→exit 0（冇截圖）。
- `stick2-test.exe`、trace log 唔入 repo。


## 8. 2026-12-23 晚間追加 — 「唔好兩排平排」：四方八面入場（用戶 feedback）

### 改動
- **入場編排**：`Scene` 開場唔再即刻擺 14 隻落兩排；所有角色 `Gone=true`、`EnterState=0`，由 `UpdateEntrances` 按 `EnterAt` 逐隻叫出場（`StartEntrance`）：
  - `EnterKind 0` **撕開桌布**：原位加 `Tear`（`TearArt` 畫鋸齒窿：紙白撕邊、翻起紙角、墨裂紋、墨點），`Mode.Emerge` 2.55s：窿脹大 → 角色經 ellipse clip 探頭／爬出 → 彈出企好；窿留下。
  - `EnterKind 1` **側邊行入**：`Mode.WalkTo`，由最近左右邊界外 0.62Hc 慢慢行入（0.88× 速度）。
  - `EnterKind 2` **由頂跌落**：`Mode.DropIn`，Y = −0.9Hc → 落 home（線性、0.88–1.22s），stretch → 落地 dust＋star＋squash→反彈；影子留喺 home。
  - `EnterKind 3` **鬼祟爬入**：`Mode.SneakTo`（0.72× 速度、踮腳、Peek 表情）由側邊潛入。
  - 14 隻：4 tear／6 walk／2 drop／2 crawl；預覽 4 隻：tear／walk／drop／tear。0.25s 起、每 ~0.6–1.2s 一隻，最後一隻約 18–24s 企定。
  - 全部 `Busy=true`、`Gone=true` 直到入場完成 → 導演唔會打斷入場；`ForceNextKind` 改為「等到真係起到 story 才消耗」（之前空 pair 時會白白冇咗 forced prank）。
- **layout**：2–4 層 depth band（4 層 y=0.455/0.593/0.732/0.87H、3 層 0.56–0.87、2 層 0.675–0.865），每層 count 平均分、x 有 random shift＋jitter，鬆弛 pass（同層 0.78×minHc、鄰層 0.70×minHc）避免疊柱。`BandCount` 傳畀 `PickPair`（只配同層；唔再跨層 fallback）。
- **`Mode.Emerge`／`Mode.DropIn`**：`StickmanAct.cs` 新 pose（Emerge：Crouch、抓邊手、彈出 JumpY、Squash；DropIn：fall stretch／落地 squash 三段）；`DrawShadow` 跌落時留喺地面並縮細。
- **`Scene.Draw`**：先畫 `Tears`（before marks／actors）；Emerg 用 `GraphicsPath` ellipse clip 做「喺窿入面出嚟」。
- **新 preview**：`stickman-entrances.png`（6 格：撕開／爬出／跌落／行入／爬入／四方八面），storyboard 換新 timeline 畫面；`stickman-preview.png`（15.2s）、`stickman-thumb.png` 重出；manifest description 更新；install/uninstall payload 加 entrances png。
- 小修：`OnPaint` 明確設 `SmoothingMode.AntiAlias`；`count<=5` 角色 0.86×、tear 0.82×（4 隻唔會頂住個窿）；走路 flip 只限中間角色（避免 20s 馬拉松）；DropIn 改線性下落＋加長，低層都睇到跌落。

### 測試（2026-12-23 晚間，最新 build）
- **編譯**：`install.ps1` 4 saver＋launcher exit 0；火柴人 4 source **0 warning 0 error**（C# 5）。
- **/shot**（installed，最新 build）：**421ms**、exit 0、1440×860、同 `stickman-preview.png` byte-identical；同 seed 兩次 hash 相同；無效路徑 `C:\Windows` → **exit 1**；`/sheet` exit 0。
- **/shot 尺寸**：1800×1075、2160×1290、3840×1080 → exit 0、正常 render（等比例 125%／150%／超闊**模擬**）。
- **/c**：開窗「搗蛋火柴人 · 火柴人 2.0」→ WM_CLOSE → exit 0。
- **/s 退出**：滑鼠 → **1028ms**、exit 0。
- **/p（Launcher）**：預設選中「搗蛋火柴人」、preview child title 正確；切換 水彩→星戰→煤炭 正常；關閉後（扣返 hidden soak 嘅 process）0 殘留；新 `launcher-window.png`（1196×799）見到 entrance preview（一隻喺 torn hole 探頭）。
- **參數**：count=4／24 → exit 0；count=4 = 兩層、角色 0.86×、tear 0.82×（4 隻）；count=24 = 4 層 6 隻；測完 settings 還原。
- **導演 headless（含入場）**：
  - seed 4242 300s：kind0 8／kind1 7／kind2 9／kind3 6；max story 31.2s；maxMarks 2；入場最尾 23.9s；maxZeroStoryGap 5.0s（開場入場）；NaN 0、OOB 0；tears 最多 4。
  - seed 777 300s：kind0 11／kind1 9／kind2 2／kind3 5；max story 32.3s；入場最尾 20.9s；gap 5.3s；NaN 0、OOB 0。
  - seed 20261223 **600s／10 分鐘邏輯 soak**：kind0 23／kind1 14／kind2 9／kind3 10；max story 32.6s；maxMarks 4；入場最尾 17.8s；gap 5.2s；NaN 0、OOB 0；lastStoryEnd 591.4s。
- **效能 benchmark**（offscreen GDI+，Update+Draw，20s warmup＋300 frames，已包含 4 個 tear；**唔係**上屏 composited fps）：
  - 14 隻：1440×860 **13.3ms（75.2fps）**；1920×1080 **16.1ms（62.2fps）**；1280×720 11.7ms（85.1fps）。
  - 24 隻：1440×860 19.3ms（51.8fps）；1920×1080 22.4ms（44.7fps）；1280×720 17.9ms（56.0fps）。
  - 比上一版慢 ~2–3ms：tear 繪製＋真全屏 OnPaint 開咗 AntiAlias。
- **穩定性（全螢幕 /s，1920×1080，hidden Win32 desktop）**：
  - **3 分鐘**：181.2s 完成、alive、平均 **0.617 核 CPU**、WS 60.1→70.7MB（peak 71.8）、handles ≤492、WM_CLOSE → **exit 0**（41ms）。
  - **10 分鐘**：601.7s 完成、alive、平均 **0.659 核 CPU**、WS 60.0→68.8MB（peak 71.9）、handles ≤496、WM_CLOSE → **exit 0**（24ms）；冇 crash／hang、memory 持平（3 分鐘 70.7MB → 10 分鐘 68.8MB）。
  - 真桌面 `/s` 長測仍被用戶滑鼠移動中止（trace：`panic: mousemove` → exit 0）；所以長測用 hidden desktop。受控 24s 監察 topmost 正常。
- **安裝／解除安裝**：temp install→uninstall（shortcut 保留）→真 uninstall→再 install **25 檔**（加咗 `stickman-entrances.png`）＋捷徑＋registry 一致；settings 前後 hash 相同。
- **`STICKMAN_TRACE`**（env）：actor band／enter、entrance start/done、story start/done、push hit、slip、panic 原因 → `stickman-trace.log`（已 gitignore）。

