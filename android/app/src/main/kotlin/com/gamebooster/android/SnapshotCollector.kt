package com.gamebooster.android

import android.app.ActivityManager
import android.app.WallpaperManager
import android.content.Context
import android.content.Intent
import android.content.IntentFilter
import android.content.pm.PackageManager
import android.net.ConnectivityManager
import android.net.NetworkCapabilities
import android.net.wifi.WifiManager
import android.os.BatteryManager
import android.os.Environment
import android.os.PowerManager
import android.os.StatFs
import android.provider.Settings
import com.gamebooster.core.DeviceSnapshot
import com.gamebooster.core.InstalledRemoteApp
import com.gamebooster.core.KnownRemoteApps
import com.gamebooster.core.WifiState

object SnapshotCollector {
    fun collect(ctx: Context): DeviceSnapshot {
        val stat = StatFs(Environment.getDataDirectory().path)
        val mem = ActivityManager.MemoryInfo().also {
            ctx.getSystemService(ActivityManager::class.java).getMemoryInfo(it)
        }
        val power = ctx.getSystemService(PowerManager::class.java)
        return DeviceSnapshot(
            windowAnimationScale = Settings.Global.getString(ctx.contentResolver, Settings.Global.WINDOW_ANIMATION_SCALE)
                ?.toFloatOrNull(),
            storageFreeBytes = stat.availableBytes,
            storageTotalBytes = stat.totalBytes,
            ramAvailableBytes = mem.availMem,
            ramTotalBytes = mem.totalMem,
            liveWallpaper = runCatching { WallpaperManager.getInstance(ctx).wallpaperInfo != null }.getOrDefault(false),
            batteryTempC = batteryTemp(ctx),
            powerSaveMode = power.isPowerSaveMode,
            wifi = wifi(ctx),
            remoteApps = KnownRemoteApps.ALL.filter { installed(ctx, it.packageName) }.map {
                InstalledRemoteApp(it, batteryOptimized = !power.isIgnoringBatteryOptimizations(it.packageName))
            },
            canWriteSecureSettings = RemoteMode.canWriteSecure(ctx),
            canWriteSystemSettings = RemoteMode.canWriteSystem(ctx),
            hasDndAccess = RemoteMode.hasDndAccess(ctx),
            remoteModeActive = RemoteMode.isActive(ctx),
        )
    }

    private fun batteryTemp(ctx: Context): Float? {
        val i = ctx.registerReceiver(null, IntentFilter(Intent.ACTION_BATTERY_CHANGED)) ?: return null
        val t = i.getIntExtra(BatteryManager.EXTRA_TEMPERATURE, Int.MIN_VALUE)
        return if (t == Int.MIN_VALUE) null else t / 10f
    }

    private fun wifi(ctx: Context): WifiState? {
        val cm = ctx.getSystemService(ConnectivityManager::class.java)
        val caps = cm.getNetworkCapabilities(cm.activeNetwork) ?: return null
        if (!caps.hasTransport(NetworkCapabilities.TRANSPORT_WIFI)) return null
        @Suppress("DEPRECATION")
        val info = ctx.applicationContext.getSystemService(WifiManager::class.java).connectionInfo
        return WifiState(info.frequency, info.rssi)
    }

    private fun installed(ctx: Context, pkg: String) = try {
        ctx.packageManager.getApplicationInfo(pkg, 0)
        true
    } catch (e: PackageManager.NameNotFoundException) {
        false
    }
}
