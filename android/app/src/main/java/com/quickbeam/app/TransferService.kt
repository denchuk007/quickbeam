package com.quickbeam.app

import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.app.Service
import android.content.Intent
import android.content.pm.ServiceInfo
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
        engine.onFileReceived = { peerName, fileName, _ ->
            showReceivedNotification(peerName, fileName)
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
                NotificationChannel(CHANNEL_FILES, "Полученные файлы", NotificationManager.IMPORTANCE_DEFAULT)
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
            .setContentTitle("QuickBeam активен")
            .setContentText("Ожидание файлов по локальной сети")
            .setSmallIcon(android.R.drawable.stat_sys_download_done)
            .setContentIntent(pi)
            .setOngoing(true)
            .build()
    }

    private fun showReceivedNotification(peerName: String, fileName: String) {
        val nm = getSystemService(NotificationManager::class.java)
        val n = NotificationCompat.Builder(this, CHANNEL_FILES)
            .setContentTitle("Файл получен от $peerName")
            .setContentText("$fileName (сохранён в Загрузки/QuickBeam)")
            .setSmallIcon(android.R.drawable.stat_sys_download_done)
            .setAutoCancel(true)
            .build()
        nm.notify((System.currentTimeMillis() and 0xFFFF).toInt(), n)
    }
}
