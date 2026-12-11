package com.gamebooster.core

import java.io.File
import kotlin.test.Test
import kotlin.test.assertEquals
import kotlin.test.assertFalse
import kotlin.test.assertTrue

class PackageListsTest {
    private val dir = File(System.getProperty("adbTools"))
    private val candidates = PackageLists.parseCandidates(File(dir, "safe-to-disable.txt").readText())
    private val never = PackageLists.parseNeverPatterns(File(dir, "never-disable.txt").readText())

    @Test
    fun noCandidateIsProtected() {
        val clash = candidates.filter { PackageLists.isProtected(it.packageName, never) }
        assertEquals(emptyList(), clash)
    }

    @Test
    fun noDuplicates() {
        val names = candidates.map { it.packageName }
        assertEquals(names.size, names.toSet().size)
    }

    @Test
    fun essentialsAreProtected() {
        listOf(
            "android", "com.android.systemui", "com.android.providers.media", "com.google.android.gms",
            "com.sec.android.app.launcher", "com.samsung.android.honeyboard", "com.gamebooster.android",
            "com.android.vending",
        ).forEach { assertTrue(PackageLists.isProtected(it, never), it) }
    }

    @Test
    fun patternMatching() {
        assertTrue(PackageLists.isProtected("com.samsung.android.knox.attestation", listOf("com.samsung.android.knox*")))
        assertFalse(PackageLists.isProtected("com.android.settingsx", listOf("com.android.settings")))
    }
}
