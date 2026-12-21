# Format paczki `.ftak`

Paczka `.ftak` to archiwum ZIP. Builder (moduł „Generator paczek”) tworzy jedną paczkę na każdą stronę konfliktu:
`out\<STRONA>\<WYDARZENIE>_<STRONA>.ftak`. Aplikacja Field TAK Hub na telefonie (`apps/android-hub`) czyta ją z pliku,
z linku albo z kodu QR i od etapu 4 sprawdza podpis organizatora.

Kod: zapis paczki — `CleanFactionPackageEngine.WriteSingleAuditedFactionFtakArchive` (`Services/BuilderUiSimplifier.cs`)
i `FtakArchiveWriter` (`Services/PackageSigning.cs`); odczyt w telefonie — `FtakParser` (`core/FtakReader.kt`).

## Zawartość paczki strony (v3.0)

Pliki w kolejności zapisu:

| Plik w paczce | Co zawiera |
|---|---|
| `config.json` | ustawienia strony — opis niżej |
| `manifest.json` | to samo co `config.json` |
| `opord.html` | rozkaz strony do druku i do podglądu w telefonie |
| `opord.json` | rozkaz strony (dni, kanały, hasła) — z niego telefon buduje zakładkę OPORD |
| pliki z folderu `source` | z tą samą ścieżką co w `source`, np. `apk/ATAK-CIV-5.6.0.apk`, `maps/teren.mbtiles`, `factions/blufor/strefa.kml` |
| `META-INF/checksums.sha256`<br>`META-INF/signature.ed25519`<br>`META-INF/publisher.pub` | podpis organizatora — opis niżej |

Z folderu `source` do paczki trafiają tylko pliki `.apk`, `.zip`, `.mbtiles`, `.sqlite`, `.kmz`, `.kml`, `.gpx`, `.p12`,
`.pref` i `.html` (lista `PackageStatusSpec.PackagedExtensions` — ta sama, którą pokazuje karta „Status paczki”). Poza tym:

- pliki z `source\factions\<strona>\` trafiają tylko do paczki tej strony;
- strona, która ma własne nakładki `.kmz` / `.gpx`, nie dostaje wspólnych nakładek spoza `maps\` i `datapackage\`;
- plik o nazwie, która już jest w paczce (np. `opord.html` w głównym folderze `source`), zostaje pominięty —
  w paczce jest rozkaz z Buildera. Wielkość liter się nie liczy, bo telefon tak samo szuka plików.

## `config.json`

```json
{
  "schemaVersion": "3.0",
  "packageValidityHours": 0,
  "qrValidityHours": 0,
  "neverExpires": true,
  "expiresAt": "2126-11-29T08:00:00.0000000+00:00",
  "eventName": "Operacja Wilk",
  "activeFaction": "BLUFOR",
  "Name": "BLUFOR",
  "ColorHex": "#2684FF",
  "AtakTeam": "Blue",
  "ChannelName": "BLUFOR-MESH",
  "Psk": "<klucz kanału, Base64>",
  "ChannelUrl": "https://meshtastic.org/e/#…",
  "LoraRegion": "EU_868",
  "LoraModemPreset": "SHORT_FAST",
  "HopLimit": 3,
  "OtsHost": "192.168.1.20",
  "EnrollmentUri": "tak://com.atakmap.app/enroll?…",
  "EmergencyPhone": "+48600100200",
  "PliProfile": "…",
  "MeshProfile": "…",
  "VoiceChannels": [ { "roleName": "Dowodzenie", "bandType": "PMR", "freqMhz": "CH 1 (446.00625)", "toneOrCode": "CTCSS 67.0 Hz" } ],
  "RequiredPackages": [ { "role": "ATAK-CIV", "packageName": "com.atakmap.app.civ", "displayName": "ATAK-CIV",
                          "requiredVersion": "5.6.0", "bundledZipPath": "apk/ATAK-CIV-5.6.0.apk", "sha256Short": "…", "fileSizeBytes": 0 } ],
  "OpordSummary": { "operationNumber": "…", "missionStatement": "…" },
  "factions": [ { "Name": "BLUFOR", "…": "te same pola strony jeszcze raz" } ],
  "security": { "hash": "SHA-256", "signature": "Ed25519", "publisherFingerprintSha256": "<64 znaki hex>" },
  "buildInputSha256": "<64 znaki hex>"
}
```

`neverExpires` jest `true`, gdy ważność paczki to 0 h; wtedy `expiresAt` leży 100 lat w przyszłości. Blok `security`
ma tylko paczka podpisana.

`AtakTeam` (od grudnia 2026) — kolor zespołu, który telefon ustawia w ATAK (`locationTeam`), jedna z 14 nazw ATAK:
`White`, `Yellow`, `Orange`, `Magenta`, `Red`, `Maroon`, `Purple`, `Dark Blue`, `Blue`, `Cyan`, `Teal`, `Green`,
`Dark Green`, `Brown`. Builder zapisuje kolor wybrany na karcie strony („Kolor w ATAK”) albo najbliższy kolorowi strony
`ColorHex`. Paczki bez tego pola (starsze) i z nazwą, której ATAK nie zna, dostają w telefonie zespół najbliższy
`ColorHex` — tą samą regułą co w Builderze (opis w [`ANDROID_1_1_2.md`](ANDROID_1_1_2.md)). Kod offline ma to pole
przy stronie (`factions[0]`).

`buildInputSha256` (od etapu 5) — skrót SHA-256 tego, z czego Builder zbudował paczkę: nazwy wydarzenia, ważności,
ustawień strony, rozkazu OPORD i plików strony z folderu `source` (opis w
[`BUILDER_GENERATOR_PACZEK_ETAP5.md`](BUILDER_GENERATOR_PACZEK_ETAP5.md)). Builder porównuje go z ekranem i pokazuje
w karcie „Paczki stron”, że paczka jest nieaktualna. Telefon go pomija; paczki bez tego pola (starsze) Builder
oznacza „zbuduj ponownie”.

Paczka zawiera klucz kanału Meshtastic strony (`Psk`, `ChannelUrl`) — rozdaje się ją tylko graczom tej strony.

## Opis siatki w pliku mapy (`fth_grid.json`, od grudnia 2026)

Plik KMZ mapy z generatora map (`maps\grg_map_overlay.kmz` albo `factions\<strona>\grg_map_<strona>.kmz` w paczce,
a także plik z „Mapa .KMZ…”) zawiera obok `doc.kml` i obrazu GRG plik `fth_grid.json`. Opisuje on arkusz tak, żeby
inny program liczył te same kody sektorów (A1, B2…), keypad i kratki MGRS, które widać na mapie. ATAK i Google Earth
pomijają ten plik. Telefon go nie czyta; korzysta z niego np. asystent SZTAB-AI (`sztab-ai siatka import`).

```json
{
  "kind": "fth-grid",
  "version": 1,
  "generator": "Field TAK Hub Builder 2.3.0",
  "createdUtc": "2026-12-11T13:00:00Z",
  "coordSystem": "MGRS / UTM (Siatka wojskowa w metrach)",
  "projection": "EPSG:3857",
  "canvas": { "widthPx": 1600, "heightPx": 1131, "centerLat": 49.849444, "centerLon": 18.812667, "zoom": 16,
              "metersPerPixel": 1.3125, "scaleDenominator": 5000,
              "north": 49.856111, "south": 49.842776, "east": 18.827295, "west": 18.798039 },
  "sectorGrid": { "visible": true, "sizeMeters": 250, "sectorPx": 190.476, "columns": 9, "rows": 6,
                  "origin": "top-left", "subdivision": "keypad", "subdivisionLabel": "Keypad 1-9 (3×3)" },
  "mgrsGrid": { "stepMeters": 100, "subdivision": "keypad", "subdivisionLabel": "Co 33 m (Keypad 1-9)" },
  "wgs84LabelFormat": "DMS (49°50'58\"N) — Stopnie Minuty Sekundy"
}
```

- `canvas` — arkusz w pikselach ekranu i odwzorowaniu Web Mercator: piksel `(x, y)` punktu liczy się jak
  `LatLonToScreen` w generatorze map (kafel 256 px w powiększeniu `zoom`, przeskalowany tak, żeby w środku arkusza
  piksel miał `metersPerPixel` metrów). `north`, `south`, `east`, `west` to granice obrazu GRG.
- `sectorGrid` — sektory od lewego górnego rogu arkusza, bok `sectorPx` pikseli: kolumny A, B, C… (po Z: AA, AB…),
  wiersze 1, 2, 3… w dół. `subdivision`: `keypad` (7 8 9 u góry, 1 2 3 na dole), `quarters-abcd` (A B u góry, C D
  na dole), `quarters-nwse`, `grid-4x4` (pola 1–16 wierszami od lewego górnego) albo `none`. `visible` mówi, czy
  sektory są na arkuszu.
- `mgrsGrid` — krok oczka siatki MGRS na arkuszu (`stepMeters`) i jego podział: `keypad` (1–9, 7 8 9 u góry),
  `quarters` (A B u góry, C D na dole) albo `none`.
- `coordSystem` i `wgs84LabelFormat` — pozycje list „Główny system współrzędnych na mapie” i „Format zapisu
  współrzędnych na ramce”.

## Podpis organizatora (od etapu 4)

Ten sam układ plików co w dawnych paczkach v2, które telefon sprawdzał od początku:

- **`META-INF/checksums.sha256`** — jedna linia na każdy plik paczki, w kolejności zapisu, UTF-8:
  `<SHA-256 pliku, 64 znaki hex małymi literami><dwie spacje><nazwa pliku w paczce>\n`.
  Trzech plików podpisu nie ma na liście.
- **`META-INF/signature.ed25519`** — podpis Ed25519 (64 bajty, Base64) dokładnych bajtów listy.
- **`META-INF/publisher.pub`** — klucz publiczny Ed25519 organizatora (32 bajty, Base64).
- **Odcisk klucza** — SHA-256 klucza publicznego, 64 znaki hex; ten sam jest w `security.publisherFingerprintSha256`.
  Do porównania „na oko” służy skrót: pierwsze 16 znaków w grupach po 4, np. `2d1f e846 56a8 606c`. Builder pokazuje go
  na karcie „Podpis paczek”, w oknie „Rozdaj paczkę” i w stopce plakatu, a telefon w szczegółach paczki
  („Podpis: Zgodny · klucz 2d1f e846 56a8 606c”).

### Klucz organizatora w Builderze

- Builder tworzy klucz przy pierwszym budowaniu paczek i trzyma go w `%APPDATA%\FieldTakHub\keys\default.ed25519.dpapi`,
  zaszyfrowany DPAPI dla bieżącego konta Windows (`SigningKeyService`).
- **Kopia klucza** (`.fthkey`, przycisk „💾 Zapisz kopię klucza”): JSON z kluczem zaszyfrowanym hasłem
  (PBKDF2-SHA256, 600 000 rund, AES-256-GCM; hasło co najmniej 10 znaków) i jawnym odciskiem. Przycisk „📥 Wczytaj klucz”
  przenosi ten klucz na inny komputer albo do Windows po reinstalacji. Wczytanie innego klucza zostawia poprzedni
  w folderze klucza jako `default.ed25519.dpapi.<data-godzina>.bak`.
- Gdy klucza nie da się użyć (np. folder klucza skopiowany z innego konta Windows), Builder buduje paczki bez podpisu
  i bez bloku `security`, a w komunikacie po budowaniu pisze „BEZ PODPISU” z powodem.

## Jak telefon sprawdza paczkę

1. Brak plików podpisu i brak bloku `security` — paczka „BEZ PODPISU” (Builder sprzed etapu 4). Telefon ją importuje.
2. Są pliki podpisu — telefon sprawdza podpis listy, czy każdy plik paczki jest na liście z tą samą sumą SHA-256
   i czy odcisk klucza zgadza się z `security`. Wszystko zgodne — paczka „PODPISANA”.
3. Paczkę odrzuca (nie importuje): podpis niezgodny z listą, zmieniony plik, plik spoza listy, tylko część plików
   podpisu, blok `security` bez plików podpisu, odcisk inny niż w `security`.
4. Pierwsza podpisana paczka danego wydarzenia i strony zapamiętuje klucz organizatora. Później paczka tego wydarzenia
   i strony podpisana innym kluczem wywołuje ostrzeżenie „Inny wydawca paczki!”, a paczka bez podpisu — „Paczka bez
   podpisu!”. Telefon importuje ją dopiero po potwierdzeniu. Wydarzenie i stronę rozpoznaje po nazwach — po zmianie
   nazwy wydarzenia albo strony paczka jest dla telefonu nowa.

Podpis jest w samej paczce, więc działa tak samo przy każdej drodze do telefonu:

- plik `.ftak` (np. z komunikatora) — w aplikacji „Otwórz plik”;
- link z chmury w kodzie QR — `fieldtak://provision?packageUrl=<adres>&label=<opis>`;
- Wi-Fi z komputera organizatora — `http://<IP>:8766/deploy/<losowy token>.ftak`; kod może też zawierać sieć Wi-Fi
  (`wifiSsid`, `wifiPass`, `wifiSec`).

Sam rozkaz OPORD strony (bez paczki i bez podpisu) idzie przez ten sam serwer, z tym samym tokenem strony:
`http://<IP>:8766/opord/<token>.html` (przeglądarka) i `.json` (telefon zapisuje go jako rozkaz). Z siecią Wi-Fi kod
rozkazu to `fieldtak://provision?packageUrl=<adres .json>&wifiSsid=…`, jak kod paczki. Telefon (od wersji 1.1.0)
pobiera przy tym także `.html` spod tego samego adresu — dokument rozkazu z mapą Załącznika 3 — i trzyma go obok
rozkazu.

Telefon pokazuje rozkaz z `opord.json` w układzie `opord.html`: rozdziały 1–5 i załączniki, punkty z literami
Buildera. Kanały dnia bierze z własnej tabeli dnia (`IncludeCustomChannelsTable` i `CustomChannels`), a bez niej
z `VoiceChannels` paczki strony; rozkaz bez paczki — z pól `PrimaryRadioFreq`/`PrimaryChannel` i dalszych.

Pole `Frago` rozkazu to ostatnia zmiana rozkazu wydana w trakcie gry: numer, czas, zdanie organizatora i lista zmian.
Telefon od wersji 1.2.0 pokazuje z niego pasek FRAGO i oznacza zmienione punkty. Opis: `docs/FRAGO.md`.

Pole `HiddenItems` rozkazu to lista elementów wyłączonych ptaszkiem w Builderze (klucze jak `signals.sarneg`,
wspólne dla wszystkich dni). Builder wysyła te elementy z pustymi polami. Telefon od wersji 1.2.0 z kluczem
`signals.channels` pomija blok kanałów, zamiast dokładać do niego kanały z paczki. Lista kluczy:
`docs/OPORD_ELEMENTY_I_DATA.md`.

## Starsze formaty (telefon je czyta, Builder ich już nie tworzy)

- **`.ftak` v2** — `META-INF/fieldtak.json`, pliki w `payload/`, ten sam podpis co wyżej (Builder 2.x).
  Opis manifestu: `schemas/fieldtak-v2.schema.json`.
- **`.ftak` v2.4** — `manifest.json` ze `schemaVersion` 2.4 i pliki w `source/`; bez podpisu.
- **„QR offline”** — `config.json` v3.0 jako JSON w kodzie QR, bez plików; bez podpisu.
- **`fieldtak://provision?url=`** — deskryptor paczki w sieci lokalnej (Builder 2.x),
  `schemas/provision-descriptor-v1.schema.json`.
