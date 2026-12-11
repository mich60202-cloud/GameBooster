package com.gamebooster.android

import android.Manifest
import android.app.NotificationManager
import android.content.ComponentName
import android.content.Context
import android.content.pm.PackageManager
import android.provider.Settings
import android.service.quicksettings.TileService
import com.gamebooster.core.AnimationLevel
import com.gamebooster.core.BackupCodec
import com.gamebooster.core.BackupStore
import com.gamebooster.core.BoostSession
import com.gamebooster.core.Knob
import com.gamebooster.core.KnobIds
import com.gamebooster.core.RemoteModeOptions
import com.gamebooster.core.StartResult
import com.gamebooster.core.StopResult

private class PrefsBackupStore(context: Context) : BackupStore {
    private val prefs = context.getSharedPreferences("remote_mode", Context.MODE_PRIVATE)

    // A corrupt backup still counts as active (empty) so the user can always switch it off.
    override fun load(): Map<String, String?>? =
        prefs.getString(KEY, null)?.let { BackupCodec.decode(it) ?: emptyMap() }

    // commit(): the backup must be on disk before any setting changes.
    override fun save(values: Map<String, String?>) {
        prefs.edit().putString(KEY, BackupCodec.encode(values)).commit()
    }

    override fun clear() {
        prefs.edit().remove(KEY).commit()
    }

    private companion object { const val KEY = "backup" }
}

object RemoteMode {
    private const val OPTIONS = "options"

    private fun allKnobs(ctx: Context): List<Knob> {
        val r = ctx.contentResolver
        return listOf(
            GlobalSettingKnob(r, Settings.Global.WINDOW_ANIMATION_SCALE, "1.0"),
            GlobalSettingKnob(r, Settings.Global.TRANSITION_ANIMATION_SCALE, "1.0"),
            GlobalSettingKnob(r, Settings.Global.ANIMATOR_DURATION_SCALE, "1.0"),
            SystemSettingKnob(ctx, Settings.System.SCREEN_OFF_TIMEOUT, "60000"),
            DndKnob(ctx.getSystemService(NotificationManager::class.java)),
        )
    }

    private fun session(ctx: Context) = BoostSession(PrefsBackupStore(ctx), allKnobs(ctx))

    fun canWriteSecure(ctx: Context) =
        ctx.checkSelfPermission(Manifest.permission.WRITE_SECURE_SETTINGS) == PackageManager.PERMISSION_GRANTED

    fun canWriteSystem(ctx: Context) = Settings.System.canWrite(ctx)

    fun hasDndAccess(ctx: Context) =
        ctx.getSystemService(NotificationManager::class.java).isNotificationPolicyAccessGranted

    /** Knobs whose permission is in place; options for the others are skipped instead of failing. */
    private fun usableKnobs(ctx: Context): Map<String, Knob> = allKnobs(ctx).filter {
        when (it.id) {
            in KnobIds.ANIMATIONS -> canWriteSecure(ctx)
            KnobIds.SCREEN_TIMEOUT -> canWriteSystem(ctx)
            KnobIds.DO_NOT_DISTURB -> hasDndAccess(ctx)
            else -> true
        }
    }.associateBy { it.id }

    fun isActive(ctx: Context) = session(ctx).isActive

    fun loadOptions(ctx: Context): RemoteModeOptions {
        val p = ctx.getSharedPreferences(OPTIONS, Context.MODE_PRIVATE)
        val d = RemoteModeOptions()
        return RemoteModeOptions(
            animations = runCatching { AnimationLevel.valueOf(p.getString("animations", d.animations.name)!!) }
                .getOrDefault(d.animations),
            extendScreenTimeout = p.getBoolean("screenTimeout", d.extendScreenTimeout),
            doNotDisturb = p.getBoolean("dnd", d.doNotDisturb),
        )
    }

    fun saveOptions(ctx: Context, o: RemoteModeOptions) {
        ctx.getSharedPreferences(OPTIONS, Context.MODE_PRIVATE).edit()
            .putString("animations", o.animations.name)
            .putBoolean("screenTimeout", o.extendScreenTimeout)
            .putBoolean("dnd", o.doNotDisturb)
            .apply()
    }

    fun start(ctx: Context): StartResult =
        session(ctx).start(loadOptions(ctx).targets(usableKnobs(ctx))).also { refreshTile(ctx) }

    fun stop(ctx: Context): StopResult = session(ctx).stop().also { refreshTile(ctx) }

    fun describe(r: StartResult): String = when (r) {
        StartResult.Started -> "遠端模式已開啟"
        StartResult.AlreadyActive -> "遠端模式已經開啟"
        StartResult.NothingSelected -> "沒有可套用的項目：請先完成電腦端設定或開啟權限"
        is StartResult.Failed ->
            if (r.rollbackFailed.isEmpty()) "開啟失敗，已全部還原（${names(r.failedIds)}）"
            else "開啟失敗，有 ${r.rollbackFailed.size} 項尚未還原，請再按一次關閉"
    }

    fun describe(r: StopResult): String = when (r) {
        StopResult.NotActive -> "遠端模式原本就是關閉的"
        is StopResult.Stopped ->
            if (r.remainingIds.isEmpty()) "已還原所有設定"
            else "有 ${r.remainingIds.size} 項無法還原（${names(r.remainingIds)}），請再試一次"
    }

    private fun names(ids: Collection<String>) = ids.map {
        when (it) {
            in KnobIds.ANIMATIONS -> "動畫"
            KnobIds.SCREEN_TIMEOUT -> "螢幕逾時"
            KnobIds.DO_NOT_DISTURB -> "勿擾"
            else -> it
        }
    }.distinct().joinToString("、")

    private fun refreshTile(ctx: Context) {
        TileService.requestListeningState(ctx, ComponentName(ctx, RemoteModeTileService::class.java))
    }
}
