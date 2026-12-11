package com.gamebooster.core

object KnobIds {
    const val WINDOW_ANIMATION = "global:window_animation_scale"
    const val TRANSITION_ANIMATION = "global:transition_animation_scale"
    const val ANIMATOR_DURATION = "global:animator_duration_scale"
    const val SCREEN_TIMEOUT = "system:screen_off_timeout"
    const val DO_NOT_DISTURB = "dnd:interruption_filter"

    val ANIMATIONS = listOf(WINDOW_ANIMATION, TRANSITION_ANIMATION, ANIMATOR_DURATION)
}

enum class AnimationLevel(val scale: String?) {
    UNCHANGED(null),
    HALF("0.5"),
    OFF("0"),
}

data class RemoteModeOptions(
    val animations: AnimationLevel = AnimationLevel.HALF,
    val extendScreenTimeout: Boolean = true,
    val doNotDisturb: Boolean = false,
) {
    companion object {
        const val SCREEN_TIMEOUT_MS = "1800000" // 30 minutes
        /** NotificationManager.INTERRUPTION_FILTER_PRIORITY */
        const val DND_PRIORITY = "2"
    }

    /** Targets for the knobs that exist; options whose knob is missing are skipped. */
    fun targets(knobs: Map<String, Knob>): List<Target> = buildList {
        animations.scale?.let { scale ->
            KnobIds.ANIMATIONS.forEach { id -> knobs[id]?.let { add(Target(it, scale)) } }
        }
        if (extendScreenTimeout) knobs[KnobIds.SCREEN_TIMEOUT]?.let { add(Target(it, SCREEN_TIMEOUT_MS)) }
        if (doNotDisturb) knobs[KnobIds.DO_NOT_DISTURB]?.let { add(Target(it, DND_PRIORITY)) }
    }
}
