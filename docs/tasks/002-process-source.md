# 002 行程快照（Claude）
- 實作 `IProcessSource` / `WindowsProcessSource`：Pid、ParentPid、Name、ExePath、CommandLine、SessionId、IsCurrentUser、HasMainWindow、WorkingSetBytes。
- 取不到資訊（權限不足）時欄位填 null，不可拋例外。
- 不要動：Policy、Termination。
- 驗收：建置成功；提供 `FakeProcessSource` 供測試使用。
