# 007 MemoryTrimmer（Claude）
- 對剩餘非遊戲、非系統行程呼叫 EmptyWorkingSet。
- 有管理員權限時清除 standby list（NtSetSystemInformation），否則略過並回報。
- 驗收：建置成功；非 Windows 平台安全地 no-op。
