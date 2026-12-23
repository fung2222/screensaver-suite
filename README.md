# 螢幕保護程式套件（Screensaver Atelier）

> GitHub repo：<https://github.com/fung2222/screensaver-suite>　｜　交畀下一位開發者／ChatGPT 嘅接手清單：NEXT-STEPS.md

Windows 11 螢幕保護程式套件。高貴安靜、K11 MUSEA 式墨綠黑＋象牙白＋香檳金控制台；四個主題，各自有自己嘅質感。
全部用 Windows 內建 .NET Framework 4.x、C# 5、WinForms／System.Drawing（星球大戰用標準 WPF 3D），csc.exe 編譯，無 NuGet、無網絡、唔需要管理員權限。

## 檔案
| 檔案 | 說明 |
|---|---|
| `Launcher.cs` → `螢幕保護程式.exe` | 控制台：左欄主題縮圖＋簡介、中央 16:9 **/p 即時嵌入預覽**、右欄基本／進階參數（slider／下拉）、底部等候分鐘＋立即全螢幕＋套用為預設 saver＋還原本主題預設＋Windows 設定。 |
| `SuiteSettings.cs` | 共用設定模組：`%LOCALAPPDATA%\ScreensaverSuite\settings.xml`（schemaVersion=1）、自動 clamp、壞檔自動備份為 `settings.xml.bak` 並回復預設。各 saver 共用 source。 |
| `CoalSoot.cs` → `煤炭屎鬼.scr` | 絨毛多層、6 種可愛表情（好奇／呆滯／得意／滿足／困倦／驚）、眨眼、注視、squash/stretch、落地影、碎屑。慢行／跳行／發呆／震小塊／食桌面／帶走橢圓圖塊；有覆蓋上限；滑鼠一動驚走。 |
| `Stickman.cs`＋`StickmanAct.cs`＋`StickmanArt.cs`＋`StickmanStory.cs` → `火柴人.scr` | **搗蛋火柴人 2.0**：日系 2D 卡通墨水火柴人（大頭、手繪墨線、紅色圍巾、呆毛、腮紅、圓手）；15 個表情（10 個主表情＋大笑／無聊／暈眩／生氣／打呵欠）、獨立眼／眉／嘴、squash & stretch、antisipation、follow-through、overlap、ease in/out；state-driven 導演編排有因果嘅短故事（偷襲／偷看／自己跣低／無聊→鬼主意），有目擊者反應；墨跡面積有硬上限。見下面「火柴人 2.0」一節。 |
| `StarWars.cs`＋`StarWars3D.cs`＋`StarWarsScene.cs`＋`StarWarsSim.cs` → `星球大戰.scr` | **真正 3D（WPF Viewport3D／MeshGeometry3D／PerspectiveCamera／Material／Light，經 ElementHost 嵌入 WinForms）**：藍白 vs 紅兩隊，輕型／中型／重型三種原創程序化 3D 機體；AI 追逐、脫離、重新接戰；僚機以交錯隊形跟隨領隊、接近目標時散開，並更傾向協同集中火力；護盾、爆炸、重生；深空星野、星雲、行星邊光；鏡頭慢漂移；**無畫面震動**。 |
| `Watercolor.cs` → `幾何水彩.scr` | 幾何 × 水彩 × graffiti 生成藝術：透明疊色、顏料堆邊、顆粒、水痕、不規則邊緣；香檳金／翡翠／孔雀藍／奶油白；4 palette；三層動態；留白安靜；固定 seed 可重現。2026-12-23 加入三條跟 palette／Strength／Flow／Drift 嘅流動顏料帶。 |
| `Launcher.cs` 讀取 `*.saver.xml` | 每個 saver 嘅 manifest（id、名稱、簡介、排序、版本、縮圖、預覽、參數定義 bool/integer/double/enum）。無 manifest 嘅舊 `.scr` 一樣列出及可啟動。 |
| `<名稱>.saver.xml` | 四個 manifest：`火柴人.saver.xml`、`煤炭屎鬼.saver.xml`、`星球大戰.saver.xml`、`幾何水彩.saver.xml`。 |
| `*-preview.png`、`*-thumb.png`、`launcher-window.png` | `/shot` 離線預覽、控制台縮圖、控制台實際執行截圖。火柴人另有 `stickman-expressions.png`（10 表情設定圖）、`stickman-storyboard.png`（偷看／失手／偷襲／扮無辜四格分鏡）。 |
| `install.ps1` | 編譯四個 `.scr` 同控制台、**先檢查目標檔案有冇被佔用（有就中止，唔會半新半舊）**、複製 `.scr`／exe／manifest／預覽／縮圖／README 到 `C:\Users\fung2\Screensavers`、更新桌面捷徑。 |
| `uninstall.ps1` | 解除安裝：只按安裝清單刪除本套件嘅檔案（預設保留 settings 同桌面捷徑；`-RemoveSettings` 一併清設定；`-KeepShortcut` 保留捷徑）。可按 `-InstallDir` 指向可攜安裝位置。 |

> `StarWars2D.cs.bak` 係之前 2D 版本備份，唔會編譯。

## 建置／安裝
```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File install.ps1
```
實際 csc 指令（install.ps1 入面）：
- 煤炭屎鬼／幾何水彩：`csc /target:winexe /optimize+ /out:<name>.scr /r:System.Windows.Forms.dll /r:System.Drawing.dll <Saver>.cs SuiteSettings.cs`
- 火柴人：`csc /target:winexe /optimize+ /out:火柴人.scr /r:System.Windows.Forms.dll /r:System.Drawing.dll Stickman.cs StickmanAct.cs StickmanArt.cs StickmanStory.cs SuiteSettings.cs`
- 星球大戰：同上，另加 `/r:<FX>\WPF\PresentationCore.dll PresentationFramework.dll WindowsBase.dll WindowsFormsIntegration.dll` 同 `/r:<FX>\System.Xaml.dll`，sources：`StarWars.cs StarWars3D.cs StarWarsScene.cs StarWarsSim.cs SuiteSettings.cs`
- 控制台：`csc /target:winexe /optimize+ /out:螢幕保護程式.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Xml.dll Launcher.cs SuiteSettings.cs`
（FX = `C:\Windows\Microsoft.NET\Framework64\v4.0.30319`）

## 命令列（四個 saver 相同）
- 無參數或 `/s`：全螢幕（虛擬螢幕多螢幕、DPI aware；先截桌面背景再淡入）
- `/c`：說明 MessageBox
- `/p [hwnd]`：容器預覽（控制台即時預覽用；唔受控制台滑鼠／鍵盤影響；parent 關閉自動退出）
- `/shot <png>`：離線 1440×860 預覽 PNG（唔彈全螢幕；失敗回傳非零 exit code）
- 火柴人另有：`/sheet <png>`（10 表情設定圖，1440×900）；`/shot <png> [秒數] [seed] [寬] [高]`（自訂 QA 尺寸；預設 15.2 秒／seed 20261223 係「偷襲衝擊＋撕裂／行入／跌落同時發生」嗰刻）；`/shot <png> panic`（驚慌退場示意）。
- 幾何水彩另有 `/shot <png> [palette] [seed] [background] [time]` 方便出唔同構圖。
- 星球大戰另有 `/bench w h frames`（只量 scene 更新 CPU 時間）同 `/sim`（開發用）。

> **測試 /shot 提示**：Windows 對 `.scr` 嘅 shell 動詞係 `"%1" /S`，即係用 Explorer／PowerShell 5 `Start-Process`／雙擊去開 `.scr` 會自動加 `/S`（變全螢幕），你傳嘅 `/shot` 會變成第 2 個參數。要測 `/shot`／`/p`，請用 `UseShellExecute=false` 直接 CreateProcess（控制台內部就是咁做），例如：
> ```powershell
> $psi = [Diagnostics.ProcessStartInfo]::new()
> $psi.FileName = 'C:\Users\fung2\Screensavers\幾何水彩.scr'; $psi.UseShellExecute = $false
> $psi.Arguments = '/shot "C:\temp\wc.png"'; [Diagnostics.Process]::Start($psi).WaitForExit()
> ```

## 參數（控制台右欄動態建立；存入 settings.xml，按主題獨立）
**搗蛋火柴人**：角色數量 4–24（14）／動作速度 0.4–1.6（1.0x）／線條粗幼 2–10（6）／卡通彈性 0–100（80%，squash/stretch、bob、sway、lean、頭部擺動幅度）／色彩飽和 0–100（70%，圍巾／腮紅／汗珠／金色閃光）／惡作劇傾向 0–100（55%，偷襲、無聊→鬼主意、偷看嘅權重）／笑料意外頻率 0–100（40%，跣低／撞到＋旁觀者反應）／群體互動 0–100（35%，偷看／目擊者／圍觀反應）／畫面墨跡上限 0–15%（12%，硬上限 15%）
**煤炭屎鬼**：數量 8–60（26）／可愛度 0–100（88%）／毛絨質感 0–100（80%）／移動速度 0.4–1.4（1.05x）／大小差異 0–100（80%）／食量 0–100（35%）／惡作劇頻率 0–100（55%）／畫面覆蓋上限 5–30%（18%）
**星球大戰**：戰機數量 6–24（18）／戰鬥節奏 0.4–1.4（0.75x）／開火強度 0–100（45%）／鏡頭漂移 0–100（30%）／星空密度 0–100（35%）／引擎光效 0–100（55%）／爆炸強度 0–100（45%）／星雲濃度 0–100（30%）／景深 0–100（60%）／Bloom 0–100（30%）；震動固定關閉
**幾何水彩**：整體強度 0–100（45%）／演化速度 0.1–2.0（0.55x）／色彩主題 香檳夜幕・翡翠薄霧・維港藍調・暮色酒紅／背景 墨黑・墨綠黑・暖白／構圖種子（有「換一個構圖」）／幾何密度 4–60（22）／漸變流動 0–100（45%）／水彩擴散 0–100（55%）／顏料顆粒 0–100（35%）／Graffiti 線條 0–100（25%）／噴霧微粒 0–100（18%）／邊緣清晰度 0–100（40%）／漂移幅度 0–100（30%）／層疊上限 2–12（6）／品質 慳電・平衡・高

## 測試結果（2026-12-23 00:30）
- **編譯**：`install.ps1` csc.exe 編譯 4 個 saver＋launcher 全部 exit 0（淨係 unused field 警告）。
- **/shot（經 UseShellExecute=false 直接 CreateProcess）**：煤炭屎鬼 1606ms、火柴人 287ms、星球大戰 3607ms、幾何水彩 1226ms，全部 exit 0、1440×860 PNG 寫出；有效路徑已用圖像工具檢視。無效輸出目標（`C:\Windows`）四個全部 exit=1。
- **全螢幕退出**（實際 /s）：煤炭屎鬼 1005ms、火柴人 1042ms、幾何水彩 1073ms、星球大戰（3D）滑鼠 1186ms、星球大戰鍵盤 1192ms；全部落 0.7–1.3 秒。
- **控制台**：manifest 列出 4 主題；Win32 選取切換 /p 子程序：火柴人 → 幾何水彩 → 星球大戰 → 煤炭屎鬼，全部嵌入預覽（464×261）；滑鼠喺預覽區移動後子程序仍生存；關閉控制台後 0 個殘留 `.scr`。控制台截圖 `launcher-window.png`（水彩 live）、`launcher-live-print-2.png`（星球大戰 live）。
- **設定**：`SettingsCheck`：save→load、clamp、missing default、壞檔→`.bak`＋回預設、reset、per-theme 獨立，全部 True。
- **參數生效**：改 settings.xml 後 /shot：火柴人／煤炭屎鬼／水彩 default vs extreme hash 全部不同。實際試用時設定（水彩 wine／墨黑、strength 18、speed 1.6）經 settings.xml 持久化，重跑 /shot 出到酒紅夜幕圖。
- **穩定性**：煤炭屎鬼全螢幕 181s 完成（peak RAM 77MB、平均 CPU 8.2%、滑鼠退出 1024ms）。火柴人 82s、幾何水彩 68s、星球大戰 3s 被滑鼠活動中斷（再證 >6px 即退）；後續控制台＋/p 連續 86s（launcher 峰值 69.8MB、水彩預覽峰值 149.3MB）後被關閉。3 分鐘×4 全螢幕未全部完成；10 分鐘穩定性未測（長時間佔用你部機做唔到，亦多次被滑鼠活動中斷）。
- **/shot 失敗回傳**：四個都 exit 1 且 3.6 秒內返回（唔會 hang）。

## 測試結果（2026-12-23 18:55，v2.1 動畫更新 — Windows 實測）
ChatGPT 嘅 `screensaver-suite-source-update.zip` 已喺 Windows 11 編譯＋驗收；本輪另外修正咗水彩 ribbons 同火柴人 prank 嘅細節。
- **編譯**：`install.ps1` 4 個 `.scr`＋控制台 exit 0（只係原有 unused field 警告）。
- **/shot**（直接 CreateProcess，含 PowerShell 起程序 overhead）：煤炭屎鬼 1.93s、火柴人 0.59s、星球大戰 3.76s、幾何水彩 1.59s，全部 exit 0 → 1440×860；無效目標（`C:\Windows`）全部 exit 1。
- **全螢幕滑鼠退出**：煤炭屎鬼 1009ms、火柴人 1050ms、幾何水彩 1082ms、星球大戰（3D）1165ms。
- **控制台**：4 主題列出；Win32 切換 /p 子程序（火柴人→幾何水彩→星球大戰→煤炭屎鬼）成功；關閉後 0 殘留 `.scr`；水彩 live preview 正常。
- **星戰 AI（Simulation 無 UI 模擬）**：180s、18 機、seed 20261222 — kills 37→40、avgAttack 7.2→6.5、avgTargets 14.7→13.6、maxOnOne 2.0→2.2、rmsSpread 48.6→49.5；ships 6：9→10 殺、ships 24：47→51 殺；4 seeds×150s：舊 33/35/36/31 → 新 34/25/27/33 殺。冇結隊擠埋或停戰；集火略升，擊殺大約 -12%～+8%。
- **火柴人 prank（headless 180s×2 seeds）**：pranks 40 / 31 次；NaN 0；maxSpeed 221/227；取樣見到 `act=Walk` 中途 `dir` 反轉。已加 `!Stopping` 守衛避免停步 easing 期間誤觸發。
- **煤炭新預設**：cute 88／speed 1.05／mischief 55（code＋manifest 一致）；已重出 `coal-preview.png`／`coal-moods.png`。你原有 settings 值（cute 75、speed 1.15 等）照舊保留。
- **水彩 ribbons 修正**：原稿三條帶唔跟 palette、唔跟 strength、flow=0 仲郁 → 改為 `pal.Pig` roles {0,2,4}（香檳 金/青/粉、翡翠 綠/薄荷/玫瑰、維港 藍/金/紫、酒紅 酒紅/紫/藍）、alpha×alphaMul×Flow、振幅跟 Drift、Flow=0 唔畫。已 /shot 對比 strength 0/18/45/100、emerald、white、flow=0（0 = 只有紙）。
- **previews**：全部用新預設重出（coal、coal-moods、stickman、starwars、watercolor×2）＋ 4 個 thumbs。
- **仍然未測**：fps／frame time、3 分鐘×4＋10 分鐘全螢幕穩定性、125%/150% DPI、多螢幕、`/c`、UI 逐粒自動化（見下）。

## 火柴人 2.0 — 日系 2D 卡通「搗蛋火柴人」（2026-12-23 晚間）

### 角色與演出
- **造型**：大頭（頭高約身長 0.72 倍）、米白紙感身體、粗幼不一手繪墨線＋淡紙暈、豆豆眉、獨立左右眼／眉／嘴、紅色圍巾（兩條尾跟住跑動飄）、呆毛、腮紅、圓手、布鞋、落地影。
- **15 個表情**：正常放鬆、偷偷觀察、狡猾奸笑、假裝無辜、心虛、驚訝、得意、驚慌、不屑、睡眼惺忪；另有大笑、無聊、暈眩、生氣、打呵欠（`Expr` enum）。眼、眉、嘴分開畫，表情可以獨立組合（例如偷看＋奸笑、驚訝＋汗珠、無辜＋向上望）。
- **動畫原理**：`Bob / Sway / Squash / Lean / HeadRot` 跟「卡通彈性」；跑跳 stretch、落地／起身 squash、推人前有 anticipation → lunge → follow-through；圍巾延遲、呆毛、眨眼、瞳孔注視、汗珠、閃光、暈眩星等 secondary motion。角色有獨立 idle 腦：發呆、望東望西、無聊、玩手指、雙手背後、伸懶腰、打呵欠、抓頭、單腳平衡、傻笑、坐下、漫步（漫步會避開其他人）。
- **排位**：**唔再係兩排平排** — 2–4 層 depth band（y 約 0.455H–0.87H，上層 0.86×、下層 1.0×），每層 x 隨機錯開＋鬆弛 pass 避免同層／鄰層疊成柱；入場後全畫面四散（上／中／左／右／角落）。預設 14 隻；4–24 隻自動縮放。`/p` 預覽 4 隻、兩層、放大少少。

### 四方八面入場（2026-12-23 晚間追加，回應「唔好兩排平排」feedback）
- **開場唔係排好兩行**：全部角色一開始隱形，跟住喺唔同時間、唔同位置逐隻出場；14 隻嘅分配係 **4 隻撕開桌布爬出嚟、6 隻由左右邊慢慢行入嚟、2 隻由頭頂跌落嚟、2 隻鬼祟踮腳爬入嚟**（4 隻預覽：撕開／行入／跌落／撕開）。入場由 0.25s 開始、大約 12–13s 內全部開始，最後一隻約 18–24s 企定。
- **撕開桌布**：喺角色嘅「屋企」位置突然撕出鋸齒窿（紙白撕邊、翻起紙角、墨裂紋、墨點）；角色喺窿入面探頭（眼仔睩睩）→ 雙手扒住邊 → 成隻爬出嚟 → 彈一下企好；個窿會留喺牆紙（成個 session，最多 12 個）。窿可以喺正中間、上面、左／右、角落——唔一定係下面。
- **跌落**：由上邊（Y≈−0.9Hc）跌落嚟，stretch → 落地 squash＋塵＋星；**行入**：由最近嘅左右邊慢慢行（速度 0.88×）；**爬入**：踮腳用 Sneak 步（0.72×）鬼祟潛入。
- **企位**：2–4 層 depth band（y≈0.455H–0.87H，上層 0.86×、下層 1.0×），每層 x 隨機錯開，鬆弛 pass 令同層／鄰層唔會疊成柱；入場後全畫面四散（上中下左右角落都有），唔再係下面兩行。
- **故事照跑**：pair 只會喺同一層（同一條 ground line）揀；觀眾可以跨層。第一個故事仍然強制「偷襲」，但會等到同層有兩隻已入場先開演（約 5–6s 就有；唔會因為等唔到而冇咗個 opening）；其他人繼續慢慢入場，形成「一邊有人偷襲、一邊有人爬出嚟／跌落嚟」嘅熱鬧畫面。
- 檔案：`Stickman.cs` 新增 `UpdateEntrances`／`StartEntrance`、`Mode.Emerge`／`Mode.DropIn`；`StickmanAct.cs` 新 entrance fields＋兩個 mode 嘅 pose；`StickmanArt.cs` 新 `TearArt`（鋸齒窿）＋跌落影子；新 preview **`stickman-entrances.png`** 6 格分鏡；`stickman-preview.png` 改咗做 15.2s（偷襲 impact＋撕裂／行入／跌落同時發生）。

### 導演（唔係隨機抽動作）
`StickmanStory.cs` 係 beat-based 劇本：每個 beat 有 Enter／Tick／Until／MinTime／HardCap；`StoryFactory.TryCreate` 依「惡作劇傾向／笑料意外頻率／群體互動」加權，只揀空閒角色，唔會打斷進行中嘅戲。

| 故事 | 節奏（有因果） |
|---|---|
| **A 偷襲** `BuildPrank` | 無聊坐下→打呵欠→「叮」鬼主意→奸笑→左右張望→起身→行去目標後面→望多眼→踮腳偷偷埋去→蓄力→一推（impact burst、有機會留墨跡）→逃→受害人呆住／踉蹌→轉頭發現→遠處探頭心虛→再探→彈出嚟扮無辜（雙手攤開、眼神向上飄、吹口哨 ♪）→心虛偷望→若無其事行開。約 60% 普通踉蹌、25% 受害人跣低、15% 推人者自己跣低。 |
| **B 偷看／試探** `BuildPeek` | 沿邊緣鬼祟探頭→縮返→再探→目標察覺→目標心虛退後→探頭者彈出嚟扮無辜吹口哨→行開。 |
| **C 自己跣低／撞到** `BuildSlip` | 漫步→（行到邊緣附近先會）撞到／踩到嘢→跣低→暈陀陀→望左望右→（有人見到就心虛）→起身→扮無辜／鬆一口氣→行開。 |
| **D 無聊→鬼主意→偷襲** | A 嘅加長版：坐下、打呵欠、「叮」、奸笑先入戲。 |
| **群眾** | 附近目擊者（`PickWitness`）會 Surprised／Laugh／Peek／Smug 反應；「群體互動」控制目擊／偷看概率。 |

- 角色多過 1 時最多同時 2 套故事（預覽 1 套）；一套未完，下一套可以喺另一組人開場（唔搶同一批角色），所以長時間睇都有人做戲。第一個故事一定係「偷襲」（或按設定轉做偷看／跣低），開場唔會呆等。
- **墨跡**：推／跣低有機會留低墨跡（螺旋、星、zigzag、皇冠、箭嘴、眨眼笑臉），會慢慢淡出；總墨跡面積受「畫面墨跡上限」硬限制（預設 12%）。
- **故事分鏡**：`stickman-storyboard.png`（偷看／失手／偷襲／扮無辜）；**表情表**：`stickman-expressions.png`。

### 指令（火柴人）
- `/s`、`/c`、`/p [hwnd]` 同以前一樣；`/c` message box 標題「搗蛋火柴人 · 火柴人 2.0」。
- `/sheet <png>`：1440×900 十表情設定圖。
- `/shot <png> [秒數] [seed] [寬] [高]`：預設 15.2 秒、seed 20261223 → 偷襲衝擊＋撕裂／行入／跌落同時發生（`stickman-preview.png`）；可自訂尺寸，例如 `/shot out.png 15.2 20261223 1800 1075`。
- `/shot <png> panic`：驚慌退場示意。

### 本輪測試（2026-12-23 晚間實測，最新 entrance build）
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

### 已知限制（火柴人 2.0）
- 4–24 隻以外唔接受（manifest min/max 同 Cfg clamp）；預設 14 隻。`count=24` 時角色會幾密（自動縮細、4 層，但睇落仍擠）。
- 墨跡上限預設 12% 好少會觸頂（設計上唔想遮住桌面）；想睇到上限效果可調低到 1–2%。
- 「群體互動＝0」時偷看故事停用、目擊者都唔會出現，只剩偷襲／跣低；三個傾向全 0 就只會 idle（唔會 crash）。
- 撕開窿會留到 session 完（唔會自動補返）；預設 14 隻 4 個窿、24 隻 6 個、4–5 隻 2 個（縮細 0.82×）。
- 入場頭 ~24s 陸續有角色未企定（設計）；`/shot` 15.2s 就係貪佢同時有入場＋偷襲。同層暫時冇兩隻 free 嘅話，套故事會等 1.4s 再試。
- 真正多螢幕／125%–150% DPI 仲未實機測（見下面）。
- 長測期間見過一次全螢幕窗被 Explorer 蓋過（當時桌面有人手動操作）；受控 24s 監察 topmost 正常（ex-style 0x10008）。如遇到，動一動滑鼠即退。

## 未完成／限制（誠實）
- 未做到 4 個主題各 3 分鐘全螢幕＋10 分鐘全螢幕穩定性（衹煤炭屎鬼完成 181s；其餘被使用者滑鼠活動中斷）。做過 86s 控制台＋/p 預覽長跑（見上）。
- 未直接量度 fps／frame time（星球大戰 `/bench` 只量到 scene CPU 更新 ~0.1ms/step；未量 GPU composited fps）。CPU／RAM 以 Process 計數器量度。
- 未喺 125%／150% DPI 及多螢幕實機測試（僅保留 DPI aware、VirtualScreen 設計）。
- 未用 UI 自動化逐個拖 slider／按還原／套用；以 `SettingsCheck`＋`/shot` 驗證設定 pipeline；Win32 層驗證主題切換。實際使用者操作已寫入 settings.xml（水彩值），但按鈕逐粒未自動化驗證。
- `/c` 說明視窗未逐個 UI 截圖驗證（code 保留 MessageBox）；火柴人 2.0 已測開窗（標題）→WM_CLOSE→exit 0，其他三個未逐個。
- 星球大戰 3D 已達到真 3D、可運行；30fps 未直接量測；極端低階 GPU 未測。
- 水彩 quality（慳電／平衡／高）已接線但未逐檔位量 fps。
- 火柴人 2.0：3 分鐘＋10 分鐘 fullscreen soak（hidden desktop）＋/c、參數／尺寸模擬已測（見上面）；**未做** 125%／150% DPI 實機、多螢幕實機、其他主題新一輪長時間穩定性（舊結果只作參考）；真實桌面長測被使用者滑鼠打斷（exit 0），詳見上。
- 火柴人 2.0 offscreen GDI+ benchmark（Update+Draw，20s warmup 後 300 frames，14 隻）：1440×860 13.3ms（75.2fps）；1920×1080 16.1ms（62.2fps）；24 隻：19.3ms（51.8fps）／22.4ms（44.7fps）。呢個係 CPU 繪圖成本，唔係上屏 composited fps。
