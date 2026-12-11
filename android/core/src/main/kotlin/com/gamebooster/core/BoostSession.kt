package com.gamebooster.core

data class Target(val knob: Knob, val value: String?)

sealed interface StartResult {
    data object Started : StartResult
    data object AlreadyActive : StartResult
    data object NothingSelected : StartResult
    /** Nothing stays applied unless [rollbackFailed] is non-empty; those remain in the backup. */
    data class Failed(val failedIds: List<String>, val rollbackFailed: List<String>) : StartResult
}

sealed interface StopResult {
    data object NotActive : StopResult
    /** [remainingIds] could not be restored and are kept in the backup for a retry. */
    data class Stopped(val remainingIds: Set<String>) : StopResult
}

/**
 * Backup -> apply -> restore. The backup is written before anything changes, so a crash or reboot
 * in the middle still leaves enough information to put every value back.
 */
class BoostSession(
    private val backup: BackupStore,
    knobs: Collection<Knob>,
) {
    private val knobsById = knobs.associateBy { it.id }

    val isActive: Boolean get() = backup.load() != null

    fun start(targets: List<Target>): StartResult {
        if (isActive) return StartResult.AlreadyActive
        if (targets.isEmpty()) return StartResult.NothingSelected

        val originals = LinkedHashMap<String, String?>()
        for (t in targets) originals[t.knob.id] = t.knob.read()
        backup.save(originals)

        val applied = mutableListOf<Knob>()
        val failed = mutableListOf<String>()
        for (t in targets) {
            if (safeWrite(t.knob, t.value)) applied += t.knob else failed += t.knob.id
        }
        if (failed.isEmpty()) return StartResult.Started

        // All or nothing: undo what was applied.
        val rollbackFailed = applied.filterNot { safeWrite(it, originals[it.id]) }.map { it.id }
        if (rollbackFailed.isEmpty()) {
            backup.clear()
        } else {
            backup.save(originals.filterKeys { it in rollbackFailed })
        }
        return StartResult.Failed(failed, rollbackFailed)
    }

    fun stop(): StopResult {
        val saved = backup.load() ?: return StopResult.NotActive
        val remaining = LinkedHashMap<String, String?>()
        for ((id, value) in saved) {
            // A knob that no longer exists (removed in an app update) cannot be restored; drop it.
            val knob = knobsById[id] ?: continue
            if (!safeWrite(knob, value)) remaining[id] = value
        }
        if (remaining.isEmpty()) backup.clear() else backup.save(remaining)
        return StopResult.Stopped(remaining.keys)
    }

    private fun safeWrite(knob: Knob, value: String?): Boolean =
        try {
            knob.write(value)
        } catch (e: Exception) {
            false
        }
}
