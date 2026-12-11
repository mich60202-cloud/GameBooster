# 022 電腦端一次性設定腳本
- `android/adb-tools/setup.bat`：檢查 adb、偵測裝置、授予 WRITE_SECURE_SETTINGS、停用勾選的內建 App、產生 restore.bat。
- 內建 `safe-to-disable.txt`（Galaxy Tab A8）與 `never-disable.txt` 黑名單；黑名單內的套件一律拒絕。
- 驗收：黑名單單元測試（以 PowerShell/Pester 或 Kotlin 共用清單驗證）；restore.bat 能還原所有變更。
