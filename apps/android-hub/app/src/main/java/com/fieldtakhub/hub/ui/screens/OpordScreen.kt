package com.fieldtakhub.hub.ui.screens

import android.graphics.BitmapFactory
import android.location.Location
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.Image
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.gestures.detectTransformGestures
import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.ExpandLess
import androidx.compose.material.icons.filled.ExpandMore
import androidx.compose.material.icons.filled.Map
import androidx.compose.material.icons.filled.Share
import androidx.compose.material3.Icon
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.DisposableEffect
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableFloatStateOf
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.draw.clipToBounds
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.ImageBitmap
import androidx.compose.ui.graphics.asImageBitmap
import androidx.compose.ui.graphics.graphicsLayer
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.res.vectorResource
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import com.fieldtakhub.hub.HubState
import com.fieldtakhub.hub.HubViewModel
import com.fieldtakhub.hub.R
import com.fieldtakhub.hub.core.MeshConfig
import com.fieldtakhub.hub.core.Mgrs
import com.fieldtakhub.hub.core.OpordBlock
import com.fieldtakhub.hub.core.OpordChannel
import com.fieldtakhub.hub.core.OpordCodeword
import com.fieldtakhub.hub.core.OpordColumns
import com.fieldtakhub.hub.core.OpordDay
import com.fieldtakhub.hub.core.OpordFrago
import com.fieldtakhub.hub.core.OpordFragoChange
import com.fieldtakhub.hub.core.OpordParser
import com.fieldtakhub.hub.core.SarnegKey
import com.fieldtakhub.hub.core.VoiceChannel
import com.fieldtakhub.hub.data.StoredPackage
import com.fieldtakhub.hub.platform.Intents
import com.fieldtakhub.hub.ui.components.Badge
import com.fieldtakhub.hub.ui.components.BracketTab
import com.fieldtakhub.hub.ui.components.FrameLine
import com.fieldtakhub.hub.ui.components.HubHeader
import com.fieldtakhub.hub.ui.components.HubPanel
import com.fieldtakhub.hub.ui.components.KeyValue
import com.fieldtakhub.hub.ui.components.SecondaryButton
import com.fieldtakhub.hub.ui.components.SectionLabel
import com.fieldtakhub.hub.ui.theme.Hub
import com.fieldtakhub.hub.ui.theme.Mono
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import java.time.LocalDate

@Composable
fun OpordScreen(state: HubState, vm: HubViewModel) {
    val source = state.opordSource
    val opord = source?.pkg?.opord
    Column(
        Modifier
            .fillMaxSize()
            .verticalScroll(rememberScrollState())
            .padding(horizontal = 16.dp, vertical = 12.dp)
    ) {
        HubHeader()
        Spacer(Modifier.height(14.dp))
        SosPanel(state, vm)
        if (source == null || opord == null || opord.days.isEmpty()) {
            Spacer(Modifier.height(14.dp))
            HubPanel {
                Text("Brak rozkazu OPORD", color = Hub.Text, fontWeight = FontWeight.Bold)
                Text(
                    "Zaimportuj paczkę strony z rozkazem albo zeskanuj kod z okna „Rozkaz przez Wi-Fi” w Builderze.",
                    color = Hub.TextDim, fontSize = 13.sp
                )
            }
            return@Column
        }
        SectionLabel("Rozkaz bojowy (OPORD)", color = Hub.Text)
        Text(
            listOf(opord.eventName, opord.operationNumber, opord.faction).filter { it.isNotBlank() }.joinToString(" · "),
            color = Hub.TextDim, fontSize = 13.sp
        )
        // FRAGO (Builder 2.2): the bar on top, a dot on the days with changes, the changed items marked in amber.
        val frago = opord.frago
        if (frago != null) FragoBanner(frago)
        // Opens on today's day (before the event: the first one), like the day bar in Builder.
        var selected by rememberSaveable(source.id) { mutableIntStateOf(opord.dayIndexFor(LocalDate.now())) }
        val mapIndex = opord.days.size
        val shown = selected.coerceIn(0, mapIndex)
        Row(
            Modifier.fillMaxWidth().horizontalScroll(rememberScrollState()).padding(vertical = 10.dp),
            horizontalArrangement = Arrangement.spacedBy(8.dp)
        ) {
            opord.days.forEachIndexed { i, d ->
                val changed = frago?.changesFor(d)?.isNotEmpty() == true
                BracketTab(if (changed) d.chip + " •" else d.chip, shown == i) { selected = i }
            }
            BracketTab("Mapa", shown == mapIndex) { selected = mapIndex }
        }
        if (shown < opord.days.size) {
            val day = opord.days[shown]
            DayView(day, opord.eventName, source, state, vm, frago?.changesFor(day).orEmpty())
        } else {
            MapView(source, opord.days, vm)
        }
        Spacer(Modifier.height(16.dp))
    }
}

@Composable
private fun SosPanel(state: HubState, vm: HubViewModel) {
    val context = LocalContext.current
    var tick by remember { mutableIntStateOf(0) }
    val granted = remember(tick) { HubPermissions.granted(context, HubPermissions.location) }
    val launcher = rememberLauncherForActivityResult(ActivityResultContracts.RequestMultiplePermissions()) { tick++ }
    DisposableEffect(granted) {
        if (granted) vm.location.start()
        onDispose { vm.location.stop() }
    }
    val location by vm.location.location.collectAsStateWithLifecycle()
    val phone = state.emergencyPhone
    val shape = RoundedCornerShape(12.dp)
    Column(
        Modifier
            .fillMaxWidth()
            .clip(shape)
            .background(Hub.RedPanel)
            .border(2.dp, Hub.Red, shape)
            .padding(14.dp)
    ) {
        Text("SOS MGRS ALARM", color = Hub.Red, fontSize = 26.sp, fontWeight = FontWeight.Bold, textAlign = TextAlign.Center, modifier = Modifier.fillMaxWidth())
        Spacer(Modifier.height(8.dp))
        Row(verticalAlignment = Alignment.CenterVertically) {
            Column(Modifier.weight(1f)) {
                val loc: Location? = location
                when {
                    !granted -> {
                        Text("Brak dostępu do lokalizacji", color = Hub.Text, fontSize = 14.sp)
                        Text(
                            "Nadaj", color = Hub.Cyan, fontSize = 14.sp, fontWeight = FontWeight.Bold,
                            modifier = Modifier.padding(top = 4.dp).clickable { launcher.launch(HubPermissions.location) }
                        )
                    }
                    loc == null -> Text(
                        if (vm.location.gpsEnabled) "Szukam pozycji GPS…" else "GPS wyłączony — włącz lokalizację",
                        color = Hub.Text, fontSize = 15.sp
                    )
                    !Mgrs.isSupported(loc.latitude, loc.longitude) -> Text(Mgrs.formatLatLon(loc.latitude, loc.longitude), color = Hub.Text, fontFamily = Mono)
                    else -> {
                        val mgrs = Mgrs.format(loc.latitude, loc.longitude)
                        Text("MGRS: " + mgrs.substringBefore(' '), color = Hub.Text, fontSize = 18.sp, fontFamily = Mono)
                        Text(mgrs.substringAfter(' '), color = Hub.Text, fontSize = 18.sp, fontFamily = Mono)
                        Text("±${loc.accuracy.toInt()} m", color = Hub.TextDim, fontSize = 12.sp)
                    }
                }
            }
            val enabled = !phone.isNullOrBlank()
            Row(
                Modifier
                    .clip(RoundedCornerShape(10.dp))
                    .background(if (enabled) Hub.Red else Hub.RedDeep)
                    .clickable(enabled = enabled) { vm.sendSos(location) }
                    .padding(horizontal = 12.dp, vertical = 12.dp),
                verticalAlignment = Alignment.CenterVertically
            ) {
                Icon(ImageVector.vectorResource(R.drawable.ic_sos_beacon_red), contentDescription = null, tint = Color.White, modifier = Modifier.size(28.dp))
                Spacer(Modifier.width(8.dp))
                Text("WYŚLIJ\nSMS SOS", color = Color.White, fontWeight = FontWeight.Bold, fontSize = 15.sp, lineHeight = 17.sp)
            }
        }
        Text(
            if (phone.isNullOrBlank()) "Paczka nie zawiera numeru organizatora." else "SMS do organizatora: $phone (wysyłasz go sam w aplikacji SMS).",
            color = Hub.TextDim, fontSize = 11.sp, modifier = Modifier.padding(top = 8.dp)
        )
    }
}

/** The side's channels: from the order's own package, else from the active package of the same side. */
internal fun sideChannelsFor(source: StoredPackage, state: HubState): List<VoiceChannel> {
    if (source.pkg.voiceChannels.isNotEmpty()) return source.pkg.voiceChannels
    val active = state.active?.pkg ?: return emptyList()
    val side = source.pkg.opord?.faction.orEmpty()
    return if (side.isBlank() || active.faction.equals(side, ignoreCase = true)) active.voiceChannels else emptyList()
}

/** The FRAGO bar (Builder 2.2): number and time, the organizer's sentence and the changes, four of them until opened. */
@Composable
private fun FragoBanner(frago: OpordFrago) {
    var all by rememberSaveable(frago.number, frago.issuedAt) { mutableStateOf(false) }
    val listed = if (all) frago.changes else frago.changes.take(4)
    Spacer(Modifier.height(10.dp))
    HubPanel(border = Hub.Amber) {
        Text(frago.title(LocalDate.now()), color = Hub.Amber, fontWeight = FontWeight.Bold, fontSize = 16.sp, letterSpacing = 0.6.sp)
        if (frago.summary.isNotBlank()) {
            Text(frago.summary, color = Hub.Text, fontSize = 14.sp, lineHeight = 20.sp, modifier = Modifier.padding(top = 4.dp))
        }
        if (frago.changes.isNotEmpty()) {
            Text(
                "Zmiany w rozkazie: ${frago.changes.size} · oznaczone na żółto",
                color = Hub.TextDim, fontSize = 12.sp, modifier = Modifier.padding(top = 6.dp)
            )
            for (c in listed) Text("• " + c.line, color = Hub.Text, fontSize = 13.sp, lineHeight = 18.sp, modifier = Modifier.padding(top = 2.dp))
            if (frago.changes.size > 4) {
                Text(
                    if (all) "Pokaż mniej" else "Pokaż wszystkie (${frago.changes.size})",
                    color = Hub.Cyan, fontSize = 13.sp, fontWeight = FontWeight.Bold,
                    modifier = Modifier.padding(top = 6.dp).clickable { all = !all }
                )
            }
        }
    }
}

@Composable
private fun DayView(
    day: OpordDay,
    eventName: String,
    source: StoredPackage,
    state: HubState,
    vm: HubViewModel,
    changes: List<OpordFragoChange> = emptyList()
) {
    val mesh: MeshConfig? = source.pkg.mesh ?: state.active?.pkg?.mesh
    val sideChannels = sideChannelsFor(source, state)
    val headerChanges = changes.filter { it.section == 0 }

    // Header of the printout: classification banner, order, day and date, HQ, DTG, area, maps.
    HubPanel(border = if (day.secret) Hub.Red else if (headerChanges.isNotEmpty()) Hub.Amber else Hub.Border) {
        Text(
            day.banner, color = if (day.secret) Hub.Red else Hub.TextDim, fontSize = 12.sp, fontWeight = FontWeight.Bold,
            letterSpacing = 1.sp, textAlign = TextAlign.Center, modifier = Modifier.fillMaxWidth()
        )
        Text(
            "OPORD " + eventName.ifBlank { "OPERACJA" } + if (day.operationNumber.isBlank()) "" else " — " + day.operationNumber,
            color = Hub.Text, fontWeight = FontWeight.Bold, fontSize = 17.sp, modifier = Modifier.padding(top = 6.dp)
        )
        Text(listOf(day.title, day.longDate).filter { it.isNotBlank() }.joinToString(" · "), color = Hub.Cyan, fontSize = 13.sp)
        val meta = listOfNotNull(
            day.issuingHq.ifBlank { null }?.let { "${OpordColumns.HQ}: $it" },
            day.dtg.ifBlank { null }?.let { "DTG: $it" }
        )
        if (meta.isNotEmpty()) Text(meta.joinToString("  ·  "), color = Hub.TextDim, fontSize = 12.sp, modifier = Modifier.padding(top = 4.dp))
        if (day.locationName.isNotBlank()) Text("${OpordColumns.AREA}: ${day.locationName}", color = Hub.TextDim, fontSize = 12.sp)
        if (day.mapReferences.isNotBlank()) Text("${OpordColumns.MAPS}: ${day.mapReferences}", color = Hub.TextDim, fontSize = 12.sp)
        for (c in headerChanges) {
            Text(
                "● " + c.item + if (c.hasValues) ": " + c.valueText else " — zmiana",
                color = Hub.Amber, fontSize = 12.sp, lineHeight = 16.sp, modifier = Modifier.padding(top = 4.dp)
            )
        }
    }

    if (day.metoc.isNotEmpty() || day.schedule.isNotBlank()) {
        Spacer(Modifier.height(8.dp))
        HubPanel {
            if (day.metoc.isNotEmpty()) {
                Text(OpordColumns.WEATHER.uppercase(), color = Hub.TextDim, fontSize = 12.sp, letterSpacing = 1.sp)
                for ((label, value) in day.metoc) KeyValue(label, value)
                if (day.metocSource.isNotBlank()) Text(day.metocSource, color = Hub.Muted, fontSize = 11.sp)
            }
            if (day.schedule.isNotBlank()) {
                Text(
                    OpordColumns.SCHEDULE.uppercase(), color = Hub.TextDim, fontSize = 12.sp, letterSpacing = 1.sp,
                    modifier = Modifier.padding(top = if (day.metoc.isEmpty()) 0.dp else 10.dp)
                )
                Text(day.schedule, color = Hub.Text, fontSize = 14.sp, lineHeight = 20.sp)
            }
        }
    }

    // Sections 1–5 and the annexes in Builder's order; mission and communications open first.
    Spacer(Modifier.height(10.dp))
    for (section in day.sections) {
        val index = OpordFrago.sectionIndex(section)
        val sectionChanges = changes.filter { it.section == index }
        var open by remember(day.title, day.dateIso, section.heading) {
            mutableStateOf(section.number == "2" || section.number == "4" || sectionChanges.isNotEmpty())
        }
        HubPanel(modifier = Modifier.padding(vertical = 4.dp), border = if (sectionChanges.isEmpty()) Hub.Border else Hub.Amber) {
            Row(Modifier.fillMaxWidth().clickable { open = !open }, verticalAlignment = Alignment.CenterVertically) {
                Text(section.heading, color = Hub.Text, fontWeight = FontWeight.SemiBold, letterSpacing = 0.6.sp, modifier = Modifier.weight(1f))
                if (sectionChanges.isNotEmpty()) {
                    Badge("ZMIANA", Hub.Amber)
                    Spacer(Modifier.width(6.dp))
                }
                Icon(if (open) Icons.Filled.ExpandLess else Icons.Filled.ExpandMore, contentDescription = null, tint = Hub.TextDim)
            }
            if (open) for (block in section.blocks) BlockView(block, day, sideChannels, mesh, sectionChanges.filter { it.item == block.label })
        }
    }
    if (source.pkg.opordHtmlEntry != null) {
        Spacer(Modifier.height(8.dp))
        SecondaryButton("Pełny rozkaz (dokument)", ImageVector.vectorResource(R.drawable.ic_nav_opord_active), Modifier.fillMaxWidth()) { vm.showDocument(true) }
    }
    Spacer(Modifier.height(8.dp))
    SecondaryButton("Udostępnij rozkaz", Icons.Filled.Share, Modifier.fillMaxWidth()) { vm.showOpordShare(true) }
}

/** Label of an item; an item changed by the FRAGO is amber with „ZMIANA” and, for short values, „old → new” below. */
@Composable
private fun BlockLabel(text: String, warn: Boolean = false, changes: List<OpordFragoChange> = emptyList()) {
    val changed = changes.isNotEmpty()
    Text(
        if (changed) "$text · ZMIANA" else text, color = if (warn || changed) Hub.Amber else Hub.Cyan, fontSize = 12.sp, fontWeight = FontWeight.SemiBold,
        modifier = Modifier.padding(top = 10.dp, bottom = 2.dp)
    )
    for (c in changes.filter { it.hasValues }) {
        Text(c.valueText, color = Hub.Amber, fontSize = 13.sp, fontFamily = Mono, modifier = Modifier.padding(bottom = 2.dp))
    }
}

@Composable
private fun BlockView(
    block: OpordBlock,
    day: OpordDay,
    sideChannels: List<VoiceChannel>,
    mesh: MeshConfig?,
    changes: List<OpordFragoChange> = emptyList()
) {
    when (block) {
        is OpordBlock.Para -> {
            BlockLabel(block.label, changes = changes)
            Text(block.value, color = Hub.Text, fontSize = 14.sp, lineHeight = 20.sp)
        }
        is OpordBlock.Task -> {
            BlockLabel(block.label, changes = changes)
            val shape = RoundedCornerShape(8.dp)
            Text(
                block.value, color = Hub.Text, fontSize = 16.sp, fontWeight = FontWeight.Bold, lineHeight = 22.sp,
                modifier = Modifier.fillMaxWidth().clip(shape).background(Hub.CyanSoft).border(1.5.dp, Hub.Cyan, shape).padding(10.dp)
            )
        }
        is OpordBlock.ChannelTable -> {
            BlockLabel(block.label, changes = changes)
            if (block.summary.isNotBlank()) Text(block.summary, color = Hub.TextDim, fontSize = 12.sp, lineHeight = 17.sp)
            val rows = day.channelRows(sideChannels)
            for (c in rows) ChannelRow(c)
            if (mesh != null) FrameLine(mesh.summaryLine(), color = Hub.TextDim)
            if (rows.isEmpty() && block.summary.isBlank() && mesh == null) Text("Brak kanałów w rozkazie i w paczce.", color = Hub.Muted, fontSize = 13.sp)
            if (day.channels.isNotEmpty()) Text("Własna tabela kanałów tego dnia.", color = Hub.Muted, fontSize = 11.sp)
        }
        is OpordBlock.CodewordTable -> {
            BlockLabel(block.label, changes = changes)
            for (c in block.rows) CodewordRow(c)
        }
        is OpordBlock.SarnegTable -> {
            BlockLabel(block.label + if (block.key.valid) "" else " — " + block.key.note, warn = !block.key.valid, changes = changes)
            SarnegGrid(block.key)
        }
        is OpordBlock.RosterTable -> {
            BlockLabel(block.label, changes = changes)
            for (r in block.rows) {
                Text(r.callsign.ifBlank { "—" }, color = Hub.Cyan, fontSize = 14.sp, fontWeight = FontWeight.Bold, modifier = Modifier.padding(top = 4.dp))
                val detail = listOf(r.role, r.gear).filter { it.isNotBlank() }.joinToString(" · ")
                if (detail.isNotBlank()) Text(detail, color = Hub.TextDim, fontSize = 13.sp)
            }
        }
        is OpordBlock.RoleTable -> {
            BlockLabel(block.label, changes = changes)
            for (r in block.rows) {
                Text(
                    r.name + if (r.dutyMode.isBlank()) "" else " · " + r.dutyMode,
                    color = Hub.Cyan, fontSize = 14.sp, fontWeight = FontWeight.Bold, modifier = Modifier.padding(top = 4.dp)
                )
                if (r.duties.isNotBlank()) Text(r.duties, color = Hub.Text, fontSize = 13.sp, lineHeight = 18.sp)
            }
        }
        is OpordBlock.MapAnnex -> {
            BlockLabel(block.label, changes = changes)
            if (block.title.isNotBlank()) Text(block.title, color = Hub.Text, fontWeight = FontWeight.SemiBold)
            if (block.notes.isNotBlank()) Text(block.notes, color = Hub.TextDim, fontSize = 13.sp)
            Text("Mapa jest w zakładce „Mapa”.", color = Hub.Muted, fontSize = 12.sp)
        }
    }
}

/** One radio channel: role and band, the frequency large, tone or code below. */
@Composable
internal fun ChannelRow(c: OpordChannel) {
    val shape = RoundedCornerShape(6.dp)
    Column(
        Modifier
            .fillMaxWidth()
            .padding(vertical = 3.dp)
            .clip(shape)
            .background(Hub.Background)
            .border(1.dp, Hub.Border, shape)
            .padding(horizontal = 10.dp, vertical = 7.dp)
    ) {
        Row(verticalAlignment = Alignment.CenterVertically) {
            Text(c.role.ifBlank { OpordColumns.CHANNEL_ROLE }, color = Hub.Text, fontWeight = FontWeight.Bold, fontSize = 14.sp, modifier = Modifier.weight(1f))
            if (c.band.isNotBlank()) Badge(c.band, Hub.Cyan)
        }
        Text(c.frequency.ifBlank { "—" }, color = Hub.Cyan, fontFamily = Mono, fontSize = 16.sp, fontWeight = FontWeight.Bold)
        if (c.tone.isNotBlank()) Text("${OpordColumns.TONE}: ${c.tone}", color = Hub.TextDim, fontSize = 12.sp)
    }
}

@Composable
internal fun CodewordRow(c: OpordCodeword) {
    Row(Modifier.fillMaxWidth().padding(top = 6.dp), verticalAlignment = Alignment.CenterVertically) {
        Text(c.word.ifBlank { "—" }, color = Hub.Text, fontFamily = Mono, fontWeight = FontWeight.Bold, fontSize = 15.sp, modifier = Modifier.weight(1f))
        val code = listOfNotNull(
            c.letter.ifBlank { null }?.let { "${OpordColumns.LETTER} $it" },
            c.digit.ifBlank { null }?.let { "${OpordColumns.DIGIT} $it" }
        ).joinToString(" · ")
        if (code.isNotBlank()) Text(code, color = Hub.Cyan, fontSize = 13.sp)
    }
    if (c.duress.isNotBlank()) Text("${OpordColumns.DURESS}: ${c.duress}", color = Hub.Red, fontSize = 13.sp)
}

/** Ten letters over the digits 0–9, like the SARNEG table of Builder's printout. */
@Composable
internal fun SarnegGrid(key: SarnegKey) {
    val shape = RoundedCornerShape(4.dp)
    Row(Modifier.fillMaxWidth().padding(top = 4.dp)) {
        key.letters.forEachIndexed { i, ch ->
            Column(
                Modifier
                    .weight(1f)
                    .padding(1.dp)
                    .clip(shape)
                    .background(Hub.Background)
                    .border(1.dp, Hub.Border, shape)
                    .padding(vertical = 4.dp),
                horizontalAlignment = Alignment.CenterHorizontally
            ) {
                Text(ch.toString(), color = if (key.valid) Hub.Cyan else Hub.Amber, fontFamily = Mono, fontWeight = FontWeight.Bold, fontSize = 15.sp)
                Text(i.toString(), color = Hub.TextDim, fontFamily = Mono, fontSize = 12.sp)
            }
        }
    }
}

@Composable
private fun MapView(source: StoredPackage, days: List<OpordDay>, vm: HubViewModel) {
    var images by remember(source.id) { mutableStateOf<List<ImageBitmap>?>(null) }
    LaunchedEffect(source.id) {
        images = withContext(Dispatchers.IO) {
            val html = vm.readOpordHtml() ?: return@withContext emptyList()
            OpordParser.extractImages(html).mapNotNull { decodeScaled(it, 2048) }
        }
    }
    val list = images
    when {
        list == null -> Text("Wczytywanie mapy…", color = Hub.TextDim)
        list.isEmpty() -> HubPanel {
            Text("Brak mapy w rozkazie", color = Hub.Text, fontWeight = FontWeight.SemiBold)
            Text(
                if (source.archive == null && source.pkg.opordHtmlEntry == null)
                    "Ten rozkaz trafił do telefonu bez dokumentu. Zeskanuj kod z okna „Rozkaz przez Wi-Fi” jeszcze raz — telefon pobierze też mapę."
                else
                    "Mapa pojawi się, gdy organizator dołączy Załącznik 3 w Builderze. Warstwy KMZ/KML z paczki możesz wysłać do ATAK poniżej.",
                color = Hub.TextDim, fontSize = 13.sp
            )
        }
        else -> for (img in list) ZoomableImage(img)
    }
    for (d in days.filter { it.annex3 && (it.annex3Title.isNotBlank() || it.mapNotes.isNotBlank()) }) {
        Spacer(Modifier.height(8.dp))
        HubPanel {
            Text("Załącznik 3. Mapa" + if (days.size > 1) " · " + d.chip else "", color = Hub.Cyan, fontSize = 12.sp, fontWeight = FontWeight.SemiBold)
            if (d.annex3Title.isNotBlank()) Text(d.annex3Title, color = Hub.Text, fontWeight = FontWeight.SemiBold)
            if (d.mapNotes.isNotBlank()) Text(d.mapNotes, color = Hub.TextDim, fontSize = 13.sp)
        }
    }
    val day = days.firstOrNull { it.lat != null && it.lon != null }
    if (day != null) {
        val lat = day.lat ?: 0.0
        val lon = day.lon ?: 0.0
        Spacer(Modifier.height(10.dp))
        HubPanel {
            Text(OpordColumns.AREA, color = Hub.TextDim, fontSize = 12.sp)
            Text(day.locationName.ifBlank { "Punkt zbiórki" }, color = Hub.Text, fontWeight = FontWeight.SemiBold)
            if (Mgrs.isSupported(lat, lon)) Text(Mgrs.format(lat, lon), color = Hub.Cyan, fontFamily = Mono)
            Text(Mgrs.formatLatLon(lat, lon), color = Hub.TextDim, fontFamily = Mono, fontSize = 12.sp)
            Spacer(Modifier.height(6.dp))
            SecondaryButton("Pokaż w mapach", Icons.Filled.Map) { vm.startIntent(Intents.geo(lat, lon, day.locationName.ifBlank { "Rejon" })) }
        }
    }
    val overlays = source.pkg.overlays
    if (overlays.isNotEmpty()) {
        Spacer(Modifier.height(10.dp))
        HubPanel {
            Text("Warstwy mapy w paczce", color = Hub.Text, fontWeight = FontWeight.SemiBold)
            Text("ATAK zapyta o import — zatwierdź „Tak”. Gdy dopiero się uruchamiał, wyślij jeszcze raz po wczytaniu mapy.", color = Hub.TextDim, fontSize = 12.sp)
            for (o in overlays) {
                Row(Modifier.fillMaxWidth().padding(top = 6.dp), verticalAlignment = Alignment.CenterVertically) {
                    Text(o.substringAfterLast('/'), color = Hub.Text, fontSize = 14.sp, modifier = Modifier.weight(1f))
                    SecondaryButton("Do ATAK", ImageVector.vectorResource(R.drawable.ic_inject_sync_cyan)) { vm.injectAtakFile(o, source.id) }
                }
            }
        }
    }
}

@Composable
private fun ZoomableImage(image: ImageBitmap) {
    var scale by remember { mutableFloatStateOf(1f) }
    var offset by remember { mutableStateOf(Offset.Zero) }
    Image(
        bitmap = image,
        contentDescription = "Mapa",
        contentScale = ContentScale.FillWidth,
        modifier = Modifier
            .fillMaxWidth()
            .heightIn(max = 520.dp)
            .padding(vertical = 4.dp)
            .clip(RoundedCornerShape(8.dp))
            .border(1.dp, Hub.BorderStrong, RoundedCornerShape(8.dp))
            .clipToBounds()
            .pointerInput(Unit) {
                detectTransformGestures { _, pan, zoom, _ ->
                    scale = (scale * zoom).coerceIn(1f, 6f)
                    offset = if (scale == 1f) Offset.Zero else offset + pan
                }
            }
            .graphicsLayer {
                scaleX = scale
                scaleY = scale
                translationX = offset.x
                translationY = offset.y
            }
    )
}

private fun decodeScaled(bytes: ByteArray, maxSide: Int): ImageBitmap? {
    val bounds = BitmapFactory.Options().apply { inJustDecodeBounds = true }
    BitmapFactory.decodeByteArray(bytes, 0, bytes.size, bounds)
    if (bounds.outWidth <= 0 || bounds.outHeight <= 0) return null
    var sample = 1
    while (maxOf(bounds.outWidth, bounds.outHeight) / sample > maxSide) sample *= 2
    val opts = BitmapFactory.Options().apply { inSampleSize = sample }
    return BitmapFactory.decodeByteArray(bytes, 0, bytes.size, opts)?.asImageBitmap()
}
