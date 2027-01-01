package com.quickbeam.app

object Protocol {
    const val APP_ID = "quickbeam"
    const val VERSION = 1
    const val DISCOVERY_PORT = 45678
    const val TRANSFER_PORT = 45679
    const val CHUNK_SIZE = 64 * 1024
    const val TAG_SIZE = 16
    const val NONCE_SIZE = 12
    const val KEY_SIZE = 32
    const val PBKDF2_ITERATIONS = 50_000
}

data class DiscoveredPeer(
    val id: String,
    val name: String,
    val platform: String,
    val address: String,
    val port: Int,
    val viaRelay: Boolean,
    val lastSeenMs: Long
) {
    val endpointLabel: String
        get() = if (viaRelay) "Relay" else "$address:$port"
}

data class PairedPeer(
    val id: String,
    var name: String,
    var platform: String,
    var keyBase64: String,
    var lastAddress: String?,
    var lastPort: Int = Protocol.TRANSFER_PORT
)
