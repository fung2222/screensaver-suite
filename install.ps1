param(
    [string]$InstallDir = "",
    [switch]$NoShortcut
)
$ErrorActionPreference = "Stop"

# 可攜版（GitHub）：以呢個 script 所在資料夾為來源，安裝到 %USERPROFILE%\Screensavers
# 進階：-InstallDir <path> 可裝去自訂目錄；-NoShortcut 唔改桌面捷徑（測試用）。
$suite = $PSScriptRoot
if (-not $suite) { $suite = (Get-Location).Path }
if ($InstallDir -and $InstallDir.Trim().Length -gt 0) { $install = $InstallDir } else { $install = Join-Path $env:USERPROFILE "Screensavers" }
$fx = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319"
$csc = Join-Path $fx "csc.exe"
$wpf = Join-Path $fx "WPF"
if (-not (Test-Path -LiteralPath $csc)) { throw "找不到 .NET Framework 4 csc.exe：$csc" }

New-Item -ItemType Directory -Force $install | Out-Null

function Invoke-Csc([string[]]$sources, [string]$out, [string[]]$refs) {
    $argsList = @("/nologo", "/target:winexe", "/optimize+", "/out:$suite\$out")
    foreach ($r in $refs) { $argsList += "/r:$r" }
    foreach ($s in $sources) { $argsList += (Join-Path $suite $s) }
    & $csc @argsList
    if ($LASTEXITCODE -ne 0) { throw "編譯失敗：$out（exit $LASTEXITCODE）" }
    "compiled $out"
}

$basic = @("System.Windows.Forms.dll", "System.Drawing.dll")
$launcherRefs = @("System.Windows.Forms.dll", "System.Drawing.dll", "System.Xml.dll")
$wpfRefs = @(
    "System.Windows.Forms.dll", "System.Drawing.dll",
    (Join-Path $wpf "PresentationCore.dll"),
    (Join-Path $wpf "PresentationFramework.dll"),
    (Join-Path $wpf "WindowsBase.dll"),
    (Join-Path $wpf "WindowsFormsIntegration.dll"),
    (Join-Path $fx "System.Xaml.dll")
)

Invoke-Csc @("CoalSoot.cs", "SuiteSettings.cs") "煤炭屎鬼.scr" $basic
Invoke-Csc @("Stickman.cs", "StickmanAct.cs", "StickmanArt.cs", "StickmanStory.cs", "SuiteSettings.cs") "火柴人.scr" $basic
Invoke-Csc @("StarWars.cs", "StarWars3D.cs", "StarWarsScene.cs", "StarWarsSim.cs", "SuiteSettings.cs") "星球大戰.scr" $wpfRefs
Invoke-Csc @("Watercolor.cs", "SuiteSettings.cs") "幾何水彩.scr" $basic
Invoke-Csc @("Launcher.cs", "SuiteSettings.cs") "螢幕保護程式.exe" $launcherRefs

# ---------- refuse to half-update: check every destination is writable first ----------
$payload = @()
foreach ($pattern in @("*.scr", "*.saver.xml", "*preview*.png", "*thumb.png", "stickman-expressions.png", "stickman-storyboard.png", "stickman-entrances.png", "螢幕保護程式.exe", "README.md", "NEXT-STEPS.md", "handoff-report.md", "uninstall.ps1")) {
    foreach ($f in (Get-ChildItem -Path $suite -Filter $pattern -File -ErrorAction SilentlyContinue)) {
        if ($payload -notcontains $f.Name) { $payload += $f.Name }
    }
}
$locked = @()
foreach ($name in $payload) {
    $dest = Join-Path $install $name
    if (Test-Path $dest) {
        try {
            $fs = [System.IO.File]::Open($dest, 'Open', 'ReadWrite', 'None')
            $fs.Close()
        } catch {
            $locked += $name
        }
    }
}
if ($locked.Count -gt 0) {
    Write-Host "安裝中止：以下檔案正被使用，請先關閉「螢幕保護程式」或任何正在全螢幕／預覽嘅 saver，再重試："
    foreach ($l in $locked) { Write-Host "  - $l" }
    throw "安裝中止（有檔案被佔用），未有複製任何檔案"
}

foreach ($name in $payload) {
    Copy-Item (Join-Path $suite $name) (Join-Path $install $name) -Force
}
"copied $($payload.Count) files to $install"

$lnk = ""
if (-not $NoShortcut) {
    $wshell = New-Object -ComObject WScript.Shell
    $desktop = [Environment]::GetFolderPath("Desktop")
    $lnk = Join-Path $desktop "螢幕保護程式.lnk"
    $sc = $wshell.CreateShortcut($lnk)
    $sc.TargetPath = Join-Path $install "螢幕保護程式.exe"
    $sc.WorkingDirectory = $install
    $sc.IconLocation = (Join-Path $install "螢幕保護程式.exe") + ",0"
    $sc.Description = "螢幕保護程式藝廊：火柴人、煤炭屎鬼、星球大戰 3D、幾何水彩"
    $sc.Save()
}

"--- installed ---"
Get-ChildItem $install | Sort-Object Name | Select-Object Name, Length, LastWriteTime | Format-Table -AutoSize | Out-String
if ($lnk) { "shortcut exists: $(Test-Path $lnk)" } else { "shortcut skipped (-NoShortcut)" }
