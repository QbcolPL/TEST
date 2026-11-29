# Generator paczek .ftak: ekran spójny z resztą Buildera (etap 5 porządkowania modułu 1)

Po etapach 1–4 paczka strony zawiera to, co widać na ekranie, ma podpis i trafia do telefonów z jednego okna. Sam ekran
modułu 1 wyglądał jednak inaczej niż reszta Buildera: miał własne kolory (tło `#050F10`, akcent `#10E3ED`), duże
nagłówki z grafikami PNG, osobne karty „Status paczki”, „Ostatnie paczki .ftak” i „Podpis paczek”, pasek
„🎯 Generator paczek .ftak” z trzema przyciskami nad stronami i karty stron ze wszystkimi polami naraz. Etap 5 układa
ekran w trzy kroki i dwie karty po prawej, w kolorach i kształtach generatora map i programatora USB.

## Kolory i kształty

Ekran używa tej samej palety co pozostałe moduły (`TacticalConfigPanel.Brush*`). Test
`ScreenColorsAreTheSameAsInTheOtherModules` pilnuje, żeby kolory w `MainWindow.xaml` zgadzały się z kodem.

| Klucz w `MainWindow.xaml` | Pędzel w kodzie | Kolor | Do czego |
|---|---|---|---|
| `Bg` | `BrushCardBg` | `#091418` | tło ekranu (jak generator map i programator USB) |
| `Panel` | `BrushItemBg` | `#0F2025` | karty sekcji |
| `Input` | `BrushInputBg` | `#081316` | pola, przyciski, karty stron |
| `Border` | `BrushTileBorder` | `#1C4048` | obwódki kart |
| `InputBorder` | `BrushInputBorder` | `#1E424A` | obwódki pól i przycisków |
| `Accent` | `BrushAccent` | `#1FE0C5` | tytuły sekcji, znak „✓”, obwódka po najechaniu |
| `ButtonAccent` | `BrushButtonAccent` | `#2CE5D0` | przycisk „⚡ Zbuduj paczki”, wybrana ważność |
| `DarkText` | `BrushDarkFg` | `#061618` | napis na przycisku w kolorze akcentu |
| `Muted` | `BrushMutedText` | `#8AA8A4` | etykiety i podpowiedzi |

Uwagi są pomarańczowe (`#FAB040`, jak w oknie „Rozdaj paczkę”).

- Karty sekcji: tło `#0F2025`, obwódka `#1C4048`, zaokrąglenie 8 — jak karty generatora map. Tytuły sekcji: numer
  kroku i napis wielkimi literami w kolorze akcentu — jak sekcje programatora USB.
- Przyciski (style w `MainWindow.xaml`): `PrimaryButton` — „⚡ Zbuduj paczki”; `SecondaryButton` — ciemny
  z obwódką; `AccentButton` — napis i obwódka w kolorze akcentu („🎲 Nowy klucz”, „+ Dodaj kanał”); `LinkButton` —
  odnośniki „zmień”, „edytuj”, „📂 otwórz folder”; `IconButton` — 🗑, ▾, ✕; `SegmentButton` — przełącznik ważności.
  Najechanie rozjaśnia przycisk i podświetla obwódkę akcentem (zamiast jasnoniebieskiego tła Windows).
- Pola tekstowe w oknie głównym mają zaokrąglone rogi, a obwódka pola z kursorem ma kolor akcentu zamiast niebieskiego —
  także w generatorze map, OPORD i programatorze USB. Szablon pola jest taki sam jak domyślny (`PART_ContentHost`),
  więc pola wielowierszowe przewijają się jak dotąd.
- Ikona w nagłówku to ta sama ikona wektorowa co w pasku bocznym. Grafiki `Assets/navicons/` (package, server, certs)
  nie są już potrzebne i zostały usunięte.

## Układ ekranu

- **Nagłówek**: „Generator paczek .ftak”, jedno zdanie, co moduł robi, i znaczek stanu po prawej: „! Popraw przed
  budowaniem”, „! Nieaktualne: 1 z 2”, „✓ Paczki aktualne”, „Paczki jeszcze nie zbudowane” albo „Zbudowane: 1 z 2”.
- **Lewa kolumna**: 1. Wydarzenie, 2. Strony konfliktu, 3. Pliki wspólne.
- **Prawa kolumna**: „Gotowość” (z przyciskiem budowania) i „Paczki stron”.
- Kolumny przewijają się osobno — „Zbuduj paczki” zostaje na widoku przy długich kartach stron. Okno węższe niż
  900 punktów przewija się w poziomie, jak dotąd.

### 1. Wydarzenie

- Nazwa wydarzenia (`NameBox`, zapisuje się w projekcie jak dotąd).
- Ważność paczek: „bez limitu”, „24 h”, „48 h” albo „własna” — dopiero „własna” odsłania pole z liczbą godzin.
  Przycisk 6 h zniknął (6 h ustawisz przez „własna”). Po wczytaniu projektu zaznaczony jest przycisk, który pasuje
  do zapisanej liczby godzin.

### 2. Strony konfliktu

Karty stron jedna pod drugą. Rozwinięta jest jedna; pozostałe pokazują nazwę, kolor i jedną linię, np.
„OPFOR-MESH · bez serwera TAK · bez kanałów głosowych”. Kliknięcie karty ją rozwija, „▾” zwija.

Rozwinięta karta ma wiersze „etykieta — pole”:

| Wiersz | Pole |
|---|---|
| Nazwa strony | nazwa i przycisk „Kolor” (paleta RGB) |
| Kanał Meshtastic | nazwa kanału i „🎲 Nowy klucz” |
| Radio LoRa | jedna linia „EU 868 · Short fast · 3 skoki”; pod „zmień”: region, profil radia, skoki, własny link kanału, klucz kanału (Base64) i „🔌 Programuj płytki USB tej strony” |
| Serwer TAK | adres, z podpowiedzią „puste: tylko sieć Meshtastic” |
| Link rejestracji | link `tak://…` z panelu OpenTAK |
| Wysyłanie pozycji | stałe albo dynamiczne |
| Kanały głosowe | jedna linia „Dowodzenie (CH 1), Ratunkowy (CH 8)”; pod „edytuj” — tabela i „+ Dodaj kanał” |
| Telefon SOS | numer organizatora lub medyka |
| Nakładki strony | liczba plików w `source\factions\<strona>\` i „📂 otwórz folder” |

- Przy nazwie strony znacznik klucza kanału: „klucz prywatny”, „klucz publiczny”, „brak klucza”, „zły klucz” albo
  „kanał z linku”.
- Uwagi do pól (adres serwera, link rejestracji, nazwa kanału ponad 11 bajtów, klucz) pojawiają się pod polem — te same
  reguły co sprawdzenie przed budowaniem.
- 🗑 usuwa stronę po potwierdzeniu; pliki w `out\` i `source\factions\` zostają. Ostatniej strony nie da się usunąć.
- „+ Dodaj stronę”: nowa strona dostaje własny losowy klucz kanału, ustawienia radia, serwera i wysyłania pozycji
  ostatniej strony i pustą tabelę kanałów głosowych.
- Teksty kart powstają w bieżącym języku; przełącznik PL / EN buduje karty od nowa.

### 3. Pliki wspólne

Co z folderu `source` trafi do paczek: ATAK, Meshtastic, pluginy, mapy offline, nakładki i trasy, certyfikaty i inne
pliki oraz pominięte pliki. Przy brakującym pliku jest wyjaśnienie, co to znaczy dla telefonu (np. „Bez pliku APK
telefony muszą mieć już zainstalowany ATAK.”), przy plikach, które są, ich lista jest w podpowiedzi. Pod listą —
ścieżka folderu `source` i „📂 Otwórz folder source”.

### Gotowość

- Stan: „✓ Gotowe do zbudowania” albo „! Popraw przed budowaniem” z powodem (te same reguły co dotąd).
- Wiersze: strony konfliktu, pliki wspólne jedną linią („ATAK, 2 pluginy, mapa offline”), serwer TAK, uwagi do
  ustawień stron, pominięte pliki.
- **Podpis paczek**: skrót klucza (albo „powstanie przy budowaniu” / „klucz nieczytelny”), krótka podpowiedź
  i przyciski „💾 Kopia klucza” i „📥 Wczytaj klucz” — to, co dotąd było osobną kartą. Pełny opis i pełny odcisk
  są w podpowiedzi.
- **„⚡ Zbuduj paczki (2)”** (przy jednej stronie „⚡ Zbuduj paczkę”) — paczki wszystkich stron z tego, co widać na
  ekranie. Pod przyciskiem: ważność i miejsce zapisu („bez limitu ważności · zapis do folderu out”), a po budowaniu
  wynik, np. „✓ Zbudowano 2 paczki w folderze out\ · podpisane kluczem 2d1f e846 56a8 606c”. Wynik jest krótszy niż
  dawny komunikat paska (bez liczby zasobów i profilu APK).
- Budowanie nie otwiera już folderu w Eksploratorze — gotowe paczki pokazuje karta „Paczki stron”, a folder otwiera
  „📂 Otwórz folder paczek”.

### Paczki stron

Każda strona z jej paczką z `out\<STRONA>\`:

| Stan | Kiedy |
|---|---|
| ○ nie zbudowana | w folderze strony nie ma paczki |
| ✓ aktualna | paczka powstała z tego, co jest teraz na ekranie i w folderze `source` |
| ! nieaktualna — zmiany po budowaniu | od budowania zmieniły się ustawienia strony, nazwa wydarzenia, ważność, rozkaz OPORD albo pliki strony |
| ! zbuduj ponownie — ze starszej wersji Buildera | paczka sprzed etapu 5 (bez skrótu wejścia) |
| ! wygasła — zbuduj ją ponownie | minęła ważność zapisana w paczce — telefon jej już nie przyjmie |

- Pod stanem: kiedy zbudowana, rozmiar, podpis i do kiedy ważna („dziś 14:02 · 12,4 MB · podpisana · ważna do jutra 14:02”).
- „📤 Rozdaj” otwiera okno „Rozdaj paczkę” tej strony, „🖨 Plakat” — to samo okno przewinięte do plakatu A4. Gdy paczka
  nie jest aktualna, Builder najpierw buduje paczkę tej strony — jak dawny przycisk „📤 Rozdaj paczki”, tylko dla
  jednej strony.
- Gdy działa serwer Wi-Fi paczek, pod listą jest jego adres i liczba pobrań (dawniej w pasku nad stronami).

## Skąd Builder wie, że paczka jest nieaktualna

Builder zapisuje w `config.json` każdej paczki pole `buildInputSha256` — skrót SHA-256 tego, z czego paczka powstała
(`PackageInputSpec`):

- nazwa wydarzenia i ważność paczek,
- ustawienia strony, które trafiają do paczki: nazwa, kolor, wysyłanie pozycji, region, profil radia, skoki, nazwa,
  link i klucz kanału, serwer TAK, link rejestracji, telefon SOS i kanały głosowe (ustawienia plakatu i adres Wi-Fi
  paczki go nie zmieniają),
- rozkaz OPORD strony (treść pliku `%LOCALAPPDATA%\FieldTakHub\opord_<strona>.json`, który generator OPORD zapisuje
  przy każdej zmianie),
- pliki strony z folderu `source`: ścieżka i treść (SHA-256) plików do 4 MB, a większych — rozmiar i czas zapisu.

Co 3,2 s, gdy widać moduł, Builder liczy ten sam skrót z ekranu i porównuje go z paczką. Treść małych plików jest
porównywana zamiast czasu zapisu, bo Ctrl+S zapisuje rozkazy OPORD stron ponownie (bez zmian) — paczka nie staje się
przez to nieaktualna. Znaczniki plików zostają w pamięci, dopóki plik się nie zmieni, więc przegląd nie czyta plików
od nowa.

Wybór plików do paczki i do skrótu to jedna funkcja (`PackageInputSpec.Includes`): zapis paczki korzysta z niej
zamiast z własnej kopii reguł. Przed budowaniem Builder tworzy też rozkaz OPORD każdej strony, która go jeszcze nie ma,
żeby plik rozkazu nowej strony był w paczce od pierwszego budowania.

Telefon pomija pole `buildInputSha256` (format: [`FTAK_FORMAT.md`](FTAK_FORMAT.md)).

## Usunięte

- Pasek „🎯 Generator paczek .ftak” z przyciskami „📤 Rozdaj paczki”, „📂 Wspólny folder Stron”, „⚡ Buduj Wszystkie
  Strony”, linią wyniku i stanem serwera Wi-Fi (`BuilderUiSimplifier`, ok. 200 wierszy) — ich miejsca są wyżej.
- Karty „Status paczki”, „Ostatnie paczki .ftak” i „Podpis paczek” w `MainWindow.xaml`.
- Dawne karty stron w `TacticalConfigPanel.cs` (ok. 640 wierszy) — nowe są w `TacticalConfigPanel.FactionCards.cs`.
- 57 nieużywanych tłumaczeń dawnego ekranu w słowniku `BuilderI18n`.
- Grafiki `Assets/navicons/` (package, server, certs).

Pliki pomocy, które Builder zapisuje w projekcie (`source\README-WRZUC-PLIKI-TUTAJ.txt`, `README.md`), wymieniają
teraz nowe przyciski.

## Testy

`FieldTakHub.Builder.Tests/PackageGeneratorStage5Tests.cs`:

- skrót wejścia: tylko ustawienia, które trafiają do paczki; ta sama kolejność plików i ukośniki dają ten sam skrót,
  inna treść pliku, rozkaz albo ustawienia — inny; wybór plików jak przy zapisie paczki (pliki innych stron, własne
  nakładki strony);
- stany paczek stron (aktualna, nieaktualna, ze starszego Buildera, wygasła, nie zbudowana), najnowsza paczka strony,
  tekst ważności;
- znaczek w nagłówku, wiersze „Gotowości”, linia wyniku budowania, wiersz podpisu;
- teksty kart stron: linia zwiniętej karty, radio, kanały głosowe, znacznik klucza, nakładki strony;
- przyciski ważności i napis na przycisku budowania;
- znacznik treści pliku (ta sama treść zapisana ponownie — ten sam znacznik) i odczyt skrótu i ważności z gotowej paczki;
- ekran: kolory `MainWindow.xaml` = pędzle `TacticalConfigPanel`, style przycisków używane w kodzie są w oknie,
  każdy stały tekst ekranu ma tłumaczenie w słowniku, w kodzie nie ma dawnego paska, a paczka zapisuje skrót wejścia;
- pliki pomocy wymieniają nowe przyciski.

## Do sprawdzenia po zbudowaniu

1. Ekran modułu 1 ma te same kolory co generator map i programator USB; przyciski po najechaniu podświetlają obwódkę.
2. „1. Wydarzenie”: „24 h” — pod przyciskiem budowania „ważne 24 h od zbudowania · zapis do folderu out”; „własna” —
   pojawia się pole godzin. Po zapisaniu i ponownym wczytaniu projektu zaznaczony jest ten sam przycisk.
3. Karty stron: kliknięcie zwiniętej karty ją rozwija; „zmień” przy radiu i „edytuj” przy kanałach głosowych
   odsłaniają szczegóły; „+ Dodaj stronę” dodaje rozwiniętą kartę ze znacznikiem „klucz prywatny”.
4. „⚡ Zbuduj paczki” — w „Paczki stron” każda strona „✓ aktualna”, nagłówek „✓ Paczki aktualne”.
5. Zmień telefon SOS strony — w ciągu kilku sekund jej paczka jest „nieaktualna — zmiany po budowaniu”; cofnij zmianę —
   znowu „aktualna”. To samo przy wrzuceniu pliku `.kml` do `source\factions\<strona>\`.
6. Ctrl+S bez zmian — paczki zostają „aktualne”.
7. „📤 Rozdaj” przy nieaktualnej paczce — Builder buduje paczkę tej strony i otwiera okno „Rozdaj paczkę”;
   „🖨 Plakat” — okno otwiera się na plakacie.
8. Ważność 24 h i paczka sprzed doby — „wygasła — zbuduj ją ponownie”.
9. PL / EN w pasku bocznym — cały ekran, karty stron i karty po prawej zmieniają język.

## Pliki

| Plik | Zmiana |
|---|---|
| `MainWindow.xaml`, `MainWindow.xaml.cs` | nowy układ ekranu, paleta i style jak w pozostałych modułach, przyciski ważności |
| `Services/TacticalConfigPanel.FactionCards.cs` | nowy: karty stron (zwijane, wiersze „etykieta — pole”, „zmień”, „edytuj”) |
| `Services/TacticalConfigPanel.cs` | klasa podzielona na dwa pliki; bez dawnych kart; lista plików `source` ze znacznikami treści, skrót wejścia stron |
| `Services/PackageStatusView.cs` | przepisany: nagłówek, „Gotowość”, „3. Pliki wspólne”, „Paczki stron”, budowanie i otwieranie okna strony |
| `Services/PackageSigningView.cs` | wiersz „Podpis paczek” w „Gotowości” zamiast osobnej karty |
| `Services/PackageFreshness.cs` | nowy: znaczniki treści plików i rozkazu, skrót wejścia i ważność z gotowej paczki |
| `Services/Shell/PackageGeneratorScreenSpec.cs` | nowy: skrót wejścia, stany paczek stron, teksty kart stron, ważność, nagłówek, wynik budowania |
| `Services/Shell/PackageStatusSpec.cs` | wiersze z miejscem na ekranie, linia plików wspólnych, ważność paczki |
| `Services/Shell/PackageSignatureSpec.cs` | teksty wiersza „Podpis paczek” |
| `Services/BuilderUiSimplifier.cs` | bez dawnego paska; skrót wejścia w `config.json`; wspólne reguły wyboru plików; rozkazy OPORD przed zapisem; krótszy wynik budowania |
| `Services/PackageDistributionWindow.cs` | `ShowPoster` — okno przewinięte do plakatu |
| `Services/BuilderLocalizationAndOpordEngine.cs` | tłumaczenia nowego ekranu, bez 57 nieużywanych |
| `Services/WorkspaceService.cs` | pliki pomocy z nowymi przyciskami |
| `Assets/navicons/*.png` | usunięte |
| `FieldTakHub.Builder.Tests/PackageGeneratorStage5Tests.cs` | nowy |
