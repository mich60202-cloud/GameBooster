# 011 Tweak 架構與 session 持久化
- `ITweak { string Id; TweakResult Apply(TweakContext); TweakResult Revert(JsonElement? state); }`，Apply 回傳需要保存的還原狀態。
- `TweakSession`：依序 Apply，每套用一項就寫入 session.json；Revert 依反向順序還原，成功後刪除該項紀錄。
- 啟動時若 session.json 存在，就提示並可還原。
- 驗收：用假的 tweak 測試套用順序、部分失敗、當機後從檔案還原。
