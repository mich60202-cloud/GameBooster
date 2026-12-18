# 021 狂暴模式：停止非必要服務
- AppConfig.BerserkServices（預設清單見 ARCHITECTURE §13），舊設定檔用 ConfigVersion 3 補上。
- BerserkServiceTweak：只在 context.Berserk 時啟用；沒有管理員權限回報略過；只停原本在執行的、只還原自己停的。
- 和既有的「暫停 Windows Update」重疊的服務不重複處理。
- 驗收：用假的 IServiceControl 測試停止 / 還原 / 非管理員 / 重疊服務。
