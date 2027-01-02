package com.quickbeam.app

import android.app.DownloadManager
import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.app.Service
import android.content.Intent
import android.content.pm.ServiceInfo
import android.net.Uri
import android.os.Binder
import android.os.Build
import android.os.IBinder
import androidx.core.app.NotificationCompat

class TransferService : Service() {
    companion object {
        const val CHANNEL_STATUS = "quickbeam_status"
        const val CHANNEL_FILES = "quickbeam_files"
        var engineInstance: NetworkEngine? = null
            private set
    }

    private val binder = LocalBinder()
    lateinit var engine: NetworkEngine
        private set

    inner class LocalBinder : Binder() {
        fun service(): TransferService = this@TransferService
    }

    override fun onCreate() {
        super.onCreate()
        createChannels()
        val store = ConfigStore(applicationContext)
        engine = NetworkEngine(applicationContext, store)
        engineInstance = engine
        engine.onFileReceived = { rf ->
            showReceivedNotification(rf)
        }
        engine.start()

        val notif = buildStatusNotification()
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.Q) {
            startForeground(1, notif, ServiceInfo.FOREGROUND_SERVICE_TYPE_DATA_SYNC)
        } else {
            startForeground(1, notif)
        }
    }

    override fun onStartCommand(intent: Intent?, flags: Int, startId: Int): Int = START_STICKY

    override fun onBind(intent: Intent?): IBinder = binder

    override fun onDestroy() {
        engine.stop()
        engineInstance = null
        super.onDestroy()
    }

    private fun createChannels() {
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
            val nm = getSystemService(NotificationManager::class.java)
            nm.createNotificationChannel(
                NotificationChannel(CHANNEL_STATUS, "QuickBeam Service", NotificationManager.IMPORTANCE_LOW)
            )
            nm.createNotificationChannel(
                NotificationChannel(CHANNEL_FILES, "Received files", NotificationManager.IMPORTANCE_DEFAULT)
            )
        }
    }

    private fun buildStatusNotification(): Notification {
        val pi = PendingIntent.getActivity(
            this, 0,
            Intent(this, MainActivity::class.java),
            PendingIntent.FLAG_IMMUTABLE
        )
        return NotificationCompat.Builder(this, CHANNEL_STATUS)
            .setContentTitle("QuickBeam")
            .setContentText("Waiting for incoming files")
            .setSmallIcon(R.drawable.ic_quickbeam_notif)
            .setContentIntent(pi)
            .setOngoing(true)
            .build()
    }

    private fun showReceivedNotification(rf: ReceivedFile) {
        val nm = getSystemService(NotificationManager::class.java)
        val str = QbStrings.resolve(engine.store.language)
        val notifId = (System.currentTimeMillis() and 0xFFFF).toInt()

        val openFileIntent = Intent(Intent.ACTION_VIEW).apply {
            setDataAndType(Uri.parse(rf.uriString), rf.mimeType.ifBlank { "*/*" })
            addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION or Intent.FLAG_ACTIVITY_NEW_TASK)
        }
        val openFilePi = PendingIntent.getActivity(
            this,
            notifId,
            openFileIntent,
            PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT
        )

        val folderIntent = Intent(DownloadManager.ACTION_VIEW_DOWNLOADS).apply {
            addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)
        }
        val folderPi = PendingIntent.getActivity(
            this,
            notifId + 1,
            folderIntent,
            PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT
        )

        val title = if (engine.store.language.equals("en", ignoreCase = true)) {
            "File received from ${rf.peerName}"
        } else {
            "Файл получен от ${rf.peerName}"
        }
        val body = "${rf.fileName} (${formatBytes(rf.size)})"

        val n = NotificationCompat.Builder(this, CHANNEL_FILES)
            .setContentTitle(title)
            .setContentText(body)
            .setSmallIcon(R.drawable.ic_quickbeam_notif)
            .setContentIntent(openFilePi)
            .addAction(0, str.openFile, openFilePi)
            .addAction(0, str.openFolder, folderPi)
            .setAutoCancel(true)
            .build()
        nm.notify(notifId, n)
    }

    private fun formatBytes(bytes: Long): String = when {
        bytes < 1024 -> "$bytes B"
        bytes < 1024 * 1024 -> String.format("%.1f KB", bytes / 1024.0)
        bytes < 1024L * 1024L * 1024L -> String.format("%.1f MB", bytes / (1024.0 * 1024.0))
        else -> String.format("%.2f GB", bytes / (1024.0 * 1024.0 * 1024.0))
    }
}
