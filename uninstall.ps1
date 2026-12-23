param(
    [string]$InstallDir = "",
    [switch]$RemoveSettings,
    [switch]$KeepShortcut
)
# 螢幕保護程式套件 — 解除安裝（只會刪除本套件安裝嘅檔案；唔會亂刪其他嘢）
$ErrorActionPreference = "Stop"
if ($InstallDir -and $InstallDir.Trim().Length -gt 0) { $install = $InstallDir } else { $install = Join-Path $env:USERPROFILE "Screensavers" }

if (-not (Test-Path -LiteralPath $install)) {
    Write-Host "安裝資料夾唔存在：$install（可能已經解除安裝）"
} else {
    $keep = @()
    $names = @()
    # 安裝清單（同 install.ps1 複製嘅一致）
    $patterns = @("*.scr", "*.saver.xml", "*preview*.png", "*thumb.png", "stickman-expressions.png", "stickman-storyboard.png", "stickman-entrances.png", "stickman-error.log", "stickman-trace.log",
        "螢幕保護程式.exe", "README.md", "NEXT-STEPS.md", "handoff-report.md", "uninstall.ps1")
    foreach ($p in $patterns) {
        foreach ($f in (Get-ChildItem -LiteralPath $install -Filter $p -File -ErrorAction SilentlyContinue)) { $names += $f.Name }
    }
    $names = $names | Sort-Object -Unique
    if ($names.Count -eq 0) {
        Write-Host "找唔到本套件嘅檔案；唔會刪除任何嘢。"
    } else {
        foreach ($n in $names) {
            try { Remove-Item -LiteralPath (Join-Path $install $n) -Force; "removed $n" }
            catch { Write-Host "刪除唔到：$n（可能使用中）"; }
        }
    }
    $rest = @(Get-ChildItem -LiteralPath $install -Force -ErrorAction SilentlyContinue)
    if ($rest.Count -eq 0) { Remove-Item -LiteralPath $install -Force; "removed folder $install" }
    else { Write-Host "資料夾仍有其他檔案，保留：$install" }
}

if (-not $KeepShortcut) {
    $lnk = Join-Path ([Environment]::GetFolderPath("Desktop")) "螢幕保護程式.lnk"
    if (Test-Path -LiteralPath $lnk) { Remove-Item -LiteralPath $lnk -Force; "removed shortcut $lnk" }
}
if ($RemoveSettings) {
    $cfg = Join-Path $env:LOCALAPPDATA "ScreensaverSuite"
    if (Test-Path -LiteralPath $cfg) { Remove-Item -LiteralPath $cfg -Recurse -Force; "removed settings $cfg" }
}
Write-Host "解除安裝完成。"
