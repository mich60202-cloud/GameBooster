# 遠端加速器（Android）

讓舊平板（以 **Samsung Galaxy Tab A8** 為主）當遠端桌面時更順。需要一台 Windows 電腦和 USB 線做**一次性**設定。

> 這不是「一鍵清記憶體」App。在 Android 8 以後，強制關閉背景 App 幾乎沒有效果，被關的 App 會自己重開，反而更耗電、更卡。這裡只做真正有效的調整，而且全部都可以還原。

## 它做了什麼

| 項目 | 何時 | 還原方式 |
|---|---|---|
| 停用用不到的三星／預載 App（Bixby、Game Launcher、Facebook 預載程式等） | 電腦端設定時，自己勾選 | `restore.bat` |
| 系統動畫加快為 0.5x 或關閉 | 開啟「遠端模式」時 | 關閉遠端模式 |
| 螢幕逾時延長為 30 分鐘 | 開啟「遠端模式」時 | 關閉遠端模式 |
| 勿擾（可選） | 開啟「遠端模式」時 | 關閉遠端模式 |
| 健檢：Wi-Fi 2.4/5 GHz 與訊號強度、遠端 App 是否被省電限制、儲存空間、記憶體、動態桌布、過熱、省電模式 | 打開 App 時 | 只提醒，不會自動修改 |

## 安裝與設定

1. 到 GitHub 的 **Releases**（或 Actions 的建置結果）下載 `GameBooster-Android.zip`，在電腦上解壓縮。
2. 平板：**設定 → 關於平板 → 軟體資訊**，連點「版本號碼」7 次，開啟開發人員選項。
3. 平板：**設定 → 開發人員選項**，開啟「USB 偵錯」。
4. 用 USB 線接上電腦，雙擊 `setup.bat`。
   - 電腦沒有 adb 的話，會自動從 Google 官方網站下載。
   - 平板跳出「允許 USB 偵錯嗎？」時，勾選「一律允許」，再按「允許」。
   - 腳本會安裝 App、授權，並列出可以停用的內建 App。直接按 Enter 會停用所有 ★ 建議項目。
5. 完成後可以關閉 USB 偵錯，授權會保留。

## 使用

- 打開「遠端加速器」，開啟 **遠端模式**，然後開啟遠端桌面 App。用完再關閉，設定會還原。
- 也可以下拉通知列，按鉛筆圖示，把 **遠端模式** 磚塊拖進去，之後一鍵切換。
- 想讓勿擾和螢幕逾時也能自動調整，依照 App 裡「健檢」的按鈕開啟對應權限。

## 還原

- 遠端模式：在 App 或磁塊上關閉。如果 App 被清除或當掉，重新打開 App，開關會顯示仍在開啟，關閉即可還原。
- 停用的內建 App：接上電腦，雙擊 `restore.bat`。它會依照 `disabled-packages.txt` 的記錄重新啟用。
- 解除安裝 App 之前，請先關閉遠端模式。

## 常見問題

**一直偵測不到平板？** 換一條可以傳資料的 USB 線，或到 Samsung 官網安裝「Samsung Android USB Driver」。

**更新 App 時說簽章不同？** 目前建置使用每次都不同的測試簽章。`setup.bat` 會詢問是否解除安裝舊版再重裝；之後重跑一次 `setup.bat` 授權即可。若要固定簽章，可在 repo 的 Actions secrets 設定 `ANDROID_KEYSTORE_BASE64`、`ANDROID_KEYSTORE_PASSWORD`、`ANDROID_KEY_ALIAS`、`ANDROID_KEY_PASSWORD`。

**遠端畫面還是卡？** 卡頓多半來自網路和影像解碼：
- 平板改連 5 GHz Wi-Fi，靠近路由器；電腦盡量接網路線。
- 遠端 App 裡把解析度調到 1920×1200 以下，畫質選「平衡」或「速度優先」。
- 設定 → 電池 → 背景使用限制：確認遠端 App 不在「休眠中的 App」。

## 開發

```bash
cd android
./gradlew :core:test            # 純 Kotlin 邏輯，不需要 Android SDK
./gradlew :app:assembleRelease  # 需要 Android SDK
```

`core/` 是可單元測試的邏輯（遠端模式的備份、套用、回滾與還原、健檢規則、套件清單）；`app/` 是 Android 介面；`adb-tools/` 是電腦端腳本。`adb-tools/*.txt` 的清單也會由 core 測試檢查。
