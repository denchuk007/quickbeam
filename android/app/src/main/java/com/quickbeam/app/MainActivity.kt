package com.quickbeam.app

import android.Manifest
import android.content.Intent
import android.content.pm.PackageManager
import android.graphics.Typeface
import android.net.Uri
import android.os.Build
import android.os.Bundle
import android.text.InputType
import android.view.ViewGroup.LayoutParams.MATCH_PARENT
import android.view.ViewGroup.LayoutParams.WRAP_CONTENT
import android.widget.ArrayAdapter
import android.widget.Button
import android.widget.EditText
import android.widget.LinearLayout
import android.widget.ListView
import android.widget.ScrollView
import android.widget.TextView
import android.widget.Toast
import androidx.activity.result.contract.ActivityResultContracts
import androidx.appcompat.app.AlertDialog
import androidx.appcompat.app.AppCompatActivity
import androidx.core.app.ActivityCompat
import androidx.core.content.ContextCompat
import java.util.concurrent.Executors

class MainActivity : AppCompatActivity() {
    private val bg = Executors.newSingleThreadExecutor()
    private lateinit var infoText: TextView
    private lateinit var pinText: TextView
    private lateinit var discoveredAdapter: ArrayAdapter<String>
    private lateinit var pairedAdapter: ArrayAdapter<String>
    private var discoveredSnapshot: List<DiscoveredPeer> = emptyList()
    private var pairedSnapshot: List<PairedPeer> = emptyList()
    private var pendingShareUris: List<Uri> = emptyList()

    private val pickFiles = registerForActivityResult(ActivityResultContracts.OpenMultipleDocuments()) { uris ->
        if (uris.isNotEmpty()) {
            showSendPicker(uris)
        }
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)

        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU &&
            ContextCompat.checkSelfPermission(this, Manifest.permission.POST_NOTIFICATIONS) != PackageManager.PERMISSION_GRANTED
        ) {
            ActivityCompat.requestPermissions(this, arrayOf(Manifest.permission.POST_NOTIFICATIONS), 100)
        }

        val svcIntent = Intent(this, TransferService::class.java)
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) startForegroundService(svcIntent)
        else startService(svcIntent)

        buildUi()
        handleIncomingShare(intent)

        // Wait briefly for service startup, then hook callbacks
        window.decorView.postDelayed({ hookEngine() }, 350)
    }

    override fun onNewIntent(intent: Intent) {
        super.onNewIntent(intent)
        handleIncomingShare(intent)
    }

    private fun buildUi() {
        val root = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(32, 24, 32, 24)
        }

        infoText = TextView(this).apply {
            text = "QuickBeam запускается..."
            textSize = 13f
        }
        pinText = TextView(this).apply {
            text = "PIN не активен"
            textSize = 17f
            setTypeface(null, Typeface.BOLD)
            setPadding(0, 12, 0, 16)
        }

        val btnRow1 = LinearLayout(this).apply { orientation = LinearLayout.HORIZONTAL }
        btnRow1.addView(Button(this).apply {
            text = "Отправить файл"
            setOnClickListener { pickFiles.launch(arrayOf("*/*")) }
        }, LinearLayout.LayoutParams(0, WRAP_CONTENT, 1f))
        btnRow1.addView(Button(this).apply {
            text = "Показать PIN"
            setOnClickListener { showNewPin() }
        }, LinearLayout.LayoutParams(0, WRAP_CONTENT, 1f))

        val btnRow2 = LinearLayout(this).apply { orientation = LinearLayout.HORIZONTAL }
        btnRow2.addView(Button(this).apply {
            text = "Сопрячь по IP"
            setOnClickListener { promptPairManual() }
        }, LinearLayout.LayoutParams(0, WRAP_CONTENT, 1f))
        btnRow2.addView(Button(this).apply {
            text = "Настройки"
            setOnClickListener { showSettingsDialog() }
        }, LinearLayout.LayoutParams(0, WRAP_CONTENT, 1f))

        val discLabel = TextView(this).apply {
            text = "Найдены в сети (нажмите для сопряжения):"
            setTypeface(null, Typeface.BOLD)
            setPadding(0, 20, 0, 8)
        }
        discoveredAdapter = ArrayAdapter(this, android.R.layout.simple_list_item_1, mutableListOf())
        val discList = ListView(this).apply {
            adapter = discoveredAdapter
            setOnItemClickListener { _, _, pos, _ ->
                val p = discoveredSnapshot.getOrNull(pos) ?: return@setOnItemClickListener
                if (p.viaRelay) {
                    toast("Для первичного сопряжения нужен локальный Wi-Fi или IP:порт")
                } else {
                    promptPinAndPair(p.address, p.port)
                }
            }
        }

        val pairedLabel = TextView(this).apply {
            text = "Сопряжённые устройства (удержание — удалить):"
            setTypeface(null, Typeface.BOLD)
            setPadding(0, 20, 0, 8)
        }
        pairedAdapter = ArrayAdapter(this, android.R.layout.simple_list_item_1, mutableListOf())
        val pairedList = ListView(this).apply {
            adapter = pairedAdapter
            setOnItemClickListener { _, _, pos, _ ->
                val peer = pairedSnapshot.getOrNull(pos) ?: return@setOnItemClickListener
                if (pendingShareUris.isNotEmpty()) {
                    sendUrisToPeer(peer, pendingShareUris)
                    pendingShareUris = emptyList()
                } else {
                    pickFiles.launch(arrayOf("*/*"))
                }
            }
            setOnItemLongClickListener { _, _, pos, _ ->
                val peer = pairedSnapshot.getOrNull(pos) ?: return@setOnItemLongClickListener true
                AlertDialog.Builder(this@MainActivity)
                    .setTitle("Удалить устройство?")
                    .setMessage(peer.name)
                    .setPositiveButton("Удалить") { _, _ ->
                        TransferService.engineInstance?.store?.removePeer(peer.id)
                        refreshLists()
                    }
                    .setNegativeButton("Отмена", null)
                    .show()
                true
            }
        }

        root.addView(infoText)
        root.addView(pinText)
        root.addView(btnRow1)
        root.addView(btnRow2)
        root.addView(discLabel)
        root.addView(discList, LinearLayout.LayoutParams(MATCH_PARENT, 340))
        root.addView(pairedLabel)
        root.addView(pairedList, LinearLayout.LayoutParams(MATCH_PARENT, 420))

        setContentView(ScrollView(this).apply { addView(root) })
    }

    private fun hookEngine() {
        val engine = TransferService.engineInstance ?: return
        engine.onPeersChanged = { runOnUiThread { refreshLists() } }
        engine.onPaired = { runOnUiThread { pinText.text = "PIN не активен"; refreshLists() } }
        engine.onLog = { msg -> runOnUiThread { toast(msg) } }
        refreshLists()

        if (pendingShareUris.isNotEmpty()) {
            showSendPicker(pendingShareUris)
        }
    }

    private fun refreshLists() {
        val engine = TransferService.engineInstance ?: return
        val ips = engine.getLocalIps().joinToString(", ").ifBlank { "нет сети" }
        val relay = if (engine.store.relayUrl.isBlank()) "не задан"
        else if (engine.relayConnected) "подключён" else "отключён"
        infoText.text = "IP: $ips:${Protocol.TRANSFER_PORT} | Relay: $relay"

        discoveredSnapshot = engine.getDiscoveredPeers()
        discoveredAdapter.clear()
        discoveredAdapter.addAll(discoveredSnapshot.map { "[${if (it.viaRelay) "Relay" else "LAN"}] ${it.name} (${it.endpointLabel})" })

        pairedSnapshot = engine.store.getPeers()
        pairedAdapter.clear()
        pairedAdapter.addAll(pairedSnapshot.map { "${it.name} (${it.platform}) — ${it.lastAddress ?: "без IP"}" })
    }

    private fun showNewPin() {
        val engine = TransferService.engineInstance ?: return
        val pin = engine.startPairing()
        pinText.text = "PIN: $pin (действует 3 мин)"
    }

    private fun promptPairManual() {
        val input = EditText(this).apply { hint = "192.168.1.10:45679" }
        AlertDialog.Builder(this)
            .setTitle("Сопряжение по IP")
            .setView(input)
            .setPositiveButton("Далее") { _, _ ->
                val raw = input.text.toString().trim()
                if (raw.isEmpty()) return@setPositiveButton
                val parts = raw.split(":")
                val host = parts[0].trim()
                val port = parts.getOrNull(1)?.toIntOrNull() ?: Protocol.TRANSFER_PORT
                promptPinAndPair(host, port)
            }
            .setNegativeButton("Отмена", null)
            .show()
    }

    private fun promptPinAndPair(host: String, port: Int) {
        val input = EditText(this).apply {
            hint = "6-значный PIN"
            inputType = InputType.TYPE_CLASS_NUMBER
        }
        AlertDialog.Builder(this)
            .setTitle("PIN с $host")
            .setView(input)
            .setPositiveButton("Сопрячь") { _, _ ->
                val pin = input.text.toString().trim()
                if (pin.length != 6) {
                    toast("PIN должен содержать 6 цифр")
                    return@setPositiveButton
                }
                bg.execute {
                    try {
                        val peer = TransferService.engineInstance?.pairWith(host, port, pin)
                        runOnUiThread {
                            toast("Сопряжено: ${peer?.name}")
                            refreshLists()
                        }
                    } catch (e: Exception) {
                        runOnUiThread { toast("Ошибка: ${e.message}") }
                    }
                }
            }
            .setNegativeButton("Отмена", null)
            .show()
    }

    private fun showSettingsDialog() {
        val engine = TransferService.engineInstance ?: return
        val nameInput = EditText(this).apply {
            hint = "Имя устройства"
            setText(engine.store.deviceName)
        }
        val relayInput = EditText(this).apply {
            hint = "Relay URL (например ws://ip:45680/ws)"
            setText(engine.store.relayUrl)
        }
        val box = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(40, 20, 40, 10)
            addView(nameInput)
            addView(relayInput)
        }
        AlertDialog.Builder(this)
            .setTitle("Настройки")
            .setView(box)
            .setPositiveButton("Сохранить") { _, _ ->
                engine.store.deviceName = nameInput.text.toString()
                engine.store.relayUrl = relayInput.text.toString()
                engine.restartRelay()
                refreshLists()
                toast("Сохранено")
            }
            .setNegativeButton("Отмена", null)
            .show()
    }

    private fun handleIncomingShare(intent: Intent?) {
        if (intent == null) return
        val uris = mutableListOf<Uri>()
        when (intent.action) {
            Intent.ACTION_SEND -> {
                val u = if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
                    intent.getParcelableExtra(Intent.EXTRA_STREAM, Uri::class.java)
                } else {
                    @Suppress("DEPRECATION")
                    intent.getParcelableExtra(Intent.EXTRA_STREAM)
                }
                if (u != null) uris.add(u)
            }
            Intent.ACTION_SEND_MULTIPLE -> {
                val list = if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
                    intent.getParcelableArrayListExtra(Intent.EXTRA_STREAM, Uri::class.java)
                } else {
                    @Suppress("DEPRECATION")
                    intent.getParcelableArrayListExtra(Intent.EXTRA_STREAM)
                }
                if (list != null) uris.addAll(list)
            }
        }
        if (uris.isNotEmpty()) {
            pendingShareUris = uris
            if (TransferService.engineInstance != null) {
                showSendPicker(uris)
            }
        }
    }

    private fun showSendPicker(uris: List<Uri>) {
        val engine = TransferService.engineInstance ?: return
        val peers = engine.store.getPeers()
        if (peers.isEmpty()) {
            toast("Сначала выполните сопряжение с ПК (PIN)")
            return
        }
        val names = peers.map { "${it.name} (${it.platform})" }.toTypedArray()
        AlertDialog.Builder(this)
            .setTitle("Отправить ${uris.size} файл(ов) на:")
            .setItems(names) { _, which ->
                sendUrisToPeer(peers[which], uris)
                pendingShareUris = emptyList()
            }
            .setNegativeButton("Отмена", null)
            .show()
    }

    private fun sendUrisToPeer(peer: PairedPeer, uris: List<Uri>) {
        val engine = TransferService.engineInstance ?: return
        val disc = engine.getDiscoveredPeers().firstOrNull { it.id.equals(peer.id, ignoreCase = true) }
        val useRelay = (disc == null || disc.viaRelay) && engine.relayConnected
        val host = disc?.takeIf { !it.viaRelay }?.address ?: peer.lastAddress
        val port = disc?.takeIf { !it.viaRelay }?.port ?: peer.lastPort

        toast("Отправка ${uris.size} файл(ов) → ${peer.name}...")
        bg.execute {
            try {
                for (uri in uris) {
                    if (useRelay) engine.sendUriViaRelay(peer, uri)
                    else if (!host.isNullOrBlank()) engine.sendUriDirect(host, port, peer, uri)
                    else throw IllegalStateException("Устройство не найдено в сети и Relay не подключён")
                }
                runOnUiThread { toast("Готово! Отправлено ${uris.size} файл(ов).") }
            } catch (e: Exception) {
                runOnUiThread { toast("Ошибка отправки: ${e.message}") }
            }
        }
    }

    private fun toast(msg: String) = Toast.makeText(this, msg, Toast.LENGTH_SHORT).show()
}
