package com.gamebooster.core

import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertNull

class BackupCodecTest {
    @Test
    fun roundTrip() {
        val m = linkedMapOf("a" to "1.0", "b" to null, "c" to "", "d\te" to "x\ny\\z")
        assertEquals<Map<String, String?>?>(m, BackupCodec.decode(BackupCodec.encode(m)))
    }

    @Test
    fun emptyBackup() {
        val empty: Map<String, String?> = emptyMap()
        assertEquals<Map<String, String?>?>(empty, BackupCodec.decode(BackupCodec.encode(empty)))
    }

    @Test
    fun corruptInputReturnsNull() {
        assertNull(BackupCodec.decode("garbage"))
        assertNull(BackupCodec.decode("a\t?x"))
        assertNull(BackupCodec.decode("a\t=bad\\q"))
    }
}
