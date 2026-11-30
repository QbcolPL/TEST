# Generator OPORD: rozkaz w pliku projektu i nowy ekran (etap 1 porządkowania modułu OPORD)

Do etapu 1 rozkaz każdej strony żył tylko w `%LOCALAPPDATA%\FieldTakHub\opord_<strona>.json` — jednym pliku na
komputer, wspólnym dla wszystkich projektów. Otwarcie innego projektu zostawiało stary rozkaz, plik `.fthproj`
przeniesiony na inny komputer przychodził bez rozkazu, a zmiana nazwy strony dawała jej nowy, pusty rozkaz. Ekran
był długim formularzem, który kilka warstw kodu przerabiało po napisach: podmieniało pola łączności, dokładało
własną tabelę kanałów (gubioną po ponownym uruchomieniu) i wstrzykiwało Załącznik 3 z mapą (też gubiony).

Etap 1 przenosi rozkazy do pliku projektu i zastępuje ekran nowym, zbudowanym według kanwy z przeglądu modułu.

## Rozkaz w pliku projektu

- Rozkazy **wszystkich stron** zapisują się w pliku projektu `.fthproj` (Ctrl+S) i w autozapisie sesji — w polu
  `opord`:

  ```json
  "opord": {
    "format": 1,
    "sides": [ { "TargetFaction": "BLUFOR", "EventName": "…", "Days": [ … ], "ActiveDayIndex": 0 } ],
    "images": { "<sha256>": { "mime": "image/png", "data": "<base64>" } }
  }
  ```

  Rozkaz strony ma te same pola co `opord.json` w paczce. Obraz mapy z Załącznika 3 leży w projekcie raz, pod skrótem
  SHA-256 swojej treści — dzień trzyma tylko skrót (`Annex3MapImageId`), więc kopia dnia nie podwaja obrazu.
- **Otwarcie projektu** (Ctrl+O, ostatni projekt, przywrócona sesja) podmienia rozkazy na te z projektu. **Nowy projekt**
  (Ctrl+N) zaczyna bez rozkazów — strona dostaje nowy rozkaz przy pierwszym otwarciu ekranu.
- **Dawne rozkazy.** Projekt bez pola `opord` (zapisany przed etapem 1) i autozapis sesji sprzed aktualizacji dostają
  rozkazy z `%LOCALAPPDATA%\FieldTakHub\opord_*.json` — te same, które dawny Builder pokazywał w każdym projekcie.
  Builder tych plików już nie zapisuje ani nie usuwa. Po pierwszym uruchomieniu po aktualizacji projekt ma więc
  niezapisane zmiany (●): to rozkazy, których plik projektu jeszcze nie ma — Ctrl+S zapisuje je w projekcie.
- **Zmiana nazwy strony** w karcie generatora paczek przenosi jej rozkaz pod nową nazwę (z „Drużyna BLUFOR” w polu
  „Kto”). Gdy nowa nazwa jest już zajęta przez inną stronę, rozkaz czeka pod ostatnią własną nazwą.
- Znacznik w nagłówku ekranu: „Zapisano w projekcie · 14:32”, „Niezapisane zmiany · Ctrl+S” albo „Projekt bez
  pliku · Ctrl+S”. Każda zmiana w rozkazie oznacza projekt jako niezapisany, jak zmiana w innych modułach.
- Podpis projektu (znacznik niezapisanych zmian) nie liczy dnia otwartego na ekranie ani kopii obrazów — samo
  przełączenie dnia nie jest zmianą projektu.
- **Kopie w `source\factions\`.** Do etapu 1 Builder zapisywał tam `opord_<strona>.json` i `OPORD_<STRONA>.html` —
  trafiały do paczki strony jako drugi, nieaktualny rozkaz i liczyły się w „Pliki strony”. Teraz usuwa dokładnie te
  dwa pliki przy budowaniu paczek i przy nowym projekcie; inne pliki z „opord” w nazwie zostają. Rozkaz do paczki
  i do folderu `out\<STRONA>\` powstaje z rozkazu w projekcie.

## Nowy ekran

- **Nagłówek:** „Rozkaz OPORD”, przełącznik stron konfliktu (strony z karty generatora paczek) i znacznik zapisu.
- **Pasek dni:** dzień z ✓ jest w rozkazie (wydruk, Discord, paczka, telefon); kliknięcie ✓ pomija dzień. Nazwa
  dnia z datą: „Dzień 1 · ndz 29.11”. „+ Nowy dzień” robi kopię otwartego dnia na dzień po ostatnim — te same teksty
  i tabele, nowy klucz SARNEG, bez pogody poprzedniego dnia (dawny „+” wpisywał wzory „…na Dzień 2” zamiast
  wpisanej treści). „⋯” — zmień nazwę, duplikuj (dokładna kopia z „(kopia)”), usuń (z pytaniem; nie ostatni dzień).
  Obok: „W rozkazie: 2 z 3 dni” i przyciski „🖨 Drukuj / PDF”, „📡 Udostępnij przez Wi-Fi”, „💬 Kopiuj na Discorda”.
- **Spis rozkazu** po lewej: 0 Nagłówek, 1 Sytuacja, 2 Misja, 3 Wykonanie, 4 Łączność i sygnały, 5 Logistyka,
  Z Załączniki. Przy sekcji: liczba tekstów przykładowych („3 przykłady”), „do uzupełnienia” (sekcja bez treści),
  ✓ albo lista dołączonych załączników („role · zadania · mapa”). W wąskim oknie spis jest nad sekcją.
- **Jedna sekcja naraz**, z nagłówkiem „1. SYTUACJA”, datą dnia („niedziela 29.11.2026”) i przejściem do sąsiednich
  sekcji na dole („‹ 0. Nagłówek”, „2. Misja ›”). Pole ma opis po lewej (w wąskim oknie — nad polem) i podpowiedź,
  co wpisać.

## Teksty przykładowe

Nowy rozkaz dostaje wzory treści, żeby było widać, co wpisać. Do etapu 1 trafiały one niezauważone na wydruk,
do paczki i na telefon. Teraz pole z wzorem ma pomarańczową obwódkę i znaczek „tekst przykładowy”, a spis liczy
takie pola w każdej sekcji. „Wyczyść teksty przykładowe” w sekcji usuwa wzory (po polsku i po angielsku, także
wzory dawnego „+” z numerem dnia) — tekst wpisany przez organizatora zostaje. Tabela składu i tabela słów kodowych
równe wzorom też liczą się jako tekst przykładowy.

## Sekcje

- **0 Nagłówek:** klauzula (Jawne / Tajne — tylko dla strony, z tekstem klauzuli do zmiany), numer rozkazu, data
  dnia (29.11.2026, 29.11.26 albo 2026-11-29; zła data — pomarańczowa obwódka), DTG z „ustaw teraz”, sztab wydający,
  mapy, harmonogram dnia.
- **1 Sytuacja:** panel pogody i światła — rejon dnia (miejscowość albo obszar AO zaznaczony w generatorze map, z MGRS;
  „zmień rejon”), data i „Pobierz prognozę”. Cztery kafelki: Słońce (wschód–zachód, BMNT, EENT), Księżyc (faza,
  oświetlenie, „jasna noc” / „ciemna noc (zalecana podczerwień)”), temperatura (z odczuwalną, wilgotnością
  i opadami), wiatr (kierunek, porywy). Pod nimi: warunki, źródło („Open-Meteo · pobrano 29.11 14:31”) i ostrzeżenie,
  gdy pogoda jest na inny dzień niż data dnia. Prognoza dopisuje do pola „B. Teren i pogoda” jeden akapit
  „Pogoda (METOC) 29.11.2026: …”, a kolejna podmienia tylko ten akapit (także dawny blok „🌦️ [PROGNOZA POGODY…]”).
  „📍 Wstaw punkty z mapy” dopisuje do pola A nazwane punkty z generatora map z ich MGRS.
- **2 Misja:** opis fabularny, pola 5W (Kto, Co, Kiedy, Gdzie, Po co) i podgląd „TAK ZADANIE BRZMI W ROZKAZIE” —
  zadanie główne powstaje zawsze z tych pól (dawniej przełączenie języka nadpisywało tekst wpisany ręcznie), zadania
  dodatkowe.
- **3 Wykonanie:** zamiar dowódcy, koncepcja działania, zadania pododdziałów, koordynacja i ROE, łańcuch dowodzenia
  i tabela składu (przełącznik „Tabela składu w rozkazie”, role z listy Załącznika 1, „+ Dodaj osobę”). Usunięte
  wiersze składu nie wracają już po ponownym otwarciu rozkazu.
- **4 Łączność i sygnały:** A — kanał Meshtastic, serwer TAK i numer SOS strony oraz kanały głosowe z karty strony
  („Zmień w karcie strony BLUFOR ›” otwiera generator paczek z rozwiniętą kartą); przełącznik „Własne kanały w tym
  rozkazie” daje dniowi własną tabelę (na start kopia kanałów z karty), zapisywaną w projekcie. B — kryptonimy,
  C — słowa kodowe (litera, cyfra, słowo alarmowe; usunięte wiersze nie wracają), D — klucz SARNEG: 10 różnych liter
  (polskie znaki bez ogonków), opis błędu („wpisano 8 z 10 liter”, „litery się powtarzają: E, O”), siatka liter
  i cyfr, „🎲 Losuj nowy klucz”; każdy nowy dzień ma własny losowy klucz (pierwszy dzień miał zawsze „PRZEDMIOTY”).
  E — hasła rozpoznawcze, F — leczenie i respawn.
- **5 Logistyka:** zaopatrzenie, szpejlista, wyposażenie specjalne, dojazd i parking, regulamin gry (link).
- **Załączniki:** 1 — role drużynowe (przełącznik, tabela, „Przywróć listę ról”), 2 — opracowanie zadań, 3 — mapa:
  „Pobierz arkusz z generatora map” (obraz arkusza w obecnym stanie generatora) albo „📂 Wczytaj obraz…” (PNG, JPG,
  BMP), podgląd, tytuł i opis. Obraz PNG albo JPG do 2400 px i 3 MB zostaje bez zmian; inne Builder zapisuje jako
  JPG (najwyżej 2400 px).
  Mapa trafia na wydruk (osobna strona) i na telefon.

Wszystkie teksty ekranu są po polsku i po angielsku; po zmianie języka ekran rysuje się od nowa, a wzory treści
w rozkazie zmieniają język (tekst organizatora zostaje).

## Rozkaz do wysłania

Wydruk A4 / PDF, Discord, `opord.json` i `opord.html` w paczce strony oraz rozkaz przez Wi-Fi powstają z tej samej
kopii rozkazu (`OpordExport.Prepare`), w wątku interfejsu (do etapu 1 wydruk do paczki powstawał w wątku budowania
i czytał okno z niewłaściwego wątku):

- **Wydruk** ma te same sekcje i litery co ekran i pomija puste pola. Nowe na wydruku: zadania pododdziałów,
  koordynacja i ROE, mapy, tabela słów kodowych, tabela kanałów dnia z linią Meshtastic / serwer TAK / SOS, siatka
  SARNEG, regulamin gry, Załącznik 3 z obrazem. Tylko dni z ✓; bez zaznaczonych dni — dzień otwarty na ekranie.
- **Telefon** (`Opord.kt`) dostaje uzupełnione pola **każdego** dnia w rozkazie, nie tylko otwartego na ekranie:
  kanały dnia (główny, zapasowy, HQ: częstotliwość z pasmem, rola z tonem), tabelę własnych kanałów, zadanie główne,
  rejon z obszaru AO, gdy dzień nie ma miejscowości, i nazwę wydarzenia z ekranu generatora paczek.
- **Bez ukrytych wzorów:** dawne pola ogólne rozkazu (sprzed dni) są w kopii puste — telefon brał z nich wzory, gdy
  pole dnia było puste (np. częstotliwości PMR 446.00625, „Operacja Taktyczna”). Wiersz składu ma „Callsign” równy
  „Operator / zespół” (telefon czyta „Callsign” pierwszy, a było w nim zawsze „ALFA-1”). Gdy prognoza się nie uda,
  rozkaz nie dostaje wymyślonej pogody — tylko Słońce i Księżyc policzone w Builderze, z takim podpisem.
- **Skrót rozkazu w `config.json`** paczki (`opordSummary`) pochodzi z pierwszego dnia w rozkazie, a nie z dawnych
  pól ogólnych.
- **Znacznik rozkazu** w skrócie wejścia paczki (aktualność paczek stron) liczy się z treści rozkazu w projekcie —
  bez dnia otwartego na ekranie; ta sama treść to ten sam znacznik także po ponownym uruchomieniu.

## Pogoda

- Rejon: miejscowość dnia (wyszukiwana w Open-Meteo) albo — bez miejscowości — środek obszaru AO z generatora map.
  Bez jednego i drugiego Builder prosi o rejon. Dawny punkt domyślny 49,8494° N 18,8127° E (Bielsko-Biała) zniknął
  z nowych dni, a w dniach z plików jest czyszczony, gdy dzień nie ma pogody ani miejscowości.
- Prognoza na dziś i 15 kolejnych dni; dla dat sprzed ponad tygodnia — archiwum Open-Meteo. Gdy pogody nie ma
  (brak internetu, data za daleko, brak danych), Builder mówi, co się stało, a Słońce i Księżyc liczy zawsze sam.

## Usunięte

- `Services/BuilderLocalizationAndOpordEngine.UiPart.cs` (2 865 linii): dawny formularz, `V34CleanOpordUiTransformer`,
  `V34CleanOpordCommsStore`, `V34CleanAnnex3AndDiscordEngine`, zapis rozkazów do `source\factions\`, przycisk
  „Zapisz w .FTAK”.
- Z silnika: `SaveAllOpordsToDisk` (zapis do `%LOCALAPPDATA%` przy każdym zapisie projektu), `DrawRandomWord`,
  `MetocReportData`, `TryExtractAoCenterFromMapStudio` (rejon zgadywany ze średniej punktów z plików GPX / KML
  w `source\` — teraz rejon to obszar AO z generatora map), `Annex3MapImagePath`; z `BuilderUiSimplifier.cs` —
  `ShowOpordView`.
- `V34CleanOpordDataEngine` zostaje tylko z nazwami stron i przejściem na ekran rozkazu.

## Na później

- ✅ Etap 2: rozkaz przez Wi-Fi przez zabezpieczony serwer paczek `:8766` zamiast osobnego `:8769` —
  `docs/BUILDER_OPORD_ETAP2.md`.
- ✅ Etap 3: podział `BuilderLocalizationAndOpordEngine.cs` na pliki tematyczne (tłumaczenia, SARNEG, pogoda, modele
  rozkazu; serwer LAN zniknął w etapie 2) — `docs/BUILDER_OPORD_ETAP3.md`.

## Kod

- `Services/Shell/OpordScreenSpec.cs` — sekcje i ich numery, daty dni, zdanie zadania z pól 5W, klucz SARNEG,
  kanały, znacznik zapisu, teksty pogody i akapit METOC; bez WPF.
- `Services/OpordSamples.cs` — pola tekstowe sekcji, rozpoznawanie, liczenie i czyszczenie tekstów przykładowych,
  tabele wzorów.
- `Services/OpordProjectStore.cs` — pole `opord` w projekcie i autozapisie, przeniesienie dawnych rozkazów, obrazy map,
  zmiana nazwy strony, znaczniki rozkazów dla aktualności paczek, usuwanie kopii z `source\factions\`.
- `Services/OpordExport.cs` — kopia do wysłania, `opord.json`, skrót do `config.json`, wydruk A4, Discord.
- `Services/OpordView.cs`, `OpordView.Sections.cs`, `OpordView.Share.cs` — ekran: nagłówek, dni, spis, sekcje,
  okno Wi-Fi.
- `Services/BuilderLocalizationAndOpordEngine.cs` — modele rozkazu (nowe: `OpordChannelRow`, `CustomChannels`,
  `Annex3MapImageId`, `MetocSource`, `MetocForDate`), `OpordBuilderManager` (rozkazy w pamięci, nowy dzień,
  duplikat, wzory PL/EN, serwer `:8769`), pogoda `OpordMetocWeatherService.FetchAsync` (od etapu 3 — `OpordModels.cs`,
  `OpordBuilderManager.cs`, `OpordMetocWeatherService.cs`).
- `Services/TacticalConfigPanel.cs` — `BuildFullWorkspaceStateJson` / `ApplyFullWorkspaceStateJson` z polem `opord`;
  `TacticalConfigPanel.FactionCards.cs` — zmiana nazwy strony, `FocusFactionCard`.
- `Services/TacticalMapGeneratorView.cs` — obszar AO i nazwane punkty mapy dla rozkazu.
- Testy: `OpordStage1Tests` — sekcje, daty, zdanie zadania, SARNEG, kanały, znacznik zapisu, pogoda i akapit METOC,
  teksty przykładowe, nowy dzień i duplikat, zmiana nazwy strony, odczyt rozkazu z projektu, znaczniki, podpis
  projektu, wydruk, Discord i skrót do `config.json`, brak dawnych warstw w kodzie.
