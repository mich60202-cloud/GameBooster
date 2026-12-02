# GameBooster 架構設計

## 1. 目標

在 Windows 10/11 上，玩遊戲前按一個快捷鍵（或托盤按鈕），**積極地**關閉遊戲以外的所有使用者程式，釋放記憶體與 CPU；結束遊戲模式時可選擇把被關掉的程式重新開回來。

非目標（v1 不做）：自動偵測遊戲、超頻 / GPU 調校、修改登錄檔或停用開機啟動項。

## 2. 技術選型

| 項目 | 選擇 | 理由 |
|---|---|---|
| 語言 / 執行環境 | C# / .NET 8 | Windows 原生 API 容易呼叫，可發佈成單一 .exe |
| UI | WinForms | 托盤圖示 (NotifyIcon) 與小型設定視窗最簡單，閒置時記憶體約 30–50 MB |
| 設定檔 | JSON（`%APPDATA%\GameBooster\config.json`） | 好讀、好手動編輯 |
| 測試 | xUnit | Core 邏輯透過介面抽象，可在非 Windows 環境跑單元測試 |

## 3. 專案結構

```
GameBooster.sln
src/
  GameBooster.Core/        # 純邏輯，無 UI；Windows API 包在介面後面
    Config/                # AppConfig, ConfigStore
    Processes/             # ProcessInfo, IProcessSource, WindowsProcessSource
    Policy/                # KillPolicy, ProtectedList（核心安全邏輯）
    Termination/           # ITerminator, ProcessTerminator
    Restore/               # RestoreJournal（記錄被關的程式以便重開）
    Memory/                # MemoryTrimmer（EmptyWorkingSet / 清 standby list）
  GameBooster.App/         # WinForms：托盤、全域快捷鍵、倒數提示、設定視窗
tests/
  GameBooster.Core.Tests/
```

## 4. 主流程（按下快捷鍵時）

```
Ctrl+Alt+G
  └─> 依設定的 GameExes（可多個，比對檔名或完整路徑）找出執行中的遊戲行程
        （遊戲尚未啟動也照常清理，方便「先清再開遊戲」；遊戲 exe 名稱之後啟動也不會被關）
  └─> ProcessSource.Snapshot()           列出所有行程
  └─> KillPolicy.Classify(snapshot, game) 分成 Protected / Game / Target
  └─> 托盤通知：「將在 3 秒後關閉 N 個程式（約釋放 X GB），再按一次取消」
  └─> Terminator.Close(targets)
        1. 有視窗者先 CloseMainWindow()（等同按 X，讓程式有機會存檔）
        2. 等待 GracefulTimeout（預設 3 秒）
        3. 仍存活者 Kill(entireProcessTree)
  └─> RestoreJournal 記下被關程式的 exe 路徑與參數
  └─> （可選）MemoryTrimmer 對剩餘背景程式 EmptyWorkingSet
  └─> 托盤顯示結果：關閉了幾個、釋放多少記憶體、失敗清單
再按一次 / 托盤「結束遊戲模式」
  └─> 依 RestoreJournal 重新啟動（可在設定中關閉此功能）
```

## 5. 核心安全規則（KillPolicy）—— 積極模式下「什麼絕對不能關」

依序判斷，命中即保護：

1. **Session 0 行程**（所有 Windows 服務）→ 不碰。
2. **非目前使用者擁有**的行程 → 不碰（本來也關不掉）。
3. **系統關鍵行程硬編碼清單**：`System, Idle, smss, csrss, wininit, winlogon, services, lsass, svchost, dwm, fontdrvhost, sihost, ctfmon（中文輸入法！）, TextInputHost, ChsIME, audiodg, conhost, taskhostw, RuntimeBroker, ShellExperienceHost, StartMenuExperienceHost, SearchHost, SecurityHealthSystray, MsMpEng, dllhost, WmiPrvSE, explorer` 等。
4. **遊戲本身與其行程樹**：名稱/路徑符合 GameExes 的行程，及其所有子孫行程。
5. **GameBooster 自己與其父行程鏈**。
6. **使用者保護清單**（設定檔，預設含 Discord、Steam、Epic、Battle.net、NVIDIA / AMD overlay、音效驅動面板、OBS）。
7. 其餘在使用者 session 中的行程 → **Target**。

另有「永遠關閉清單」可強制把某些程式列為 Target（優先度低於 1–5）。

> 權衡：積極模式會關掉有未存檔資料的程式。緩解措施：先送關閉訊息讓程式自己跳出存檔對話框、3 秒倒數可取消、關閉後可一鍵重開。

## 6. 主要介面（草案）

```csharp
record ProcessInfo(int Pid, int ParentPid, string Name, string? ExePath,
                   string? CommandLine, int SessionId, bool IsCurrentUser,
                   bool HasMainWindow, long WorkingSetBytes);

interface IProcessSource { IReadOnlyList<ProcessInfo> Snapshot(); }

enum Verdict { Protected, Game, Target }
record Classification(ProcessInfo Process, Verdict Verdict, string Reason);

class KillPolicy {
    KillPolicy(AppConfig config, int selfPid);
    IReadOnlyList<Classification> Classify(IReadOnlyList<ProcessInfo> snapshot);  // 遊戲由 config.GameExes 判斷
}

interface ITerminator {
    Task<TerminationReport> CloseAsync(IReadOnlyList<ProcessInfo> targets,
                                       TimeSpan gracefulTimeout, CancellationToken ct);
}
```

## 7. 權限

- 預設以一般使用者執行：可關閉自己 session 的程式，已足夠處理大多數情況。
- 「清除 standby 記憶體」需系統管理員權限（`SeProfileSingleProcessPrivilege`），設為可選功能，未提權時自動略過並提示。

## 8. 開發與驗證限制

- 開發環境是 Linux 雲端容器：Core 與單元測試可在此建置與執行；WinForms App 可建置（`EnableWindowsTargeting`）但**無法實際執行**。
- 最終實測（快捷鍵、托盤、真的關程式）需要在你的 Windows 電腦上進行。

## 9. 任務拆分（Codex 未連線，全部由 Claude 實作）

| 編號 | 任務 | 負責 |
|---|---|---|
| 001 | 專案骨架 + 設定檔 | Claude |
| 002 | 行程快照（WindowsProcessSource） | Claude |
| 003 | KillPolicy 分類規則 + 測試 | Claude |
| 004 | ProcessTerminator 關閉流程 | Claude |
| 005 | 托盤 / 快捷鍵 / 倒數 UI | Claude |
| 006 | RestoreJournal 重開程式 | Claude |
| 007 | MemoryTrimmer | Claude |
| 008 | 打包 + README | Claude |
