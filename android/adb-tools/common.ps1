# Shared helpers for setup.ps1 / restore.ps1 (Windows PowerShell 5.1+).
$ErrorActionPreference = 'Continue'
try { [Console]::OutputEncoding = [System.Text.Encoding]::UTF8 } catch {}

$Here = $PSScriptRoot
$AppPackage = 'com.gamebooster.android'
$StateFile = Join-Path $Here 'disabled-packages.txt'
$script:AdbPath = $null
$script:Serial = $null

function Write-Step([string]$Text) {
    Write-Host ''
    Write-Host "== $Text ==" -ForegroundColor Cyan
}

function Write-Ok([string]$Text) { Write-Host "  [OK] $Text" -ForegroundColor Green }
function Write-Warn([string]$Text) { Write-Host "  [!] $Text" -ForegroundColor Yellow }
function Write-Fail([string]$Text) { Write-Host "  [X] $Text" -ForegroundColor Red }

function Exit-Script([int]$Code) {
    Write-Host ''
    Read-Host '按 Enter 關閉視窗' | Out-Null
    exit $Code
}

function Find-Adb {
    $local = Join-Path $Here 'platform-tools\adb.exe'
    if (Test-Path $local) { return $local }
    $cmd = Get-Command adb -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }

    Write-Host '找不到 adb，正在從 Google 官方網站下載 platform-tools（約 7 MB）...'
    $zip = Join-Path $env:TEMP 'gamebooster-platform-tools.zip'
    try {
        [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
        $ProgressPreference = 'SilentlyContinue'
        Invoke-WebRequest 'https://dl.google.com/android/repository/platform-tools-latest-windows.zip' `
            -OutFile $zip -UseBasicParsing
        Expand-Archive $zip -DestinationPath $Here -Force
        Remove-Item $zip -ErrorAction SilentlyContinue
    } catch {
        Write-Fail "下載失敗：$($_.Exception.Message)"
        return $null
    }
    if (Test-Path $local) { return $local }
    return $null
}

# Runs adb against the selected device and returns its output as one string.
function Invoke-Adb {
    $all = @()
    if ($script:Serial) { $all += @('-s', $script:Serial) }
    $all += $args
    $out = & $script:AdbPath @all 2>&1 | ForEach-Object { "$_" }
    return ($out -join "`n")
}

function Wait-Device {
    while ($true) {
        $lines = & $script:AdbPath devices 2>&1 | ForEach-Object { "$_" }
        $ready = @()
        $unauthorized = $false
        foreach ($l in $lines) {
            if ($l -match '^(\S+)\s+device$') { $ready += $Matches[1] }
            elseif ($l -match '^\S+\s+unauthorized') { $unauthorized = $true }
        }
        if ($ready.Count -ge 1) {
            if ($ready.Count -gt 1) { Write-Warn "偵測到 $($ready.Count) 台裝置，只會設定第一台：$($ready[0])" }
            $script:Serial = $ready[0]
            return $true
        }
        if ($unauthorized) {
            Write-Warn '平板上應該跳出「允許 USB 偵錯嗎？」，請勾選「一律允許這部電腦」再按「允許」。'
        } else {
            Write-Warn '沒有偵測到平板。請在平板上：'
            Write-Host '    1. 設定 → 關於平板 → 軟體資訊 → 連點「版本號碼」7 次（開啟開發人員選項）'
            Write-Host '    2. 設定 → 開發人員選項 → 開啟「USB 偵錯」'
            Write-Host '    3. 用 USB 線接上電腦'
            Write-Host '    一直偵測不到的話，請到 Samsung 官網下載安裝「Samsung Android USB Driver」。'
        }
        $r = Read-Host '完成後按 Enter 重試（輸入 q 離開）'
        if ($r -eq 'q') { return $false }
    }
}

function Read-ContentLines([string]$Name) {
    $path = Join-Path $Here $Name
    if (-not (Test-Path $path)) { return @() }
    return @(Get-Content $path -Encoding UTF8 |
        ForEach-Object { $_.Trim().TrimStart([char]0xFEFF) } |
        Where-Object { $_ -ne '' -and -not $_.StartsWith('#') })
}

# Same rules as core/PackageLists.kt.
function Test-Protected([string]$Package, $Patterns) {
    foreach ($p in $Patterns) {
        if ($p.EndsWith('*')) {
            if ($Package.StartsWith($p.Substring(0, $p.Length - 1))) { return $true }
        } elseif ($Package -eq $p) { return $true }
    }
    return $false
}

function Initialize-Adb {
    $script:AdbPath = Find-Adb
    if (-not $script:AdbPath) {
        Write-Fail '無法取得 adb。請手動下載 platform-tools，解壓縮到這個資料夾後再執行一次。'
        Exit-Script 1
    }
    if (-not (Wait-Device)) { Exit-Script 1 }
    $model = (Invoke-Adb shell getprop ro.product.model).Trim()
    Write-Ok "已連線：$model"
    if ($model -notmatch '^SM-X20[05789]') {
        Write-Warn '這台不是 Galaxy Tab A8，內建 App 清單可能不完全符合，但仍可使用。'
    }
}
