# GameBooster for Android 架構設計

## 1. 目標

讓老舊、未 root 的 Android 平板在**玩遊戲、一般操作、看影片/上網**時減少掉幀卡頓。

### 先說清楚：在沒有 root 的 Android 上，什麼有用、什麼沒用

| 做法 | 實際效果 | 本專案 |
|---|---|---|
| 「一鍵清理記憶體」殺背景 App | **幾乎沒用，甚至更卡**：Android 8+ 不允許 App 強制關閉別的 App，`killBackgroundProcesses` 只能殺已在背景的快取程序，被殺的 App 會馬上重啟、反而耗 CPU 和電 | ❌ 不做 |
| 「清快取加速」 | Android 8+ 一般 App 無法清別人的快取；快取清掉後 App 要重建，短期更慢 | ❌ 不做（只在儲存空間快滿時提醒） |
| **關閉/縮短系統動畫** | 老平板最有感的一項，開 App、切換、滑動明顯變快 | ✅ |
| **停用用不到的內建 App（bloatware）** | 它們常駐背景、開機自啟，停用後真的釋放記憶體與 CPU | ✅ |
| **降低螢幕解析度** | 高解析度老平板 GPU 吃不消，降一級遊戲和捲動 FPS 可明顯提升 | ✅（可還原） |
| 儲存空間 < 10% 時清空間 | 快閃記憶體太滿會讓整台機器寫入變慢 | ✅ 偵測＋提醒 |
| 動態桌布、桌面小工具、過熱降頻 | 常見卡頓來源 | ✅ 健檢提醒 |
| 遊戲模式：螢幕常亮、勿擾、遊戲前提醒 | 避免通知彈出掉幀 | ✅ |

> 結論：真正有效的調整多半需要**一次性**用電腦透過 USB（ADB）授權或執行，之後平板上的 App 就能自己切換與還原。

## 2. 組成

```
android/
  app/                       # Android App（Kotlin + Jetpack Compose）
  adb-tools/                 # 電腦端一次性腳本（Windows .bat + 說明）
```

### 2.1 電腦端一次性設定（adb-tools）
在 Windows 電腦雙擊 `setup.bat`（內含官方 platform-tools 下載說明）：
1. 授予 App `WRITE_SECURE_SETTINGS` 權限（之後 App 才能自己改動畫、解析度）。
2. 列出平板上的 App，讓使用者勾選要停用的內建 App（`pm disable-user --user 0`，**可還原**，不是解除安裝）；提供預設的「安全可停用」清單＋「絕對不可停用」黑名單。
3. 產生 `restore.bat`，一鍵還原所有停用的 App 與設定。

### 2.2 平板 App 功能
| 畫面 | 內容 |
|---|---|
| 首頁 | 一個「加速模式」開關＋目前狀態（可用記憶體、儲存空間、電池溫度） |
| 加速模式（開） | 動畫 0.5x 或關閉、可選降解析度、勿擾、螢幕常亮；關閉時全部還原 |
| 健檢 | 檢查：動畫倍率、儲存空間、動態桌布、電池溫度/過熱、省電模式、未授權項目；每項附「去設定」按鈕 |
| 耗資源 App | 用 `UsageStatsManager` 列出最近很少用但常在背景的 App，提供「前往停用 / 解除安裝」 |

### 2.3 技術選型
| 項目 | 選擇 | 理由 |
|---|---|---|
| 語言 / UI | Kotlin + Jetpack Compose | 官方主流；但 Compose 在很老的機器上啟動較慢 → **待確認**，備案用傳統 View |
| minSdk | 24（Android 7.0）**待確認** | 依平板實際版本調整 |
| 架構 | `core`（純邏輯、可單元測試）＋ `SettingsGateway` 介面包住系統呼叫 | 與 Windows 版相同的作法 |
| 狀態保存 | 進入加速模式前把原始設定寫入 DataStore；App 被殺或重開機後提示還原 | 避免改了忘了還原 |
| 建置 | GitHub Actions 產出 APK 到 Release（此雲端環境無法下載 Android SDK） | 使用者直接下載 APK 安裝 |

## 3. 安全原則
- 所有調整都**可還原**；只停用不解除安裝；黑名單保護系統關鍵套件（launcher、輸入法、Google Play 服務、系統 UI 等）。
- 不收集、不上傳任何資料；不需要網路權限。

## 4. 已確認的決定（2026-12-11）
- 裝置：**Samsung Galaxy Tab A8**（SM-X200/X205，Unisoc T618，3–4 GB RAM，Android 11 出廠可升到 14）→ minSdk 30、targetSdk 35。
- 主要用途：**當遠端桌面使用**，很少玩遊戲 → 加速模式改名「遠端模式」，健檢加入遠端相關檢查（Wi-Fi 頻段/訊號、遠端 App 是否被省電限制）。
- 有 Windows 電腦和 USB 線 → 做電腦端一次性設定。
- 程式碼放本 repo `android/`。
- **不做**降低解析度；**不做**「耗資源 App」清單（內建 App 改由電腦端腳本處理）。
- 「結束遠端模式」入口：App 內開關＋**快速設定磚**（下拉通知列即可切換），不使用常駐前景服務以免多吃資源。

## 5. 遠端模式調整項
| 項目 | 實作 | 需要 |
|---|---|---|
| 動畫 0.5x / 關閉 | `Settings.Global` 三個 animation scale | WRITE_SECURE_SETTINGS（adb 授權） |
| 螢幕逾時延長為 30 分鐘 | `Settings.System.SCREEN_OFF_TIMEOUT` | WRITE_SETTINGS（adb appops 授權） |
| 勿擾 | `NotificationManager.setInterruptionFilter(PRIORITY)` | 通知政策存取（使用者在設定頁開啟） |

`core` 以 `Knob`（read/write 一個值）抽象每個調整點；`BoostSession` 先把原值寫入備份、再套用，任何一項失敗就回滾；結束時依備份還原，還原失敗的項目留在備份裡下次再試。
