# GameBooster

玩遊戲前按一個快捷鍵，關閉遊戲以外的程式來釋放記憶體；結束遊戲模式時，會自動把剛才關掉的程式開回來。

> ⚠️ **積極模式**：除了系統、遊戲和保護清單以外的程式都會被關閉。程式會先收到「關閉視窗」的要求（可跳出存檔提示），超過等待秒數仍未關閉就會**強制結束，未存檔的資料會遺失**。使用前請先存檔。

## 安裝

1. 下載 `GameBooster.exe`（已內含 .NET 執行環境，不需另外安裝）。
2. 放在任意資料夾後直接執行，右下角系統匣會出現灰色的 **G** 圖示。
3. 想開機自動啟動：按 `Win+R` 輸入 `shell:startup`，把 exe 的捷徑放進去。

## 更新到新版本

1. 在系統匣圖示按右鍵 →「離開」，關掉舊版。
2. 用新下載的檔案**覆蓋原本的 `GameBooster.exe`**（同一個資料夾、同一個檔名），這樣「開機自動啟動」會直接使用新版。
3. 執行它。右鍵選單最上面會顯示目前的版本號。

如果忘了關舊版，開啟新版時會詢問是否關閉舊版、改用新版。

## 第一次設定（重要）

雙擊系統匣圖示開啟設定：

1. **遊戲執行檔**：按「加入遊戲執行檔...」選擇遊戲的 exe（例如 `eldenring.exe`）。可以加入多個遊戲。
2. 按 **「預覽會被關閉的程式」**，確認清單中沒有你想保留的程式。
3. 想保留的程式，把名稱加到 **保護清單**（每行一個，例如 `chrome`、`LINE`、`Spotify`）。
4. 按「儲存」。

## 使用方式

| 動作 | 結果 |
|---|---|
| 按 `Ctrl+Alt+G` | 圖示變成橘色並開始倒數 3 秒，跳出通知顯示將關閉幾個程式 |
| 倒數期間再按一次 | 取消，不會關閉任何程式 |
| 倒數結束 | 關閉程式並顯示可用記憶體變化，圖示變成綠色 |
| 遊戲模式中再按一次 | 結束遊戲模式，跳出清單讓你勾選要重新開啟哪些程式（預設只勾選原本有開視窗的） |

也可以從系統匣右鍵選單操作。關閉的程式明細記錄在「開啟記錄檔」裡。

## 狂暴模式（v1.3 新增）

在系統匣圖示按右鍵，選 **「進入狂暴模式」**（紅色字）。為了避免誤觸，只能從選單開啟，結束方式和一般遊戲模式一樣（按快捷鍵或選單「結束遊戲模式」）。狂暴模式期間圖示是紅色的。

狂暴模式＝一般遊戲模式的全部功能，再加上：

1. **暫停非必要系統服務**：只停下表清單中原本在執行的服務，結束時重新啟動。不在清單上的服務一律不碰。

   | 服務 | 用途 |
   |---|---|
   | WSearch | Windows 搜尋索引 |
   | SysMain | 預先載入常用程式 |
   | DiagTrack、dmwappushservice、WerSvc | 遙測與錯誤報告 |
   | wuauserv、BITS、DoSvc | Windows Update 與下載 |
   | Spooler | 列印 |
   | MapsBroker | 離線地圖 |
   | edgeupdate、edgeupdatem、gupdate、gupdatem | Edge / Chrome 自動更新 |
   | DSAService、DSAUpdateService | Intel 驅動程式與支援助理 |
   | LenovoVantageService、ImControllerService | Lenovo Vantage |

   音效、網路、防毒、顯示卡驅動、輸入法、Xbox 服務、反作弊（HoYoProtect、EasyAntiCheat 等）都不會被停止。清單可以在設定檔的 `BerserkServices` 修改。

2. **記憶體守護**：遊戲中每 30 秒檢查一次，可用記憶體低於 1 GB（`BerserkLowMemoryMB`）時自動清除系統待命記憶體，兩次清理至少間隔 2 分鐘。清理紀錄寫在記錄檔。

狂暴模式需要以系統管理員身分執行（建議勾選「開機時以系統管理員自動啟動」）。沒有權限時會詢問是否重新啟動。

萬一 GameBooster 當掉，下次啟動時按快捷鍵結束遊戲模式就會把服務重新啟動；直接重新開機，服務也會自動恢復。

## 效能加速（v1.1 新增）

進入遊戲模式時，除了關閉程式，還會一併做以下調整；按快捷鍵結束遊戲模式（或從選單選「離開」）時會自動還原。每一項都可以在設定的「效能加速」區塊個別關閉。

| 項目 | 說明 | 結束後還原 |
|---|---|---|
| 強制使用獨顯 | 把遊戲設為 Windows「圖形設定 → 高效能」。**第一次設定後要重新啟動遊戲才生效** | 不還原（永久設定） |
| 電源最佳效能 | Windows 電源模式切到「最佳效能」；沒有這個選項的電腦改用「高效能」電源計畫 | ✅ |
| 遊戲優先順序 | 遊戲設為「高」，並避免被 Windows 排到省電核心 | ✅ |
| 背景程式優先順序 | Steam、啟動器等保留的程式設為「低於標準」；Discord、OBS 等語音與錄影程式不調整 | ✅ |
| 暫停 Windows Update | 停止背景下載，需要系統管理員身分，沒有就略過 | ✅ |

遊戲在按下快捷鍵之後才開也沒關係，GameBooster 會每 2 秒檢查一次，偵測到遊戲啟動就自動套用。

萬一 GameBooster 當掉或電腦重新開機，下次啟動時會提示你按快捷鍵結束遊戲模式，把設定還原。

### 筆電使用者注意

- **玩遊戲請插電**：NVIDIA 筆電用電池時，顯示卡功耗會被大幅限制。用電池進入遊戲模式時會跳出警告。
- 如果 NVIDIA 控制面板裡把遊戲設成「整合式圖形」，會覆蓋 Windows 的設定，請改成「高效能 NVIDIA 處理器」或「自動選取」。

### Windows 效能健檢

在設定中按「Windows 效能健檢...」，會檢查以下項目，每項都可以一鍵修正：

- 是否插電
- Windows 遊戲模式是否開啟
- Xbox 背景錄影是否關閉（開著會持續錄影，很吃顯示卡）
- 硬體加速 GPU 排程（需要系統管理員身分，修正後要重新開機）

## 絕對不會被關閉的程式

- 所有 Windows 服務、其他使用者的程式
- 系統關鍵程式：桌面 / 工作列（explorer）、**中文輸入法（ctfmon、ChtIME）**、音效（audiodg）、Windows Defender 等
- 遊戲本身，以及遊戲啟動的子程式
- 保護清單（預設包含 Discord、HoYoPlay、Steam、Epic、Battle.net、EA、Ubisoft、Riot、NVIDIA / AMD 面板、音效驅動、OBS），以及這些程式開出來的子程式

### 關了又會自己出現的程式

Xbox Game Bar 和 Windows 小工具（例如 Spotify Widget）被關閉後，Windows 會自動重新啟動它們。不需要的話，請到 Windows 設定關閉：
- 設定 → 遊戲 → Xbox Game Bar → 關閉
- 工作列上按右鍵 → 工作列設定 → 小工具 → 關閉

「永遠關閉」清單可以讓保護清單裡的程式照樣被關閉，但系統關鍵程式仍然不會被關閉。

## 系統管理員模式（建議開啟）

很多遊戲和啟動器（例如 HoYoPlay、米哈遊遊戲）會以系統管理員身分執行。GameBooster 要同樣以系統管理員身分執行，才能：
- 關閉以系統管理員身分執行的程式
- 調整遊戲的 CPU 優先順序
- 清除系統待命記憶體、暫停 Windows Update

**建議做法**：在系統匣圖示按右鍵，勾選 **「開機時以系統管理員自動啟動」**，在 UAC 視窗按「是」。只需要設定這一次，之後開機會自動以系統管理員身分執行，不會再跳 UAC。設定完成後，如果「啟動」資料夾（`Win+R` 輸入 `shell:startup`）裡有 GameBooster 的捷徑，可以刪掉。

設定後，就算手動雙擊 exe，也會自動切換成系統管理員身分，不會跳 UAC。如果移動了 exe 的位置，需要重新勾選一次。

## 設定檔

`%APPDATA%\GameBooster\config.json`：

| 欄位 | 預設 | 說明 |
|---|---|---|
| `Hotkey` | `Ctrl+Alt+G` | 修飾鍵（Ctrl/Alt/Shift/Win）＋ A–Z、0–9、F1–F24、Home、End、Insert、Delete、PageUp、PageDown、Pause、ScrollLock |
| `GameExes` | `[]` | 遊戲檔名或完整路徑 |
| `ProtectedNames` | 見上 | 不關閉的程式名稱（可省略 `.exe`，不分大小寫） |
| `AlwaysKillNames` | `[]` | 強制關閉的程式名稱 |
| `CountdownSeconds` | 3 | 倒數秒數 |
| `GracefulTimeoutSeconds` | 3 | 等待程式自行關閉的秒數 |
| `RestoreOnExit` | true | 結束遊戲模式時重新開啟程式 |
| `TrimMemory` | true | 壓縮保留程式的記憶體 |
| `PurgeStandbyList` | true | 清除待命記憶體（需系統管理員） |
| `PreferDiscreteGpu` | true | 遊戲強制使用獨顯 |
| `BoostPower` | true | 電源切換為最佳效能 |
| `BoostGamePriority` | true | 提高遊戲優先順序 |
| `LowerBackgroundPriority` | true | 降低背景程式優先順序 |
| `PauseBackgroundDownloads` | true | 暫停 Windows Update（需系統管理員） |
| `BerserkServices` | 見「狂暴模式」 | 狂暴模式要暫停的服務名稱 |
| `BerserkLowMemoryMB` | 1024 | 狂暴模式記憶體守護的觸發門檻（MB） |

## 從原始碼建置

需要 .NET 8 SDK：

```powershell
dotnet test
./publish.ps1
```
