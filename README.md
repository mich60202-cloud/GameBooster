# GameBooster

玩遊戲前按一個快捷鍵，關閉遊戲以外的程式來釋放記憶體；結束遊戲模式時，會自動把剛才關掉的程式開回來。

> ⚠️ **積極模式**：除了系統、遊戲和保護清單以外的程式都會被關閉。程式會先收到「關閉視窗」的要求（可跳出存檔提示），超過等待秒數仍未關閉就會**強制結束，未存檔的資料會遺失**。使用前請先存檔。

## 安裝

1. 下載 `GameBooster.exe`（已內含 .NET 執行環境，不需另外安裝）。
2. 放在任意資料夾後直接執行，右下角系統匣會出現灰色的 **G** 圖示。
3. 想開機自動啟動：按 `Win+R` 輸入 `shell:startup`，把 exe 的捷徑放進去。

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
| 遊戲模式中再按一次 | 結束遊戲模式並重新開啟被關閉的程式 |

也可以從系統匣右鍵選單操作。關閉的程式明細記錄在「開啟記錄檔」裡。

## 絕對不會被關閉的程式

- 所有 Windows 服務、其他使用者的程式
- 系統關鍵程式：桌面 / 工作列（explorer）、**中文輸入法（ctfmon、ChtIME）**、音效（audiodg）、Windows Defender 等
- 遊戲本身，以及遊戲啟動的子程式
- 保護清單（預設包含 Discord、Steam、Epic、Battle.net、EA、Ubisoft、Riot、NVIDIA / AMD 面板、音效驅動、OBS）

「永遠關閉」清單可以讓保護清單裡的程式照樣被關閉，但系統關鍵程式仍然不會被關閉。

## 系統管理員模式（選用）

右鍵選單選「以系統管理員身分重新啟動」後，可以額外 **清除系統待命記憶體**（Windows 用來快取檔案的記憶體），並且能關閉更多程式。不使用系統管理員身分也能正常運作，只是會略過這兩項。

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

## 從原始碼建置

需要 .NET 8 SDK：

```powershell
dotnet test
./publish.ps1
```
