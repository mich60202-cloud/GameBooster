package com.gamebooster.core

/** One system value Remote Mode can change and later restore. `null` means "not set". */
interface Knob {
    val id: String
    fun read(): String?
    /** Returns false when the value could not be written (e.g. permission missing). */
    fun write(value: String?): Boolean
}

/** Persists the values that were in place before Remote Mode started. */
interface BackupStore {
    /** null when Remote Mode is not active. */
    fun load(): Map<String, String?>?
    fun save(values: Map<String, String?>)
    fun clear()
}
