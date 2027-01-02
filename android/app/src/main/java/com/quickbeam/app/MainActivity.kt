package com.quickbeam.app

import android.Manifest
import android.app.Dialog
import android.app.DownloadManager
import android.content.Intent
import android.content.pm.PackageManager
import android.content.res.Configuration
import android.graphics.Color
import android.graphics.Typeface
import android.graphics.drawable.GradientDrawable
import android.graphics.drawable.StateListDrawable
import android.net.Uri
import android.os.Build
import android.os.Bundle
import android.text.InputType
import android.text.TextUtils
import android.util.TypedValue
import android.view.Gravity
import android.view.View
import android.view.ViewGroup
import android.view.ViewGroup.LayoutParams.MATCH_PARENT
import android.view.ViewGroup.LayoutParams.WRAP_CONTENT
import android.widget.ArrayAdapter
import android.widget.Button
import android.widget.EditText
import android.widget.FrameLayout
import android.widget.ImageButton
import android.widget.ImageView
import android.widget.LinearLayout
import android.widget.ScrollView
import android.widget.Spinner
import android.widget.TextView
import android.widget.Toast
import androidx.activity.result.contract.ActivityResultContracts
import androidx.appcompat.app.AlertDialog
import androidx.appcompat.app.AppCompatActivity
import androidx.core.app.ActivityCompat
import androidx.core.content.ContextCompat
import androidx.core.view.WindowInsetsControllerCompat
import java.util.concurrent.Executors

class MainActivity : AppCompatActivity() {
    // Dynamic palette (Light / Dark / System)
    private var isDark = true
    private var cBg = 0
    private var cSurface = 0
    private var cSurfaceAlt = 0
    private var cConsoleBg = 0
    private var cBorder = 0
    private var cPrimary = Color.parseColor("#2563EB")
    private var cPrimaryFocus = Color.parseColor("#3B82F6")
    private var cSoftBg = 0
    private var cSoftBorder = 0
    private var cSoftText = 0
    private var cSoftFocusBg = 0
    private var cCyan = 0
    private var cFocusRing = 0
    private var cFocusFill = 0
    private var cSuccess = 0
    private val cSuccessBtn = Color.parseColor("#059669")
    private val cSuccessBtnFocus = Color.parseColor("#10B981")
    private var cWarning = 0
    private var cDanger = 0
    private var cDangerText = 0
    private var cText = 0
    private var cMuted = 0
    private val tfRegular: Typeface by lazy { Typeface.create("sans-serif", Typeface.NORMAL) }
    private val tfMedium: Typeface by lazy { Typeface.create("sans-serif-medium", Typeface.NORMAL) }

    private lateinit var store: ConfigStore
    private lateinit var str: QbStrings
    private val bg = Executors.newSingleThreadExecutor()

    private lateinit var ipText: TextView
    private lateinit var relayText: TextView
    private lateinit var pinCard: LinearLayout
    private lateinit var pinText: TextView
    private var settingsBadgeView: View? = null
    private lateinit var discoveredContainer: LinearLayout
    private lateinit var pairedContainer: LinearLayout
    private lateinit var receivedCard: LinearLayout
    private lateinit var receivedContainer: LinearLayout
    private var pendingShareUris: List<Uri> = emptyList()
    private var availableUpdate: UpdateInfo? = null
    private var downloadingUpdate = false
    private var isCheckingUpdates = false
    private var lastUpdateCheckMs = 0L
    private var showingSettings = false
    private var settingsDialog: Dialog? = null
    private var updateStatusText = ""
    private var updateStatusIsError = false
    private var draftLang = "system"
    private var draftTheme = "system"
    private var draftName = ""
    private var draftRelay = ""
    private var settingsUpdateBtnSlot: LinearLayout? = null
    private var settingsUpdateBtn: LinearLayout? = null
    private var settingsUpdateStatusView: TextView? = null
    private var settingsCheckBtn: LinearLayout? = null

    private val pickFiles = registerForActivityResult(ActivityResultContracts.OpenMultipleDocuments()) { uris ->
        if (uris.isNotEmpty()) showSendPicker(uris)
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        store = ConfigStore(applicationContext)

        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU &&
            ContextCompat.checkSelfPermission(this, Manifest.permission.POST_NOTIFICATIONS) != PackageManager.PERMISSION_GRANTED
        ) {
            ActivityCompat.requestPermissions(this, arrayOf(Manifest.permission.POST_NOTIFICATIONS), 100)
        }

        val svcIntent = Intent(this, TransferService::class.java)
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) startForegroundService(svcIntent)
        else startService(svcIntent)

        applyThemeAndLang()
        buildUi()
        handleIncomingShare(intent)

        window.decorView.postDelayed({ hookEngine() }, 350)
        checkForUpdates(force = true)
    }

    override fun onResume() {
        super.onResume()
        // Android keeps apps alive in memory, so re-check on resume (throttled to 15 min)
        checkForUpdates(force = false)
    }

    override fun onConfigurationChanged(newConfig: Configuration) {
        super.onConfigurationChanged(newConfig)
        applyThemeAndLang()
        buildUi()
        refreshLists()
        if (showingSettings) buildSettingsOverlay()
    }

    override fun onNewIntent(intent: Intent) {
        super.onNewIntent(intent)
        handleIncomingShare(intent)
    }

    private fun isLandscapeOrWide(): Boolean =
        resources.configuration.orientation == Configuration.ORIENTATION_LANDSCAPE ||
            resources.configuration.screenWidthDp >= 640

    private fun applyThemeAndLang() {
        str = QbStrings.resolve(store.language)
        isDark = when (store.theme.lowercase()) {
            "dark" -> true
            "light" -> false
            else -> (resources.configuration.uiMode and Configuration.UI_MODE_NIGHT_MASK) == Configuration.UI_MODE_NIGHT_YES
        }

        if (isDark) {
            cBg = Color.parseColor("#0F172A")
            cSurface = Color.parseColor("#1E293B")
            cSurfaceAlt = Color.parseColor("#141D2E")
            cConsoleBg = Color.parseColor("#0B1120")
            cBorder = Color.parseColor("#334155")
            cCyan = Color.parseColor("#38BDF8")
            cSoftBg = Color.parseColor("#1E3A5F")
            cSoftBorder = Color.parseColor("#3B82F6")
            cSoftText = Color.parseColor("#93C5FD")
            cSoftFocusBg = Color.parseColor("#254A78")
            cFocusRing = Color.parseColor("#38BDF8")
            cFocusFill = Color.parseColor("#2A3B57")
            cSuccess = Color.parseColor("#34D399")
            cWarning = Color.parseColor("#FBBF24")
            cDanger = Color.parseColor("#F87171")
            cDangerText = Color.parseColor("#F87171")
            cText = Color.parseColor("#F1F5F9")
            cMuted = Color.parseColor("#94A3B8")
        } else {
            cBg = Color.parseColor("#E8EEF5")
            cSurface = Color.parseColor("#FFFFFF")
            cSurfaceAlt = Color.parseColor("#F1F5F9")
            cConsoleBg = Color.parseColor("#F1F5F9")
            cBorder = Color.parseColor("#C2CEDE")
            cCyan = Color.parseColor("#0284C7")
            cSoftBg = Color.parseColor("#DBEAFE")
            cSoftBorder = Color.parseColor("#93C5FD")
            cSoftText = Color.parseColor("#1D4ED8")
            cSoftFocusBg = Color.parseColor("#BFDBFE")
            cFocusRing = Color.parseColor("#2563EB")
            cFocusFill = Color.parseColor("#DBEAFE")
            cSuccess = Color.parseColor("#059669")
            cWarning = Color.parseColor("#D97706")
            cDanger = Color.parseColor("#DC2626")
            cDangerText = Color.parseColor("#DC2626")
            cText = Color.parseColor("#0F172A")
            cMuted = Color.parseColor("#475569")
        }

        window.statusBarColor = cBg
        window.navigationBarColor = cBg
        val insets = WindowInsetsControllerCompat(window, window.decorView)
        insets.isAppearanceLightStatusBars = !isDark
        insets.isAppearanceLightNavigationBars = !isDark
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

    /**
     * Builds a StateListDrawable with a bright, unmistakable 3dp focus ring for Android TV / D-Pad remotes.
     */
    private fun focusableBg(
        normalFill: Int,
        normalStroke: Int?,
        focusedFill: Int,
        focusedStroke: Int,
        radiusDp: Int = 10
    ): StateListDrawable = StateListDrawable().apply {
        addState(
            intArrayOf(android.R.attr.state_focused),
            roundedBg(focusedFill, focusedStroke, radiusDp, strokeDp = 2)
        )
        addState(
            intArrayOf(android.R.attr.state_selected),
            roundedBg(focusedFill, focusedStroke, radiusDp, strokeDp = 2)
        )
        addState(
            intArrayOf(android.R.attr.state_pressed),
            roundedBg(focusedFill, focusedStroke, radiusDp, strokeDp = 2)
        )
        addState(
            intArrayOf(),
            roundedBg(normalFill, normalStroke, radiusDp, strokeDp = 1)
        )
    }

    private fun attachFocusZoom(view: View) {
        view.setOnFocusChangeListener { v, hasFocus ->
            v.translationZ = if (hasFocus) dp(6).toFloat() else 0f
            v.animate()
                .scaleX(if (hasFocus) 1.02f else 1.0f)
                .scaleY(if (hasFocus) 1.02f else 1.0f)
                .setDuration(110)
                .start()
        }
    }

    /** Prevents parent ViewGroups/ScrollViews from clipping TV focus rings and scale animations. */
    private fun disableClipping(view: View) {
        if (view is ViewGroup) {
            view.clipChildren = false
            view.clipToPadding = false
            for (i in 0 until view.childCount) {
                disableClipping(view.getChildAt(i))
            }
        }
    }

    private fun makeHeaderBadge(iconRes: Int): FrameLayout =
        FrameLayout(this).apply {
            background = GradientDrawable(
                GradientDrawable.Orientation.TL_BR,
                intArrayOf(Color.parseColor("#2563EB"), Color.parseColor("#06B6D4"))
            ).apply {
                shape = GradientDrawable.RECTANGLE
                cornerRadius = dp(12).toFloat()
            }
            addView(ImageView(context).apply {
                setImageResource(iconRes)
                imageTintList = android.content.res.ColorStateList.valueOf(Color.WHITE)
                scaleType = ImageView.ScaleType.FIT_CENTER
            }, FrameLayout.LayoutParams(dp(20), dp(20), Gravity.CENTER))
        }

    private fun buildUi() {
        val wide = isLandscapeOrWide()
        val scroll = ScrollView(this).apply {
            setBackgroundColor(cBg)
            isFillViewport = true
        }
        val root = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setBackgroundColor(cBg)
            val padH = if (wide) dp(28) else dp(16)
            setPadding(padH, dp(14), padH, dp(20))
        }

        // --- Header (1:1 match with TV Cast & TV Keyboard QbAppHeader) ---
        val header = LinearLayout(this).apply {
            orientation = LinearLayout.HORIZONTAL
            gravity = Gravity.CENTER_VERTICAL
            setPadding(0, 0, 0, dp(16))
        }
        header.addView(
            makeHeaderBadge(R.drawable.ic_swap),
            LinearLayout.LayoutParams(dp(40), dp(40)).apply { marginEnd = dp(12) }
        )

        val titleCol = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL }
        titleCol.addView(TextView(this).apply {
            text = "QuickBeam"
            textSize = 18f
            typeface = tfMedium
            setTextColor(cText)
            maxLines = 1
            ellipsize = TextUtils.TruncateAt.END
        })
        titleCol.addView(TextView(this).apply {
            text = str.appSubtitle
            textSize = 12f
            typeface = tfRegular
            setTextColor(cMuted)
            maxLines = 1
            ellipsize = TextUtils.TruncateAt.END
        })
        header.addView(titleCol, LinearLayout.LayoutParams(0, WRAP_CONTENT, 1f).apply { marginEnd = dp(8) })

        header.addView(makeIconButton(R.drawable.ic_refresh, str.refreshList, danger = false) {
            manualRefresh()
        }, LinearLayout.LayoutParams(dp(40), dp(40)).apply { marginEnd = dp(8) })
        header.addView(makeIconButtonWithBadge(R.drawable.ic_settings, str.settingsTitle, showBadge = availableUpdate != null) {
            showSettingsDialog()
        }, LinearLayout.LayoutParams(dp(40), dp(40)).apply { marginEnd = dp(8) })
        header.addView(makeIconButton(R.drawable.ic_power, str.exit, danger = true) {
            exitAppCompletely()
        }, LinearLayout.LayoutParams(dp(40), dp(40)))
        root.addView(header)

        // --- Top Control & Status Card (matches TV Cast & TV Keyboard main card) ---
        val mainCard = makeSectionCard(str.sectionGeneral, "", iconRes = R.drawable.ic_devices)

        val statusBox = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            background = roundedBg(cSurfaceAlt, cBorder, 12)
            setPadding(dp(12), dp(10), dp(12), dp(10))
        }
        ipText = TextView(this).apply { text = "IP: ..."; textSize = 13f; typeface = tfRegular; setTextColor(cText) }
        relayText = TextView(this).apply { text = str.relayOff; textSize = 12f; typeface = tfRegular; setTextColor(cMuted); setPadding(0, dp(3), 0, 0) }
        statusBox.addView(ipText)
        statusBox.addView(relayText)
        mainCard.addView(statusBox, LinearLayout.LayoutParams(MATCH_PARENT, WRAP_CONTENT).apply { bottomMargin = dp(10) })

        pinCard = LinearLayout(this).apply {
            orientation = LinearLayout.HORIZONTAL
            gravity = Gravity.CENTER
            background = roundedBg(cSurfaceAlt, cBorder, 12)
            setPadding(dp(12), dp(10), dp(12), dp(10))
        }
        pinText = TextView(this).apply {
            text = str.pinInactive
            textSize = if (wide) 15f else 14f
            typeface = tfMedium
            setTextColor(cMuted)
            gravity = Gravity.CENTER
        }
        pinCard.addView(pinText)
        mainCard.addView(pinCard, LinearLayout.LayoutParams(MATCH_PARENT, WRAP_CONTENT).apply { bottomMargin = dp(10) })

        val sendBtn = makeActionButton(str.sendFile, iconRes = R.drawable.ic_send, primary = true) {
            pickFiles.launch(arrayOf("*/*"))
        }
        val showPinBtn = makeActionButton(str.showPin, iconRes = R.drawable.ic_pin, primary = false) {
            showNewPin()
        }
        val pairIpBtn = makeActionButton(str.pairByIp, iconRes = R.drawable.ic_link, primary = false) {
            promptPairManual()
        }
        val downloadsBtn = makeActionButton(str.downloads, iconRes = R.drawable.ic_folder, primary = false) {
            openDownloadsFolder()
        }
        mainCard.addView(sendBtn, LinearLayout.LayoutParams(MATCH_PARENT, dp(44)).apply { bottomMargin = dp(8) })
        val pairRow = LinearLayout(this).apply { orientation = LinearLayout.HORIZONTAL }
        pairRow.addView(showPinBtn, LinearLayout.LayoutParams(0, dp(44), 1f).apply { marginEnd = dp(4) })
        pairRow.addView(pairIpBtn, LinearLayout.LayoutParams(0, dp(44), 1f).apply { marginStart = dp(4) })
        mainCard.addView(pairRow, LinearLayout.LayoutParams(MATCH_PARENT, WRAP_CONTENT).apply { bottomMargin = dp(8) })
        mainCard.addView(downloadsBtn, LinearLayout.LayoutParams(MATCH_PARENT, dp(44)))

        receivedCard = makeSectionCard(str.cardReceived, str.cardReceivedHint, iconRes = R.drawable.ic_folder).apply {
            visibility = View.GONE
        }
        val receivedHdrBtnRow = LinearLayout(this).apply {
            orientation = LinearLayout.HORIZONTAL
            gravity = Gravity.END
            setPadding(0, 0, 0, dp(8))
        }
        receivedHdrBtnRow.addView(
            makeActionButton(str.openFolder, iconRes = R.drawable.ic_folder, primary = false) { openDownloadsFolder() },
            LinearLayout.LayoutParams(WRAP_CONTENT, dp(38))
        )
        receivedCard.addView(receivedHdrBtnRow)
        receivedContainer = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL }
        receivedCard.addView(receivedContainer)

        val discCard = makeSectionCard(str.cardDiscovered, str.cardDiscoveredHint, iconRes = R.drawable.ic_wifi)
        discoveredContainer = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL }
        discCard.addView(discoveredContainer)

        val pairedCard = makeSectionCard(str.cardPaired, str.cardPairedHint, iconRes = R.drawable.ic_devices)
        pairedContainer = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL }
        pairedCard.addView(pairedContainer)

        val footerView = TextView(this).apply {
            text = "${str.footerHint}\nv${UpdateChecker.getCurrentVersion(this@MainActivity)}"
            textSize = 12f
            typeface = tfRegular
            setTextColor(cMuted)
            gravity = Gravity.CENTER
            setPadding(0, dp(4), 0, 0)
        }

        if (wide) {
            val columns = LinearLayout(this).apply {
                orientation = LinearLayout.HORIZONTAL
                gravity = Gravity.TOP
            }

            val leftCol = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL }
            leftCol.addView(mainCard, LinearLayout.LayoutParams(MATCH_PARENT, WRAP_CONTENT).apply { bottomMargin = dp(12) })
            leftCol.addView(footerView)

            val rightCol = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL }
            rightCol.addView(receivedCard, LinearLayout.LayoutParams(MATCH_PARENT, WRAP_CONTENT).apply { bottomMargin = dp(12) })
            rightCol.addView(discCard, LinearLayout.LayoutParams(MATCH_PARENT, WRAP_CONTENT).apply { bottomMargin = dp(12) })
            rightCol.addView(pairedCard, LinearLayout.LayoutParams(MATCH_PARENT, WRAP_CONTENT))

            columns.addView(leftCol, LinearLayout.LayoutParams(0, WRAP_CONTENT, 0.44f).apply { marginEnd = dp(12) })
            columns.addView(rightCol, LinearLayout.LayoutParams(0, WRAP_CONTENT, 0.56f))
            root.addView(columns, LinearLayout.LayoutParams(MATCH_PARENT, WRAP_CONTENT))
        } else {
            root.addView(mainCard, LinearLayout.LayoutParams(MATCH_PARENT, WRAP_CONTENT).apply { bottomMargin = dp(12) })
            root.addView(receivedCard, LinearLayout.LayoutParams(MATCH_PARENT, WRAP_CONTENT).apply { bottomMargin = dp(12) })
            root.addView(discCard, LinearLayout.LayoutParams(MATCH_PARENT, WRAP_CONTENT).apply { bottomMargin = dp(12) })
            root.addView(pairedCard, LinearLayout.LayoutParams(MATCH_PARENT, WRAP_CONTENT).apply { bottomMargin = dp(12) })
            root.addView(footerView)
        }

        scroll.addView(root)
        disableClipping(scroll)
        setContentView(scroll)

        if (wide) {
            showPinBtn.post { showPinBtn.requestFocus() }
        }
    }

    private fun makeSectionCard(title: String, hint: String, iconRes: Int? = null): LinearLayout =
        LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            background = roundedBg(cSurface, cBorder, 16)
            setPadding(dp(16), dp(16), dp(16), dp(16))

            val hdr = LinearLayout(context).apply {
                orientation = LinearLayout.HORIZONTAL
                gravity = Gravity.CENTER_VERTICAL
                setPadding(0, 0, 0, dp(10))
            }
            if (iconRes != null) {
                hdr.addView(ImageView(context).apply {
                    setImageResource(iconRes)
                    imageTintList = android.content.res.ColorStateList.valueOf(cPrimary)
                    scaleType = ImageView.ScaleType.FIT_CENTER
                }, LinearLayout.LayoutParams(dp(18), dp(18)).apply { marginEnd = dp(8) })
            }
            hdr.addView(TextView(context).apply {
                text = title
                textSize = 14f
                typeface = tfMedium
                maxLines = 1
                ellipsize = TextUtils.TruncateAt.END
                setTextColor(cText)
            }, LinearLayout.LayoutParams(0, WRAP_CONTENT, 1f).apply { marginEnd = dp(8) })
            if (hint.isNotEmpty()) {
                hdr.addView(TextView(context).apply {
                    text = hint
                    textSize = 12f
                    typeface = tfRegular
                    maxLines = 1
                    ellipsize = TextUtils.TruncateAt.END
                    gravity = Gravity.END
                    setTextColor(cMuted)
                })
            }
            addView(hdr)
        }

    private fun makeIconButton(
        iconRes: Int,
        desc: String,
        danger: Boolean = false,
        onClick: () -> Unit
    ): ImageButton =
        ImageButton(this).apply {
            setImageResource(iconRes)
            imageTintList = android.content.res.ColorStateList.valueOf(if (danger) cDangerText else cText)
            scaleType = ImageView.ScaleType.CENTER_INSIDE
            contentDescription = desc
            isFocusable = true
            minimumWidth = 0
            minimumHeight = 0
            setPadding(dp(10), dp(10), dp(10), dp(10))
            background = focusableBg(cSurface, cBorder, cFocusFill, cFocusRing, radiusDp = 12)
            attachFocusZoom(this)
            setOnClickListener { onClick() }
        }

    private fun makeIconButtonWithBadge(
        iconRes: Int,
        desc: String,
        showBadge: Boolean,
        onClick: () -> Unit
    ): FrameLayout = FrameLayout(this).apply {
        val btn = makeIconButton(iconRes, desc, danger = false, onClick = onClick)
        addView(btn, FrameLayout.LayoutParams(MATCH_PARENT, MATCH_PARENT))
        val dot = View(context).apply {
            background = GradientDrawable().apply {
                shape = GradientDrawable.OVAL
                setColor(cSuccess)
                setStroke((resources.displayMetrics.density * 1.5f).toInt().coerceAtLeast(1), cSurface)
            }
            visibility = if (showBadge) View.VISIBLE else View.GONE
        }
        settingsBadgeView = dot
        addView(dot, FrameLayout.LayoutParams(dp(9), dp(9)).apply {
            gravity = Gravity.TOP or Gravity.END
            topMargin = dp(5)
            marginEnd = dp(5)
        })
    }

    /** Unified 44dp button with centered icon + text matching QbPrimaryButton / QbSecondaryButton / QbSuccessButton. */
    private fun makeActionButton(
        label: String,
        iconRes: Int? = null,
        primary: Boolean = false,
        success: Boolean = false,
        onClick: () -> Unit
    ): LinearLayout {
        val fgColor = if (primary || success) Color.WHITE else cText
        val normalFill = when {
            primary -> cPrimary
            success -> cSuccessBtn
            else -> cSurfaceAlt
        }
        val normalStroke = if (primary || success) null else cBorder
        val focusedFill = when {
            primary -> cPrimaryFocus
            success -> cSuccessBtnFocus
            else -> cFocusFill
        }
        val focusedStroke = if (primary || success) Color.WHITE else cFocusRing

        return LinearLayout(this).apply {
            orientation = LinearLayout.HORIZONTAL
            gravity = Gravity.CENTER
            isClickable = true
            isFocusable = true
            minimumHeight = dp(44)
            setPadding(dp(10), 0, dp(10), 0)
            background = StateListDrawable().apply {
                addState(
                    intArrayOf(android.R.attr.state_focused),
                    roundedBg(focusedFill, focusedStroke, 12, strokeDp = 2)
                )
                addState(
                    intArrayOf(android.R.attr.state_pressed),
                    roundedBg(focusedFill, focusedStroke, 12, strokeDp = 2)
                )
                addState(
                    intArrayOf(),
                    roundedBg(normalFill, normalStroke, 12, strokeDp = 1)
                )
            }
            if (iconRes != null) {
                addView(ImageView(context).apply {
                    setImageResource(iconRes)
                    imageTintList = android.content.res.ColorStateList.valueOf(fgColor)
                    scaleType = ImageView.ScaleType.FIT_CENTER
                }, LinearLayout.LayoutParams(dp(18), dp(18)).apply { marginEnd = dp(6) })
            }
            addView(TextView(context).apply {
                tag = "label"
                text = label
                textSize = 13f
                typeface = tfMedium
                includeFontPadding = false
                maxLines = 1
                ellipsize = TextUtils.TruncateAt.END
                gravity = Gravity.CENTER
                setTextColor(fgColor)
            })
            attachFocusZoom(this)
            setOnClickListener { onClick() }
        }
    }

    private fun setActionButtonLabel(btn: LinearLayout?, text: String) {
        btn?.findViewWithTag<TextView>("label")?.text = text
    }

    /** Unified 40dp Soft Tint selectable pill matching QbSelectablePill 1:1. */
    private fun makePillButton(
        label: String,
        selected: Boolean,
        onClick: () -> Unit
    ): Button =
        Button(this).apply {
            text = label
            isAllCaps = false
            isFocusable = true
            minWidth = 0
            minimumWidth = 0
            minHeight = dp(40)
            minimumHeight = dp(40)
            maxLines = 1
            ellipsize = TextUtils.TruncateAt.END
            gravity = Gravity.CENTER
            textSize = 13f
            typeface = tfMedium
            includeFontPadding = false
            setTextColor(if (selected) cSoftText else cText)
            val normalFill = if (selected) cSoftBg else cSurfaceAlt
            val normalStroke = if (selected) cSoftBorder else cBorder
            val normalStrokeDp = if (selected) 1.5f else 1f
            val focusedFill = if (selected) cSoftFocusBg else cFocusFill
            background = StateListDrawable().apply {
                addState(
                    intArrayOf(android.R.attr.state_focused),
                    roundedBg(focusedFill, cFocusRing, 12, strokeDp = 2)
                )
                addState(
                    intArrayOf(android.R.attr.state_pressed),
                    roundedBg(focusedFill, cFocusRing, 12, strokeDp = 2)
                )
                addState(
                    intArrayOf(),
                    GradientDrawable().apply {
                        shape = GradientDrawable.RECTANGLE
                        cornerRadius = dp(12).toFloat()
                        setColor(normalFill)
                        setStroke((resources.displayMetrics.density * normalStrokeDp).toInt().coerceAtLeast(1), normalStroke)
                    }
                )
            }
            setPadding(dp(4), 0, dp(4), 0)
            attachFocusZoom(this)
            setOnClickListener { onClick() }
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
            background = focusableBg(cConsoleBg, cBorder, cFocusFill, cFocusRing, radiusDp = 10)
            setPadding(dp(12), dp(12), dp(14), dp(12))
            isClickable = true
            isFocusable = true
            attachFocusZoom(this)
            setOnClickListener { onClick() }
            if (onLongClick != null) setOnLongClickListener { onLongClick(); true }
        }

        val pill = TextView(this).apply {
            text = badge
            textSize = 11f
            typeface = tfMedium
            setTextColor(badgeColor)
            gravity = Gravity.CENTER
            background = roundedBg(Color.argb(38, Color.red(badgeColor), Color.green(badgeColor), Color.blue(badgeColor)), badgeColor, 6)
            setPadding(dp(8), dp(3), dp(8), dp(3))
        }
        row.addView(pill, LinearLayout.LayoutParams(WRAP_CONTENT, WRAP_CONTENT).apply { marginEnd = dp(10) })

        val col = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL }
        col.addView(TextView(this).apply {
            text = title
            textSize = 13f
            typeface = tfMedium
            setTextColor(cText)
            maxLines = 1
            ellipsize = TextUtils.TruncateAt.END
        })
        col.addView(TextView(this).apply {
            text = subtitle
            textSize = 12f
            typeface = tfRegular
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
            textSize = 12f
            typeface = tfRegular
            setTextColor(cMuted)
            gravity = Gravity.CENTER
            setPadding(dp(8), dp(14), dp(8), dp(14))
        }

    private fun dialogBuilder(): AlertDialog.Builder =
        AlertDialog.Builder(this, if (isDark) R.style.Theme_QuickBeam_Dialog else R.style.Theme_QuickBeam_Dialog_Light)

    private fun refreshSettingsUpdateSlot() {
        val slot = settingsUpdateBtnSlot ?: return
        slot.removeAllViews()
        settingsUpdateBtn = null
        val info = availableUpdate ?: return
        val btn = makeActionButton(
            if (downloadingUpdate) str.updateDownloading(0) else str.updateAvailable(info.latestTag),
            iconRes = R.drawable.ic_download,
            success = true
        ) { startInAppUpdate() }.apply {
            isEnabled = !downloadingUpdate
        }
        settingsUpdateBtn = btn
        slot.addView(btn, LinearLayout.LayoutParams(MATCH_PARENT, dp(44)).apply { bottomMargin = dp(8) })
    }

    private fun checkForUpdates(force: Boolean = false, showUpToDate: Boolean = false) {
        val now = System.currentTimeMillis()
        if (!force && now - lastUpdateCheckMs < 15 * 60 * 1000L) return
        if (isCheckingUpdates) return
        isCheckingUpdates = true
        lastUpdateCheckMs = now
        if (showUpToDate) {
            runOnUiThread {
                settingsCheckBtn?.isEnabled = false
                setActionButtonLabel(settingsCheckBtn, str.checkingUpdates)
                settingsUpdateStatusView?.text = ""
                settingsUpdateStatusView?.visibility = View.GONE
                updateStatusIsError = false
            }
        }
        bg.execute {
            val info = UpdateChecker.check(applicationContext)
            runOnUiThread {
                isCheckingUpdates = false
                settingsCheckBtn?.isEnabled = true
                setActionButtonLabel(settingsCheckBtn, str.checkUpdates)
                if (info != null) {
                    availableUpdate = info
                    updateStatusText = ""
                    updateStatusIsError = false
                    settingsBadgeView?.visibility = View.VISIBLE
                    if (showingSettings) {
                        refreshSettingsUpdateSlot()
                    }
                    settingsUpdateStatusView?.text = ""
                    settingsUpdateStatusView?.visibility = View.GONE
                } else if (showUpToDate) {
                    updateStatusText = str.upToDate(UpdateChecker.getCurrentVersion(this@MainActivity))
                    updateStatusIsError = false
                    settingsUpdateStatusView?.setTextColor(cSuccess)
                    settingsUpdateStatusView?.text = updateStatusText
                    settingsUpdateStatusView?.visibility = View.VISIBLE
                }
            }
        }
    }

    private fun startInAppUpdate() {
        val info = availableUpdate ?: return
        if (downloadingUpdate) return
        if (!info.downloadUrl.endsWith(".apk", ignoreCase = true)) {
            startActivity(Intent(Intent.ACTION_VIEW, Uri.parse(info.downloadUrl)))
            return
        }
        downloadingUpdate = true
        settingsUpdateBtn?.isEnabled = false
        setActionButtonLabel(settingsUpdateBtn, str.updateDownloading(0))
        bg.execute {
            try {
                val apk = UpdateChecker.downloadApk(applicationContext, info) { pct ->
                    runOnUiThread { setActionButtonLabel(settingsUpdateBtn, str.updateDownloading(pct)) }
                }
                runOnUiThread {
                    downloadingUpdate = false
                    settingsUpdateBtn?.isEnabled = true
                    setActionButtonLabel(settingsUpdateBtn, str.updateAvailable(info.latestTag))
                    if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O && !packageManager.canRequestPackageInstalls()) {
                        updateStatusText = str.updateInstallPerm
                        updateStatusIsError = true
                        settingsUpdateStatusView?.setTextColor(cDangerText)
                        settingsUpdateStatusView?.text = updateStatusText
                        settingsUpdateStatusView?.visibility = View.VISIBLE
                        toast(str.updateInstallPerm)
                    }
                    UpdateChecker.installApk(this@MainActivity, apk)
                }
            } catch (e: Exception) {
                runOnUiThread {
                    downloadingUpdate = false
                    settingsUpdateBtn?.isEnabled = true
                    setActionButtonLabel(settingsUpdateBtn, str.updateAvailable(info.latestTag))
                    updateStatusText = str.errorPrefix(e.message)
                    updateStatusIsError = true
                    settingsUpdateStatusView?.setTextColor(cDangerText)
                    settingsUpdateStatusView?.text = updateStatusText
                    settingsUpdateStatusView?.visibility = View.VISIBLE
                    toast(str.errorPrefix(e.message))
                }
            }
        }
    }

    private fun hookEngine() {
        val engine = TransferService.engineInstance ?: return
        engine.onPeersChanged = { runOnUiThread { refreshLists() } }
        engine.onPaired = {
            runOnUiThread {
                pinText.text = str.pinInactive
                pinText.setTextColor(cMuted)
                pinCard.background = roundedBg(cSurfaceAlt, cBorder, 12)
                refreshLists()
            }
        }
        engine.onLog = { msg -> runOnUiThread { toast(msg) } }
        engine.onFileReceivedUi = { runOnUiThread { refreshLists() } }
        refreshLists()
        if (pendingShareUris.isNotEmpty()) showSendPicker(pendingShareUris)
    }

    private fun refreshLists() {
        if (showingSettings) return
        val engine = TransferService.engineInstance ?: return
        val ips = engine.getLocalIps().joinToString("  •  ").ifBlank { str.noNetwork }
        ipText.text = str.ipLine(ips, Protocol.TRANSFER_PORT)

        when {
            engine.store.relayUrl.isBlank() -> {
                relayText.text = str.relayOff
                relayText.setTextColor(cMuted)
            }
            engine.relayConnected -> {
                relayText.text = str.relayOn
                relayText.setTextColor(cSuccess)
            }
            else -> {
                relayText.text = str.relayReconnecting
                relayText.setTextColor(cWarning)
            }
        }

        val recent = engine.getRecentFiles()
        if (recent.isEmpty()) {
            receivedCard.visibility = View.GONE
        } else {
            receivedCard.visibility = View.VISIBLE
            receivedContainer.removeAllViews()
            recent.forEach { rf ->
                val row = makePeerRow(
                    badge = str.openFile.uppercase(),
                    badgeColor = cSuccess,
                    title = rf.fileName,
                    subtitle = "${rf.peerName}  •  ${formatBytes(rf.size)}",
                    onClick = { openReceivedFile(rf) }
                )
                receivedContainer.addView(row, LinearLayout.LayoutParams(MATCH_PARENT, WRAP_CONTENT).apply { bottomMargin = dp(6) })
            }
            disableClipping(receivedCard)
        }

        discoveredContainer.removeAllViews()
        val disc = engine.getDiscoveredPeers()
        if (disc.isEmpty()) {
            discoveredContainer.addView(makeEmptyHint(str.emptyDiscovered))
        } else {
            disc.forEach { p ->
                val row = makePeerRow(
                    badge = if (p.viaRelay) "RELAY" else "LAN",
                    badgeColor = if (p.viaRelay) cCyan else cSuccess,
                    title = "${p.name} (${p.platform})",
                    subtitle = if (p.viaRelay) str.relayOnline else p.endpointLabel,
                    onClick = {
                        if (p.viaRelay) toast(str.pairRelayHint)
                        else promptPinAndPair(p.address, p.port)
                    }
                )
                discoveredContainer.addView(row, LinearLayout.LayoutParams(MATCH_PARENT, WRAP_CONTENT).apply { bottomMargin = dp(6) })
            }
        }

        pairedContainer.removeAllViews()
        val paired = engine.store.getPeers()
        if (paired.isEmpty()) {
            pairedContainer.addView(makeEmptyHint(str.emptyPaired))
        } else {
            paired.forEach { peer ->
                val row = makePeerRow(
                    badge = peer.platform.uppercase().ifBlank { "DEV" },
                    badgeColor = cCyan,
                    title = peer.name,
                    subtitle = peer.lastAddress?.let { str.lastIp(it, peer.lastPort) } ?: str.waitingConnection,
                    onClick = {
                        if (pendingShareUris.isNotEmpty()) {
                            sendUrisToPeer(peer, pendingShareUris)
                            pendingShareUris = emptyList()
                        } else {
                            pickFiles.launch(arrayOf("*/*"))
                        }
                    },
                    onLongClick = {
                        dialogBuilder()
                            .setTitle(str.removeTitle)
                            .setMessage(peer.name)
                            .setPositiveButton(str.remove) { _, _ ->
                                TransferService.engineInstance?.store?.removePeer(peer.id)
                                refreshLists()
                            }
                            .setNegativeButton(str.cancel, null)
                            .show()
                    }
                )
                pairedContainer.addView(row, LinearLayout.LayoutParams(MATCH_PARENT, WRAP_CONTENT).apply { bottomMargin = dp(6) })
            }
        }
        disableClipping(discoveredContainer)
        disableClipping(pairedContainer)
    }

    private fun openReceivedFile(rf: ReceivedFile) {
        try {
            val intent = Intent(Intent.ACTION_VIEW).apply {
                setDataAndType(Uri.parse(rf.uriString), rf.mimeType.ifBlank { "*/*" })
                addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION or Intent.FLAG_ACTIVITY_NEW_TASK)
            }
            startActivity(intent)
        } catch (_: Exception) {
            toast(str.cannotOpenFile)
        }
    }

    private fun openDownloadsFolder() {
        try {
            startActivity(Intent(DownloadManager.ACTION_VIEW_DOWNLOADS).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK))
            return
        } catch (_: Exception) {}
        try {
            val uri = Uri.parse("content://com.android.externalstorage.documents/document/primary%3ADownload%2FQuickBeam")
            val intent = Intent(Intent.ACTION_VIEW).apply {
                setDataAndType(uri, "vnd.android.document/directory")
                addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)
            }
            startActivity(intent)
        } catch (_: Exception) {
            toast(str.cannotOpenFolder)
        }
    }

    private fun formatBytes(bytes: Long): String = when {
        bytes < 1024 -> "$bytes B"
        bytes < 1024 * 1024 -> String.format("%.1f KB", bytes / 1024.0)
        bytes < 1024L * 1024L * 1024L -> String.format("%.1f MB", bytes / (1024.0 * 1024.0))
        else -> String.format("%.2f GB", bytes / (1024.0 * 1024.0 * 1024.0))
    }

    private fun manualRefresh() {
        val engine = TransferService.engineInstance
        if (engine == null) {
            toast(str.serviceStarting)
            return
        }
        toast(str.refreshing)
        checkForUpdates(force = true)
        engine.refreshNow { found, paired ->
            runOnUiThread {
                refreshLists()
                toast(str.refreshed(found, paired))
            }
        }
    }

    private fun exitAppCompletely() {
        try { stopService(Intent(this, TransferService::class.java)) } catch (_: Exception) {}
        finishAndRemoveTask()
        android.os.Process.killProcess(android.os.Process.myPid())
    }

    private fun showNewPin() {
        val engine = TransferService.engineInstance ?: return
        val pin = engine.startPairing()
        pinText.text = str.pinActive(pin)
        pinText.setTextColor(cCyan)
        pinCard.background = roundedBg(cConsoleBg, cCyan, 12, strokeDp = 2)
    }

    private fun styledEditText(hintText: String, initial: String = "", inputTypeVal: Int = InputType.TYPE_CLASS_TEXT): EditText =
        EditText(this).apply {
            hint = hintText
            setText(initial)
            inputType = inputTypeVal
            setTextColor(cText)
            setHintTextColor(cMuted)
            background = focusableBg(cSurfaceAlt, cBorder, cSurfaceAlt, cPrimary, radiusDp = 12)
            setPadding(dp(12), dp(10), dp(12), dp(10))
        }

    private fun promptPairManual() {
        val wrap = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(dp(20), dp(12), dp(20), dp(4))
        }
        val input = styledEditText("192.168.1.10:45679")
        wrap.addView(input)

        dialogBuilder()
            .setTitle(str.pairIpTitle)
            .setView(wrap)
            .setPositiveButton(str.next) { _, _ ->
                val raw = input.text.toString().trim()
                if (raw.isEmpty()) return@setPositiveButton
                val parts = raw.split(":")
                val host = parts[0].trim()
                val port = parts.getOrNull(1)?.toIntOrNull() ?: Protocol.TRANSFER_PORT
                promptPinAndPair(host, port)
            }
            .setNegativeButton(str.cancel, null)
            .show()
    }

    private fun promptPinAndPair(host: String, port: Int) {
        val wrap = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(dp(20), dp(12), dp(20), dp(4))
        }
        val input = styledEditText(str.pinHint, "", InputType.TYPE_CLASS_NUMBER).apply {
            gravity = Gravity.CENTER
            textSize = 18f
        }
        wrap.addView(input)

        dialogBuilder()
            .setTitle(str.pinFrom(host))
            .setView(wrap)
            .setPositiveButton(str.pair) { _, _ ->
                val pin = input.text.toString().trim()
                if (pin.length != 6) {
                    toast(str.pinMustBe6)
                    return@setPositiveButton
                }
                bg.execute {
                    try {
                        val peer = TransferService.engineInstance?.pairWith(host, port, pin)
                        runOnUiThread {
                            toast(str.pairedOk(peer?.name ?: host))
                            refreshLists()
                        }
                    } catch (e: Exception) {
                        runOnUiThread { toast(str.errorPrefix(e.message)) }
                    }
                }
            }
            .setNegativeButton(str.cancel, null)
            .show()
    }

    private fun showSettingsDialog() {
        val engine = TransferService.engineInstance
        draftName = engine?.store?.deviceName ?: store.deviceName
        draftRelay = engine?.store?.relayUrl ?: store.relayUrl
        draftLang = store.language
        draftTheme = store.theme
        showingSettings = true
        buildSettingsOverlay()
    }

    private fun dismissSettingsOverlay() {
        showingSettings = false
        settingsDialog?.dismiss()
        settingsDialog = null
        refreshLists()
    }

    private fun buildSettingsOverlay() {
        val existing = settingsDialog
        val dialog = existing ?: Dialog(this, android.R.style.Theme_NoTitleBar).apply {
            setOnDismissListener {
                showingSettings = false
                settingsDialog = null
                settingsUpdateBtnSlot = null
                settingsUpdateBtn = null
                settingsUpdateStatusView = null
                settingsCheckBtn = null
            }
            window?.apply {
                setLayout(MATCH_PARENT, MATCH_PARENT)
                setBackgroundDrawable(android.graphics.drawable.ColorDrawable(cBg))
                statusBarColor = cBg
                navigationBarColor = cBg
                val insets = WindowInsetsControllerCompat(this, decorView)
                insets.isAppearanceLightStatusBars = !isDark
                insets.isAppearanceLightNavigationBars = !isDark
            }
        }
        settingsDialog = dialog
        dialog.window?.apply {
            statusBarColor = cBg
            navigationBarColor = cBg
            setBackgroundDrawable(android.graphics.drawable.ColorDrawable(cBg))
            val insets = WindowInsetsControllerCompat(this, decorView)
            insets.isAppearanceLightStatusBars = !isDark
            insets.isAppearanceLightNavigationBars = !isDark
        }
        val content = buildSettingsView()
        dialog.setContentView(content)
        dialog.window?.setLayout(MATCH_PARENT, MATCH_PARENT)
        if (!dialog.isShowing) dialog.show()
    }

    private fun buildSettingsView(): View {
        val wide = isLandscapeOrWide()
        val scroll = ScrollView(this).apply {
            setBackgroundColor(cBg)
            isFillViewport = true
        }
        val root = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setBackgroundColor(cBg)
            val padH = if (wide) dp(28) else dp(16)
            setPadding(padH, dp(14), padH, dp(20))
        }

        // Header matching QbSettingsHeader 1:1
        val header = LinearLayout(this).apply {
            orientation = LinearLayout.HORIZONTAL
            gravity = Gravity.CENTER_VERTICAL
            setPadding(0, 0, 0, dp(16))
        }
        val backBtn = makeIconButton(R.drawable.ic_arrow_back, str.back, danger = false) {
            dismissSettingsOverlay()
        }
        header.addView(backBtn, LinearLayout.LayoutParams(dp(40), dp(40)).apply { marginEnd = dp(12) })
        header.addView(TextView(this).apply {
            text = str.settingsTitle
            textSize = 18f
            typeface = tfMedium
            setTextColor(cText)
        }, LinearLayout.LayoutParams(0, WRAP_CONTENT, 1f).apply { marginEnd = dp(8) })
        header.addView(makeIconButton(R.drawable.ic_power, str.exit, danger = true) {
            dismissSettingsOverlay()
            exitAppCompletely()
        }, LinearLayout.LayoutParams(dp(40), dp(40)))
        root.addView(header)

        // Card 1: Network & Device
        val netCard = makeSectionCard(str.sectionGeneral, "", iconRes = R.drawable.ic_wifi)
        val nameInput = styledEditText(str.settingName, draftName).apply { textSize = 13f; typeface = tfRegular }
        val relayInput = styledEditText(str.settingRelayHint, draftRelay).apply { textSize = 13f; typeface = tfRegular }
        netCard.addView(TextView(this).apply { text = str.settingName; textSize = 13f; typeface = tfMedium; setTextColor(cMuted); setPadding(0, 0, 0, dp(6)) })
        netCard.addView(nameInput, LinearLayout.LayoutParams(MATCH_PARENT, WRAP_CONTENT).apply { bottomMargin = dp(10) })
        netCard.addView(TextView(this).apply { text = str.settingRelay; textSize = 13f; typeface = tfMedium; setTextColor(cMuted); setPadding(0, 0, 0, dp(6)) })
        netCard.addView(relayInput, LinearLayout.LayoutParams(MATCH_PARENT, WRAP_CONTENT).apply { bottomMargin = dp(12) })
        val saveBtn = makeActionButton(str.save, iconRes = R.drawable.ic_check, primary = true) {
            val engine = TransferService.engineInstance
            draftName = nameInput.text.toString()
            draftRelay = relayInput.text.toString()
            engine?.store?.deviceName = draftName
            engine?.store?.relayUrl = draftRelay
            store.deviceName = draftName
            store.relayUrl = draftRelay
            engine?.restartRelay()
            refreshLists()
            toast(str.saved)
        }
        netCard.addView(saveBtn, LinearLayout.LayoutParams(MATCH_PARENT, dp(44)))
        root.addView(netCard, LinearLayout.LayoutParams(MATCH_PARENT, WRAP_CONTENT).apply { bottomMargin = dp(12) })

        // Card 2: Appearance & Language (instant apply, exact match to TV Cast & TV Keyboard!)
        val appCard = makeSectionCard(str.sectionAppearance, "", iconRes = R.drawable.ic_palette)
        appCard.addView(TextView(this).apply { text = str.settingLang; textSize = 13f; typeface = tfMedium; setTextColor(cMuted); setPadding(0, 0, 0, dp(8)) })
        val langRow = LinearLayout(this).apply { orientation = LinearLayout.HORIZONTAL }
        listOf("system" to str.optSystem, "en" to "English", "ru" to "Русский").forEachIndexed { idx, (code, label) ->
            val b = makePillButton(label, selected = draftLang.equals(code, ignoreCase = true)) {
                draftName = nameInput.text.toString()
                draftRelay = relayInput.text.toString()
                draftLang = code
                store.language = code
                applyThemeAndLang()
                buildUi()
                buildSettingsOverlay()
            }
            langRow.addView(b, LinearLayout.LayoutParams(0, dp(40), 1f).apply {
                if (idx > 0) marginStart = dp(4)
                if (idx < 2) marginEnd = dp(4)
            })
        }
        appCard.addView(langRow, LinearLayout.LayoutParams(MATCH_PARENT, WRAP_CONTENT).apply { bottomMargin = dp(12) })

        appCard.addView(TextView(this).apply { text = str.settingTheme; textSize = 13f; typeface = tfMedium; setTextColor(cMuted); setPadding(0, 0, 0, dp(8)) })
        val themeRow = LinearLayout(this).apply { orientation = LinearLayout.HORIZONTAL }
        listOf("system" to str.optThemeSystem, "light" to str.optLight, "dark" to str.optDark).forEachIndexed { idx, (code, label) ->
            val b = makePillButton(label, selected = draftTheme.equals(code, ignoreCase = true)) {
                draftName = nameInput.text.toString()
                draftRelay = relayInput.text.toString()
                draftTheme = code
                store.theme = code
                applyThemeAndLang()
                buildUi()
                buildSettingsOverlay()
            }
            themeRow.addView(b, LinearLayout.LayoutParams(0, dp(40), 1f).apply {
                if (idx > 0) marginStart = dp(4)
                if (idx < 2) marginEnd = dp(4)
            })
        }
        appCard.addView(themeRow)
        root.addView(appCard, LinearLayout.LayoutParams(MATCH_PARENT, WRAP_CONTENT).apply { bottomMargin = dp(12) })

        // Card 3: Updates & About
        val curVer = UpdateChecker.getCurrentVersion(this)
        val updCard = makeSectionCard(str.sectionUpdates, str.versionLabel(curVer), iconRes = R.drawable.ic_system_update)
        val btnSlot = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL }
        settingsUpdateBtnSlot = btnSlot
        updCard.addView(btnSlot, LinearLayout.LayoutParams(MATCH_PARENT, WRAP_CONTENT))
        refreshSettingsUpdateSlot()
        val checkBtn = makeActionButton(
            if (isCheckingUpdates) str.checkingUpdates else str.checkUpdates,
            iconRes = R.drawable.ic_refresh,
            primary = false
        ) {
            checkForUpdates(force = true, showUpToDate = true)
        }.apply {
            isEnabled = !isCheckingUpdates
        }
        settingsCheckBtn = checkBtn
        updCard.addView(checkBtn, LinearLayout.LayoutParams(MATCH_PARENT, dp(44)))
        val statusTv = TextView(this).apply {
            text = updateStatusText
            textSize = 12f
            typeface = tfRegular
            setTextColor(if (updateStatusIsError) cDangerText else cSuccess)
            setPadding(0, dp(8), 0, 0)
            visibility = if (updateStatusText.isNotEmpty()) View.VISIBLE else View.GONE
        }
        settingsUpdateStatusView = statusTv
        updCard.addView(statusTv)
        root.addView(updCard, LinearLayout.LayoutParams(MATCH_PARENT, WRAP_CONTENT))

        scroll.addView(root)
        disableClipping(scroll)
        if (wide) backBtn.post { backBtn.requestFocus() }
        return scroll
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
            toast(str.pairFirst)
            return
        }
        val names = peers.map { "${it.name} (${it.platform})" }.toTypedArray()
        dialogBuilder()
            .setTitle(str.sendToTitle(uris.size))
            .setItems(names) { _, which ->
                sendUrisToPeer(peers[which], uris)
                pendingShareUris = emptyList()
            }
            .setNegativeButton(str.cancel, null)
            .show()
    }

    private fun sendUrisToPeer(peer: PairedPeer, uris: List<Uri>) {
        val engine = TransferService.engineInstance ?: return
        val disc = engine.getDiscoveredPeers().firstOrNull { it.id.equals(peer.id, ignoreCase = true) }
        val useRelay = (disc == null || disc.viaRelay) && engine.relayConnected
        val host = disc?.takeIf { !it.viaRelay }?.address ?: peer.lastAddress
        val port = disc?.takeIf { !it.viaRelay }?.port ?: peer.lastPort

        toast(str.sendingProgress(uris.size, peer.name))
        bg.execute {
            try {
                for (uri in uris) {
                    if (useRelay) engine.sendUriViaRelay(peer, uri)
                    else if (!host.isNullOrBlank()) engine.sendUriDirect(host, port, peer, uri)
                    else throw IllegalStateException(str.offlineError)
                }
                runOnUiThread { toast(str.sentDone(uris.size)) }
            } catch (e: Exception) {
                runOnUiThread {
                    dialogBuilder()
                        .setTitle(str.sendErrorTitle)
                        .setMessage(e.message ?: e.javaClass.simpleName)
                        .setPositiveButton("OK", null)
                        .show()
                }
            }
        }
    }

    private fun toast(msg: String) = Toast.makeText(this, msg, Toast.LENGTH_SHORT).show()
}
