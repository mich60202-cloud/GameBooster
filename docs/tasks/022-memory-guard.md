# 022 MemoryGuard
- 每 30 秒檢查可用實體記憶體，低於門檻（預設 1024 MB，config.BerserkLowMemoryMB）且距上次清理超過 2 分鐘時清除待命記憶體。
- 透過 IMemoryApi 抽象（GetAvailableBytes / PurgeStandbyList），Tick() 可直接測試。
- 驗收：測試門檻、冷卻時間、非管理員不清理、停止後不再執行。
