# Generator OPORD: elementy rozkazu na ptaszek i data z kalendarza

Zmiana z grudnia 2026 (Builder i aplikacja Android 1.2.0, ta sama paczka co FRAGO).

## Elementy rozkazu na ptaszek

Nie każdy scenariusz potrzebuje każdego punktu rozkazu. Na grze drużynowej klucz SARNEG jest zbędny, na grze sztabowej
już nie. Dlatego każdy punkt rozkazu ma przy tytule ptaszek „w rozkazie”.

- Nowy rozkaz ma zaznaczone wszystkie elementy.
- Ptaszek obowiązuje we wszystkich dniach rozkazu strony. Drugą stronę ustawia się osobno, na jej rozkazie.
- Odznaczony element zwija się do nagłówka z ptaszkiem i dopiskiem „poza rozkazem”. Pod spisem rozkazu widać listę
  „Poza rozkazem: …”, a rozdział bez żadnego elementu ma w spisie „poza rozkazem”.
- Wydruk A4, PDF, „Kopiuj na Discorda”, paczka strony, rozkaz przez Wi-Fi i FRAGO pomijają odznaczony element.
  Rozdział bez żadnego elementu nie ma nagłówka.
- Wpisana treść zostaje w projekcie, więc ponowne zaznaczenie ją przywraca.
- Teksty przykładowe w odznaczonych elementach nie liczą się w spisie rozkazu. „Wyczyść teksty przykładowe” ich nie
  rusza.
- Zmiana ptaszka zmienia rozkaz: paczka strony staje się nieaktualna, a FRAGO pokazuje element jako zmieniony.
- Bez ptaszka są data dnia, nazwa dnia i rejon, bo to tożsamość dnia.

Przełączniki w środku wiersza („Tabela składu w tym dniu”, „Dołącz w tym dniu”, „Dołącz mapę w tym dniu”) działają
jak dotąd, osobno dla każdego dnia. Ptaszek przy tytule wyłącza cały element we wszystkich dniach.

Panel „Pogoda i światło” ma ptaszek przy swoim tytule. Odznaczony zwija prognozę, kafelki i przycisk „Pobierz
prognozę”, a z wysyłanego rozkazu znika też akapit „Pogoda (METOC) …” dopisany do „B. Teren i pogoda”. Data i rejon
zostają, bo są w nagłówku dnia.

### Zapis

Lista wyłączonych elementów to pole `HiddenItems` rozkazu strony. Leży w pliku projektu `.fthproj` i w `opord.json`
(paczka i Wi-Fi). Pusta lista oznacza wszystkie elementy. Klucze nie zależą od języka:

| Rozdział | Element | Klucz |
| --- | --- | --- |
| Nagłówek | Klauzula | `header.classification` |
| Nagłówek | Numer rozkazu | `header.number` |
| Nagłówek | Wydano (DTG) | `header.dtg` |
| Nagłówek | Sztab wydający | `header.hq` |
| Nagłówek | Mapy | `header.maps` |
| Nagłówek | Harmonogram dnia | `header.schedule` |
| 1. Sytuacja | Pogoda i światło | `situation.weather` |
| 1. Sytuacja | A. Obszar zainteresowania | `situation.area` |
| 1. Sytuacja | B. Teren i pogoda | `situation.terrain` |
| 1. Sytuacja | C. Siły przeciwnika | `situation.enemy` |
| 1. Sytuacja | D. Siły własne | `situation.friendly` |
| 2. Misja | A. Opis fabularny | `mission.story` |
| 2. Misja | B. Zadanie główne | `mission.main` |
| 2. Misja | C. Zadania dodatkowe | `mission.extra` |
| 3. Wykonanie | A. Zamiar dowódcy | `execution.intent` |
| 3. Wykonanie | B. Koncepcja działania | `execution.concept` |
| 3. Wykonanie | C. Zadania pododdziałów | `execution.tasks` |
| 3. Wykonanie | D. Koordynacja i ROE | `execution.coordination` |
| 3. Wykonanie | E. Łańcuch dowodzenia | `execution.chain` |
| 3. Wykonanie | F. Skład oddziału | `execution.roster` |
| 4. Łączność i sygnały | A. Kanały łączności | `signals.channels` |
| 4. Łączność i sygnały | B. Kryptonimy obiektów | `signals.codenames` |
| 4. Łączność i sygnały | C. Słowa kodowe | `signals.codewords` |
| 4. Łączność i sygnały | D. Klucz SARNEG | `signals.sarneg` |
| 4. Łączność i sygnały | E. Hasła rozpoznawcze | `signals.challenge` |
| 4. Łączność i sygnały | F. Leczenie i respawn | `signals.medical` |
| 5. Logistyka | A. Zaopatrzenie i styl wyposażenia | `logistics.supply` |
| 5. Logistyka | B. Szpejlista | `logistics.gear` |
| 5. Logistyka | C. Wyposażenie specjalne | `logistics.special` |
| 5. Logistyka | D. Dojazd i parking | `logistics.travel` |
| 5. Logistyka | E. Regulamin gry | `logistics.rules` |
| Załączniki | Załącznik 1. Role drużynowe | `annex.roles` |
| Załączniki | Załącznik 2. Opracowanie zadań | `annex.tasks` |
| Załączniki | Załącznik 3. Mapa | `annex.map` |

Builder wysyła odznaczone elementy z pustymi polami (tekst pusty, przełącznik wyłączony, tabela pusta). Dlatego
telefon w każdej wersji ich nie pokazuje. Wyjątkiem jest blok „A. Kanały łączności”, do którego telefon dokłada kanały
strony z paczki. Aplikacja 1.2.0 czyta `HiddenItems` i z kluczem `signals.channels` pomija ten blok. Aplikacja 1.1.3
i starsze pokazują wtedy kanały z paczki.

Kod: katalog elementów i czyszczenie przy wysyłce — `Services/OpordElements.cs`; ptaszek w wierszu — `Row(…, element)`
i `ElementCheck` w `Services/OpordView.cs`; wydruk i Discord — `Services/OpordExport.cs`; telefon —
`OpordParser.hiddenItems` w `apps/android-hub/.../core/Opord.kt`.

## Data dnia z kalendarza

- Pole daty dnia (w nagłówku i w panelu „Pogoda i światło”) ma zapis DD-MM-RRRR, np. `21-12-2026`.
- Klik w pole otwiera mały kalendarz. Tydzień zaczyna się od poniedziałku, dzisiejszy dzień jest wyróżniony, a pod
  kalendarzem jest przycisk „Dziś”. Klik w dzień wpisuje datę i zamyka kalendarz.
- Datę można też wpisać ręcznie. Pole przyjmuje `21-12-2026`, `1-2-2027`, `21-12-26`, `21122026`, a także dawne
  `21.12.2026` i `2026-12-21`. Kalendarz przechodzi na wpisaną datę.
- Zła data dostaje bursztynową obwódkę, a rozkaz zostaje przy poprzedniej dacie. Po wyjściu z pola poprawna data
  wraca do zapisu DD-MM-RRRR.
- Klawiatura: Alt+↓ albo F4 otwiera i zamyka kalendarz, Esc i Enter go zamykają.
- Nowy rozkaz dostaje dzisiejszą datę systemową. Puste pole po wyjściu z niego też, podobnie jak pusta albo
  nieczytelna data w pliku projektu. Zapisany rozkaz z poprawną datą zostaje przy swojej dacie. „+ Nowy dzień” dostaje
  dzień po ostatnim dniu rozkazu, jak dotąd.
- Wydruk, Discord i FRAGO pokazują datę jak dotąd: `21.12.2026`.

Kod: `DateBox` w `Services/OpordView.Sections.cs`; formaty — `OpordScreenSpec.TryParseDate` i `DateFieldText`;
dzisiejsza data dla pustej daty — `OpordBuilderManager.EnsureDayShape`.

## Testy

- Builder: `FieldTakHub.Builder.Tests/OpordElementsTests.cs` — katalog elementów, zapis listy, czyszczenie pól przy
  wysyłce, wydruk, Discord, FRAGO, teksty przykładowe, formaty daty i dzisiejsza data.
- Telefon: `app/src/test/.../core/OpordElementsTest.kt` — blok kanałów z `HiddenItems` i bez niego.

## Jak sprawdzić

1. Nowy projekt → Generator OPORD: data dnia ma dzisiejszą datę w zapisie DD-MM-RRRR.
2. Klik w pole daty: otwiera się kalendarz. Wybierz dzień i sprawdź, czy zmieniła się data dnia w pasku dni.
   Wpisz `1-3-2027` i wyjdź z pola: pole pokazuje `01-03-2027`.
3. 4. Łączność i sygnały → odznacz „D. Klucz SARNEG”: wiersz się zwija, pod spisem widać „Poza rozkazem: D. Klucz
   SARNEG”. Dodaj drugi dzień i sprawdź, że tam też go nie ma.
4. „Drukuj / PDF” i „Kopiuj na Discorda”: bez SARNEG. Zbuduj paczkę i zeskanuj ją telefonem: w zakładce OPORD też
   bez SARNEG.
5. Odznacz „A. Kanały łączności”: telefon 1.2.0 nie pokazuje bloku kanałów w rozkazie. Ściąga nadal ma kanały
   z paczki.
6. Zaznacz element z powrotem: wraca z tą samą treścią.
