package com.gamebooster.core

data class DisableCandidate(val packageName: String, val label: String, val recommended: Boolean)

/** Parses the package lists shared with adb-tools/setup.ps1 (same rules as the script). */
object PackageLists {
    private val PACKAGE = Regex("^[A-Za-z][A-Za-z0-9_]*(\\.[A-Za-z0-9_]+)*$")

    fun parseCandidates(text: String): List<DisableCandidate> = contentLines(text).map { line ->
        val parts = line.split('|')
        require(parts.size == 3) { "Expected package|label|y/n: $line" }
        val (pkg, label, rec) = parts.map { it.trim() }
        require(PACKAGE.matches(pkg)) { "Bad package name: $pkg" }
        require(label.isNotEmpty()) { "Missing label: $line" }
        require(rec == "y" || rec == "n") { "Recommended must be y or n: $line" }
        DisableCandidate(pkg, label, rec == "y")
    }

    fun parseNeverPatterns(text: String): List<String> = contentLines(text)

    fun isProtected(packageName: String, patterns: List<String>): Boolean = patterns.any { p ->
        if (p.endsWith("*")) packageName.startsWith(p.dropLast(1)) else packageName == p
    }

    private fun contentLines(text: String) = text.lineSequence()
        .map { it.trim().removePrefix("﻿") }
        .filter { it.isNotEmpty() && !it.startsWith("#") }
        .toList()
}
