# 023 系統設定存取層（核心，自己做）
- `core`：`SettingsGateway` 介面（動畫倍率、解析度/密度、螢幕常亮、勿擾）＋ `BoostSession`（備份 → 套用 → 還原，可重入、崩潰後可還原）。
- `app`：以 `Settings.Global` / `WindowManager` 實作；未授權時回報 `NotGranted` 而不是崩潰。
- 驗收：BoostSession 單元測試（套用失敗部分回滾、重複還原安全、重開機後偵測到未還原狀態）。
