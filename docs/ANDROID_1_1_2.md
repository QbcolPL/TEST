# Aplikacja Android 1.1.2 i Builder: warstwy GPX w ATAK, kolor zespołu ze strony

Dwie sprawy zgłoszone po testach wersji 1.1.1.

## „Nie zaimportowano nieobsługiwanego pliku: punkty_taktyczne.gpx.gml”

**Przyczyna.** Poprawka z 1.1.1 była błędna. ATAK nazywa pobrany plik ostatnią częścią adresu i dopisuje do nazwy
rozszerzenie pierwszego typu ze swojej tabeli (`ResourceFile.MIMEType`) o tym samym Content-Type, chyba że nazwa już
się nim kończy (`ImportFileDownloader`). Typ `application/octet-stream`, wybrany w 1.1.1 jako „nieznany”, ATAK zna:
to typ plików GML (a także SHP i GeoPackage), a GML stoi w tabeli przed GPX. Stąd `punkty_taktyczne.gpx.gml`.
W 1.1.0 ten sam mechanizm dawał `punkty_taktyczne.gpx.zip`.

**Poprawka.** Każdy plik idzie z typem, który ATAK zamienia z powrotem na rozszerzenie tego pliku, albo z typem,
którego ATAK nie zna:

| Plik | Content-Type | Nazwa w ATAK |
|---|---|---|
| `.gpx` | `application/gpx+xml` | bez zmian |
| `.kml` | `application/vnd.google-earth.kml+xml` | bez zmian |
| `.kmz` | `application/vnd.google-earth.kmz` | bez zmian |
| `.zip` (paczki danych, połączenie z serwerem, ustawienia) | `application/zip` | bez zmian |
| `.dpk` | `application/zip` | `….dpk.zip` — jak przed 1.1.1; ATAK importuje ją jako paczkę danych |
| pozostałe (`.pref`, `.sqlite`, `.mbtiles`, `.p12`) i rozszerzenia pisane wielkimi literami | `application/x-fieldtakhub` (ATAK go nie zna) | bez zmian |

ATAK porównuje rozszerzenie z uwzględnieniem wielkości liter — `TRASA.GPX` z typem GPX dostałby nazwę
`TRASA.GPX.gpx`, więc idzie jako typ nieznany; importery ATAK wielkości liter nie sprawdzają.

Test `AtakImportTest` odtwarza nazewnictwo ATAK z tabelą typów ATAK-CIV 5.5.1.10 i sprawdza, że każdy plik z paczki
zachowuje nazwę, a typy z 1.1.0 i 1.1.1 dają `.gpx.zip` i `.gpx.gml`.

## Kolor zespołu w ATAK

**Jak było.** ATAK ma 14 stałych kolorów zespołu (`locationTeam`), a kolor strony w Builderze jest dowolny. Telefon
sam dobierał najbliższy kolor ATAK prostym porównaniem odcienia — Builder nie pokazywał, który kolor wyjdzie w ATAK,
i nie dało się go wybrać. Kolory różowe, malinowe i pomarańczowo-czerwone wychodziły jako czerwony.

**Builder.** Na karcie strony jest nowy wiersz **„Kolor w ATAK”**: lista „Automatycznie — z koloru strony” i 14
kolorów ATAK, a obok kropka i nazwa koloru, który telefon ustawi („w ATAK: Niebieski (Blue)”). Zmiana koloru strony od
razu zmienia podpowiedź. Builder zapisuje wynik w paczce (pole `AtakTeam` w `config.json`, także w kodzie offline).
Kolor wybrany ręcznie zapisuje się w projekcie i zmienia skrót wejścia paczki (paczka jest „nieaktualna”, trzeba ją
zbudować ponownie). Przy „Automatycznie” plik projektu i skrót się nie zmieniają.

**Dobór automatyczny** (Builder `AtakTeamSpec.Nearest`, telefon `Atak.nearestTeam` — ta sama lista i reguła):

1. Kolor prawie szary (nasycenie OKLab poniżej 0,035) → Biały — ATAK nie ma szarego ani czarnego zespołu.
2. W pozostałych: zespół najbliższego odcienia wzorcowego w przestrzeni OKLCh — najpierw odcień
   (2 × różnica / 180°), potem jasność, potem połowa różnicy nasycenia.
3. Każdy zespół ma kilka odcieni wzorcowych: kolor, którym rysuje go ATAK (`Icon2525cIconAdapter.teamToColor`, np.
   `#0000FF`, `#00007F`), i odcienie, które zwykle wybiera się dla tego koloru (np. `#2196F3`, `#2684FF` dla
   niebieskiego). Porównany tylko z czystymi kolorami ATAK typowy kolor strony trafiał w ciemny wariant albo sąsiedni
   odcień.

| Kolor strony | Kolor w ATAK |
|---|---|
| `#2684FF` (domyślny BLUFOR) | Niebieski (Blue) |
| `#EB4034` (domyślny OPFOR) | Czerwony (Red) |
| `#2ECC71`, `#A3CB38` | Zielony (Green) |
| `#F5B82E` | Żółty (Yellow) |
| `#FF9F43` | Pomarańczowy (Orange) |
| `#9B59B6` | Fioletowy (Purple) |
| `#E84393` | Fuksja (Magenta) |
| `#1FE0C5`, `#00CEC9` | Cyjan (Cyan) |
| `#10AC84` | Morski (Teal) |
| `#54A0FF`, `#5F27CD` | Niebieski (Blue) |
| `#FF6B6B` | Czerwony (Red) |
| szary, biały, czarny | Biały (White) |

**Telefon.** Ustawia w ATAK kolor z pola `AtakTeam` paczki. Paczki bez tego pola (ze starszego Buildera) i z nazwą,
której ATAK nie zna, dostają kolor najbliższy kolorowi strony — ten sam, który nowy Builder pokazuje na karcie, więc
wcześniej zbudowanych paczek nie trzeba budować ponownie, chyba że kolor ma być inny niż automatyczny. W kroku 2
(„ATAK: callsign, zespół, raportowanie”) i w ściągawce kolor jest po polsku z nazwą z ATAK: „Niebieski (Blue)” —
ATAK także w wersji polskiej podaje kolory zespołów po angielsku (ustawienie „Mój zespół”).

Kolor zespołu zmienia tylko „Wyślij do ATAK” (link ustawień). Plik `.pref` albo paczka danych `.zip` z innego źródła
(np. ustawienia wyeksportowane z ATAK) może nieść własny kolor zespołu i zmienić go przy imporcie.

## Kod

- Telefon: `Atak.downloadType` i `Atak.UNKNOWN_TYPE`; `Atak.nearestTeam` (nowa reguła), `Atak.canonicalTeam`,
  `Atak.teamLabel`, `Atak.identitySettings(callsign, team)`; `HubPackage.atakTeam` i `resolvedAtakTeam`;
  `FtakReader` czyta `AtakTeam`; testy `AtakImportTest`, `CoreTest`.
- Builder: `Services/Shell/AtakTeamSpec.cs` (lista kolorów ATAK, dobór, pozycje listy na karcie);
  `FactionProfileModel.AtakTeam` (w pliku projektu tylko kolor wybrany ręcznie); `WorkspaceSnapshotSpec`;
  `CleanFactionPackageEngine` (pole `AtakTeam` w `config.json` i w kodzie offline); `PackageInputSpec.SettingsText`;
  karta strony (`TacticalConfigPanel.FactionCards.cs`); testy `AtakTeamTests`.
- Wersja aplikacji 1.1.2 (kod 4).
