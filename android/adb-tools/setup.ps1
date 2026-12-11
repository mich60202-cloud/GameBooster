# GameBooster Android - one-time PC setup.
. (Join-Path $PSScriptRoot 'common.ps1')

Write-Host '遠端加速器：電腦端一次性設定' -ForegroundColor Cyan
Write-Step '1/3 連接平板'
Initialize-Adb

Write-Step '2/3 安裝 App 並授權'
$apk = Get-ChildItem $Here -Filter *.apk | Sort-Object LastWriteTime -Descending | Select-Object -First 1
if ($apk) {
    Write-Host "  安裝 $($apk.Name) ..."
    $out = Invoke-Adb install -r $apk.FullName
    if ($out -match 'INSTALL_FAILED_UPDATE_INCOMPATIBLE') {
        Write-Warn '平板上的舊版簽章不同，必須先解除安裝舊版才能更新。'
        Write-Warn '請先在平板的 App 裡關閉「遠端模式」，讓設定還原。'
        if ((Read-Host '  要解除安裝舊版並重新安裝嗎？(y/N)') -eq 'y') {
            Invoke-Adb uninstall $AppPackage | Out-Null
            $out = Invoke-Adb install $apk.FullName
        }
    }
    if ($out -match 'Success') { Write-Ok '安裝完成' } else { Write-Fail "安裝失敗：$out" }
} else {
    Write-Warn '這個資料夾裡沒有 APK，略過安裝。'
}

$installed = (Invoke-Adb shell pm list packages $AppPackage) -match "package:$([regex]::Escape($AppPackage))(\r?\n|$)"
if ($installed) {
    $g = Invoke-Adb shell pm grant $AppPackage android.permission.WRITE_SECURE_SETTINGS
    if ($g -match 'Exception|Error') { Write-Fail "授權失敗：$g" } else { Write-Ok '已授權修改系統動畫設定' }
    $w = Invoke-Adb shell appops set $AppPackage WRITE_SETTINGS allow
    if ($w -match 'Exception|Error') { Write-Warn "螢幕逾時授權失敗，可在 App 裡手動開啟：$w" } else { Write-Ok '已授權延長螢幕逾時' }
} else {
    Write-Warn '平板上還沒有安裝遠端加速器 App。把 APK 放到這個資料夾後再執行一次即可授權。'
}

Write-Step '3/3 停用用不到的內建 App'
$never = Read-ContentLines 'never-disable.txt'
$enabled = @{}
foreach ($l in (Invoke-Adb shell pm list packages -e) -split "`r?`n") {
    if ($l -match '^package:(.+)$') { $enabled[$Matches[1].Trim()] = $true }
}
$candidates = @()
foreach ($line in Read-ContentLines 'safe-to-disable.txt') {
    $parts = $line.Split('|')
    if ($parts.Count -ne 3) { continue }
    $pkg = $parts[0].Trim()
    if (-not $enabled.ContainsKey($pkg)) { continue }
    if (Test-Protected $pkg $never) { continue }
    $candidates += [pscustomobject]@{ Package = $pkg; Label = $parts[1].Trim(); Recommended = ($parts[2].Trim() -eq 'y') }
}

if ($candidates.Count -eq 0) {
    Write-Ok '沒有可停用的內建 App（可能之前已經停用過）。'
} else {
    Write-Host '  停用後不會刪除，隨時可用 restore.bat 還原。★ = 建議停用'
    for ($i = 0; $i -lt $candidates.Count; $i++) {
        $c = $candidates[$i]
        $mark = if ($c.Recommended) { '★' } else { '  ' }
        Write-Host ('  [{0,2}] {1} {2}  ({3})' -f ($i + 1), $mark, $c.Label, $c.Package)
    }
    Write-Host ''
    $answer = Read-Host '  直接按 Enter = 停用所有 ★ 項目；輸入編號自訂（例如 1,3,5）；輸入 n = 跳過'
    $selected = @()
    if ($answer -eq '') {
        $selected = @($candidates | Where-Object { $_.Recommended })
    } elseif ($answer -ne 'n') {
        foreach ($token in $answer -split '[,\s]+') {
            $n = 0
            if ([int]::TryParse($token, [ref]$n) -and $n -ge 1 -and $n -le $candidates.Count) {
                $selected += $candidates[$n - 1]
            }
        }
    }
    foreach ($c in $selected) {
        $o = Invoke-Adb shell pm disable-user --user 0 $c.Package
        if ($o -match 'disabled-user') {
            Add-Content -Path $StateFile -Value $c.Package -Encoding ASCII
            Write-Ok "已停用 $($c.Label)"
        } else {
            Write-Fail "$($c.Label) 停用失敗：$o"
        }
    }
}

Write-Step '完成'
Write-Host '  1. 在平板打開「遠端加速器」App，開啟「遠端模式」。'
Write-Host '  2. 也可以下拉通知列 → 按鉛筆圖示編輯 → 把「遠端模式」磚塊拖進去，之後一鍵切換。'
Write-Host '  3. 想還原停用的 App：執行 restore.bat。'
Write-Host '  4. 設定完成後可以關閉「USB 偵錯」，授權會保留。'
Exit-Script 0
