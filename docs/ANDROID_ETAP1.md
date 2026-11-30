# Aplikacja Android, etap 1: rozkaz jak w Builderze i grafiki z paczki

Telefon czytał paczki obecnego Buildera, ale ekran rozkazu pochodził sprzed generatora OPORD z etapów 1–4: inny
układ rozdziałów, kanały pokazane dwa razy, bez załącznika ról i bez notatek do mapy. Kod „Rozkaz przez Wi-Fi”
przynosił sam rozkaz, bez dokumentu i mapy. Ten etap dopasowuje aplikację do Buildera i wstawia do obu programów
grafiki z paczki „Field TAK Hub UI Assets Pack” — tylko tam, gdzie pasują. Aplikacja ma wersję **1.1.0**.

## Rozkaz na telefonie

- **Ten sam układ co wydruk z Buildera** (`opord.html`): `1. SYTUACJA`, `2. MISJA`, `3. WYKONANIE`,
  `4. ŁĄCZNOŚĆ I SYGNAŁY`, `5. LOGISTYKA`, `ZAŁĄCZNIKI`, z literami i nazwami punktów z Buildera („A. Obszar
  zainteresowania”, „B. Zadanie główne”, „F. Skład oddziału”…). Wcześniej łączność była w punkcie 5, a logistyka
  w punkcie 4. Misja i łączność są od razu rozwinięte; pozostałe rozdziały otwiera się dotknięciem nagłówka.
- **Nagłówek dnia jak na wydruku:** klasyfikacja i dzień („JAWNE — DZIEŃ 1 (28.11.2026)”, czerwona dla tajnej),
  numer rozkazu, dzień tygodnia z datą, sztab, DTG, rejon i mapy. Pod nim „Pogoda i światło” (z informacją, skąd
  pogoda) i „Harmonogram dnia”.
- **Dzień na dziś.** Zakładki dni mają etykiety z Buildera („Dzień 1 · sob 28.11”), a rozkaz otwiera się na dzisiejszym
  dniu; przed grą na pierwszym, po grze na ostatnim. Ściąga też pokazuje kanały i hasła dnia dzisiejszego, nie zawsze
  pierwszego.
- **Kanały raz, w tej kolejności co w Builderze:** własna tabela kanałów dnia, a bez niej kanały strony z paczki.
  Wcześniej telefon pokazywał kanały strony i obok te same kanały jeszcze raz jako „Główna / Zapasowa / HQ”, a przy
  własnej tabeli dnia — także kanały strony, które tego dnia nie obowiązywały. Rozkaz bez paczki (kod Wi-Fi) bierze
  kanały z aktywnej paczki tej samej strony, a bez niej — z pól rozkazu. Pod kanałami jest wiersz Meshtastic
  z odciskiem klucza kanału.
- **Odcisk klucza kanału** („klucz 72CD-6E84”) — ten sam, który Builder pokazuje po „🎲 Nowy klucz”. Jest też
  w szczegółach paczki, na Ściądze i przy zeskanowanym linku kanału, więc gracz może sprawdzić, czy ma aktualny klucz.
- **Nowe elementy rozkazu:** Załącznik 1 (role drużynowe: rola, obowiązki, zajęcie), Załącznik 3 (tytuł i opis mapy —
  na karcie dnia i w zakładce „Mapa”), klucz SARNEG jako tabela 10 liter nad cyframi 0–9 z tym samym sprawdzeniem co
  w Builderze („litery się powtarzają: A”), słowa kodowe z kolumnami Buildera („Słowo alarmowe” zamiast „Przymus”).
- **Rozkaz przez Wi-Fi z dokumentem i mapą.** Kod z okna „Rozkaz przez Wi-Fi” prowadzi do `…/opord/<kod>.json`. Telefon
  pobiera teraz także `…/opord/<kod>.html` z tego samego serwera i sieci, więc ma „Pełny rozkaz (dokument)” i mapę
  Załącznika 3, jak przy imporcie paczki. Gdy dokumentu nie da się pobrać, rozkaz i tak się zapisuje.

Telefon czyta też paczki i rozkazy starszych Builderów jak dotąd (pola ogólne rozkazu, gdy dzień ich nie ma).

## Grafiki

**Telefon** — ikony z paczki przekolorowane na kolory aplikacji (turkus `#2EE6D6`, szary `#93B2AF`, bursztyn, czerwień
i zieleń z motywu):

- ikona aplikacji: tło topograficzne i emblemat z paczki (w kolorach paczki, jak ikona Buildera) oraz warstwa
  jednobarwna dla ikon tematycznych Androida 13+,
- emblemat w nagłówku zamiast rysowanego celownika, strzałka „Wstecz”,
- dolny pasek: skaner, paczki, OPORD, ściąga (wersje aktywne i nieaktywne z paczki), bursztynowa kłódka, dopóki nie ma
  rozkazu,
- przyciski: aparat i kod QR, plik `.ftak`, hotspot, Meshtastic (Bluetooth/LoRa), instalacja APK, „Do ATAK”,
  potwierdzenie, GPS, nadajnik SOS,
- tło: linie topograficzne z paczki, przeliczone na tło aplikacji (`#061012`), w formacie WebP (31 KB).

**Builder:**

- nowa ikona programu (`Assets/tak-field-hub-builder.ico`, rozmiary 16–256 px) — okno, pasek zadań i plik `.exe`,
- emblemat w karcie „FIELD TAK HUB” paska bocznego i ikony modułów: paczki, mapy, OPORD, programator USB — w pełnym
  i w wąskim pasku; nagłówek generatora paczek ma tę samą ikonę co jego przycisk,
- logo w stopce wydruku mapy (opcja „Logo Field TAK Hub”): emblemat na ciemnym kwadracie (`Assets/fth-emblem-tile.png`)
  zamiast logo linii 2.x (`field-tak-hub-2.3-icon.png`, usunięte).

Ikony Buildera są w `Assets/FthTacticalIcons.xaml` w kolorach Buildera (`#1FE0C5`, `#2CE5D0`). Słownik WPF z paczki
zgubił przezroczystość (np. sześcian „paczki” był pełną, turkusową plamą), więc słownik powstał z wektorów Androida
z paczki, które ją mają. Każda ikona ma pole 24 × 24, więc wszystkie skalują się jednakowo. Paczka nie ma ikony USB —
`FthIcon_UsbBoard` jest dorysowana w tym samym stylu. Bez słownika (np. uszkodzony plik) pasek boczny rysuje dawne ikony.

### Czego nie wstawiono i dlaczego

- przyciski i panele PNG (`05_Przyciski_i_Panele_UI_PNG`) — obie aplikacje rysują je w kodzie, w każdym rozmiarze
  ekranu; obrazki miałyby wpisany na stałe tekst i rozmywałyby się przy skalowaniu,
- ramka i laser skanera QR — skaner rysuje je już w kodzie, z animacją,
- ikony bez miejsca w aplikacjach: wycinek ognia, siatka MGRS i radio na telefonie, ikony stanu (aplikacja ma kropki
  stanu), ciemne warianty SOS i synchronizacji,
- tło topograficzne w Builderze — ekrany Buildera to gęste formularze z własnym tłem; linie pod nimi utrudniałyby
  czytanie,
- logo poziome — stopka wydruku ma miejsce 7,4 mm wysokości i najwyżej dwa razy tyle szerokości; poziome logo byłoby
  zniekształcone.

## Jak sprawdzić z Builderem

1. W Builderze zbuduj paczkę strony z rozkazem na 2 dni: w jednym dniu włącz własną tabelę kanałów, w drugim nie;
   włącz Załącznik 1 (role) i Załącznik 3 (mapa z obrazem).
2. Zaimportuj paczkę na telefonie (kod z okna „Rozdaj paczkę”). Zakładka OPORD: rozdziały 1–5 i załączniki jak na
   wydruku, kanały bez powtórzeń, w dniu z własną tabelą — tylko ona.
3. Na ekranie rozkazu w Builderze „📡 Udostępnij przez Wi-Fi” i zeskanuj kod: telefon zapisuje rozkaz z dokumentem,
   zakładka „Mapa” pokazuje mapę Załącznika 3.
4. Po „🎲 Nowy klucz” i ponownym zbudowaniu paczki odcisk w Builderze i na telefonie (Ściąga, szczegóły paczki) jest
   ten sam.
5. Ikona aplikacji na telefonie i ikona Buildera (pasek zadań) są nowe; dolny pasek telefonu i pasek boczny Buildera
   mają ikony z paczki.

## Kod

- `core/Opord.kt` — rozdziały i punkty w kolejności wydruku (`OpordBlock`), kanały dnia (`OpordDay.channelRows`),
  załącznik ról, Załącznik 3, klucz SARNEG (`SarnegRules`), daty po polsku (`OpordDates`), dzień na dziś
  (`Opord.dayIndexFor`), nazwy kolumn Buildera (`OpordColumns`).
- `core/MeshChannel.kt` — `keyFingerprint` (jak `ChannelKeySpec.Fingerprint` w Builderze);
  `core/FtakModel.kt` — `MeshConfig.summaryLine`; `core/Util.kt` — `NetRules.opordHtmlUrl`.
- `data/PackageStore.kt` — `opord.html` obok rozkazu zaimportowanego bez paczki; `HubViewModel.kt` — pobranie
  dokumentu przy kodzie rozkazu.
- `ui/screens/OpordScreen.kt` (przebudowany), `CheatSheetScreen.kt`, `Dialogs.kt`, `ScannerScreen.kt`,
  `PackagesScreen.kt`, `OnboardingScreen.kt`, `ui/components/Components.kt` — ekrany i ikony.
- `res/` — 20 ikon, ikona aplikacji (`mipmap-*`, `drawable/ic_launcher_*.xml`), tło `drawable-nodpi/bg_tactical_topo.webp`.
- Builder: `Assets/FthTacticalIcons.xaml`, `Services/FthIcons.cs`, `Services/BuilderCoreSidebarAndProjectEngine.cs`,
  `MainWindow.xaml`, `Services/TacticalMapGeneratorView.Print.cs`, `Assets/tak-field-hub-builder.ico`,
  `Assets/fth-emblem-tile.png`.

## Testy

- `app/src/test/.../core/OpordTest.kt` — rozkaz w kształcie z Buildera: rozdziały i punkty, nagłówek, pogoda, kanały
  dnia (własna tabela, kanały strony, rozkaz bez paczki), SARNEG, dzień na dziś, odcisk klucza (te same wektory co
  w testach Buildera), adres dokumentu rozkazu. Test `labelsAreBuildersOwn` czyta `OpordExport.cs`
  i `OpordScreenSpec.cs` z repozytorium: gdy Builder zmieni nazwę punktu, test powie, której brakuje.
  Rdzeń aplikacji (`core/`) skompilowano i przetestowano przed wysłaniem; ekrany kompiluje CI.
- `FieldTakHub.Builder.Tests/BuilderGraphicsTests.cs` — słownik ikon (klucze, kolory Buildera, pole 24 × 24), rozmiary
  ikony programu, logo wydruku i brak odwołań do starego logo, ikony w pasku bocznym z ikoną zapasową.
