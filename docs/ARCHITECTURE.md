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

---

# v2：效能加速（筆電 + NVIDIA 獨顯，改善 FPS 低與掉幀）

## 10. 目標與原則

在原本「關閉程式」之外，進入遊戲模式時一併套用以下調整，結束時**全部還原**：

| 編號 | 項目 | 做法 | 需要管理員 | 結束時還原 |
|---|---|---|---|---|
| A | 強制使用獨顯 | 寫入 `HKCU\Software\Microsoft\DirectX\UserGpuPreferences`，值名稱是遊戲完整路徑，資料 `GpuPreference=2;` | 否 | 否（屬於永久設定，下次啟動遊戲才生效） |
| B | 電源效能 | Win11「電源模式」設為最佳效能（PowerSetActiveOverlayScheme）；沒有這個選項時改切換到「高效能」電源計畫 | 否 | 是 |
| C | 插電檢查 | 用電池時跳出警告（NVIDIA 筆電用電池時，顯卡效能會大幅受限） | 否 | — |
| D | CPU 優先順序 | 遊戲設為「高」，並關閉 Windows 對遊戲的省電節流（EcoQoS，避免遊戲被排到效率核心）；保留的背景程式設為「低於標準」 | 否 | 是 |
| E | 遊戲監看 | 遊戲模式期間每 2 秒檢查一次，遊戲晚開也會補上 A／D | 否 | — |
| F | 暫停背景下載 | 停止 Windows Update（wuauserv）與 BITS 服務 | 是（沒有管理員權限就略過） | 是 |
| G | Windows 設定健檢 | 檢查並可一鍵修正：遊戲模式、Xbox 背景錄影（Game DVR）、硬體加速 GPU 排程（HAGS） | HAGS 需要，且要重新開機 | 否（使用者按「修正」才改） |

原則：
- 沒有超頻，也不寫入任何驅動程式設定。
- 每一項都可以在設定中個別關閉。
- 所有「結束時還原」的原始狀態都寫進 `%APPDATA%\GameBooster\session.json`。GameBooster 當掉或重新開機後再啟動時，也能還原。
- 遊戲中的 FPS / 溫度顯示這次不做，之後再評估。

## 11. 結構

```
Core/Tuning/
  ITweak.cs            # Apply(context) / Revert()，回傳結果訊息
  TweakSession.cs      # 依序套用、記錄到 session.json、反向還原、當機後復原
  GpuPreferenceTweak   # A
  PowerTweak           # B + C
  PriorityTweak        # D（記錄 pid+啟動時間+原優先順序）
  ServicePauseTweak    # F
  GameWatcher          # E
Core/Health/
  HealthCheck.cs       # G：Check() → 狀態；Fix()
Core/Native/
  IRegistry, IPowerApi, IServiceControl, IPriorityApi   # 方便在 Linux 上做單元測試
```

進入遊戲模式的流程變成：關閉程式 → 壓縮記憶體 → **TweakSession.Apply** → 啟動 GameWatcher。
結束遊戲模式：停止 GameWatcher → **TweakSession.Revert** → 重新開啟程式。

## 12. 任務（Codex 未連線，全部由 Claude 實作）

| 編號 | 任務 |
|---|---|
| 011 | Tweak 架構、session.json 持久化與當機復原 |
| 012 | 獨顯偏好（A） |
| 013 | 電源模式 / 電源計畫與插電檢查（B、C） |
| 014 | 優先順序、EcoQoS 與遊戲監看（D、E） |
| 015 | 暫停背景下載服務（F） |
| 016 | Windows 設定健檢與設定視窗「效能」分頁（G） |
| 017 | 串接 TrayApp、通知、README，發佈 v1.1 |

---

# v3：狂暴模式

## 13. 目標

「狂暴模式」＝一般遊戲模式的全部功能，再加上：

| 項目 | 做法 | 需要管理員 | 結束時還原 |
|---|---|---|---|
| 停止非必要系統服務 | 只停**白名單**中、確定可以安全暫停的服務（見下表），原本沒在執行的不碰 | 是 | 是，只重新啟動自己停掉的服務 |
| 遊戲中持續清理記憶體 | 每 30 秒檢查一次，可用記憶體低於 1 GB 時清除系統待命記憶體，兩次之間至少間隔 2 分鐘 | 是 | — |

- 只能從系統匣右鍵選單「進入狂暴模式」開啟（避免誤觸）；結束方式和一般遊戲模式相同（快捷鍵或選單）。
- 沒有系統管理員權限時，會先詢問是否以系統管理員身分重新啟動。
- 狂暴模式期間圖示顯示為紅色。
- 停掉的服務會寫進 session.json，當機或重新開機後也能還原（服務在重新開機後本來就會自動恢復）。

### 會停止的服務（預設清單，可在 config.json 的 `BerserkServices` 修改）

| 服務 | 用途 |
|---|---|
| WSearch | Windows 搜尋索引（背景讀寫硬碟） |
| SysMain | 預先載入常用程式到記憶體（占記憶體與硬碟） |
| DiagTrack、dmwappushservice | 遙測、診斷資料上傳 |
| WerSvc | 錯誤報告 |
| wuauserv、BITS、DoSvc | Windows Update 與傳遞最佳化下載 |
| Spooler | 列印多工緩衝處理器 |
| MapsBroker | 離線地圖下載 |
| edgeupdate、edgeupdatem、gupdate、gupdatem | Edge / Chrome 自動更新 |
| DSAService、DSAUpdateService | Intel 驅動程式與支援助理 |
| LenovoVantageService、ImControllerService | Lenovo Vantage 背景服務 |

**絕對不碰**（不在清單上就不會停）：音效、網路、Wi-Fi、防火牆、Windows Defender、顯示卡驅動、輸入法、Xbox 服務（部分遊戲需要）、反作弊（HoYoProtect、EasyAntiCheat、BattlEye、Vanguard）。

## 14. 結構

```
Core/Tuning/BerserkServiceTweak.cs   # 依 config.BerserkServices 停止 / 還原（ITweak，可當機復原）
Core/Memory/MemoryGuard.cs           # 定時檢查可用記憶體並清除待命記憶體；IMemoryApi 方便測試
TweakContext.Berserk                 # 狂暴模式才啟用上面兩項
```

## 15. 任務

| 編號 | 任務 |
|---|---|
| 021 | BerserkServiceTweak + 設定檔服務清單 |
| 022 | MemoryGuard（定時清理記憶體） |
| 023 | 右鍵選單、紅色圖示、管理員檢查、README，發佈 v1.3 |
