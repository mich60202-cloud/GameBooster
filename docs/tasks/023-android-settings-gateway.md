# 023 系統設定存取層（核心，自己做）
- `core`：`Knob` 介面（動畫倍率、螢幕逾時、勿擾）＋ `BoostSession`（備份 → 套用 → 還原，可重入、崩潰後可還原）。
- `app`：以 `Settings.Global` / `Settings.System` / `NotificationManager` 實作；未授權時回報失敗而不是崩潰。
- 驗收：BoostSession 單元測試（套用失敗部分回滾、重複還原安全、重開後偵測到未還原狀態）。
