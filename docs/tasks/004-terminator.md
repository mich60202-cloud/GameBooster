# 004 ProcessTerminator（Claude）
- 有主視窗者先 CloseMainWindow，等待 GracefulTimeout，存活者 Kill(entireProcessTree: true)。
- 並行處理、支援 CancellationToken、行程已結束 / 權限不足不得拋例外，記入 TerminationReport（成功、強制、失敗、釋放的記憶體）。
- 驗收：以假行程介面測試逾時、取消、失敗路徑。
