package com.gamebooster.core

import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertTrue

class HealthCheckTest {
    private val gb = 1L shl 30
    private val healthy = DeviceSnapshot(
        windowAnimationScale = 0.5f,
        storageFreeBytes = 20 * gb, storageTotalBytes = 64 * gb,
        ramAvailableBytes = 1 * gb, ramTotalBytes = 3 * gb,
        liveWallpaper = false, batteryTempC = 32f, powerSaveMode = false,
        wifi = WifiState(5180, -55),
        remoteApps = listOf(InstalledRemoteApp(KnownRemoteApps.ALL[0], batteryOptimized = false)),
        canWriteSecureSettings = true, canWriteSystemSettings = true, hasDndAccess = true,
        remoteModeActive = true,
    )

    private fun ids(s: DeviceSnapshot) = HealthCheck.run(s).map { it.id }

    @Test
    fun healthyDeviceHasNoFindings() = assertEquals(emptyList(), ids(healthy))

    @Test
    fun missingPermissions() {
        val f = HealthCheck.run(healthy.copy(canWriteSecureSettings = false, canWriteSystemSettings = false, hasDndAccess = false))
        assertEquals(listOf("pc_setup", "write_settings", "dnd_access"), f.map { it.id })
        assertEquals(FixAction.SHOW_PC_SETUP, f[0].action)
    }

    @Test
    fun animationHintOnlyWhenModeOffAndScaleHigh() {
        assertEquals(listOf("animations"), ids(healthy.copy(remoteModeActive = false, windowAnimationScale = 1f)))
        assertEquals(listOf("animations"), ids(healthy.copy(remoteModeActive = false, windowAnimationScale = null)))
        assertEquals(emptyList(), ids(healthy.copy(remoteModeActive = false, windowAnimationScale = 0.5f)))
    }

    @Test
    fun storageAndRamThresholds() {
        assertEquals(listOf("storage"), ids(healthy.copy(storageFreeBytes = 6 * gb)))
        assertEquals(emptyList(), ids(healthy.copy(storageFreeBytes = 7 * gb)))
        assertEquals(listOf("ram"), ids(healthy.copy(ramAvailableBytes = 400L shl 20)))
        assertEquals(emptyList(), ids(healthy.copy(storageTotalBytes = 0, ramTotalBytes = 0)))
    }

    @Test
    fun deviceConditions() {
        assertEquals(listOf("wallpaper"), ids(healthy.copy(liveWallpaper = true)))
        assertEquals(listOf("temperature"), ids(healthy.copy(batteryTempC = 40f)))
        assertEquals(emptyList(), ids(healthy.copy(batteryTempC = null)))
        assertEquals(listOf("power_save"), ids(healthy.copy(powerSaveMode = true)))
    }

    @Test
    fun wifi() {
        assertEquals(listOf("wifi_off"), ids(healthy.copy(wifi = null)))
        assertEquals(listOf("wifi_24"), ids(healthy.copy(wifi = WifiState(2437, -50))))
        assertEquals(listOf("wifi_weak"), ids(healthy.copy(wifi = WifiState(5180, -75))))
        assertEquals(emptyList(), ids(healthy.copy(wifi = WifiState(-1, -50))))
    }

    @Test
    fun remoteApps() {
        assertEquals(listOf("no_remote_app"), ids(healthy.copy(remoteApps = emptyList())))
        val f = HealthCheck.run(healthy.copy(remoteApps = listOf(InstalledRemoteApp(KnownRemoteApps.ALL[1], true))))
        assertEquals(1, f.size)
        assertEquals(FixAction.OPEN_APP_DETAILS, f[0].action)
        assertEquals("com.google.chromeremotedesktop", f[0].target)
    }

    @Test
    fun warningsComeFirst() {
        val f = HealthCheck.run(healthy.copy(hasDndAccess = false, powerSaveMode = true))
        assertEquals(listOf(Severity.WARNING, Severity.INFO), f.map { it.severity })
        assertTrue(f.first().id == "power_save")
    }
}
