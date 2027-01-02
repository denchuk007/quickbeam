package com.quickbeam.app

import android.content.ContentValues
import android.content.Context
import android.net.Uri
import android.net.wifi.WifiManager
import android.os.Build
import android.os.Environment
import android.provider.MediaStore
import android.provider.OpenableColumns
import android.util.Base64
import android.webkit.MimeTypeMap
import androidx.core.content.FileProvider
import okhttp3.OkHttpClient
import okhttp3.Request
import okhttp3.Response
import okhttp3.WebSocket
import okhttp3.WebSocketListener
import okio.ByteString
import okio.ByteString.Companion.toByteString
import org.json.JSONObject
import java.io.BufferedInputStream
import java.io.ByteArrayOutputStream
import java.io.File
import java.io.FileOutputStream
import java.io.InputStream
import java.io.OutputStream
import java.net.DatagramPacket
import java.net.DatagramSocket
import java.net.HttpURLConnection
import java.net.Inet4Address
import java.net.InetAddress
import java.net.InetSocketAddress
import java.net.NetworkInterface
import java.net.ServerSocket
import java.net.Socket
import java.net.URL
import java.net.URLDecoder
import java.net.URLEncoder
import java.nio.ByteBuffer
import java.nio.charset.StandardCharsets
import java.util.UUID
import java.util.concurrent.ConcurrentHashMap
import java.util.concurrent.CopyOnWriteArrayList
import java.util.concurrent.Executors
import java.util.concurrent.atomic.AtomicBoolean

data class ReceivedFile(
    val fileName: String,
    val peerName: String,
    val size: Long,
    val uriString: String,
    val mimeType: String,
    val timestampMs: Long
)

class NetworkEngine(private val context: Context, val store: ConfigStore) {
    private val running = AtomicBoolean(false)
    private val pool = Executors.newCachedThreadPool()
    private val discovered = ConcurrentHashMap<String, DiscoveredPeer>()
    private val relayPeers = ConcurrentHashMap<String, DiscoveredPeer>()
    private val incomingRelay = ConcurrentHashMap<String, IncomingRelayFile>()
    private val recentFiles = CopyOnWriteArrayList<ReceivedFile>()

    private var serverSocket: ServerSocket? = null
    private var udpListenSocket: DatagramSocket? = null
    private var multicastLock: WifiManager.MulticastLock? = null
    private val okHttp = OkHttpClient()
    private var relayWs: WebSocket? = null
    @Volatile var relayConnected = false
        private set

    // Pairing state
    private val pairLock = Any()
    private var activePin: String? = null
    private var activeNonce: String? = null
    private var pinExpiresMs: Long = 0L
    private var failedAttempts = 0

    var onPeersChanged: (() -> Unit)? = null
    var onPaired: ((PairedPeer) -> Unit)? = null
    var onFileReceived: ((ReceivedFile) -> Unit)? = null
    var onFileReceivedUi: ((ReceivedFile) -> Unit)? = null
    var onLog: ((String) -> Unit)? = null

    fun getRecentFiles(): List<ReceivedFile> = recentFiles.toList()

    private fun recordReceivedFile(rf: ReceivedFile) {
        recentFiles.add(0, rf)
        while (recentFiles.size > 10) recentFiles.removeAt(recentFiles.lastIndex)
        onFileReceived?.invoke(rf)
        onFileReceivedUi?.invoke(rf)
    }

    fun start() {
        if (!running.compareAndSet(false, true)) return
        try {
            val wm = context.applicationContext.getSystemService(Context.WIFI_SERVICE) as? WifiManager
            multicastLock = wm?.createMulticastLock("quickbeam_udp")?.apply {
                setReferenceCounted(false)
                acquire()
            }
        } catch (_: Exception) {}
        pool.execute { runHttpServer() }
        pool.execute { runUdpListener() }
        pool.execute { runUdpBroadcaster() }
        restartRelay()
    }

    fun stop() {
        if (!running.compareAndSet(true, false)) return
        try { multicastLock?.let { if (it.isHeld) it.release() } } catch (_: Exception) {}
        multicastLock = null
        try { serverSocket?.close() } catch (_: Exception) {}
        try { udpListenSocket?.close() } catch (_: Exception) {}
        try { relayWs?.close(1000, "Stop") } catch (_: Exception) {}
        relayWs = null
        relayConnected = false
    }

    fun markPeerSeen(id: String, name: String, platform: String, address: String, port: Int) {
        if (id.isBlank() || address.isBlank() || id.equals(store.deviceId, ignoreCase = true)) return
        discovered[id] = DiscoveredPeer(
            id = id,
            name = name.ifBlank { address },
            platform = platform,
            address = address,
            port = if (port > 0) port else Protocol.TRANSFER_PORT,
            viaRelay = false,
            lastSeenMs = System.currentTimeMillis()
        )
        store.updatePeerEndpoint(id, address, port)
        onPeersChanged?.invoke()
    }

    fun refreshNow(onDone: (found: Int, paired: Int) -> Unit) {
        pool.execute {
            sendBeaconBurst()
            val paired = store.getPeers()
            for (p in paired) {
                val addr = p.lastAddress ?: continue
                val port = if (p.lastPort > 0) p.lastPort else Protocol.TRANSFER_PORT
                try {
                    val conn = (URL("http://$addr:$port/api/info").openConnection() as HttpURLConnection).apply {
                        connectTimeout = 2500
                        readTimeout = 2500
                    }
                    val info = JSONObject(conn.inputStream.bufferedReader().readText())
                    val id = info.optString("id")
                    if (id.isNotBlank()) {
                        markPeerSeen(
                            id,
                            info.optString("name", p.name),
                            info.optString("platform", p.platform),
                            addr,
                            port
                        )
                    }
                } catch (_: Exception) {}
            }
            onPeersChanged?.invoke()
            onDone(getDiscoveredPeers().size, paired.size)
        }
    }

    private fun getSubnetBroadcastAddresses(): List<InetAddress> {
        val result = mutableListOf<InetAddress>()
        try {
            val interfaces = NetworkInterface.getNetworkInterfaces() ?: return result
            for (ni in interfaces) {
                if (!ni.isUp || ni.isLoopback) continue
                for (ia in ni.interfaceAddresses) {
                    val addr = ia.address
                    if (addr is Inet4Address && !addr.isLoopbackAddress) {
                        ia.broadcast?.let { result.add(it) }
                    }
                }
            }
        } catch (_: Exception) {}
        return result
    }

    private fun sendBeaconBurst() {
        try {
            DatagramSocket().use { socket ->
                socket.broadcast = true
                val beacon = JSONObject().apply {
                    put("app", Protocol.APP_ID)
                    put("v", Protocol.VERSION)
                    put("id", store.deviceId)
                    put("name", store.deviceName)
                    put("platform", "android")
                    put("port", Protocol.TRANSFER_PORT)
                }.toString().toByteArray(StandardCharsets.UTF_8)

                // Global broadcast
                try {
                    socket.send(DatagramPacket(beacon, beacon.size, InetAddress.getByName("255.255.255.255"), Protocol.DISCOVERY_PORT))
                } catch (_: Exception) {}

                // Directed subnet broadcasts (e.g. 192.168.1.255) — much more reliable on Wi-Fi routers
                for (bcast in getSubnetBroadcastAddresses()) {
                    try {
                        socket.send(DatagramPacket(beacon, beacon.size, bcast, Protocol.DISCOVERY_PORT))
                    } catch (_: Exception) {}
                }

                // Direct unicast to known paired peers
                for (p in store.getPeers()) {
                    val addr = p.lastAddress ?: continue
                    try {
                        socket.send(DatagramPacket(beacon, beacon.size, InetAddress.getByName(addr), Protocol.DISCOVERY_PORT))
                    } catch (_: Exception) {}
                }
            }
        } catch (_: Exception) {}
    }

    fun startPairing(durationMs: Long = 3 * 60 * 1000L): String {
        synchronized(pairLock) {
            val pin = Crypto.generatePin()
            activePin = pin
            activeNonce = Crypto.toHex(Crypto.randomBytes(16))
            pinExpiresMs = System.currentTimeMillis() + durationMs
            failedAttempts = 0
            return pin
        }
    }

    fun getDiscoveredPeers(): List<DiscoveredPeer> {
        val cutoff = System.currentTimeMillis() - 15_000L
        val lan = discovered.values.filter { it.lastSeenMs >= cutoff }
        return (lan + relayPeers.values).sortedBy { it.name.lowercase() }
    }

    fun getLocalIps(): List<String> {
        val out = mutableListOf<String>()
        try {
            val interfaces = NetworkInterface.getNetworkInterfaces() ?: return out
            for (ni in interfaces) {
                if (!ni.isUp || ni.isLoopback) continue
                for (addr in ni.inetAddresses) {
                    if (addr is Inet4Address && !addr.isLoopbackAddress) {
                        addr.hostAddress?.let { out.add(it) }
                    }
                }
            }
        } catch (_: Exception) {}
        return out
    }

    fun restartRelay() {
        try { relayWs?.close(1000, "Reconnect") } catch (_: Exception) {}
        relayWs = null
        relayConnected = false
        relayPeers.clear()

        val base = store.relayUrl
        if (base.isBlank() || !running.get()) {
            onPeersChanged?.invoke()
            return
        }

        val sep = if (base.contains("?")) "&" else "?"
        val url = "$base${sep}id=${enc(store.deviceId)}&name=${enc(store.deviceName)}&platform=android"
        val req = Request.Builder().url(url).build()
        relayWs = okHttp.newWebSocket(req, object : WebSocketListener() {
            override fun onOpen(webSocket: WebSocket, response: Response) {
                relayConnected = true
                log("Relay подключён")
                onPeersChanged?.invoke()
            }

            override fun onMessage(webSocket: WebSocket, text: String) {
                handleRelayText(text)
            }

            override fun onMessage(webSocket: WebSocket, bytes: ByteString) {
                handleRelayBinary(bytes.toByteArray())
            }

            override fun onClosed(webSocket: WebSocket, code: Int, reason: String) {
                relayConnected = false
                relayPeers.clear()
                onPeersChanged?.invoke()
            }

            override fun onFailure(webSocket: WebSocket, t: Throwable, response: Response?) {
                relayConnected = false
                relayPeers.clear()
                log("Relay ошибка: ${t.message}")
                onPeersChanged?.invoke()
            }
        })
    }

    private fun handleRelayText(text: String) {
        try {
            val o = JSONObject(text)
            when (o.optString("type")) {
                "peer_list" -> {
                    relayPeers.clear()
                    val arr = o.optJSONArray("peers") ?: return
                    for (i in 0 until arr.length()) {
                        val p = arr.getJSONObject(i)
                        val id = p.optString("id")
                        if (id.equals(store.deviceId, ignoreCase = true)) continue
                        relayPeers[id] = DiscoveredPeer(
                            id = id,
                            name = p.optString("name", id),
                            platform = p.optString("platform", ""),
                            address = "relay",
                            port = 0,
                            viaRelay = true,
                            lastSeenMs = System.currentTimeMillis()
                        )
                    }
                    onPeersChanged?.invoke()
                }
                "file_start" -> {
                    val from = o.optString("from")
                    val tid = o.optString("transferId")
                    val fileName = sanitizeFileName(o.optString("fileName", "file.bin"))
                    val nonce = Base64.decode(o.optString("nonce"), Base64.NO_WRAP)
                    val peer = store.findPeer(from) ?: return
                    val target = openDownloadOutput(fileName)
                    incomingRelay[tid] = IncomingRelayFile(
                        fromId = from,
                        peerName = peer.name,
                        fileName = target.displayName,
                        key = Base64.decode(peer.keyBase64, Base64.DEFAULT),
                        baseNonce = nonce,
                        output = target.output,
                        uri = target.uri,
                        finish = target.finish
                    )
                }
                "file_end" -> {
                    val tid = o.optString("transferId")
                    val inc = incomingRelay.remove(tid) ?: return
                    inc.output.flush()
                    inc.output.close()
                    inc.finish()
                    log("[Relay] Получен файл: ${inc.fileName} от ${inc.peerName}")
                    val rf = ReceivedFile(
                        fileName = inc.fileName,
                        peerName = inc.peerName,
                        size = inc.received,
                        uriString = inc.uri.toString(),
                        mimeType = guessMimeType(inc.fileName),
                        timestampMs = System.currentTimeMillis()
                    )
                    recordReceivedFile(rf)
                }
            }
        } catch (e: Exception) {
            log("Relay JSON error: ${e.message}")
        }
    }

    private fun handleRelayBinary(data: ByteArray) {
        try {
            var pos = 0
            val toLen = data[pos++].toInt() and 0xFF
            pos += toLen
            val fromLen = data[pos++].toInt() and 0xFF
            val fromId = String(data, pos, fromLen, StandardCharsets.UTF_8)
            pos += fromLen
            val tidLen = data[pos++].toInt() and 0xFF
            val tid = String(data, pos, tidLen, StandardCharsets.UTF_8)
            pos += tidLen
            val chunkIndex = ByteBuffer.wrap(data, pos, 4).int
            pos += 4

            val inc = incomingRelay[tid] ?: return
            if (!inc.fromId.equals(fromId, ignoreCase = true)) return

            val cipherWithTag = data.copyOfRange(pos, data.size)
            val nonce = Crypto.deriveChunkNonce(inc.baseNonce, chunkIndex)
            val aad = "$fromId:$chunkIndex".toByteArray(StandardCharsets.UTF_8)
            val plain = Crypto.decryptBytes(inc.key, nonce, cipherWithTag, aad)
            inc.output.write(plain)
            inc.received += plain.size
        } catch (e: Exception) {
            log("Relay chunk error: ${e.message}")
        }
    }

    private fun runUdpListener() {
        try {
            val socket = DatagramSocket(null).apply {
                reuseAddress = true
                bind(InetSocketAddress(Protocol.DISCOVERY_PORT))
            }
            udpListenSocket = socket
            val buf = ByteArray(2048)

            while (running.get()) {
                val packet = DatagramPacket(buf, buf.size)
                socket.receive(packet)
                try {
                    val json = String(packet.data, packet.offset, packet.length, StandardCharsets.UTF_8)
                    val o = JSONObject(json)
                    if (o.optString("app") != Protocol.APP_ID) continue
                    val id = o.optString("id")
                    if (id.isBlank() || id.equals(store.deviceId, ignoreCase = true)) continue

                    val ip = packet.address.hostAddress ?: continue
                    val port = o.optInt("port", Protocol.TRANSFER_PORT)
                    val isNew = !discovered.containsKey(id)
                    discovered[id] = DiscoveredPeer(
                        id = id,
                        name = o.optString("name", ip),
                        platform = o.optString("platform", "windows"),
                        address = ip,
                        port = port,
                        viaRelay = false,
                        lastSeenMs = System.currentTimeMillis()
                    )
                    store.updatePeerEndpoint(id, ip, port)
                    if (isNew) onPeersChanged?.invoke()
                } catch (_: Exception) {}
            }
        } catch (_: Exception) {}
    }

    private fun runUdpBroadcaster() {
        try {
            while (running.get()) {
                sendBeaconBurst()

                // Prune stale
                val cutoff = System.currentTimeMillis() - 20_000L
                var removed = false
                for ((k, v) in discovered) {
                    if (v.lastSeenMs < cutoff) {
                        discovered.remove(k)
                        removed = true
                    }
                }
                if (removed) onPeersChanged?.invoke()

                Thread.sleep(3000)
            }
        } catch (_: Exception) {}
    }

    private fun runHttpServer() {
        try {
            val ss = ServerSocket(Protocol.TRANSFER_PORT)
            serverSocket = ss
            log("Сервер слушает порт ${Protocol.TRANSFER_PORT}")
            while (running.get()) {
                val client = ss.accept()
                pool.execute { handleHttpClient(client) }
            }
        } catch (_: Exception) {}
    }

    private fun handleHttpClient(socket: Socket) {
        socket.use { s ->
            s.soTimeout = 60_000
            val remoteIp = (s.remoteSocketAddress as? InetSocketAddress)?.address?.hostAddress ?: ""
            val input = BufferedInputStream(s.getInputStream())
            val output = s.getOutputStream()

            val headerData = readHttpHeaders(input) ?: return
            val lines = headerData.split("\r\n")
            if (lines.isEmpty()) return
            val reqParts = lines[0].split(" ")
            if (reqParts.size < 2) return
            val method = reqParts[0].uppercase()
            val path = reqParts[1].substringBefore("?")

            val headers = mutableMapOf<String, String>()
            for (i in 1 until lines.size) {
                val idx = lines[i].indexOf(':')
                if (idx > 0) {
                    headers[lines[i].substring(0, idx).trim().lowercase()] = lines[i].substring(idx + 1).trim()
                }
            }

            try {
                if (method == "GET" && path == "/api/info") {
                    val snap = pairSnapshot()
                    val resp = JSONObject().apply {
                        put("app", Protocol.APP_ID)
                        put("v", Protocol.VERSION)
                        put("id", store.deviceId)
                        put("name", store.deviceName)
                        put("platform", "android")
                        put("pairingActive", snap.active)
                        put("nonce", if (snap.active) snap.nonce else "")
                    }
                    writeJson(output, 200, "OK", resp.toString())
                    return
                }

                if (method == "POST" && path == "/api/pair") {
                    val len = headers["content-length"]?.toIntOrNull() ?: 0
                    val body = ByteArray(len)
                    readFully(input, body)
                    val req = JSONObject(String(body, StandardCharsets.UTF_8))
                    val (code, json) = processPairRequest(req, remoteIp)
                    writeJson(output, code, if (code == 200) "OK" else "Forbidden", json.toString())
                    return
                }

                if (method == "POST" && path == "/api/send") {
                    val senderId = headers["x-qb-sender-id"] ?: return writeText(output, 400, "Bad Request", "Missing sender id")
                    val rawName = headers["x-qb-file-name"] ?: return writeText(output, 400, "Bad Request", "Missing file name")
                    val nonceB64 = headers["x-qb-nonce"] ?: return writeText(output, 400, "Bad Request", "Missing nonce")

                    val peer = store.findPeer(senderId) ?: return writeText(output, 403, "Forbidden", "Not paired")
                    val fileName = sanitizeFileName(URLDecoder.decode(rawName, "UTF-8"))
                    val key = Base64.decode(peer.keyBase64, Base64.DEFAULT)
                    val baseNonce = Base64.decode(nonceB64, Base64.DEFAULT)

                    val target = openDownloadOutput(fileName)
                    val received: Long
                    target.output.use { out ->
                        received = Crypto.decryptStream(input, out, key, baseNonce, senderId)
                    }
                    target.finish()

                    store.updatePeerEndpoint(senderId, remoteIp, peer.lastPort)
                    log("Получен файл: ${target.displayName} от ${peer.name}")
                    val rf = ReceivedFile(
                        fileName = target.displayName,
                        peerName = peer.name,
                        size = received,
                        uriString = target.uri.toString(),
                        mimeType = guessMimeType(target.displayName),
                        timestampMs = System.currentTimeMillis()
                    )
                    recordReceivedFile(rf)

                    val ok = JSONObject().put("ok", true).put("size", received)
                    writeJson(output, 200, "OK", ok.toString())
                    return
                }

                writeText(output, 404, "Not Found", "Not found")
            } catch (e: Exception) {
                log("HTTP error: ${e.message}")
                try { writeText(output, 500, "Internal Server Error", e.message ?: "error") } catch (_: Exception) {}
            }
        }
    }

    private data class PairSnap(val active: Boolean, val nonce: String, val pin: String?)

    private fun pairSnapshot(): PairSnap = synchronized(pairLock) {
        if (activePin == null || activeNonce == null || System.currentTimeMillis() > pinExpiresMs) {
            activePin = null
            activeNonce = null
            PairSnap(false, "", null)
        } else {
            PairSnap(true, activeNonce!!, activePin)
        }
    }

    private fun processPairRequest(req: JSONObject, remoteIp: String): Pair<Int, JSONObject> {
        val snap = pairSnapshot()
        if (!snap.active || snap.pin == null) {
            return 403 to JSONObject().put("ok", false).put("error", "Режим сопряжения выключен.")
        }

        val reqId = req.optString("id")
        val reqName = req.optString("name", remoteIp)
        val reqPlatform = req.optString("platform", "windows")
        val salt = Base64.decode(req.optString("salt"), Base64.DEFAULT)
        val clientTag = Base64.decode(req.optString("tag"), Base64.DEFAULT)

        val pinKey = Crypto.derivePinKey(snap.pin, salt)
        val expectedTag = Crypto.computePairTag(pinKey, reqId, snap.nonce)
        if (!Crypto.fixedTimeEquals(expectedTag, clientTag)) {
            val locked = synchronized(pairLock) {
                failedAttempts++
                if (failedAttempts >= 5) {
                    activePin = null
                    activeNonce = null
                    true
                } else false
            }
            return 403 to JSONObject().put("ok", false).put(
                "error",
                if (locked) "Превышено число попыток." else "Неверный PIN."
            )
        }

        val sharedKey = Crypto.randomBytes(Protocol.KEY_SIZE)
        val respNonce = Crypto.randomBytes(Protocol.NONCE_SIZE)
        val aad = "qb-pair:${store.deviceId}:$reqId".toByteArray(StandardCharsets.UTF_8)
        val sealedKey = Crypto.encryptBytes(pinKey, respNonce, sharedKey, aad)

        val peer = PairedPeer(
            id = reqId,
            name = reqName,
            platform = reqPlatform,
            keyBase64 = Base64.encodeToString(sharedKey, Base64.NO_WRAP),
            lastAddress = remoteIp.ifBlank { null },
            lastPort = Protocol.TRANSFER_PORT
        )
        store.upsertPeer(peer)
        if (remoteIp.isNotBlank()) {
            markPeerSeen(reqId, reqName, reqPlatform, remoteIp, Protocol.TRANSFER_PORT)
        }
        synchronized(pairLock) { activePin = null; activeNonce = null }
        log("Сопряжено устройство: $reqName")
        onPaired?.invoke(peer)

        val resp = JSONObject().apply {
            put("ok", true)
            put("id", store.deviceId)
            put("name", store.deviceName)
            put("platform", "android")
            put("respNonce", Base64.encodeToString(respNonce, Base64.NO_WRAP))
            put("sealedKey", Base64.encodeToString(sealedKey, Base64.NO_WRAP))
        }
        return 200 to resp
    }

    fun pairWith(host: String, port: Int, pin: String): PairedPeer {
        val infoConn = (URL("http://$host:$port/api/info").openConnection() as HttpURLConnection).apply {
            connectTimeout = 5000
            readTimeout = 5000
        }
        val info = JSONObject(infoConn.inputStream.bufferedReader().readText())
        if (!info.optBoolean("pairingActive")) {
            throw IllegalStateException("На целевом устройстве не включён режим сопряжения.")
        }
        val serverNonce = info.optString("nonce")

        val salt = Crypto.randomBytes(16)
        val clientNonce = Crypto.randomBytes(Protocol.NONCE_SIZE)
        val pinKey = Crypto.derivePinKey(pin, salt)
        val tag = Crypto.computePairTag(pinKey, store.deviceId, serverNonce)

        val reqBody = JSONObject().apply {
            put("id", store.deviceId)
            put("name", store.deviceName)
            put("platform", "android")
            put("salt", Base64.encodeToString(salt, Base64.NO_WRAP))
            put("tag", Base64.encodeToString(tag, Base64.NO_WRAP))
            put("nonce", Base64.encodeToString(clientNonce, Base64.NO_WRAP))
        }.toString().toByteArray(StandardCharsets.UTF_8)

        val pairConn = (URL("http://$host:$port/api/pair").openConnection() as HttpURLConnection).apply {
            requestMethod = "POST"
            connectTimeout = 8000
            readTimeout = 8000
            doOutput = true
            setRequestProperty("Content-Type", "application/json")
        }
        pairConn.outputStream.use { it.write(reqBody) }
        val respStream = if (pairConn.responseCode in 200..299) pairConn.inputStream else pairConn.errorStream
        val resp = JSONObject(respStream.bufferedReader().readText())
        if (!resp.optBoolean("ok")) {
            throw IllegalStateException(resp.optString("error", "Сопряжение отклонено"))
        }

        val respId = resp.optString("id")
        val respNonce = Base64.decode(resp.optString("respNonce"), Base64.DEFAULT)
        val sealedKey = Base64.decode(resp.optString("sealedKey"), Base64.DEFAULT)
        val aad = "qb-pair:$respId:${store.deviceId}".toByteArray(StandardCharsets.UTF_8)
        val sharedKey = Crypto.decryptBytes(pinKey, respNonce, sealedKey, aad)

        val peer = PairedPeer(
            id = respId,
            name = resp.optString("name", host),
            platform = resp.optString("platform", "windows"),
            keyBase64 = Base64.encodeToString(sharedKey, Base64.NO_WRAP),
            lastAddress = host,
            lastPort = port
        )
        store.upsertPeer(peer)
        markPeerSeen(respId, peer.name, peer.platform, host, port)
        onPaired?.invoke(peer)
        return peer
    }

    fun sendUriDirect(host: String, port: Int, peer: PairedPeer, uri: Uri, onProgress: ((Long, Long) -> Unit)? = null) {
        val (fileName, fileSize) = queryUriMeta(uri)
        val key = Base64.decode(peer.keyBase64, Base64.DEFAULT)
        val baseNonce = Crypto.randomBytes(Protocol.NONCE_SIZE)

        Socket().use { socket ->
            socket.connect(InetSocketAddress(host, port), 8000)
            socket.soTimeout = 120_000
            val out = socket.getOutputStream()

            // Stream is self-framed with [uint32 chunkLen][ciphertext][tag] ... [uint32 0],
            // so omit Content-Length to avoid mismatches with content:// providers that report 0 or estimated size.
            val header = StringBuilder()
                .append("POST /api/send HTTP/1.1\r\n")
                .append("Host: $host:$port\r\n")
                .append("Content-Type: application/octet-stream\r\n")
                .append("X-QB-Sender-Id: ${store.deviceId}\r\n")
                .append("X-QB-File-Name: ${enc(fileName)}\r\n")
                .append("X-QB-File-Size: $fileSize\r\n")
                .append("X-QB-Nonce: ${Base64.encodeToString(baseNonce, Base64.NO_WRAP)}\r\n")
                .append("Connection: close\r\n\r\n")
                .toString()
            out.write(header.toByteArray(StandardCharsets.US_ASCII))

            context.contentResolver.openInputStream(uri)?.use { input ->
                Crypto.encryptStream(input, out, key, baseNonce, store.deviceId) { sent ->
                    onProgress?.invoke(sent, fileSize)
                }
            } ?: throw IllegalStateException("Не удалось открыть файл")

            val reader = socket.getInputStream().bufferedReader()
            val statusLine = reader.readLine() ?: ""
            if (!statusLine.contains(" 200 ")) {
                val body = try { reader.readText().take(300) } catch (_: Exception) { "" }
                throw IllegalStateException("Ошибка приёма: $statusLine $body".trim())
            }
        }
        store.updatePeerEndpoint(peer.id, host, port)
    }

    fun sendUriViaRelay(peer: PairedPeer, uri: Uri, onProgress: ((Long, Long) -> Unit)? = null) {
        val ws = relayWs ?: throw IllegalStateException("Relay не подключён")
        if (!relayConnected) throw IllegalStateException("Relay не подключён")

        val (fileName, fileSize) = queryUriMeta(uri)
        val tid = UUID.randomUUID().toString().replace("-", "").take(12)
        val key = Base64.decode(peer.keyBase64, Base64.DEFAULT)
        val baseNonce = Crypto.randomBytes(Protocol.NONCE_SIZE)

        val startMsg = JSONObject().apply {
            put("type", "file_start")
            put("from", store.deviceId)
            put("to", peer.id)
            put("transferId", tid)
            put("fileName", fileName)
            put("fileSize", fileSize)
            put("nonce", Base64.encodeToString(baseNonce, Base64.NO_WRAP))
        }.toString()
        ws.send(startMsg)

        val toBytes = peer.id.toByteArray(StandardCharsets.UTF_8)
        val fromBytes = store.deviceId.toByteArray(StandardCharsets.UTF_8)
        val tidBytes = tid.toByteArray(StandardCharsets.UTF_8)
        val buf = ByteArray(Protocol.CHUNK_SIZE)
        var chunkIndex = 0
        var sent = 0L

        context.contentResolver.openInputStream(uri)?.use { input ->
            while (true) {
                val n = input.read(buf)
                if (n <= 0) break
                val nonce = Crypto.deriveChunkNonce(baseNonce, chunkIndex)
                val aad = "${store.deviceId}:$chunkIndex".toByteArray(StandardCharsets.UTF_8)
                val plain = if (n == buf.size) buf else buf.copyOf(n)
                val enc = Crypto.encryptBytes(key, nonce, plain, aad)

                val frame = ByteBuffer.allocate(1 + toBytes.size + 1 + fromBytes.size + 1 + tidBytes.size + 4 + enc.size)
                frame.put(toBytes.size.toByte())
                frame.put(toBytes)
                frame.put(fromBytes.size.toByte())
                frame.put(fromBytes)
                frame.put(tidBytes.size.toByte())
                frame.put(tidBytes)
                frame.putInt(chunkIndex)
                frame.put(enc)
                ws.send(frame.array().toByteString())

                sent += n
                chunkIndex++
                onProgress?.invoke(sent, fileSize)
            }
        } ?: throw IllegalStateException("Не удалось открыть файл")

        val endMsg = JSONObject().apply {
            put("type", "file_end")
            put("from", store.deviceId)
            put("to", peer.id)
            put("transferId", tid)
        }.toString()
        ws.send(endMsg)
    }

    private fun queryUriMeta(uri: Uri): Pair<String, Long> {
        var name = "file.bin"
        var size = -1L
        context.contentResolver.query(uri, null, null, null, null)?.use { c ->
            if (c.moveToFirst()) {
                val nameIdx = c.getColumnIndex(OpenableColumns.DISPLAY_NAME)
                val sizeIdx = c.getColumnIndex(OpenableColumns.SIZE)
                if (nameIdx >= 0 && !c.isNull(nameIdx)) name = c.getString(nameIdx) ?: name
                if (sizeIdx >= 0 && !c.isNull(sizeIdx)) size = c.getLong(sizeIdx)
            }
        }
        return sanitizeFileName(name) to size
    }

    private data class DownloadTarget(val displayName: String, val output: OutputStream, val uri: Uri, val finish: () -> Unit)

    private fun openDownloadOutput(rawName: String): DownloadTarget {
        val safe = sanitizeFileName(rawName)
        val mime = guessMimeType(safe)
        return if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.Q) {
            val values = ContentValues().apply {
                put(MediaStore.Downloads.DISPLAY_NAME, safe)
                put(MediaStore.Downloads.MIME_TYPE, mime)
                put(MediaStore.Downloads.RELATIVE_PATH, Environment.DIRECTORY_DOWNLOADS + "/QuickBeam")
                put(MediaStore.Downloads.IS_PENDING, 1)
            }
            val resolver = context.contentResolver
            val uri = resolver.insert(MediaStore.Downloads.EXTERNAL_CONTENT_URI, values)
                ?: throw IllegalStateException("Не удалось создать файл в Загрузках")
            val out = resolver.openOutputStream(uri)
                ?: throw IllegalStateException("Не удалось открыть поток записи")
            DownloadTarget(safe, out, uri) {
                val done = ContentValues().apply { put(MediaStore.Downloads.IS_PENDING, 0) }
                resolver.update(uri, done, null, null)
            }
        } else {
            val dir = File(Environment.getExternalStoragePublicDirectory(Environment.DIRECTORY_DOWNLOADS), "QuickBeam")
            dir.mkdirs()
            val file = File(dir, safe)
            val uri = FileProvider.getUriForFile(context, "${context.packageName}.fileprovider", file)
            DownloadTarget(file.name, FileOutputStream(file), uri) {}
        }
    }

    private fun guessMimeType(fileName: String): String {
        val ext = fileName.substringAfterLast('.', "").lowercase()
        if (ext.isBlank()) return "application/octet-stream"
        return MimeTypeMap.getSingleton().getMimeTypeFromExtension(ext) ?: "application/octet-stream"
    }

    private fun readHttpHeaders(input: InputStream): String? {
        val out = ByteArrayOutputStream()
        var state = 0
        while (out.size() < 64 * 1024) {
            val b = input.read()
            if (b < 0) return null
            out.write(b)
            state = when (state) {
                0 -> if (b == '\r'.code) 1 else 0
                1 -> if (b == '\n'.code) 2 else if (b == '\r'.code) 1 else 0
                2 -> if (b == '\r'.code) 3 else 0
                3 -> if (b == '\n'.code) return String(out.toByteArray(), 0, out.size() - 4, StandardCharsets.US_ASCII) else 0
                else -> 0
            }
        }
        return null
    }

    private fun readFully(input: InputStream, buf: ByteArray) {
        var total = 0
        while (total < buf.size) {
            val n = input.read(buf, total, buf.size - total)
            if (n <= 0) break
            total += n
        }
    }

    private fun writeJson(out: OutputStream, code: Int, status: String, json: String) {
        val body = json.toByteArray(StandardCharsets.UTF_8)
        val header = "HTTP/1.1 $code $status\r\nContent-Type: application/json; charset=utf-8\r\nContent-Length: ${body.size}\r\nConnection: close\r\n\r\n"
        out.write(header.toByteArray(StandardCharsets.US_ASCII))
        out.write(body)
        out.flush()
    }

    private fun writeText(out: OutputStream, code: Int, status: String, text: String) {
        val body = text.toByteArray(StandardCharsets.UTF_8)
        val header = "HTTP/1.1 $code $status\r\nContent-Type: text/plain; charset=utf-8\r\nContent-Length: ${body.size}\r\nConnection: close\r\n\r\n"
        out.write(header.toByteArray(StandardCharsets.US_ASCII))
        out.write(body)
        out.flush()
    }

    private fun sanitizeFileName(name: String): String =
        name.substringAfterLast('/').substringAfterLast('\\')
            .replace(Regex("[\\\\/:*?\"<>|]"), "_")
            .ifBlank { "file.bin" }

    private fun enc(s: String): String = URLEncoder.encode(s, "UTF-8").replace("+", "%20")
    private fun log(msg: String) { onLog?.invoke(msg) }

    private data class IncomingRelayFile(
        val fromId: String,
        val peerName: String,
        val fileName: String,
        val key: ByteArray,
        val baseNonce: ByteArray,
        val output: OutputStream,
        val uri: Uri,
        val finish: () -> Unit,
        var received: Long = 0L
    )
}
