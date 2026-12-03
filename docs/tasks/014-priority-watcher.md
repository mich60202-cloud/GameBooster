# 014 優先順序與遊戲監看
- 遊戲：SetPriorityClass(HIGH)，SetProcessInformation(ProcessPowerThrottling) 關閉 EXECUTION_SPEED 節流。
- 保留的背景使用者程式（Discord、Steam 等，不含系統關鍵程式）：BELOW_NORMAL。
- 記錄 pid、啟動時間、原始優先順序；還原時確認是同一個程式才還原。
- GameWatcher：遊戲模式期間每 2 秒掃描一次，對新出現的遊戲程式套用（遊戲獨顯設定 + 優先順序）。
- 驗收：用假 API 測試套用、PID 被重用時跳過、新遊戲出現時補套用。
