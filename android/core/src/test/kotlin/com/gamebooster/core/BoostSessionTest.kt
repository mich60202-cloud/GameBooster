package com.gamebooster.core

import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFalse
import kotlin.test.assertIs
import kotlin.test.assertNull
import kotlin.test.assertTrue

class BoostSessionTest {
    private val anim = FakeKnob(KnobIds.WINDOW_ANIMATION, "1.0")
    private val timeout = FakeKnob(KnobIds.SCREEN_TIMEOUT, "60000")
    private val dnd = FakeKnob(KnobIds.DO_NOT_DISTURB, "1")
    private val backup = MemoryBackup()
    private val session = BoostSession(backup, listOf(anim, timeout, dnd))

    @Test
    fun startAppliesAndStopRestores() {
        assertEquals(StartResult.Started, session.start(listOf(Target(anim, "0.5"), Target(timeout, "1800000"))))
        assertTrue(session.isActive)
        assertEquals("0.5", anim.value)
        assertEquals("1800000", timeout.value)

        assertEquals(StopResult.Stopped(emptySet()), session.stop())
        assertFalse(session.isActive)
        assertEquals("1.0", anim.value)
        assertEquals("60000", timeout.value)
    }

    @Test
    fun startWhileActiveDoesNotOverwriteBackup() {
        session.start(listOf(Target(anim, "0.5")))
        assertEquals(StartResult.AlreadyActive, session.start(listOf(Target(anim, "0"))))
        session.stop()
        assertEquals("1.0", anim.value)
    }

    @Test
    fun failedApplyRollsBackEverything() {
        dnd.writable = false
        val r = session.start(listOf(Target(anim, "0.5"), Target(dnd, "2"), Target(timeout, "1800000")))
        assertEquals(StartResult.Failed(listOf(dnd.id), emptyList()), r)
        assertEquals("1.0", anim.value)
        assertEquals("60000", timeout.value)
        assertFalse(session.isActive)
    }

    @Test
    fun failedRollbackStaysInBackupForRetry() {
        dnd.writable = false
        val anim2 = object : Knob {
            var v: String? = "1.0"
            var calls = 0
            override val id = "anim2"
            override fun read() = v
            override fun write(value: String?): Boolean = (++calls == 1).also { if (it) v = value }
        }
        val s = BoostSession(backup, listOf(anim2, dnd))
        val r = s.start(listOf(Target(anim2, "0"), Target(dnd, "2")))
        assertIs<StartResult.Failed>(r)
        assertEquals(listOf("anim2"), r.rollbackFailed)
        assertEquals(mapOf<String, String?>("anim2" to "1.0"), backup.load())
    }

    @Test
    fun stopKeepsUnrestorableValuesAndRetrySucceeds() {
        session.start(listOf(Target(anim, "0.5"), Target(dnd, "2")))
        dnd.writable = false
        assertEquals(StopResult.Stopped(setOf(dnd.id)), session.stop())
        assertTrue(session.isActive)
        assertEquals("1.0", anim.value)

        dnd.writable = true
        assertEquals(StopResult.Stopped(emptySet()), session.stop())
        assertEquals("1", dnd.value)
        assertFalse(session.isActive)
    }

    @Test
    fun stopTwiceIsSafe() {
        session.start(listOf(Target(anim, "0")))
        session.stop()
        assertEquals(StopResult.NotActive, session.stop())
        assertEquals(listOf<String?>("0", "1.0"), anim.writes)
    }

    @Test
    fun unsetOriginalIsRestoredAsNull() {
        anim.value = null
        session.start(listOf(Target(anim, "0.5")))
        session.stop()
        assertNull(anim.value)
    }

    @Test
    fun survivesRestartBecauseBackupIsPersisted() {
        session.start(listOf(Target(timeout, "1800000")))
        // New process: fresh session over the same persisted backup.
        val restarted = BoostSession(backup, listOf(anim, timeout, dnd))
        assertTrue(restarted.isActive)
        restarted.stop()
        assertEquals("60000", timeout.value)
    }

    @Test
    fun throwingKnobCountsAsFailure() {
        val boom = object : Knob {
            override val id = "boom"
            override fun read() = "x"
            override fun write(value: String?): Boolean = throw SecurityException()
        }
        val s = BoostSession(backup, listOf(anim, boom))
        assertEquals(StartResult.Failed(listOf("boom"), emptyList()), s.start(listOf(Target(anim, "0"), Target(boom, "y"))))
        assertEquals("1.0", anim.value)
    }

    @Test
    fun emptySelection() {
        assertEquals(StartResult.NothingSelected, session.start(emptyList()))
        assertFalse(session.isActive)
    }

    @Test
    fun optionsBuildTargets() {
        val knobs = listOf(
            FakeKnob(KnobIds.WINDOW_ANIMATION, "1"), FakeKnob(KnobIds.TRANSITION_ANIMATION, "1"),
            FakeKnob(KnobIds.ANIMATOR_DURATION, "1"), timeout, dnd,
        ).associateBy { it.id }
        val t = RemoteModeOptions(AnimationLevel.OFF, extendScreenTimeout = true, doNotDisturb = true).targets(knobs)
        assertEquals(5, t.size)
        assertTrue(t.take(3).all { it.value == "0" })
        assertEquals(RemoteModeOptions.DND_PRIORITY, t.last().value)
        assertTrue(RemoteModeOptions(AnimationLevel.UNCHANGED, false, false).targets(knobs).isEmpty())
    }
}
