package com.quickbeam.app

import android.content.Context
import android.os.Build
import org.json.JSONArray
import org.json.JSONObject

class ConfigStore(context: Context) {
    private val prefs = context.getSharedPreferences("quickbeam_prefs", Context.MODE_PRIVATE)
    private val lock = Any()

    val deviceId: String
        get() = synchronized(lock) {
            val existing = prefs.getString("deviceId", null)
            if (!existing.isNullOrBlank()) return@synchronized existing
            val generated = Crypto.toHex(Crypto.randomBytes(16))
            prefs.edit().putString("deviceId", generated).apply()
            generated
        }

    var deviceName: String
        get() = prefs.getString("deviceName", null)?.takeIf { it.isNotBlank() }
            ?: "${Build.MANUFACTURER} ${Build.MODEL}".trim()
        set(value) { prefs.edit().putString("deviceName", value.trim()).apply() }

    var relayUrl: String
        get() = prefs.getString("relayUrl", "")?.trim() ?: ""
        set(value) { prefs.edit().putString("relayUrl", value.trim()).apply() }

    var language: String
        get() = prefs.getString("language", "system")?.trim() ?: "system"
        set(value) { prefs.edit().putString("language", value.trim()).apply() }

    var theme: String
        get() = prefs.getString("theme", "system")?.trim() ?: "system"
        set(value) { prefs.edit().putString("theme", value.trim()).apply() }

    fun getPeers(): List<PairedPeer> = synchronized(lock) {
        val raw = prefs.getString("peers", "[]") ?: "[]"
        val arr = try { JSONArray(raw) } catch (_: Exception) { JSONArray() }
        val list = mutableListOf<PairedPeer>()
        for (i in 0 until arr.length()) {
            val o = arr.optJSONObject(i) ?: continue
            list.add(
                PairedPeer(
                    id = o.optString("id"),
                    name = o.optString("name"),
                    platform = o.optString("platform"),
                    keyBase64 = o.optString("keyBase64"),
                    lastAddress = o.optString("lastAddress").ifBlank { null },
                    lastPort = o.optInt("lastPort", Protocol.TRANSFER_PORT)
                )
            )
        }
        list
    }

    fun findPeer(id: String): PairedPeer? =
        getPeers().firstOrNull { it.id.equals(id, ignoreCase = true) }

    fun upsertPeer(peer: PairedPeer) = synchronized(lock) {
        val list = getPeers().toMutableList()
        val idx = list.indexOfFirst { it.id.equals(peer.id, ignoreCase = true) }
        if (idx >= 0) {
            val old = list[idx]
            old.name = peer.name
            old.platform = peer.platform
            old.keyBase64 = peer.keyBase64
            if (!peer.lastAddress.isNullOrBlank()) old.lastAddress = peer.lastAddress
            if (peer.lastPort > 0) old.lastPort = peer.lastPort
        } else {
            list.add(peer)
        }
        savePeers(list)
    }

    fun updatePeerEndpoint(id: String, address: String, port: Int) = synchronized(lock) {
        if (address.isBlank()) return
        val list = getPeers().toMutableList()
        val existing = list.firstOrNull { it.id.equals(id, ignoreCase = true) } ?: return
        existing.lastAddress = address
        if (port > 0) existing.lastPort = port
        savePeers(list)
    }

    fun removePeer(id: String) = synchronized(lock) {
        val list = getPeers().filterNot { it.id.equals(id, ignoreCase = true) }
        savePeers(list)
    }

    private fun savePeers(list: List<PairedPeer>) {
        val arr = JSONArray()
        for (p in list) {
            arr.put(JSONObject().apply {
                put("id", p.id)
                put("name", p.name)
                put("platform", p.platform)
                put("keyBase64", p.keyBase64)
                put("lastAddress", p.lastAddress ?: "")
                put("lastPort", p.lastPort)
            })
        }
        prefs.edit().putString("peers", arr.toString()).apply()
    }
}
