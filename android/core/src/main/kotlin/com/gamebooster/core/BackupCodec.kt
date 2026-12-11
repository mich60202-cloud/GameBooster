package com.gamebooster.core

/** Line-based encoding of a backup map that keeps `null` distinct from "". */
object BackupCodec {
    private const val NULL_MARK = "~"
    private const val VALUE_MARK = "="

    fun encode(values: Map<String, String?>): String =
        values.entries.joinToString("\n") { (id, v) ->
            escape(id) + "\t" + if (v == null) NULL_MARK else VALUE_MARK + escape(v)
        }

    /** Returns null for unreadable input so a corrupt backup never crashes the app. */
    fun decode(text: String): Map<String, String?>? {
        if (text.isEmpty()) return emptyMap()
        val result = LinkedHashMap<String, String?>()
        for (line in text.split('\n')) {
            val tab = line.indexOf('\t')
            if (tab <= 0) return null
            val id = unescape(line.substring(0, tab)) ?: return null
            val raw = line.substring(tab + 1)
            result[id] = when {
                raw == NULL_MARK -> null
                raw.startsWith(VALUE_MARK) -> unescape(raw.substring(1)) ?: return null
                else -> return null
            }
        }
        return result
    }

    private fun escape(s: String) =
        s.replace("\\", "\\\\").replace("\n", "\\n").replace("\t", "\\t")

    private fun unescape(s: String): String? {
        val sb = StringBuilder()
        var i = 0
        while (i < s.length) {
            val c = s[i]
            if (c == '\\') {
                if (i + 1 >= s.length) return null
                sb.append(
                    when (s[i + 1]) {
                        '\\' -> '\\'
                        'n' -> '\n'
                        't' -> '\t'
                        else -> return null
                    }
                )
                i += 2
            } else {
                sb.append(c); i++
            }
        }
        return sb.toString()
    }
}
