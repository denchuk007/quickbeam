package com.quickbeam.app

import android.Manifest
import android.content.Intent
import android.content.pm.PackageManager
import android.graphics.Color
import android.graphics.Typeface
import android.graphics.drawable.GradientDrawable
import android.net.Uri
import android.os.Build
import android.os.Bundle
import android.text.InputType
import android.text.TextUtils
import android.util.TypedValue
import android.view.Gravity
import android.view.View
import android.view.ViewGroup.LayoutParams.MATCH_PARENT
import android.view.ViewGroup.LayoutParams.WRAP_CONTENT
import android.widget.Button
import android.widget.EditText
import android.widget.ImageView
import android.widget.LinearLayout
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
    // Modern Dark Slate palette matching Windows app
    private val cBg = Color.parseColor("#0F172A")
    private val cSurface = Color.parseColor("#1E293B")
    private val cSurfaceAlt = Color.parseColor("#141D2E")
    private val cConsoleBg = Color.parseColor("#0B1120")
    private val cBorder = Color.parseColor("#334155")
    private val cPrimary = Color.parseColor("#2563EB")
    private val cCyan = Color.parseColor("#38BDF8")
    private val cSuccess = Color.parseColor("#34D399")
    private val cWarning = Color.parseColor("#FBBF24")
    private val cText = Color.parseColor("#F1F5F9")
    private val cMuted = Color.parseColor("#94A3B8")

    private val bg = Executors.newSingleThreadExecutor()
    private lateinit var ipText: TextView
    private lateinit var relayText: TextView
    private lateinit var pinCard: LinearLayout
    private lateinit var pinText: TextView
    private lateinit var discoveredContainer: LinearLayout
    private lateinit var pairedContainer: LinearLayout
    private var pendingShareUris: List<Uri> = emptyList()

    private val pickFiles = registerForActivityResult(ActivityResultContracts.OpenMultipleDocuments()) { uris ->
        if (uris.isNotEmpty()) showSendPicker(uris)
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

        window.decorView.postDelayed({ hookEngine() }, 350)
    }

    override fun onNewIntent(intent: Intent) {
        super.onNewIntent(intent)
        handleIncomingShare(intent)
    }

    private fun dp(value: Int): Int =
        TypedValue.applyDimension(TypedValue.COMPLEX_UNIT_DIP, value.toFloat(), resources.displayMetrics).toInt()

    private fun roundedBg(fill: Int, stroke: Int? = null, radiusDp: Int = 14, strokeDp: Int = 1): GradientDrawable =
        GradientDrawable().apply {
            shape = GradientDrawable.RECTANGLE
            cornerRadius = dp(radiusDp).toFloat()
            setColor(fill)
            if (stroke != null) setStroke(dp(strokeDp), stroke)
        }

    private fun buildUi() {
        val scroll = ScrollView(this).apply {
            setBackgroundColor(cBg)
            isFillViewport = true
        }
        val root = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setBackgroundColor(cBg)
            setPadding(dp(16), dp(18), dp(16), dp(24))
        }

        // --- Header ---
        val header = LinearLayout(this).apply {
            orientation = LinearLayout.HORIZONTAL
            gravity = Gravity.CENTER_VERTICAL
            setPadding(0, 0, 0, dp(16))
        }
        header.addView(ImageView(this).apply {
            setImageResource(R.mipmap.ic_launcher)
            scaleType = ImageView.ScaleType.FIT_CENTER
        }, LinearLayout.LayoutParams(dp(44), dp(44)).apply { marginEnd = dp(12) })

        val titleCol = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL }
        titleCol.addView(TextView(this).apply {
            text = "QuickBeam"
            textSize = 20f
            setTypeface(null, Typeface.BOLD)
            setTextColor(cText)
        })
        titleCol.addView(TextView(this).apply {
            text = "Передача файлов  •  AES-256-GCM"
            textSize = 12f
            setTextColor(cMuted)
        })
        header.addView(titleCol, LinearLayout.LayoutParams(0, WRAP_CONTENT, 1f))

        header.addView(makeButton("⚙", primary = false, compact = true) {
            showSettingsDialog()
        }, LinearLayout.LayoutParams(dp(44), dp(40)).apply { marginEnd = dp(8) })
        header.addView(makeButton("Выход", primary = false, compact = false, danger = true) {
            exitAppCompletely()
        }, LinearLayout.LayoutParams(WRAP_CONTENT, dp(40)))
        root.addView(header)

        // --- Status Card (IP + Relay) ---
        val statusCard = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            background = roundedBg(cSurfaceAlt, cBorder, 12)
            setPadding(dp(14), dp(10), dp(14), dp(10))
        }
        ipText = TextView(this).apply {
            text = "IP: запуск..."
            textSize = 13f
            setTextColor(cText)
        }
        relayText = TextView(this).apply {
            text = "● Relay: выключен"
            textSize = 12f
            setTextColor(cMuted)
            setPadding(0, dp(3), 0, 0)
        }
        statusCard.addView(ipText)
        statusCard.addView(relayText)
        root.addView(statusCard, LinearLayout.LayoutParams(MATCH_PARENT, WRAP_CONTENT).apply { bottomMargin = dp(12) })

        // --- PIN Badge Card ---
        pinCard = LinearLayout(this).apply {
            orientation = LinearLayout.HORIZONTAL
            gravity = Gravity.CENTER
            background = roundedBg(cSurfaceAlt, cBorder, 12)
            setPadding(dp(14), dp(12), dp(14), dp(12))
        }
        pinText = TextView(this).apply {
            text = "PIN не активен"
            textSize = 16f
            setTypeface(null, Typeface.BOLD)
            setTextColor(cMuted)
            gravity = Gravity.CENTER
        }
        pinCard.addView(pinText)
        root.addView(pinCard, LinearLayout.LayoutParams(MATCH_PARENT, WRAP_CONTENT).apply { bottomMargin = dp(14) })

        // --- Primary Action Button ---
        root.addView(
            makeButton("Отправить файл", primary = true) { pickFiles.launch(arrayOf("*/*")) },
            LinearLayout.LayoutParams(MATCH_PARENT, dp(48)).apply { bottomMargin = dp(10) }
        )

        // --- Secondary Action Row ---
        val btnRow = LinearLayout(this).apply { orientation = LinearLayout.HORIZONTAL }
        btnRow.addView(
            makeButton("Показать PIN", primary = false) { showNewPin() },
            LinearLayout.LayoutParams(0, dp(44), 1f).apply { marginEnd = dp(4) }
        )
        btnRow.addView(
            makeButton("Сопрячь по IP", primary = false) { promptPairManual() },
            LinearLayout.LayoutParams(0, dp(44), 1f).apply { marginStart = dp(4); marginEnd = dp(4) }
        )
        root.addView(btnRow, LinearLayout.LayoutParams(MATCH_PARENT, WRAP_CONTENT).apply { bottomMargin = dp(8) })

        // --- Manual Refresh Button ---
        root.addView(
            makeButton("Обновить список устройств", primary = false) { manualRefresh() },
            LinearLayout.LayoutParams(MATCH_PARENT, dp(42)).apply { bottomMargin = dp(16) }
        )

        // --- Discovered Peers Card ---
        val discCard = makeSectionCard("Найдены в сети", "нажмите для сопряжения")
        discoveredContainer = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL }
        discCard.addView(discoveredContainer)
        root.addView(discCard, LinearLayout.LayoutParams(MATCH_PARENT, WRAP_CONTENT).apply { bottomMargin = dp(14) })

        // --- Paired Peers Card ---
        val pairedCard = makeSectionCard("Сопряжённые устройства", "удержание — удалить")
        pairedContainer = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL }
        pairedCard.addView(pairedContainer)
        root.addView(pairedCard, LinearLayout.LayoutParams(MATCH_PARENT, WRAP_CONTENT).apply { bottomMargin = dp(12) })

        // --- Hint footer ---
        root.addView(TextView(this).apply {
            text = "Файлы сохраняются в Загрузки / QuickBeam\nРаботает между ПК ⇄ телефон и телефон ⇄ телефон"
            textSize = 11.5f
            setTextColor(cMuted)
            gravity = Gravity.CENTER
            setPadding(0, dp(6), 0, 0)
        })

        scroll.addView(root)
        setContentView(scroll)
    }

    private fun makeSectionCard(title: String, hint: String): LinearLayout =
        LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            background = roundedBg(cSurface, cBorder, 14)
            setPadding(dp(14), dp(12), dp(14), dp(12))

            val hdr = LinearLayout(context).apply {
                orientation = LinearLayout.HORIZONTAL
                gravity = Gravity.CENTER_VERTICAL
                setPadding(0, 0, 0, dp(8))
            }
            hdr.addView(TextView(context).apply {
                text = title
                textSize = 14.5f
                setTypeface(null, Typeface.BOLD)
                setTextColor(cText)
            }, LinearLayout.LayoutParams(0, WRAP_CONTENT, 1f))
            hdr.addView(TextView(context).apply {
                text = hint
                textSize = 11f
                setTextColor(cMuted)
            })
            addView(hdr)
        }

    private fun makeButton(label: String, primary: Boolean, compact: Boolean = false, danger: Boolean = false, onClick: () -> Unit): Button =
        Button(this).apply {
            text = label
            isAllCaps = false
            textSize = if (compact) 16f else if (danger) 12.5f else 13.5f
            setTypeface(null, Typeface.BOLD)
            setTextColor(if (danger) Color.parseColor("#FCA5A5") else cText)
            background = roundedBg(
                fill = if (primary) cPrimary else if (danger) cSurfaceAlt else cSurface,
                stroke = if (primary) null else if (danger) Color.parseColor("#B91C1C") else cBorder,
                radiusDp = 10
            )
            setPadding(if (compact) 0 else dp(12), 0, if (compact) 0 else dp(12), 0)
            setOnClickListener { onClick() }
        }

    private fun manualRefresh() {
        val engine = TransferService.engineInstance
        if (engine == null) {
            toast("Сервис ещё запускается...")
            return
        }
        toast("Обновление списка...")
        engine.refreshNow { found, paired ->
            runOnUiThread {
                refreshLists()
                toast("Список обновлён: в сети — $found, сопряжено — $paired")
            }
        }
    }

    private fun exitAppCompletely() {
        try { stopService(Intent(this, TransferService::class.java)) } catch (_: Exception) {}
        finishAndRemoveTask()
        android.os.Process.killProcess(android.os.Process.myPid())
    }

    private fun makePeerRow(
        badge: String,
        badgeColor: Int,
        title: String,
        subtitle: String,
        onClick: () -> Unit,
        onLongClick: (() -> Unit)? = null
    ): LinearLayout {
        val row = LinearLayout(this).apply {
            orientation = LinearLayout.HORIZONTAL
            gravity = Gravity.CENTER_VERTICAL
            background = roundedBg(cConsoleBg, cBorder, 10)
            setPadding(dp(10), dp(10), dp(12), dp(10))
            isClickable = true
            isFocusable = true
            setOnClickListener { onClick() }
            if (onLongClick != null) {
                setOnLongClickListener { onLongClick(); true }
            }
        }

        val pill = TextView(this).apply {
            text = badge
            textSize = 10f
            setTypeface(null, Typeface.BOLD)
            setTextColor(badgeColor)
            gravity = Gravity.CENTER
            background = roundedBg(Color.argb(40, Color.red(badgeColor), Color.green(badgeColor), Color.blue(badgeColor)), badgeColor, 6)
            setPadding(dp(8), dp(3), dp(8), dp(3))
        }
        row.addView(pill, LinearLayout.LayoutParams(WRAP_CONTENT, WRAP_CONTENT).apply { marginEnd = dp(10) })

        val col = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL }
        col.addView(TextView(this).apply {
            text = title
            textSize = 14f
            setTypeface(null, Typeface.BOLD)
            setTextColor(cText)
            maxLines = 1
            ellipsize = TextUtils.TruncateAt.END
        })
        col.addView(TextView(this).apply {
            text = subtitle
            textSize = 11.5f
            setTextColor(cMuted)
            maxLines = 1
            ellipsize = TextUtils.TruncateAt.END
        })
        row.addView(col, LinearLayout.LayoutParams(0, WRAP_CONTENT, 1f))
        return row
    }

    private fun makeEmptyHint(message: String): TextView =
        TextView(this).apply {
            text = message
            textSize = 12.5f
            setTextColor(cMuted)
            gravity = Gravity.CENTER
            setPadding(dp(8), dp(14), dp(8), dp(14))
        }

    private fun hookEngine() {
        val engine = TransferService.engineInstance ?: return
        engine.onPeersChanged = { runOnUiThread { refreshLists() } }
        engine.onPaired = {
            runOnUiThread {
                pinText.text = "PIN не активен"
                pinText.setTextColor(cMuted)
                pinCard.background = roundedBg(cSurfaceAlt, cBorder, 12)
                refreshLists()
            }
        }
        engine.onLog = { msg -> runOnUiThread { toast(msg) } }
        refreshLists()

        if (pendingShareUris.isNotEmpty()) {
            showSendPicker(pendingShareUris)
        }
    }

    private fun refreshLists() {
        val engine = TransferService.engineInstance ?: return
        val ips = engine.getLocalIps().joinToString("  •  ").ifBlank { "нет сети" }
        ipText.text = "IP: $ips  (порт ${Protocol.TRANSFER_PORT})"

        when {
            engine.store.relayUrl.isBlank() -> {
                relayText.text = "● Relay: выключен"
                relayText.setTextColor(cMuted)
            }
            engine.relayConnected -> {
                relayText.text = "● Relay: подключён"
                relayText.setTextColor(cSuccess)
            }
            else -> {
                relayText.text = "● Relay: переподключение..."
                relayText.setTextColor(cWarning)
            }
        }

        // Discovered peers
        discoveredContainer.removeAllViews()
        val disc = engine.getDiscoveredPeers()
        if (disc.isEmpty()) {
            discoveredContainer.addView(makeEmptyHint("Поиск устройств в локальной сети..."))
        } else {
            disc.forEach { p ->
                val row = makePeerRow(
                    badge = if (p.viaRelay) "RELAY" else "LAN",
                    badgeColor = if (p.viaRelay) cCyan else cSuccess,
                    title = "${p.name} (${p.platform})",
                    subtitle = if (p.viaRelay) "Онлайн через интернет" else p.endpointLabel,
                    onClick = {
                        if (p.viaRelay) toast("Для первичного сопряжения нужен Wi-Fi или IP:порт")
                        else promptPinAndPair(p.address, p.port)
                    }
                )
                discoveredContainer.addView(row, LinearLayout.LayoutParams(MATCH_PARENT, WRAP_CONTENT).apply { bottomMargin = dp(6) })
            }
        }

        // Paired peers
        pairedContainer.removeAllViews()
        val paired = engine.store.getPeers()
        if (paired.isEmpty()) {
            pairedContainer.addView(makeEmptyHint("Пока нет сопряжённых устройств.\nНажмите «Показать PIN» или выберите устройство выше."))
        } else {
            paired.forEach { peer ->
                val row = makePeerRow(
                    badge = peer.platform.uppercase().ifBlank { "DEV" },
                    badgeColor = cCyan,
                    title = peer.name,
                    subtitle = peer.lastAddress?.let { "Последний IP: $it:${peer.lastPort}" } ?: "Ожидает подключения",
                    onClick = {
                        if (pendingShareUris.isNotEmpty()) {
                            sendUrisToPeer(peer, pendingShareUris)
                            pendingShareUris = emptyList()
                        } else {
                            pickFiles.launch(arrayOf("*/*"))
                        }
                    },
                    onLongClick = {
                        AlertDialog.Builder(this)
                            .setTitle("Удалить устройство?")
                            .setMessage(peer.name)
                            .setPositiveButton("Удалить") { _, _ ->
                                TransferService.engineInstance?.store?.removePeer(peer.id)
                                refreshLists()
                            }
                            .setNegativeButton("Отмена", null)
                            .show()
                    }
                )
                pairedContainer.addView(row, LinearLayout.LayoutParams(MATCH_PARENT, WRAP_CONTENT).apply { bottomMargin = dp(6) })
            }
        }
    }

    private fun showNewPin() {
        val engine = TransferService.engineInstance ?: return
        val pin = engine.startPairing()
        pinText.text = "PIN: $pin  •  3 мин"
        pinText.setTextColor(cCyan)
        pinCard.background = roundedBg(cConsoleBg, cCyan, 12, strokeDp = 1)
    }

    private fun styledEditText(hintText: String, initial: String = "", inputTypeVal: Int = InputType.TYPE_CLASS_TEXT): EditText =
        EditText(this).apply {
            hint = hintText
            setText(initial)
            inputType = inputTypeVal
            setTextColor(cText)
            setHintTextColor(cMuted)
            background = roundedBg(cConsoleBg, cBorder, 8)
            setPadding(dp(12), dp(10), dp(12), dp(10))
        }

    private fun promptPairManual() {
        val wrap = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(dp(20), dp(12), dp(20), dp(4))
        }
        val input = styledEditText("192.168.1.10:45679")
        wrap.addView(input)

        AlertDialog.Builder(this)
            .setTitle("Сопряжение по IP")
            .setView(wrap)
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
        val wrap = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(dp(20), dp(12), dp(20), dp(4))
        }
        val input = styledEditText("6-значный PIN", "", InputType.TYPE_CLASS_NUMBER).apply {
            gravity = Gravity.CENTER
            textSize = 18f
        }
        wrap.addView(input)

        AlertDialog.Builder(this)
            .setTitle("PIN с $host")
            .setView(wrap)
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
        val nameInput = styledEditText("Имя устройства", engine.store.deviceName)
        val relayInput = styledEditText("ws://ip:45680/ws (необязательно)", engine.store.relayUrl)

        val box = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(dp(20), dp(12), dp(20), dp(4))
            addView(TextView(context).apply { text = "Имя устройства"; textSize = 12f; setTextColor(cMuted); setPadding(0, 0, 0, dp(4)) })
            addView(nameInput, LinearLayout.LayoutParams(MATCH_PARENT, WRAP_CONTENT).apply { bottomMargin = dp(12) })
            addView(TextView(context).apply { text = "Relay URL (WAN)"; textSize = 12f; setTextColor(cMuted); setPadding(0, 0, 0, dp(4)) })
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
            if (TransferService.engineInstance != null) showSendPicker(uris)
        }
    }

    private fun showSendPicker(uris: List<Uri>) {
        val engine = TransferService.engineInstance ?: return
        val peers = engine.store.getPeers()
        if (peers.isEmpty()) {
            toast("Сначала выполните сопряжение с другим устройством (PIN)")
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
                runOnUiThread {
                    AlertDialog.Builder(this)
                        .setTitle("Ошибка отправки")
                        .setMessage(e.message ?: e.javaClass.simpleName)
                        .setPositiveButton("OK", null)
                        .show()
                }
            }
        }
    }

    private fun toast(msg: String) = Toast.makeText(this, msg, Toast.LENGTH_SHORT).show()
}
