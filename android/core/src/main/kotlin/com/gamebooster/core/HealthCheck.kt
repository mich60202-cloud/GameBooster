package com.gamebooster.core

data class RemoteApp(val packageName: String, val label: String)

object KnownRemoteApps {
    /** Keep in sync with <queries> in the app manifest. */
    val ALL = listOf(
        RemoteApp("com.microsoft.rdc.androidx", "Windows App / 遠端桌面"),
        RemoteApp("com.google.chromeremotedesktop", "Chrome 遠端桌面"),
        RemoteApp("com.anydesk.anydeskandroid", "AnyDesk"),
        RemoteApp("com.teamviewer.teamviewer.market.mobile", "TeamViewer"),
        RemoteApp("com.carriez.flutter_hbb", "RustDesk"),
        RemoteApp("com.parsec.app", "Parsec"),
        RemoteApp("com.limelight", "Moonlight"),
        RemoteApp("com.splashtop.remote.pad.v2", "Splashtop"),
        RemoteApp("com.realvnc.viewer.android", "VNC Viewer"),
    )
}

data class InstalledRemoteApp(val app: RemoteApp, val batteryOptimized: Boolean)

data class WifiState(val frequencyMhz: Int, val rssiDbm: Int)

data class DeviceSnapshot(
    val windowAnimationScale: Float?,
    val storageFreeBytes: Long,
    val storageTotalBytes: Long,
    val ramAvailableBytes: Long,
    val ramTotalBytes: Long,
    val liveWallpaper: Boolean,
    val batteryTempC: Float?,
    val powerSaveMode: Boolean,
    /** null when not connected to Wi-Fi. */
    val wifi: WifiState?,
    val remoteApps: List<InstalledRemoteApp>,
    val canWriteSecureSettings: Boolean,
    val canWriteSystemSettings: Boolean,
    val hasDndAccess: Boolean,
    val remoteModeActive: Boolean,
)

enum class Severity { WARNING, INFO }

enum class FixAction {
    NONE,
    SHOW_PC_SETUP,
    OPEN_WRITE_SETTINGS,
    OPEN_DND_ACCESS,
    OPEN_STORAGE,
    OPEN_WALLPAPER,
    OPEN_BATTERY_SAVER,
    OPEN_WIFI,
    /** [Finding.target] holds the package name. */
    OPEN_APP_DETAILS,
}

data class Finding(
    val id: String,
    val severity: Severity,
    val title: String,
    val detail: String,
    val action: FixAction = FixAction.NONE,
    val target: String? = null,
)

object HealthCheck {
    const val LOW_STORAGE_RATIO = 0.10
    const val LOW_RAM_RATIO = 0.15
    const val HOT_C = 40f
    const val WEAK_RSSI = -70

    fun run(s: DeviceSnapshot): List<Finding> = buildList {
        if (!s.canWriteSecureSettings) add(
            Finding(
                "pc_setup", Severity.WARNING, "尚未完成電腦端設定",
                "遠端模式需要在電腦上執行一次 setup.bat，才能調整系統動畫。", FixAction.SHOW_PC_SETUP,
            )
        )
        if (!s.canWriteSystemSettings) add(
            Finding(
                "write_settings", Severity.INFO, "無法延長螢幕逾時",
                "允許「修改系統設定」後，遠端模式可把螢幕逾時延長為 30 分鐘。", FixAction.OPEN_WRITE_SETTINGS,
            )
        )
        if (!s.hasDndAccess) add(
            Finding(
                "dnd_access", Severity.INFO, "無法自動開啟勿擾",
                "允許「勿擾權限」後，遠端模式可擋掉通知彈出。", FixAction.OPEN_DND_ACCESS,
            )
        )
        if (!s.remoteModeActive && (s.windowAnimationScale ?: 1f) > 0.5f) add(
            Finding("animations", Severity.INFO, "系統動畫為正常速度", "開啟遠端模式可縮短動畫，操作反應會更快。")
        )
        if (s.storageTotalBytes > 0 && s.storageFreeBytes < s.storageTotalBytes * LOW_STORAGE_RATIO) add(
            Finding(
                "storage", Severity.WARNING, "儲存空間快滿了",
                "剩餘 ${percent(s.storageFreeBytes, s.storageTotalBytes)}。空間不足 10% 會讓整台平板變慢，建議刪除不用的影片、App。",
                FixAction.OPEN_STORAGE,
            )
        )
        if (s.ramTotalBytes > 0 && s.ramAvailableBytes < s.ramTotalBytes * LOW_RAM_RATIO) add(
            Finding(
                "ram", Severity.WARNING, "可用記憶體偏低",
                "剩餘 ${percent(s.ramAvailableBytes, s.ramTotalBytes)}。在多工畫面按「全部關閉」，並用電腦端腳本停用不用的內建 App。",
            )
        )
        if (s.liveWallpaper) add(
            Finding("wallpaper", Severity.WARNING, "正在使用動態桌布", "動態桌布會持續耗用 GPU，建議換成靜態圖片。", FixAction.OPEN_WALLPAPER)
        )
        if (s.batteryTempC != null && s.batteryTempC >= HOT_C) add(
            Finding(
                "temperature", Severity.WARNING, "平板溫度偏高（${"%.0f".format(s.batteryTempC)}°C）",
                "過熱時處理器會自動降速。避免邊充電邊長時間使用、拿掉保護殼或放在通風處。",
            )
        )
        if (s.powerSaveMode) add(
            Finding("power_save", Severity.WARNING, "省電模式已開啟", "省電模式會限制處理器速度，遠端時建議關閉。", FixAction.OPEN_BATTERY_SAVER)
        )
        when {
            s.wifi == null -> add(
                Finding("wifi_off", Severity.INFO, "沒有連上 Wi-Fi", "遠端桌面建議連 5 GHz Wi-Fi，畫面才會順。", FixAction.OPEN_WIFI)
            )
            else -> {
                if (s.wifi.frequencyMhz in 1..2999) add(
                    Finding(
                        "wifi_24", Severity.WARNING, "Wi-Fi 連在 2.4 GHz",
                        "2.4 GHz 容易干擾、頻寬小，是遠端畫面卡頓的常見原因。若路由器有 5 GHz（名稱常帶 5G），請改連它。",
                        FixAction.OPEN_WIFI,
                    )
                )
                if (s.wifi.rssiDbm < WEAK_RSSI) add(
                    Finding(
                        "wifi_weak", Severity.WARNING, "Wi-Fi 訊號偏弱（${s.wifi.rssiDbm} dBm）",
                        "靠近路由器或減少中間的牆，可降低遠端延遲。", FixAction.OPEN_WIFI,
                    )
                )
            }
        }
        if (s.remoteApps.isEmpty()) add(
            Finding("no_remote_app", Severity.INFO, "沒有偵測到遠端桌面 App", "健檢會檢查常見遠端 App 是否受到省電限制。")
        )
        s.remoteApps.filter { it.batteryOptimized }.forEach { r ->
            add(
                Finding(
                    "battery_opt:${r.app.packageName}", Severity.WARNING, "${r.app.label} 受到電池最佳化限制",
                    "切到背景時可能被暫停而斷線。請到「電池」把它設為「不受限制」。",
                    FixAction.OPEN_APP_DETAILS, r.app.packageName,
                )
            )
        }
    }.sortedBy { it.severity }

    private fun percent(part: Long, total: Long) = "${(part * 100 / total)}%"
}
