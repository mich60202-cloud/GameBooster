# 016 Windows 設定健檢
- 檢查：遊戲模式（HKCU GameBar AutoGameModeEnabled）、Game DVR（HKCU GameConfigStore GameDVR_Enabled、GameDVR AppCaptureEnabled）、HAGS（HKLM GraphicsDrivers HwSchMode=2）、是否插電。
- 設定視窗新增「效能」分頁：列出每一項的狀態，每項有「修正」按鈕；HAGS 修正需要管理員權限，修正後提示重新開機。
- 驗收：用假 registry 測試 Check / Fix。
