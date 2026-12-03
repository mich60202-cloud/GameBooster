# 013 電源模式
- 讀取目前的電源計畫與電源模式 overlay；Balanced 計畫下把 overlay 設為最佳效能（ded574b5-45a0-4f42-8737-46345c09c238），否則切換到高效能計畫（8c5e7fda-...）；兩者都不支援時回報略過。
- 還原到原本的 GUID。
- GetSystemPowerStatus 判斷是否使用電池，是的話提出警告。
- 驗收：用假的 IPowerApi 測試各分支與還原。
