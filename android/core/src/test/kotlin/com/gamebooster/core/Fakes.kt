package com.gamebooster.core

class FakeKnob(override val id: String, var value: String?, var writable: Boolean = true) : Knob {
    val writes = mutableListOf<String?>()
    override fun read() = value
    override fun write(value: String?): Boolean {
        if (!writable) return false
        writes += value
        this.value = value
        return true
    }
}

class MemoryBackup : BackupStore {
    var stored: String? = null
    override fun load() = stored?.let { BackupCodec.decode(it) }
    override fun save(values: Map<String, String?>) { stored = BackupCodec.encode(values) }
    override fun clear() { stored = null }
}
