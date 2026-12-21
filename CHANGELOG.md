# Zmiany

## Generator OPORD: elementy na ptaszek i data z kalendarza (Builder i aplikacja Android 1.2.0)

- Każdy punkt rozkazu ma przy tytule ptaszek „w rozkazie” (np. „D. Klucz SARNEG”, „Pogoda i światło”, załączniki).
  Domyślnie wszystkie są zaznaczone. Odznaczony element obowiązuje we wszystkich dniach rozkazu strony: zwija się
  na ekranie i znika z wydruku A4, PDF, Discorda, paczki strony, rozkazu przez Wi-Fi i FRAGO. Rozdział bez elementów
  nie ma nagłówka. Wpisana treść zostaje w projekcie (`HiddenItems` w rozkazie strony).
- Przełączniki w wierszach składu, Załącznika 1 i Załącznika 3 nazywają się teraz „… w tym dniu”, bo działają osobno
  dla każdego dnia.
- Data dnia: zapis DD-MM-RRRR, klik w pole otwiera kalendarz z przyciskiem „Dziś”, datę można też wpisać ręcznie.
  Nowy rozkaz i puste pole dostają dzisiejszą datę systemową; zapisany rozkaz zostaje przy swojej dacie.
- Telefon 1.2.0: blok „A. Kanały łączności” znika, gdy rozkaz go wyłączył (wcześniej telefon dokładał kanały z paczki).
- Opis i klucze elementów: `docs/OPORD_ELEMENTY_I_DATA.md`.

## FRAGO: zmiana rozkazu w trakcie gry (Builder i aplikacja Android 1.2.0)

- Builder: „📣 Wydaj FRAGO” na ekranie rozkazu strony. Builder porównuje rozkaz z ostatnio wydanym dzień po dniu,
  punkt po punkcie, pokazuje listę zmian i proponuje zdanie dla graczy. FRAGO dostaje kolejny numer i czas wydania.
- Wydany rozkaz to kopia w pliku projektu (`opord.issued`): do pierwszego FRAGO zapisuje ją budowa paczki strony,
  potem każde FRAGO. „Nowa gra” w oknie FRAGO zaczyna numerację od nowa.
- Wydruk A4, PDF i „Kopiuj na Discorda” mają na górze FRAGO z tabelą zmian. Kod „Rozkaz przez Wi-Fi” od razu wydaje
  nową wersję, a paczka strony staje się nieaktualna.
- Telefon 1.2.0: w zakładce OPORD pasek „FRAGO nr N · godzina” ze zdaniem i listą zmian, kropka przy dniach ze
  zmianami, „ZMIANA” przy rozdziałach i punktach, krótkie wartości „było → jest”. Nic nie trzeba potwierdzać.
  Aplikacja 1.1.3 i starsze pokazują rozkaz bez oznaczeń, bez błędów.
- Opis i format pola `Frago` w `opord.json`: `docs/FRAGO.md`.

## Aplikacja Android 1.1.3: rozkaz — drukowanie, PDF i udostępnianie

- Przycisk „Drukuj / zapisz jako PDF” w pełnym rozkazie działa: otwiera okno drukowania Androida z drukarkami
  i „Zapisz jako PDF” (A4 jak w Builderze). Wcześniej nic nie robił — dokument jest pokazywany bez JavaScriptu,
  a WebView Androida nie obsługuje `window.print()`. Nad dokumentem są też przyciski „Drukuj / PDF” i „Udostępnij”.
- Nowe „Udostępnij rozkaz” w zakładce OPORD: zapis PDF lub druk, plik dokumentu z mapą do komunikatora, e-maila albo
  na Dysk, kod QR dla drugiego telefonu z Field TAK Hub. Rozkaz zaimportowany sam idzie teraz na drugi telefon razem
  z dokumentem i mapą (wcześniej bez nich); działa to także z aplikacją 1.1.0–1.1.2 po drugiej stronie.
- „Udostępnij” w szczegółach paczki pyta o zgodę na hotspot jak lista paczek.
- Opis: `docs/ANDROID_1_1_3.md`.

## Builder — generator map: opis siatki w pliku KMZ

- Plik KMZ mapy (eksport do paczki `.ftak` i „Mapa .KMZ…”) zawiera `fth_grid.json`: arkusz, sektory A1, B2… z ich
  podziałem, krok i podział siatki MGRS oraz wybrany układ współrzędnych. Asystent SZTAB-AI liczy z niego te same
  kody sektorów i keypad co na mapie. ATAK, Google Earth i telefon pomijają ten plik.
- Opis: `docs/BUILDER_GENERATOR_MAP_OPIS_SIATKI_W_KMZ.md`, format: `docs/FTAK_FORMAT.md`.

## Aplikacja Android 1.1.2 i Builder: warstwy GPX w ATAK, kolor zespołu z karty strony

- Warstwy `.gpx`, `.kml`, `.kmz` trafiają do ATAK pod własną nazwą. Poprawka z 1.1.1 była błędna: typ
  `application/octet-stream` ATAK zna jako GML i dopisywał `.gml` („…gpx.gml”, nieobsługiwany plik). Każdy plik idzie
  teraz z typem, który ATAK zamienia na jego własne rozszerzenie, albo z typem, którego ATAK nie zna.
- Builder: na karcie strony wiersz „Kolor w ATAK” — „Automatycznie” (najbliższy kolorowi strony) albo jeden
  z 14 kolorów ATAK; obok widać, który kolor telefon ustawi. Wynik trafia do paczki (`AtakTeam` w `config.json`).
- Telefon ustawia w ATAK kolor z paczki; dla starszych paczek dobiera najbliższy kolorowi strony nową regułą,
  tą samą co Builder (wcześniej np. różowe i malinowe strony dostawały czerwony). Kolor widać po polsku w kroku 2
  i w ściągawce.
- Opis: `docs/ANDROID_1_1_2.md`.

## Aplikacja Android 1.1.1: ATAK pyta tylko raz; warstwy GPX, KML i KMZ trafiają do ATAK

- ATAK nie pyta już o zastosowanie zewnętrznej konfiguracji po każdym powrocie do niego. ATAK powtarzał link `tak://`,
  którym go uruchomiono, przy każdym odtworzeniu okna; aplikacja otwiera go teraz najpierw zwykłym skrótem, a link
  podaje jako nowe zlecenie, wykonywane raz. Gdy ATAK był wyłączony, link wysyła się ponownie po wczytaniu mapy.
- Pliki do ATAK (warstwy `.gpx`, `.kml`, `.kmz`, ustawienia `.pref`, mapy) idą z typem, przy którym ATAK zachowuje
  ich nazwę. Wcześniej ATAK dostawał np. `punkty_taktyczne.gpx.zip` i odrzucał go jako nieobsługiwany plik.
  (Błędnie — poprawione w 1.1.2.)
- Opis: `docs/ANDROID_1_1_1.md`.

## Builder — programator płytek USB, etap 1: ekran z projektu, płytka sprawdzana po restarcie

- Nowy ekran programatora według projektu: po lewej strona (kanał, klucz z odciskiem, radio), nazwy płytek
  z podglądem następnej i rola płytki; po prawej podłączone płytki — każdy port ma wiersz ze stanem — płytki
  zaprogramowane w tej sesji i log portu.
- Tryb taśmowy (domyślnie): każda płytka podłączona przy otwartym programatorze dostaje profil strony sama, jedna
  po drugiej; płytki z tej sesji rozpoznaje po numerze węzła i nie programuje drugi raz. Płytki podłączone przed
  otwarciem programatora czekają na przycisk. Tryb ręczny: przycisk w wierszu płytki.
- Programator czyta płytkę przed i po zapisie: po restarcie porównuje nazwy, kanał i klucz, radio i rolę ze stroną
  („✓ sprawdzona” albo „! płytka ma region US, a strona EU 868”). Wcześniej kończył na „wysłano konfigurację”.
- Kanał i radio płytki są bajt w bajt takie jak w linku kanału paczki strony; działa kanał z linku w karcie strony,
  presety `VERY_LONG_SLOW` i `LONG_MODERATE` i limit 11 bajtów nazwy kanału. Rola zapisuje się w karcie strony,
  kanały z poprzednich gier są wyłączane.
- Lista płytek zapisuje się sama w `out\<STRONA>\plytki-usb.csv`, a numeracja ciągnie się dalej w następnej sesji.
- Opis: `docs/BUILDER_PROGRAMATOR_USB_ETAP1.md`.

## Aplikacja Android, etap 1: rozkaz jak w Builderze; grafiki z paczki w obu programach

- Telefon (wersja 1.1.0) pokazuje rozkaz w układzie wydruku z Buildera: rozdziały 1–5 i załączniki z tymi samymi
  literami i nazwami punktów, nagłówek dnia (klasyfikacja, sztab, DTG, rejon, mapy), pogoda ze źródłem. Rozkaz
  i Ściąga otwierają się na dzisiejszym dniu.
- Kanały dnia raz: własna tabela dnia albo kanały strony (wcześniej powtórzone jako „Główna / Zapasowa / HQ”).
  Nowe: Załącznik 1 (role), Załącznik 3 (tytuł i opis mapy), tabela SARNEG ze sprawdzeniem jak w Builderze, odcisk
  klucza kanału jak po „🎲 Nowy klucz”.
- Kod „Rozkaz przez Wi-Fi” przynosi także dokument rozkazu z mapą Załącznika 3.
- Grafiki z paczki „Field TAK Hub UI Assets Pack”: na telefonie ikona aplikacji, emblemat, ikony dolnego paska
  i przycisków, tło topograficzne; w Builderze ikona programu, emblemat i ikony modułów w pasku bocznym, logo w stopce
  wydruku mapy. Kolory dopasowane do każdego programu; to, co nie pasowało, zostało poza nimi.
- Opis: `docs/ANDROID_ETAP1.md`.

## Builder — generator OPORD, etap 4: silnik rozkazu bez wyłączonych ostrzeżeń; „Nowy klucz” w karcie strony

- Pliki silnika rozkazu (tłumaczenia, SARNEG, pogoda, modele, rozkazy w pamięci, przejście z paska bocznego) nie
  wyłączają już ostrzeżeń kompilatora. Miejsca, w których kod może dostać `null`, mówią to w typach; pusty wpis na
  liście rozkazów z pliku Builder pomija jawnym warunkiem. Działanie bez zmian.
- „🎲 Nowy klucz” w karcie strony: przed zastąpieniem klucza prywatnego Builder pyta (domyślnie „Nie”), a po zmianie
  pod kanałem pokazuje odcisk nowego klucza i co zrobić dalej (paczka do zbudowania i rozdania, płytki do ponownego
  zaprogramowania). Wcześniej karta wyglądała po kliknięciu tak samo, jakby przycisk nie działał. Przy kanale z linku
  przycisk jest nieaktywny — klucz jest wtedy w linku.
- Opis: `docs/BUILDER_OPORD_ETAP4.md`.

## Builder — generator OPORD, etap 3: silnik rozkazu w plikach tematycznych

- `Services/BuilderLocalizationAndOpordEngine.cs` (1 439 linii) podzielony na sześć plików: tłumaczenia okna
  (`BuilderI18n.cs`), klucze SARNEG (`SarnegDictionaryService.cs`), pogoda (`OpordMetocWeatherService.cs`), modele
  rozkazu (`OpordModels.cs`), rozkazy stron w pamięci (`OpordBuilderManager.cs`) i przejście na ekran rozkazu
  z paska bocznego (`V34CleanOpordDataEngine.cs`).
- Builder działa tak samo: kod przeniesiony bez zmian, te same klasy i metody. Nowe testy pilnują podziału.
- Opis: `docs/BUILDER_OPORD_ETAP3.md`.

## Builder — generator OPORD, etap 2: rozkaz przez Wi-Fi z tokenem strony

- „📡 Udostępnij przez Wi-Fi” na ekranie rozkazu korzysta z serwera paczek (`:8766`) i adresu z losowym tokenem
  strony — tym samym co adres paczki. Osobny serwer `:8769`, który wydawał rozkaz każdej strony po jej nazwie każdemu
  w tej samej sieci, zniknął; dawne kody z nazwą strony już nie działają.
- Rozkaz idzie także do strony bez zbudowanej paczki. Po zmianie nazwy strony kod dalej działa, a „🔄 Nowy adres”
  w oknie „Rozdaj paczkę” unieważnia stare kody strony.
- Z siecią Wi-Fi wpisaną w oknie „Rozdaj paczkę” kod rozkazu łączy telefon z siecią jak kod paczki; bez niej to adres
  strony rozkazu (aplikacja albo przeglądarka). Aplikacja na telefon bez zmian.
- Okno rozkazu przez Wi-Fi: stan serwera z włączaniem i wyłączaniem, „🌐 Otwórz w przeglądarce”, liczba pobrań.
  Rozkaz nie zostaje w pamięci podręcznej przeglądarki, a jego strona nie wczytuje niczego z innych serwerów.
- Opis: `docs/BUILDER_OPORD_ETAP2.md`.

## Builder — generator OPORD, etap 1: rozkaz w pliku projektu i nowy ekran

- Rozkazy wszystkich stron zapisują się w pliku projektu `.fthproj` (Ctrl+S) i w autozapisie, razem z obrazami map
  Załącznika 3. Otwarcie innego projektu przynosi jego rozkazy, nowy projekt zaczyna bez nich, a zmiana nazwy strony
  przenosi jej rozkaz. Projekt zapisany starszym Builderem dostaje dawne rozkazy z `%LOCALAPPDATA%\FieldTakHub`
  (te pliki zostają, ale Builder już do nich nie zapisuje) — Ctrl+S zapisuje je w pliku projektu.
- Nowy ekran: strona konfliktu i znacznik zapisu, pasek dni (✓ — dzień w rozkazie, „+ Nowy dzień” jako kopia
  otwartego dnia, „⋯” — nazwa, duplikat, usunięcie), spis rozkazu z liczbą tekstów przykładowych i jedna sekcja naraz.
  „Wyczyść teksty przykładowe” usuwa wzory treści, tekst organizatora zostaje.
- Pogoda i światło w czterech kafelkach, rejon z miejscowości albo z obszaru AO generatora map; bez prognozy — tylko
  Słońce i Księżyc, bez wymyślonych wartości. Zadanie główne zawsze z pól 5W, klucz SARNEG sprawdzany i losowany
  dla każdego dnia, własne kanały dnia i mapa Załącznika 3 zapisują się w projekcie.
- Wydruk, Discord, paczka i Wi-Fi z tej samej kopii rozkazu: telefon dostaje kanały i zadanie każdego dnia w rozkazie,
  bez przykładowych częstotliwości PMR i dawnych wzorów; na wydruku nowe pola (zadania pododdziałów, ROE, słowa
  kodowe, SARNEG, kanały dnia). Builder usuwa dawne kopie rozkazu z `source\factions\`.
- Usunięte: dawny formularz (`BuilderLocalizationAndOpordEngine.UiPart.cs`) i warstwy `V34CleanOpordUiTransformer`,
  `V34CleanOpordCommsStore`, `V34CleanAnnex3AndDiscordEngine`.
- Opis: `docs/BUILDER_OPORD_ETAP1.md`.

## Builder — generator paczek, etap 6: przeciąganie plików

- Pliki przeciągnięte na ekran generatora paczek (albo na strefę w sekcji „3. Pliki wspólne”) Builder sam kopiuje
  do właściwych podfolderów `source\`: aplikacje do `ATAK\`, `Meshtastic\`, `plugins\` albo `apk\`, mapy do `maps\`,
  nakładki i paczki danych do `datapackage\`, certyfikaty do `certs\`. Kliknięcie strefy otwiera wybór plików.
- Pliki upuszczone na kartę strony trafiają do `source\factions\<strona>\`, czyli tylko do jej paczki (aplikacje
  zostają wspólne). Wiersz „Nakładki strony” w karcie to teraz „Pliki strony” i liczy wszystkie pliki tej strony.
- Dymek na dole ekranu: dokąd trafią pliki, postęp kopiowania z „Anuluj” i wynik — co gdzie trafiło, co pominięto
  i dlaczego (np. gotowe paczki `.ftak`, pliki `.pdf`). Inny plik o tej samej nazwie — jedno pytanie: zastąp, zostaw
  albo nic nie dodawaj. Ostrzeżenie o dwóch aplikacjach ATAK albo Meshtastic w `source\`.
- Przeciągnięte foldery z podfolderami; pliki z `out\` są pomijane, a pliki już leżące w `source\` zostają na miejscu.
- Opis: `docs/BUILDER_GENERATOR_PACZEK_ETAP6.md`.

## Builder — generator paczek, etap 5: ekran spójny z resztą Buildera

- Ekran modułu 1 w kolorach i kształtach generatora map i programatora USB: tło `#091418`, karty `#0F2025`, akcent
  `#1FE0C5`, przyciski z obwódką podświetlaną po najechaniu, pola z obwódką akcentu.
- Trzy kroki po lewej (1. Wydarzenie, 2. Strony konfliktu, 3. Pliki wspólne), po prawej „Gotowość” z podpisem paczek
  i przyciskiem „⚡ Zbuduj paczki” oraz „Paczki stron” z przyciskami „📤 Rozdaj” i „🖨 Plakat” przy każdej stronie.
- Karty stron zwijane: jedna rozwinięta, rzadziej zmieniane ustawienia pod „zmień” i „edytuj”.
- Paczka zapisuje w `config.json` skrót tego, z czego powstała (`buildInputSha256`); Builder pokazuje paczki
  nieaktualne, ze starszego Buildera i wygasłe.
- Usunięte: pasek „🎯 Generator paczek .ftak”, dawne karty stron i karty statusu, grafiki `Assets/navicons/`,
  nieużywane tłumaczenia.
- Opis: `docs/BUILDER_GENERATOR_PACZEK_ETAP5.md`.

## Builder — generator paczek, etap 4: podpis paczek i porządki

- Builder podpisuje każdą paczkę strony kluczem Ed25519 organizatora (te same pliki `META-INF/` co paczki v2);
  w `config.json` jest odcisk klucza. Gdy klucza nie da się użyć, paczka powstaje bez podpisu, a Builder to zgłasza.
- Karta „Podpis paczek”: skrót klucza, zapis i wczytanie kopii klucza (`.fthkey`, chroniona hasłem); poprzedni klucz
  zostaje w kopii przy wczytaniu innego.
- Skrót klucza w oknie „Rozdaj paczkę”, w stopce plakatu A4 i w komunikacie po budowaniu.
- Paczka nie ma już dwóch plików o tej samej nazwie (np. `opord.html` z folderu `source`).
- Aplikacja Android sprawdza podpis paczek v3.0: odrzuca paczkę zmienioną po podpisaniu, ostrzega o innym kluczu
  i o paczce bez podpisu po paczce podpisanej.
- Usunięte: dokumenty, skrypty i testy linii 2.x, nieużywane grafiki, zbędne pliki w katalogu głównym.
  Nowe: `docs/FTAK_FORMAT.md`, `docs/README.md`, `README.md`, `SECURITY.md`.
- Opis: `docs/BUILDER_GENERATOR_PACZEK_ETAP4.md`.

## Builder — wcześniejsze etapy

- Generator paczek, etap 3 — okno bez ukrytego układu i silnika Buildera 2.3 (`docs/BUILDER_GENERATOR_PACZEK_ETAP3.md`).
- Generator paczek, etap 2 — okno „Rozdaj paczkę” i plakat z wybranym kodem (`docs/BUILDER_GENERATOR_PACZEK_ETAP2.md`).
- Generator paczek, etap 1 — paczka zgodna z ekranem, bez atrap (`docs/BUILDER_GENERATOR_PACZEK_ETAP1.md`).
- Okno główne — projekt, skróty i prawdziwy status paczki (`docs/BUILDER_GLOWNE_OKNO_ETAP4.md`).
- Generator map — praca na mapie, cofanie zmian, panel w zakładkach, opisy siatki, szybszy Geoportal i wydruk z ramką
  (`docs/BUILDER_GENERATOR_MAP_*.md`, `docs/BUILDER_GEOPORTAL_I_WYDRUK.md`).

## Aplikacja Android (`apps/android-hub`) 1.0.0

- Nowa aplikacja telefonu gracza w miejsce makiety z `apps/mobile`: skaner kodów i plików `.ftak`, menedżer paczek,
  OPORD i ściąga (`apps/android-hub/README.md`).

---

# Archiwum: linia 2.3.0

Wpisy dawnego Buildera 2.3 i dawnej aplikacji Android — tych programów nie ma już w repozytorium.

### 2.3.0 Builder UI 2.4 FIX10
- Unified Section 2 header typography and foreground color with the rest of the tactical UI.
- Localized Advanced Mode application settings panel in PL and EN.
- Removed hard-coded Polish settings text from the visual layer so language switching updates the section correctly.
- Added an explicit SectionHeaderButton style to prevent native WPF blue/default button rendering from changing font and text color.


### 2.3.0 Builder UI 2.4 FIX7

- Advanced Mode uses a compact two-column layout sized to the visible application viewport.
- Main application canvas binds to `ScrollViewer.ViewportWidth` so Full HD fits the screen width without forced horizontal expansion.
- Advanced Server/ATAK controls are now the live controls used by the existing 2.3 engine; duplicate hidden controls were removed.
- Added a dedicated `BUILDER ADVANCED COMPACT FHD CONTRACT` test.

#### 2.3.0 Builder UI 2.4 FIX6
- Usunięto przycinanie kart w sekcji zawartości paczki przez przejście na auto-sizing.
- Dodano rozwijanie sekcji **Zawartość paczki** i **Dodatkowe opcje**.
- Zastąpiono lewy dolny artwork dokładnym dostarczonym obrazem z operatorem terenowym.
- Dodano odporną inicjalizację `source/` i `out/`, gdy pola ścieżek są puste.
- Zachowano wspólny pionowy i poziomy scroll całej aplikacji.


### 2.3.0 — UI 2.4 FHD navigation / scrolling update

- Functional left navigation with full-page scroll positioning.
- Full application vertical + horizontal scrolling instead of nested advanced-mode scrolling.
- Editable package and QR validity in hours, with quick preset buttons.
- New left-bottom tactical Field TAK Hub artwork.
- Dedicated Advanced Settings section with PL/EN quick actions.
- Updated UI 2.4 contract tests.

### 2.3.0 — Simple Mode optional steps

#### Android
- added explicit skip controls for optional Meshtastic, enrollment, Data Package and radio-configuration steps in Simple Mode;
- skipped optional actions are recorded as `SKIPPED` and do not appear as deployment failures;
- required ATAK, plugin, package-integrity and publisher-trust steps remain non-skippable;
- skipped Meshtastic does not block the Simple Mode readiness flow.


### 2.3.0 — Meshtastic role mapping fix

- `FIELD NODE` in Builder is now mapped to native Meshtastic `TAK` role in generated project/package profiles.
- Existing projects using legacy `field_node` remain readable and are migrated to `tak` on load.
- Gateway behavior remains unchanged.

### 2.3.0 — Test release

#### Android

- Simplified Simple Mode for field users.
- Added structured Advanced Mode with clear OpenTAKServer sections for **User Enrollment** and **Data Packages**.
- Retained `.ftak` import as a first-class action.
- Added one-tap Meshtastic configuration handoff when the package contains a prepared channel configuration.
- Added Smart Diagnosis and Recovery workflow.
- Improved Meshtastic runtime/link diagnostics.
- Added normal back navigation between internal screens.
- Added double-back protection on the home screen before moving the app to the background.
- Added updated Field TAK Hub application icon.
- Added bilingual author-support panel with BuyCoffee QR and link.
- Maintained Polish / English resource parity.

#### Meshtastic

- HYBRID deployment remains hardware-neutral.
- `channel.url` and optional `profile.json` remain supported.
- Gateway metadata is kept separate from radio I/O and secrets.
- BLE/USB and radio communication remain owned by the Meshtastic/ATAK layer.

#### Windows Builder

- Project folder automation retained.
- `.ftak` schema v2 retained.
- Enrollment, Data Package and Meshtastic packaging retained.
- Package validity and QR validity settings retained.

#### CI / validation

- Source Gate and static contract suite included in the repository.
- Android, Windows Builder and release GitHub Actions workflows retained.
- Release artifacts are generated by CI rather than committed to Git.

## Builder 2.3.0 / UI 2.4 — FIX9

- Improved readability of the Advanced Meshtastic form.
- Added high-contrast labels and checkbox styling for PLI / GeoChat / OTS Relay / File Transfer.
- Added clearer optional-field wording for Meshtastic channel URL and OpenTAK enrollment URI.
- Removed prefilled default Meshtastic channel URL and enrollment URI from the UI.
- Added "available soon" wording for ATAK Profiles/Settings.
- Added "available soon" wording for TAK Server certificate generation.
- Improved left navigation wrapping for the ATAK and Certificate descriptions.
- Added regression contract: `BUILDER UX DEFAULTS CONTRACT`.

## Field TAK Hub 2.3.0 Builder FIX8

### Build fixes
- Removed obsolete navigation field references (`NavServerNameBox`, `NavHostBox`, `NavCotBox`, `NavApiBox`, `NavWebBox`, `NavAtakMinBox`, `NavAtakMaxBox`).
- Left navigation now targets the canonical Advanced Mode controls directly.
- Fixed XAML event handler names for server.txt actions:
  - `LoadServer_Click` -> `LoadServerTxt_Click`
  - `SaveServer_Click` -> `SaveServerTxt_Click`

### Validation
- BUILDER ADVANCED COMPACT FHD CONTRACT: PASS
- BUILDER FULL-APP SCROLL CONTRACT: PASS
- BUILDER UI 2.4 FIX6 CONTRACT: PASS
- FULL STATIC GATE: PASS

## Field TAK Hub Android 2.3.5 — Deployment 2.0 (development)

### Cel

Development release focused on the original one-QR deployment workflow: **SCAN → VERIFY → CHECK → DEPLOY → VERIFY**.

### Changes

- Added explicit `DeploymentPlan` and per-component deployment states.
- Added automatic Meshtastic channel hand-off after Meshtastic app readiness.
- Deployment resumes after returning from Android package installer, ATAK, or Meshtastic.
- Optional ATAK data/map package is no longer treated as a hard blocker.
- OpenTAK enrollment is tracked as a deployment step instead of a separate manual workflow.
- Final completion is gated by required deployment tasks and OTS network verification.
- Added Deployment 2.0 checklist to the Simple status screen.
- Version: Android 2.3.5 / versionCode 23005 / development channel.

### Platform limitations kept explicit

- Android package installation may require system confirmation and `REQUEST_INSTALL_PACKAGES`; the app cannot silently bypass Android installer controls.
- ATAK enrollment and Mission Package are handed to ATAK; stock Android does not expose authenticated ATAK state to Field TAK Hub.
- Meshtastic channel configuration is handed to the official Meshtastic app; Field TAK Hub does not directly control the radio.
