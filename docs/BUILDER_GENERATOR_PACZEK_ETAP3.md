# Generator paczek .ftak: bez ukrytego układu 2.3 (etap 3 porządkowania modułu 1)

Na ekranie modułu 1 widać nagłówek, wydarzenie, strony konfliktu i status paczki. Pod spodem okno zawierało jednak
cały dawny Builder 2.3: lewy pasek nawigacji, górny pasek, przełącznik trybu, sekcje 2 i 3, osiem paneli trybu
zaawansowanego, karty kodu QR i chmury oraz kilkadziesiąt niewidocznych pól — razem z silnikiem, który budował
z nich paczki .ftak v2. Builder wstawiał strony konfliktu w miejsce ukrytej karty „Konfiguracja Meshtastic”
(szukał jej po napisie), a potem przy starcie, przy przełączaniu modułów i przy każdym przebiegu układu okna
chował po napisach przyciski i karty tego układu.

Etap 3 usuwa ten układ i silnik. Paczki stron buduje to samo co wcześniej (`CleanFactionPackageEngine`),
więc ich zawartość się nie zmienia.

## Co widać inaczej

- Pod stronami konfliktu nie ma zdania „Tryb prosty: pokazuje tylko opcje potrzebne do przygotowania i dystrybucji
  pakietu polowego.” — przełącznika trybu od dawna nie było na ekranie.
- Sekcja nazywa się „Informacje o wydarzeniu” (bez „1.”) — sekcji 2 i 3 już nie ma.
- Karta „Status paczki” kończy się zdaniem „Gotowe paczki rozdasz przyciskiem „📤 Rozdaj paczki”: przez Wi-Fi
  z tego komputera, link z chmury, plik albo plakat A4.” Wcześniej odsyłała do ukrytych kart LAN i chmury.
- Po przełączeniu na EN nagłówek, sekcja wydarzenia i karty w prawej kolumnie są po angielsku.
  Wcześniej zostawały po polsku — ich teksty szły przez drugi, nieużywany już system tłumaczeń.

## Co zniknęło z okna (było ukryte)

- dawny lewy pasek nawigacji (Paczka, Server, Meshtastic, ATAK, Certyfikaty, Ustawienia) z grafiką
  i górny pasek z „BETA” i przełącznikiem PL / EN;
- przełącznik „Tryb Buildera” (prosty / zaawansowany) i przycisk „Importuj .FTAK”;
- sekcja „2. Zawartość paczki” (sześć kart ze stałymi wartościami) i „3. Dodatkowe opcje”
  (Package ID, wersja, Publisher, Max downloads);
- panele trybu zaawansowanego: serwer TAK (server.txt, test serwera), zakres wersji ATAK, foldery projektu,
  Meshtastic (tryb, rola, model, link kanału), Gateway, enrollment, bezpieczeństwo (odcisk, eksport i import klucza)
  i ustawienia (język, aktualizacje, naprawa folderów);
- karty „Kod QR” (dystrybucja LAN na porcie 8765) i „Dystrybucja zewnętrzna / chmura”;
- dolny pasek („Wyczyść wszystko”, „Generuj paczkę .FTAK”) i niewidoczne pola silnika 2.3.

Ustawienia, które trafiają do telefonu, i rozdawanie paczek przejęły w etapach 1–2 karty stron konfliktu i okno
„Rozdaj paczkę”. Pozostałe pola (np. Package ID, Publisher, zakres wersji ATAK) czytał tylko silnik 2.3.

## Usunięty silnik 2.3

| Co | Pliki |
|---|---|
| budowanie paczki .ftak v2 z podpisem (nic go nie wywoływało) | `FtakPackageBuilder`, `MissionPackageBuilder`, `SourceAnalyzer`, `SourceFileFilter` |
| serwer LAN na porcie 8765 i QR z linku z chmury | `DistributionServer`, `CloudDistributionService` |
| server.txt, test i sprawdzanie serwera TAK | `ServerTextConfigService`, `ServerDiagnosticsService`, `ServerValidator` |
| import paczki .ftak i ZIP 1.x, zapis projektu 2.x | `FtakPackageImporter`, `LegacyPackageImporter`, `ProjectService`, `Models/` |
| okna „Nowy projekt” (2.x) i hasła kopii klucza | `NewProjectDialog`, `PasswordPrompt` |
| sprawdzanie aktualizacji | `UpdateService`, `update-config.json` |
| drugi system tłumaczeń | `LocalizationService`, `Resources/Strings.pl.xaml`, `Resources/Strings.en.xaml` |

- **Aktualizacje:** przy każdym starcie Builder łączył się z GitHubem (repozytorium `Qbcol/TAKFieldHub`),
  a wynik wpisywał tylko do niewidocznego pola. Teraz nie łączy się z niczym przy starcie.
- **Klucz podpisu Ed25519** (`SigningKeyService`) zostaje — przyda się przy podpisywaniu paczek stron.
  Builder nie tworzy go już przy starcie (robił to dla niewidocznego odcisku klucza); istniejący klucz zostaje
  w `%APPDATA%\FieldTakHub\keys`. Format podpisanej paczki v2 jest w historii git
  (`Services/FtakPackageBuilder.cs` przed tym etapem).
- Usunięte dokumenty opisujące tylko te funkcje: `docs/LEGACY_IMPORT_1X_PL.md`, `docs/LEGACY_IMPORT_1X_EN.md`,
  `docs/UI_2_4_BETA_DESIGN.md`. `apps/builder/README.md` opisuje obecny Builder.

## Kod bez szukania po napisach

- **Strony konfliktu** trafiają do `FactionsHost` w `MainWindow.xaml`. Wcześniej `TacticalConfigPanel` szukał
  napisu „Konfiguracja Meshtastic”, wstawiał sekcję w miejsce tej karty, chował sąsiednie karty po napisach
  („Gateway Meshtastic”, „Enrollment OpenTAK”), powtarzając to co 3,2 s, dopóki się nie udało.
- **`BuilderUiSimplifier`** dostaje sekcję stron wprost (`TacticalConfigPanel.FactionsSectionElement`). Usunięte
  szukanie jej po napisach („Dodaj stronę”, „STRONY KONFLIKTU”) i chowanie po napisach („Tryb prosty”,
  „3. Dodatkowe opcje”, „Generuj paczkę .FTAK”, „Zostanie wygenerowany po utworzeniu paczki”).
- **`BuilderCoreSidebarAndProjectEngine`** przy każdym przebiegu układu okna (`LayoutUpdated`) przeglądał całe drzewo
  okna (co 250 ms dwa razy) w poszukiwaniu przełącznika „Tryb Buildera” — teraz nie przegląda nic. Usunięte też:
  zerowanie pierwszej kolumny i wiersza dawnego układu, czyszczenie pól z „GGZS” / „MILSIM” (przykładowe wartości
  ukrytych pól), a przy każdym przełączeniu modułu — przegląd okna, który dopisywał „(0 = bezterminowo)” do etykiet
  ważności dawnego układu i poprawiał karty z nagłówkiem „Generator Stron —” (Builder ich nie tworzy).
  Martwe klasy `V34Step1ShellAndSidebarFixer` i metody bez wywołań zniknęły.
- **Co trafia do paczki** — jedna lista rozszerzeń (`PackageStatusSpec.PackagedExtensions`) dla budowania,
  karty „Status paczki” i pliku pomocy w folderze source.

## Foldery projektu i pliki pomocy

- `source\README-WRZUC-PLIKI-TUTAJ.txt` i `README.md` projektu opisywały silnik 2.3: „kliknij Analyze”,
  „Build Package”, Package ID, Publisher, `source\meshtastic\channel.url`, `source\enrollment\enroll.url`.
  Generator paczek tych plików nie czyta (karta „Status paczki” pokazuje je jako pominięte). Teraz opisują,
  co naprawdę trafia do paczki: rozszerzenia, `factions\<strona>\`, rozpoznawanie aplikacji po nazwie pliku,
  gdzie są gotowe paczki i że paczka strony zawiera klucz jej kanału Meshtastic.
- Jeden zestaw podfolderów source: `ATAK`, `Meshtastic`, `apk`, `plugins`, `datapackage`, `maps`, `certs`,
  `factions` (ten sam, który Builder tworzył już przy starcie). Domyślny projekt dostawał wcześniej drugi zestaw
  (`atak`, `apps`, `overlays`, `config`, `data`, `meshtastic`, `enrollment`). Istniejące foldery i pliki zostają.
- Plik pomocy trafia do folderu source bieżącego projektu (wcześniej tylko do domyślnego) i jest zapisywany
  tylko wtedy, gdy jego treść się zmieniła.

## Testy i skrypty

- `FieldTakHub.Builder.Tests/PackageGeneratorStage3Tests.cs`: każdy element, którego kod szuka po nazwie
  (`FindName`), jest w `MainWindow.xaml`; okno nie ma ukrytych elementów ani tekstów z `Strings.*.xaml`;
  foldery i pliki pomocy (treść, odświeżanie tylko po zmianie, README użytkownika zostaje).
- Usunięte testy silnika 2.3: `BuilderCoreTests.cs` (testy folderów projektu przeszły do testów etapu 3)
  i test ważności 0 h w `V34CleanRefactorTests.cs`.
- `tests/`: usunięte skrypty `*_contract.py` sprawdzające dawny układ i silnik 2.3 (11 plików). CI ich nie uruchamiało,
  a większość i tak już nie przechodziła. `builder_startup_contract.py` sprawdza obecne rozmiary okna,
  `full_static_gate.py` uruchamia pozostałe. Kontrakty `android_*` wskazują jeszcze dawną ścieżkę `apps/android` —
  to osobna sprawa.

## Zostało do decyzji

Rozstrzygnięte w etapie 4 (`BUILDER_GENERATOR_PACZEK_ETAP4.md`):

- Grafiki dawnego paska `Assets/field_tak_soldier.png` i `Assets/tak-field-hub-icon-1.9.png` — usunięte.
  `Assets/field-tak-hub-2.3-icon.png` zostaje: to logo na wydruku mapy (`TacticalMapGeneratorView.Print.cs`),
  tu błędnie zaliczone do nieużywanych.
- Starsze dokumenty z czasów 2.x (np. `docs/ARCHITECTURE.md`, `docs/ADMIN_GUIDE.md`, `docs/README_BUILDER_PL.txt`) — usunięte.

## Do sprawdzenia po zbudowaniu

1. Moduł „Generator paczek”: nagłówek „Paczka .FTAK”, „Informacje o wydarzeniu”, pasek „🎯 Generator paczek .ftak”
   i karty stron; po prawej „Status paczki” i „Ostatnie paczki .ftak”. Pod kartami stron nie ma zdania
   „Tryb prosty: …”, a między wydarzeniem a paskiem — pustej ramki.
2. Nazwa wydarzenia i ważność (∞ / 6 h / 24 h / 48 h) działają jak wcześniej: po zmianie ● w pasku bocznym,
   po Ctrl+S wartości są w projekcie.
3. „⚡ Buduj Wszystkie Strony” i „📤 Rozdaj paczki” — paczki w `out\<STRONA>\` jak wcześniej.
4. Alt+2, Alt+3, Alt+4 i z powrotem Alt+1 — karty stron są na miejscu.
5. PL / EN w pasku bocznym — nagłówek, sekcja wydarzenia i obie karty po prawej zmieniają język.
6. „📂 Wspólny folder Stron” — w folderze jest `README-WRZUC-PLIKI-TUTAJ.txt` z nowym opisem.
7. Nowy projekt (Ctrl+N) i otwarcie projektu (Ctrl+O) działają jak wcześniej.

## Pliki

| Plik | Zmiana |
|---|---|
| `MainWindow.xaml`, `MainWindow.xaml.cs` | tylko ekran generatora paczek i `FactionsHost`; teksty po polsku, bez silnika 2.3 |
| `App.xaml`, `FieldTakHub.Builder.csproj` | bez słowników `Strings.*.xaml` i `update-config.json` |
| `Services/TacticalConfigPanel.cs` | strony konfliktu w `FactionsHost`, bez kotwicy „Konfiguracja Meshtastic” i zapisu `tactical_config.json` |
| `Services/BuilderUiSimplifier.cs` | sekcja stron wprost, bez chowania po napisach; jedna lista rozszerzeń paczki |
| `Services/BuilderCoreSidebarAndProjectEngine.cs` | bez przeglądów drzewa przy `LayoutUpdated` i bez poprawek dawnego układu; foldery source z `WorkspaceService` |
| `Services/WorkspaceService.cs` | foldery i pliki pomocy zgodne z generatorem paczek |
| `Services/BuilderLocalizationAndOpordEngine.cs` | tłumaczenia tekstów okna |
| `FieldTakHub.Builder.Tests/PackageGeneratorStage3Tests.cs` | testy etapu 3 |
| `apps/builder/README.md` | opis obecnego Buildera zamiast układu 2.4 BETA |
| `tests/builder_startup_contract.py`, `tests/full_static_gate.py` | obecne rozmiary okna; bez usuniętych skryptów |
| usunięte | silnik 2.3 (tabela wyżej), `BuilderCoreTests.cs`, 11 skryptów `tests/*_contract.py`, 3 dokumenty |
