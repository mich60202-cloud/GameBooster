# GameBooster Android - undo the PC setup.
. (Join-Path $PSScriptRoot 'common.ps1')

Write-Host '遠端加速器：還原' -ForegroundColor Cyan
Write-Step '連接平板'
Initialize-Adb

Write-Step '重新啟用停用的內建 App'
$packages = @(Read-ContentLines 'disabled-packages.txt' | Select-Object -Unique)
$remaining = @()
if ($packages.Count -eq 0) {
    Write-Ok '沒有記錄到被停用的 App。'
}
foreach ($pkg in $packages) {
    $o = Invoke-Adb shell pm enable --user 0 $pkg
    if ($o -match 'new state: enabled') { Write-Ok "已啟用 $pkg" }
    elseif ($o -match 'Unknown package') { Write-Warn "$pkg 已不在平板上，略過" }
    else { Write-Fail "$pkg 啟用失敗：$o"; $remaining += $pkg }
}
if ($remaining.Count -gt 0) {
    Set-Content -Path $StateFile -Value $remaining -Encoding ASCII
} elseif (Test-Path $StateFile) {
    Remove-Item $StateFile
}

if ((Read-Host '也要把系統動畫還原為 1x 嗎？(y/N)') -eq 'y') {
    foreach ($k in 'window_animation_scale', 'transition_animation_scale', 'animator_duration_scale') {
        Invoke-Adb shell settings put global $k 1 | Out-Null
    }
    Write-Ok '動畫已還原為 1x'
}
Exit-Script 0
