# 012 獨顯偏好
- 對執行中遊戲的完整路徑，以及設定中寫成完整路徑的 GameExes，寫入 UserGpuPreferences：`GpuPreference=2;`。保留同一筆資料中的其他欄位（例如 `SwapEffectUpgradeEnable`）。
- 若原本不是 2，通知「已設定獨顯，下次啟動遊戲生效」。
- 驗收：用假 registry 測試新增、保留其他欄位、已設定時不重複寫入。
