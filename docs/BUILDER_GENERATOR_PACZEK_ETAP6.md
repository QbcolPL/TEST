# Generator paczek .ftak: przeciąganie plików (etap 6 porządkowania modułu 1)

Do etapu 5 pliki do paczek trzeba było samemu wrzucić do właściwych podfolderów `source\` — przycisk
„📂 Otwórz folder source” otwierał Eksploratora, a resztę robił organizator. Etap 6 pozwala przeciągnąć pliki prosto
na ekran generatora paczek: Builder sam rozpoznaje, co to za plik, i kopiuje go do właściwego podfolderu.

## Gdzie upuszczać

- **Strefa w sekcji „3. Pliki wspólne”** — „Upuść tu APK, mapy offline, nakładki i certyfikaty — Builder sam
  rozłoży je do folderów”. Kliknięcie strefy (albo Enter, gdy jest zaznaczona klawiaturą) otwiera zwykłe okno
  wyboru plików, z filtrem na rozszerzenia, które paczka zabiera.
- **Gdziekolwiek na ekranie** generatora paczek — działa tak samo jak strefa. W czasie przeciągania strefa się
  podświetla, a dymek na dole lewej kolumny mówi, dokąd trafią pliki.
- **Karta strony** w sekcji „2. Strony konfliktu” (zwinięta albo rozwinięta) — pliki tylko dla tej strony. Karta
  podświetla się pod kursorem, dymek pisze „Upuść pliki dla strony BLUFOR”.
- Przy górnej i dolnej krawędzi lewej kolumny przeciąganie przewija ją — do kart stron i do strefy.

Pliki są **kopiowane** — oryginały zostają tam, skąd je przeciągnięto (także przy przeciąganiu z Shift).
Wyjątek: plik, który już leży w folderze `source\`, zmienia tylko podfolder (np. wspólna nakładka przeciągnięta
z `source\datapackage\` na kartę BLUFOR przechodzi do `source\factions\blufor\`).

## Dokąd trafia plik

Te same podfoldery co w pliku pomocy `source\README-WRZUC-PLIKI-TUTAJ.txt` i te same reguły rozpoznawania
aplikacji po nazwie co wiersze sekcji 3 i manifest wersji APK w paczce (`SourceDropSpec`):

| Plik | Wspólne pliki | Na karcie strony |
|---|---|---|
| `.apk` z „atak” w nazwie (bez „plugin” i „meshtastic”) | `ATAK\` | `ATAK\` |
| `.apk` z „meshtastic” w nazwie (bez „plugin” i „atak”) | `Meshtastic\` | `Meshtastic\` |
| inny `.apk` z „plugin” w nazwie | `plugins\` | `plugins\` |
| pozostałe `.apk` | `apk\` | `apk\` |
| `.pref` (ustawienia ATAK) | `ATAK\` | `factions\<strona>\` |
| `.mbtiles`, `.sqlite` (mapy offline) | `maps\` | `factions\<strona>\` |
| `.kml`, `.kmz`, `.gpx` (nakładki i trasy) | `datapackage\` | `factions\<strona>\` |
| `.zip` (paczki danych ATAK) | `datapackage\` | `factions\<strona>\` |
| `.p12` (certyfikaty serwera TAK) | `certs\` | `factions\<strona>\` |
| `.html` | główny folder `source\` | `factions\<strona>\` |

- **Aplikacje zostają wspólne** także po upuszczeniu na kartę strony: manifest wersji APK w każdej paczce powstaje
  ze wszystkich plików `.apk` w `source\`, więc aplikacja tylko jednej strony trafiłaby do wymagań paczek
  pozostałych stron bez samego pliku. Dymek o tym przypomina.
- Wszystko z `source\factions\<strona>\` trafia tylko do paczki tej strony — ta sama reguła co przy budowaniu
  (`PackageInputSpec.Includes`). Wiersz „Nakładki strony” w rozwiniętej karcie nazywa się teraz **„Pliki strony”**
  i liczy wszystkie takie pliki, nie tylko nakładki.
- **Pomijane** (bez kopiowania), z powodem w dymku: pliki, których paczka nie zabiera (np. `.pdf`, `.tif`,
  `.geojson`), gotowe paczki `.ftak` („to gotowe paczki — do folderu source trafiają pliki, z których paczka
  powstaje”) i kopie klucza podpisu `.fthkey` („wczytaj ją przyciskiem „📥 Wczytaj klucz” w karcie „Gotowość””).

## Foldery

Przeciągnięty folder Builder przegląda z podfolderami (bez plików ukrytych i systemowych, najwyżej 2000 plików —
dymek mówi, gdy było ich więcej). Pliki z folderu `out\` (gotowe paczki, plakaty) są pomijane, a pliki, które już
są w `source\`, zostają na swoim miejscu — przeciągnięcie całego folderu projektu niczego w `source\` nie przestawia.

## Ten sam plik, inny plik o tej samej nazwie

- Plik o tej samej nazwie, rozmiarze i czasie zapisu już jest w docelowym folderze — nic się nie dzieje
  („Te pliki już są w folderze source”). Kopia dostaje czas zapisu oryginału, więc ponowne przeciągnięcie tych
  samych plików niczego nie zmienia.
- W docelowym folderze jest **inny** plik o tej nazwie — Builder pyta raz o wszystkie takie pliki: „Tak” — zastąp,
  „Nie” — zostaw obecne (pozostałe pliki i tak zostaną dodane), „Anuluj” — nie dodawaj niczego.
- Dwa przeciągnięte pliki o tej samej nazwie do jednego folderu — zostaje pierwszy, drugi jest pominięty.
- Po dodaniu aplikacji Builder sprawdza, czy w `source\` nie ma teraz dwóch aplikacji ATAK albo Meshtastic: paczka
  zabrałaby obie, a w wymaganiach wersji wpisałaby tylko plik zapisany najpóźniej. Niczego sam nie usuwa — dymek
  podaje nazwy plików.

## Kopiowanie i dymek

- Kopiowanie idzie w tle; dymek pokazuje „Kopiuję 2 z 5: teren.mbtiles”, ile już skopiowano i pasek postępu.
  „Anuluj” przerywa — przerwana kopia znika, a pliki skopiowane wcześniej zostają.
- Plik powstaje najpierw jako `.nazwa.fthpart` obok celu i dopiero na końcu dostaje właściwą nazwę: przegląd folderu
  `source\` pomija nazwy zaczynające się od kropki, a paczka — rozszerzenie `.fthpart`, więc niedokończona kopia
  nie liczy się nigdzie (także gdy w tym czasie ktoś kliknie „⚡ Zbuduj paczki”).
- Wynik: „✓ Dodano 3 pliki” (albo „… do strony BLUFOR”) i lista, co do którego folderu trafiło, co pominięto
  i dlaczego. Dymek z samymi dobrymi wiadomościami znika po 12 s, z uwagami — zostaje do kliknięcia „✕”.
- Zaraz potem odświeżają się „Gotowość”, „Pliki wspólne”, „Paczki stron” (paczki stają się nieaktualne, gdy zmieniły
  się ich pliki) i liczba plików w kartach stron.

## Pola tekstowe i bezpieczeństwo przeciągania

- Pliki przeciągnięte nad pole tekstowe też trafiają do `source\`: ekran obsługuje zdarzenia podglądowe
  (`PreviewDragOver`, `PreviewDrop`), zanim zrobi to pole, więc pole nie wkleja przy tym ścieżki ani adresu.
  Przeciąganie zaznaczonego tekstu między polami działa jak dotąd.
- Builder zawsze zgłasza Eksploratorowi „kopię”, nigdy „przeniesienie” — przy przeniesieniu Eksplorator usunąłby
  oryginały, zanim skończy się kopiowanie w tle.
- Dane z innych programów bez listy plików (np. załączniki przeciągane z poczty) nie są przyjmowane — kursor pokazuje
  zakaz. Takie pliki trzeba najpierw zapisać na dysku.

## Kod

- `Services/Shell/SourceDropSpec.cs` — rodzaj pliku, folder docelowy, podpowiedź w czasie przeciągania, wynik
  w dymku, pytanie o pliki o tych samych nazwach; bez WPF.
- `Services/SourceDropCopier.cs` — rozwinięcie folderów, plan (co dokąd, co już jest, co w konflikcie),
  kopiowanie przez `.fthpart` z postępem i anulowaniem; bez WPF.
- `Services/SourceDropView.cs` — przeciąganie na ekranie, podświetlenia, okno wyboru plików, dymek.
- `MainWindow.xaml` — strefa `SourceDropZone` (z ramką `SourceDropFrame`) i dymek `DropToast`.
- `Services/TacticalConfigPanel.FactionCards.cs` — karty stron jako miejsca upuszczania (`FactionOfCard`) i wiersz
  „Pliki strony” (`FactionCardSpec.CountOwnFiles`).
- Testy: `PackageGeneratorStage6Tests` — reguły folderów (także zgodność z `PackagedExtensions`,
  `WorkspaceService.SourceFolders` i `PackageInputSpec`), teksty dymka, kopiowanie, konflikty, przenoszenie w `source\`,
  foldery, anulowanie bez pozostawionego `.fthpart`.
