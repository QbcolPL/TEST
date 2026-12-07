package com.fieldtakhub.hub.ui.screens

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.filled.Phone
import androidx.compose.material.icons.filled.Refresh
import androidx.compose.material.icons.filled.Shield
import androidx.compose.material.icons.filled.Sms
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.fieldtakhub.hub.BuildConfig
import com.fieldtakhub.hub.HubState
import com.fieldtakhub.hub.HubViewModel
import com.fieldtakhub.hub.core.Atak
import com.fieldtakhub.hub.core.Callsign
import com.fieldtakhub.hub.core.MeshChannel
import com.fieldtakhub.hub.core.Codec
import com.fieldtakhub.hub.core.OpordChannel
import com.fieldtakhub.hub.core.SarnegRules
import com.fieldtakhub.hub.platform.Intents
import com.fieldtakhub.hub.ui.components.FrameLine
import com.fieldtakhub.hub.ui.components.HubHeader
import com.fieldtakhub.hub.ui.components.HubPanel
import com.fieldtakhub.hub.ui.components.KeyValue
import com.fieldtakhub.hub.ui.components.SecondaryButton
import com.fieldtakhub.hub.ui.components.SectionLabel
import com.fieldtakhub.hub.ui.theme.Hub
import java.time.LocalDate

@Composable
fun CheatSheetScreen(state: HubState, vm: HubViewModel) {
    val active = state.active?.pkg
    val source = state.opordSource
    val opord = source?.pkg?.opord
    // The day of today (before the event the first one), like the OPORD screen.
    val day = opord?.let { o -> o.days.getOrNull(o.dayIndexFor(LocalDate.now())) }
    Column(
        Modifier
            .fillMaxSize()
            .verticalScroll(rememberScrollState())
            .padding(horizontal = 16.dp, vertical = 12.dp)
    ) {
        HubHeader()
        SectionLabel("Ściąga taktyczna", Modifier.padding(top = 10.dp), color = Hub.Text)

        HubPanel {
            Text("Kontakt z organizatorem", color = Hub.Text, fontWeight = FontWeight.SemiBold)
            val phone = state.emergencyPhone
            if (phone.isNullOrBlank()) {
                Text("Paczka nie zawiera numeru organizatora.", color = Hub.Muted, fontSize = 13.sp)
            } else {
                Text(phone, color = Hub.Cyan, fontSize = 24.sp, fontWeight = FontWeight.Bold, modifier = Modifier.padding(vertical = 4.dp))
                Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                    SecondaryButton("Zadzwoń", Icons.Filled.Phone, Modifier.weight(1f)) { vm.startIntent(Intents.dial(phone)) }
                    SecondaryButton("SMS", Icons.Filled.Sms, Modifier.weight(1f)) { vm.startIntent(Intents.sms(phone, "")) }
                }
            }
        }

        Spacer(Modifier.height(10.dp))
        HubPanel {
            Text("Łączność" + (day?.let { " · " + it.chip } ?: ""), color = Hub.Text, fontWeight = FontWeight.SemiBold)
            // One list: the day's own table, else the side's channels (the same rule as the order).
            val sideChannels = if (source != null) sideChannelsFor(source, state) else active?.voiceChannels.orEmpty()
            val rows = day?.channelRows(sideChannels) ?: sideChannels.map { OpordChannel(it.role, it.band, it.frequency, it.tone) }
            for (c in rows) ChannelRow(c)
            val mesh = active?.mesh ?: source?.pkg?.mesh
            mesh?.let { m ->
                FrameLine(m.summaryLine(), color = Hub.TextDim)
                val psk = Codec.base64Decode(m.pskBase64) ?: m.channelUrl?.let { MeshChannel.decodeUrl(it)?.primary?.psk }
                if (psk != null) {
                    val print = if (m.keyFingerprint() == null) MeshChannel.keyFingerprint(psk)?.let { " · odcisk $it" }.orEmpty() else ""
                    Text("Klucz kanału: " + MeshChannel.describePsk(psk) + print, color = Hub.TextDim, fontSize = 12.sp)
                }
            }
            if (rows.isEmpty() && mesh == null) Text("Brak danych — zaimportuj paczkę.", color = Hub.Muted, fontSize = 13.sp)
        }

        if (opord != null) {
            Spacer(Modifier.height(10.dp))
            HubPanel {
                Text("Hasła i kryptonimy", color = Hub.Text, fontWeight = FontWeight.SemiBold)
                val codewords = day?.codewords ?: opord.codewords
                if (codewords.isNotEmpty()) Text("Słowa kodowe", color = Hub.TextDim, fontSize = 12.sp, modifier = Modifier.padding(top = 6.dp))
                for (c in codewords) CodewordRow(c)
                day?.let { d ->
                    if (d.challenge.isNotBlank()) KeyValue("Hasła rozpoznawcze", d.challenge)
                    if (d.sarneg.isNotBlank()) {
                        val key = SarnegRules.key(d.sarneg)
                        Text(
                            "Klucz SARNEG" + if (key.valid) "" else " — " + key.note,
                            color = if (key.valid) Hub.TextDim else Hub.Amber, fontSize = 12.sp, modifier = Modifier.padding(top = 6.dp)
                        )
                        SarnegGrid(key)
                    }
                    if (d.targetCodeNames.isNotBlank()) KeyValue("Kryptonimy obiektów", d.targetCodeNames)
                }
                if (codewords.isEmpty() && day?.challenge.isNullOrBlank() && day?.sarneg.isNullOrBlank() && day?.targetCodeNames.isNullOrBlank())
                    Text("Rozkaz nie ma haseł ani kryptonimów.", color = Hub.Muted, fontSize = 13.sp)
            }
        }

        Spacer(Modifier.height(10.dp))
        HubPanel {
            Text("Moje ustawienia", color = Hub.Text, fontWeight = FontWeight.SemiBold)
            KeyValue("Callsign (ATAK)", state.callsign.ifBlank { "—" })
            KeyValue("Meshtastic", if (state.callsign.isBlank()) "—" else "${Callsign.longName(state.callsign)} [${state.shortName}]", mono = true)
            active?.let { p ->
                KeyValue("Strona", listOf(p.faction, p.resolvedAtakTeam?.let { "zespół ATAK: ${Atak.teamLabel(it)}" }).filterNotNull().filter { it.isNotBlank() }.joinToString(" · ").ifBlank { "—" })
                p.server?.let { KeyValue("Serwer TAK", it.endpoint, mono = true) }
            }
        }

        Spacer(Modifier.height(10.dp))
        Row(horizontalArrangement = Arrangement.spacedBy(8.dp), modifier = Modifier.fillMaxWidth()) {
            SecondaryButton("Uprawnienia", Icons.Filled.Shield, Modifier.weight(1f)) { vm.showPermissions(true) }
            SecondaryButton("Odśwież status", Icons.Filled.Refresh, Modifier.weight(1f)) { vm.refreshStatus() }
        }
        Text(
            "Field TAK Hub ${BuildConfig.VERSION_NAME} · obsługuje paczki Buildera: v2 i v3.0 (z podpisem wydawcy), v2.4, QR offline, OPORD i „Rozkaz przez Wi-Fi”.",
            color = Hub.Muted, fontSize = 11.sp, modifier = Modifier.padding(top = 12.dp)
        )
        Spacer(Modifier.height(16.dp))
    }
}
