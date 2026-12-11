package com.gamebooster.android

import android.content.ActivityNotFoundException
import android.content.Context
import android.content.Intent
import android.net.Uri
import android.os.Build
import android.os.Bundle
import android.provider.Settings
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.compose.foundation.isSystemInDarkTheme
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.safeDrawingPadding
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.selection.selectable
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Card
import androidx.compose.material3.Checkbox
import androidx.compose.material3.ColorScheme
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.RadioButton
import androidx.compose.material3.Scaffold
import androidx.compose.material3.SnackbarHost
import androidx.compose.material3.SnackbarHostState
import androidx.compose.material3.Switch
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.material3.darkColorScheme
import androidx.compose.material3.dynamicDarkColorScheme
import androidx.compose.material3.dynamicLightColorScheme
import androidx.compose.material3.lightColorScheme
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import com.gamebooster.core.AnimationLevel
import com.gamebooster.core.DeviceSnapshot
import com.gamebooster.core.Finding
import com.gamebooster.core.FixAction
import com.gamebooster.core.HealthCheck
import com.gamebooster.core.RemoteModeOptions
import com.gamebooster.core.Severity

class MainActivity : ComponentActivity() {
    private var resumeTick by mutableIntStateOf(0)

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        setContent { AppTheme { MainScreen(resumeTick) } }
    }

    override fun onResume() {
        super.onResume()
        resumeTick++ // re-read state after returning from Settings or using the tile
    }
}

@Composable
private fun AppTheme(content: @Composable () -> Unit) {
    val ctx = LocalContext.current
    val dark = isSystemInDarkTheme()
    val scheme: ColorScheme = when {
        Build.VERSION.SDK_INT >= 31 && dark -> dynamicDarkColorScheme(ctx)
        Build.VERSION.SDK_INT >= 31 -> dynamicLightColorScheme(ctx)
        dark -> darkColorScheme()
        else -> lightColorScheme()
    }
    MaterialTheme(colorScheme = scheme, content = content)
}

@Composable
private fun MainScreen(resumeTick: Int) {
    val ctx = LocalContext.current
    var active by remember { mutableStateOf(RemoteMode.isActive(ctx)) }
    var options by remember { mutableStateOf(RemoteMode.loadOptions(ctx)) }
    var snapshot by remember { mutableStateOf<DeviceSnapshot?>(null) }
    var message by remember { mutableStateOf<String?>(null) }
    var showPcSetup by remember { mutableStateOf(false) }
    var refresh by remember { mutableIntStateOf(0) }
    val snackbar = remember { SnackbarHostState() }

    LaunchedEffect(resumeTick, refresh) {
        active = RemoteMode.isActive(ctx)
        snapshot = SnapshotCollector.collect(ctx)
    }
    LaunchedEffect(message) {
        message?.let { snackbar.showSnackbar(it); message = null }
    }

    Scaffold(snackbarHost = { SnackbarHost(snackbar) }) { inner ->
        Box(
            Modifier.fillMaxSize().padding(inner).safeDrawingPadding(),
            contentAlignment = Alignment.TopCenter,
        ) {
            Column(
                Modifier.widthIn(max = 760.dp).fillMaxWidth().verticalScroll(rememberScrollState()).padding(16.dp),
                verticalArrangement = Arrangement.spacedBy(16.dp),
            ) {
                Text("遠端加速器", style = MaterialTheme.typography.headlineMedium)

                ModeCard(active) { want ->
                    message = if (want) RemoteMode.describe(RemoteMode.start(ctx))
                    else RemoteMode.describe(RemoteMode.stop(ctx))
                    refresh++
                }

                snapshot?.let { s ->
                    OptionsCard(options, enabled = !active, snapshot = s) {
                        options = it
                        RemoteMode.saveOptions(ctx, it)
                    }
                    StatusCard(s)
                    HealthCard(HealthCheck.run(s)) { f ->
                        if (f.action == FixAction.SHOW_PC_SETUP) showPcSetup = true else openFix(ctx, f)
                    }
                }
                TipsCard { showPcSetup = true }
            }
        }
    }

    if (showPcSetup) PcSetupDialog { showPcSetup = false }
}

@Composable
private fun Section(title: String, content: @Composable () -> Unit) {
    Card(Modifier.fillMaxWidth()) {
        Column(Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
            Text(title, style = MaterialTheme.typography.titleMedium, fontWeight = FontWeight.Bold)
            content()
        }
    }
}

@Composable
private fun ModeCard(active: Boolean, onToggle: (Boolean) -> Unit) {
    Card(Modifier.fillMaxWidth()) {
        Row(Modifier.padding(20.dp), verticalAlignment = Alignment.CenterVertically) {
            Column(Modifier.weight(1f)) {
                Text("遠端模式", style = MaterialTheme.typography.titleLarge, fontWeight = FontWeight.Bold)
                Text(
                    if (active) "已開啟。用完請關閉，所有設定會自動還原。"
                    else "開啟後套用下方的調整，關閉時自動還原。也可以從通知列的「遠端模式」磚塊切換。",
                    style = MaterialTheme.typography.bodyMedium,
                )
            }
            Spacer(Modifier.widthIn(min = 16.dp))
            Switch(checked = active, onCheckedChange = onToggle)
        }
    }
}

@Composable
private fun OptionsCard(
    o: RemoteModeOptions,
    enabled: Boolean,
    snapshot: DeviceSnapshot,
    onChange: (RemoteModeOptions) -> Unit,
) {
    Section("調整項目" + if (enabled) "" else "（關閉遠端模式後才能修改）") {
        Text("系統動畫", fontWeight = FontWeight.Medium)
        Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            listOf(AnimationLevel.HALF to "加快 0.5x", AnimationLevel.OFF to "關閉動畫", AnimationLevel.UNCHANGED to "不調整")
                .forEach { (level, label) ->
                    Row(
                        Modifier.selectable(selected = o.animations == level, enabled = enabled) {
                            onChange(o.copy(animations = level))
                        },
                        verticalAlignment = Alignment.CenterVertically,
                    ) {
                        RadioButton(selected = o.animations == level, onClick = null, enabled = enabled)
                        Text(label, Modifier.padding(start = 4.dp, end = 8.dp))
                    }
                }
        }
        if (!snapshot.canWriteSecureSettings) Hint("需要先在電腦上執行 setup.bat")

        CheckRow("螢幕逾時延長為 30 分鐘（避免遠端時螢幕關閉）", o.extendScreenTimeout, enabled) {
            onChange(o.copy(extendScreenTimeout = it))
        }
        if (!snapshot.canWriteSystemSettings) Hint("需要允許「修改系統設定」，見下方健檢")

        CheckRow("開啟勿擾（擋掉通知彈出）", o.doNotDisturb, enabled) { onChange(o.copy(doNotDisturb = it)) }
        if (!snapshot.hasDndAccess) Hint("需要允許「勿擾權限」，見下方健檢")
    }
}

@Composable
private fun CheckRow(label: String, checked: Boolean, enabled: Boolean, onChange: (Boolean) -> Unit) {
    Row(verticalAlignment = Alignment.CenterVertically) {
        Checkbox(checked = checked, onCheckedChange = onChange, enabled = enabled)
        Text(label)
    }
}

@Composable
private fun Hint(text: String) {
    Text(text, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error)
}

@Composable
private fun StatusCard(s: DeviceSnapshot) {
    Section("目前狀態") {
        Text("可用記憶體：${gb(s.ramAvailableBytes)} / ${gb(s.ramTotalBytes)}")
        Text("剩餘儲存空間：${gb(s.storageFreeBytes)} / ${gb(s.storageTotalBytes)}")
        s.batteryTempC?.let { Text("電池溫度：${"%.1f".format(it)}°C") }
        Text(
            "Wi-Fi：" + when {
                s.wifi == null -> "未連線"
                s.wifi!!.frequencyMhz >= 4900 -> "5 GHz，訊號 ${s.wifi!!.rssiDbm} dBm"
                s.wifi!!.frequencyMhz > 0 -> "2.4 GHz，訊號 ${s.wifi!!.rssiDbm} dBm"
                else -> "已連線"
            }
        )
    }
}

private fun gb(bytes: Long) = "%.1f GB".format(bytes / 1073741824.0)

@Composable
private fun HealthCard(findings: List<Finding>, onFix: (Finding) -> Unit) {
    Section("健檢") {
        if (findings.isEmpty()) Text("一切正常")
        findings.forEach { f ->
            Column {
                Text(
                    (if (f.severity == Severity.WARNING) "⚠ " else "ℹ ") + f.title,
                    fontWeight = FontWeight.Medium,
                    color = if (f.severity == Severity.WARNING) MaterialTheme.colorScheme.error
                    else MaterialTheme.colorScheme.onSurface,
                )
                Text(f.detail, style = MaterialTheme.typography.bodyMedium)
                if (f.action != FixAction.NONE) {
                    TextButton(onClick = { onFix(f) }) {
                        Text(if (f.action == FixAction.SHOW_PC_SETUP) "查看步驟" else "前往設定")
                    }
                }
            }
        }
    }
}

@Composable
private fun TipsCard(onPcSetup: () -> Unit) {
    Section("遠端桌面小技巧") {
        Text("• 在遠端 App 裡把解析度設為 1920×1200 以下、畫質設為「平衡」或「速度優先」，老平板解碼會輕鬆很多。")
        Text("• 電腦和平板盡量都用 5 GHz Wi-Fi；電腦能接網路線更好。")
        Text("• 設定 → 電池 → 背景使用限制：確認遠端 App 不在「休眠中的 App」。")
        Text("• 用電腦端 setup.bat 停用用不到的三星內建 App，可長期釋放記憶體。")
        TextButton(onClick = onPcSetup) { Text("電腦端設定步驟") }
    }
}

@Composable
private fun PcSetupDialog(onDismiss: () -> Unit) {
    AlertDialog(
        onDismissRequest = onDismiss,
        confirmButton = { TextButton(onClick = onDismiss) { Text("知道了") } },
        title = { Text("電腦端一次性設定") },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(6.dp)) {
                Text("1. 平板：設定 → 關於平板 → 軟體資訊 → 連點「版本號碼」7 次。")
                Text("2. 平板：設定 → 開發人員選項 → 開啟「USB 偵錯」。")
                Text("3. 用 USB 線接上 Windows 電腦，在電腦上解壓縮 GameBooster-Android.zip，雙擊 setup.bat。")
                Text("4. 平板跳出「允許 USB 偵錯嗎？」時按「允許」，再依畫面指示操作。")
                Text("完成後可以關閉 USB 偵錯，授權會保留。")
            }
        },
    )
}

private fun openFix(ctx: Context, f: Finding) {
    val pkgUri = Uri.parse("package:" + (f.target ?: ctx.packageName))
    val intent = when (f.action) {
        FixAction.OPEN_WRITE_SETTINGS -> Intent(Settings.ACTION_MANAGE_WRITE_SETTINGS, pkgUri)
        FixAction.OPEN_DND_ACCESS -> Intent(Settings.ACTION_NOTIFICATION_POLICY_ACCESS_SETTINGS)
        FixAction.OPEN_STORAGE -> Intent(Settings.ACTION_INTERNAL_STORAGE_SETTINGS)
        FixAction.OPEN_WALLPAPER -> Intent.createChooser(Intent(Intent.ACTION_SET_WALLPAPER), "選擇桌布")
        FixAction.OPEN_BATTERY_SAVER -> Intent(Settings.ACTION_BATTERY_SAVER_SETTINGS)
        FixAction.OPEN_WIFI -> Intent(Settings.ACTION_WIFI_SETTINGS)
        FixAction.OPEN_APP_DETAILS -> Intent(Settings.ACTION_APPLICATION_DETAILS_SETTINGS, pkgUri)
        FixAction.NONE, FixAction.SHOW_PC_SETUP -> return
    }
    try {
        ctx.startActivity(intent)
    } catch (e: ActivityNotFoundException) {
        ctx.startActivity(Intent(Settings.ACTION_SETTINGS))
    }
}
