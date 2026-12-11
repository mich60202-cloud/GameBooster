package com.gamebooster.android

import android.app.NotificationManager
import android.content.ContentResolver
import android.content.Context
import android.provider.Settings
import com.gamebooster.core.Knob
import com.gamebooster.core.KnobIds

/** A Settings.Global value; needs WRITE_SECURE_SETTINGS (granted via adb). */
class GlobalSettingKnob(
    private val resolver: ContentResolver,
    private val name: String,
    private val valueWhenUnset: String,
) : Knob {
    override val id = "global:$name"
    override fun read(): String? = Settings.Global.getString(resolver, name)
    override fun write(value: String?): Boolean =
        Settings.Global.putString(resolver, name, value ?: valueWhenUnset)
}

/** A Settings.System value; needs "modify system settings". */
class SystemSettingKnob(
    private val context: Context,
    private val name: String,
    private val valueWhenUnset: String,
) : Knob {
    override val id = "system:$name"
    override fun read(): String? = Settings.System.getString(context.contentResolver, name)
    override fun write(value: String?): Boolean {
        if (!Settings.System.canWrite(context)) return false
        return Settings.System.putString(context.contentResolver, name, value ?: valueWhenUnset)
    }
}

/** Do Not Disturb filter; needs notification policy access. */
class DndKnob(private val nm: NotificationManager) : Knob {
    override val id = KnobIds.DO_NOT_DISTURB
    override fun read(): String {
        val f = nm.currentInterruptionFilter
        return (if (f == NotificationManager.INTERRUPTION_FILTER_UNKNOWN) NotificationManager.INTERRUPTION_FILTER_ALL else f).toString()
    }
    override fun write(value: String?): Boolean {
        if (!nm.isNotificationPolicyAccessGranted) return false
        nm.setInterruptionFilter(value?.toIntOrNull() ?: NotificationManager.INTERRUPTION_FILTER_ALL)
        return true
    }
}
