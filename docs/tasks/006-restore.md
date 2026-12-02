# 006 RestoreJournal（Claude）
- 記錄被關閉程式的 ExePath + 參數（同 exe 去重、只記有主視窗者），存到 %APPDATA%\GameBooster\restore.json。
- 結束遊戲模式時依序重新啟動，失敗略過並記錄。
- 驗收：序列化與去重的單元測試。
