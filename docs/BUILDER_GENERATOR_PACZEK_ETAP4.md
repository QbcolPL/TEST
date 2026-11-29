# Generator paczek .ftak: podpis paczek stron i porządki (etap 4 porządkowania modułu 1)

Po etapach 1–3 paczka strony zawiera to, co widać na ekranie, i trafia do telefonów z jednego okna. Nie miała jednak
podpisu: telefon pokazywał przy niej „BEZ PODPISU” i nie mógł sprawdzić, czy paczki z linku albo z komunikatora nikt
nie podmienił — np. nie zmienił adresu serwera TAK albo kanału Meshtastic. Etap 4 dodaje do każdej paczki strony podpis
organizatora, który telefon sprawdza przy imporcie, i usuwa z repozytorium pozostałości linii 2.x.

Format paczki i podpisu: [`FTAK_FORMAT.md`](FTAK_FORMAT.md).

## Podpis paczki strony

- Builder podpisuje każdą paczkę strony kluczem Ed25519 organizatora. Klucz powstaje przy pierwszym budowaniu paczek
  i leży w `%APPDATA%\FieldTakHub\keys`, zaszyfrowany DPAPI dla konta Windows (`SigningKeyService` — był w Builderze
  od linii 2.x, ale paczki stron z niego nie korzystały).
- W paczce są trzy nowe pliki: `META-INF/checksums.sha256` (suma SHA-256 każdego pliku paczki),
  `META-INF/signature.ed25519` (podpis tej listy) i `META-INF/publisher.pub` (klucz publiczny). To ten sam układ,
  który telefon sprawdzał w paczkach v2 — aplikacja sprawdza go teraz także w paczkach v3.0.
- `config.json` i `manifest.json` mają blok `security` z odciskiem klucza.
- Sumy liczą się w trakcie zapisu paczki, więc duże pliki (`.apk`, `.mbtiles`) nie są czytane drugi raz.
- Komunikat po budowaniu kończy się „Podpis: klucz 2d1f e846 56a8 606c” (skrót odcisku klucza) albo „BEZ PODPISU”.
- Gdy klucza nie da się użyć, paczki powstają bez podpisu — jak przed etapem 4 — i bez bloku `security`, a Builder
  pokazuje okno z powodem. Najczęstszy powód: klucz z innego konta Windows (DPAPI go nie odczyta) — wtedy pomaga
  kopia klucza.
- Paczka nie ma już dwóch plików o tej samej nazwie. Gdy w głównym folderze `source` leżał `opord.html`, paczka
  miała dwa pliki `opord.html` i telefon czytał jeden z nich. Teraz zostaje rozkaz z Buildera.

## Karta „Podpis paczek”

Nowa karta w prawej kolumnie, pod „Ostatnie paczki .ftak”:

- **Klucz organizatora** — skrót odcisku klucza: pierwsze 16 znaków w grupach po 4. Ten sam skrót telefon pokazuje
  w szczegółach paczki („Podpis: Zgodny · klucz 2d1f e846 56a8 606c”). Podpowiedź pokazuje pełny odcisk.
- Opis pod skrótem: przed pierwszym budowaniem — „Klucz powstanie przy pierwszym budowaniu paczek…”; z kluczem —
  co klucz robi i po co jego kopia; gdy klucza nie da się odczytać — że paczki powstaną bez podpisu i trzeba wczytać kopię.
- **„💾 Zapisz kopię klucza”** — hasło (dwa razy, co najmniej 10 znaków), potem miejsce zapisu; plik
  `FieldTakHub-klucz-<8 znaków odcisku>.fthkey`. Klucz w kopii jest zaszyfrowany hasłem (PBKDF2-SHA256, 600 000 rund,
  AES-256-GCM). Bez klucza Builder najpierw go tworzy.
- **„📥 Wczytaj klucz”** — plik `.fthkey` z innego komputera. Builder najpierw odczytuje z pliku skrót klucza (bez hasła):
  ten sam klucz — tylko informacja; inny klucz — pytanie, który klucz zastąpi który, z ostrzeżeniem, że telefony
  z paczkami obecnego klucza zgłoszą zmianę wydawcy. Dopiero potem hasło. Poprzedni klucz zostaje w folderze klucza
  jako `default.ed25519.dpapi.<data-godzina>.bak`.
- Złe hasło, uszkodzona kopia albo plik, który nie jest kopią klucza — komunikat po polsku (albo po angielsku) zamiast
  kodu błędu. Liczba rund w pliku kopii spoza zakresu 100 000–10 000 000 jest odrzucana (plik nie zawiesi Buildera).

Po co kopia: drugi komputer organizatora albo Windows po reinstalacji bez kopii oznacza nowy klucz — telefony graczy
zobaczą wtedy przy każdej stronie „Inny wydawca paczki!”.

## Skrót klucza w oknie „Rozdaj paczkę” i na plakacie

- Okno „Rozdaj paczkę”: pod opisem paczki „Podpisana kluczem 2d1f e846 56a8 606c.” albo, na pomarańczowo,
  „Bez podpisu — zbuduj ją ponownie, żeby ją podpisać.” (paczka sprzed etapu 4).
- Plakat A4: stopka nad dolną ramką — „Paczki podpisane przez organizatora — klucz 2d1f e846 56a8 606c. Telefon pokaże
  ten sam klucz w szczegółach paczki.” Tylko dla podpisanej paczki. Instrukcja w 3 krokach nie wchodzi na stopkę —
  gdy się nie mieści, plakat jest bez niej, jak dotąd przy braku miejsca.

## Telefon: podpis paczek v3.0

- Paczka v3.0 z podpisem przechodzi to samo sprawdzenie co v2: podpis listy sum, każdy plik paczki na liście z tą samą
  sumą SHA-256, odcisk klucza zgodny z `config.json`. Wynik: znacznik „PODPISANA”, w szczegółach „Podpis: Zgodny ·
  klucz …”, po imporcie „Podpis wydawcy: zgodny (…)”.
- Paczkę odrzuca („Paczka odrzucona: …”): zmieniony plik, plik spoza listy, tylko część plików podpisu, pliki podpisu
  usunięte przy zapowiedzianym w `config.json` kluczu, odcisk inny niż w `config.json`.
- Paczki ze starszego Buildera (bez podpisu i bez bloku `security`) — import jak dotąd, ze znacznikiem „BEZ PODPISU”.
- Pierwsza podpisana paczka wydarzenia i strony zapamiętuje klucz. Później paczka tego wydarzenia i strony podpisana
  innym kluczem — „Inny wydawca paczki!” z obydwoma skrótami (w tym samym zapisie co w Builderze; wcześniej okno
  pokazywało 16 znaków bez odstępów), a paczka bez podpisu — „Paczka bez podpisu!”. Import dopiero po potwierdzeniu.
- Paczki zapisane w telefonie zachowują wynik sprawdzenia z importu (bez ponownego liczenia sum przy każdym starcie) —
  jak paczki v2.
- Ściąga: „obsługuje paczki Buildera: v2 i v3.0 (z podpisem wydawcy), v2.4, QR offline i OPORD.”

## Porządki w repozytorium

Usunięte jest to, co opisuje albo uruchamia programy, których w repozytorium już nie ma (Builder 2.x z jego silnikiem,
dawna aplikacja Android z `apps/android`), oraz puste pliki i kopie. Przed usunięciem sprawdziłem, że nic z tych plików
nie korzysta: kod Buildera i aplikacji, workflow GitHub Actions, `FTH_BUILD_ALL_IN_ONE.bat`, testy i skrypty. Wszystko
jest w historii repozytorium.

| Gdzie | Usunięte |
|---|---|
| katalog główny | `Nowy Dokument tekstowy.txt` (pusty); `android-hub-build.yml` (stara kopia workflow — skrypt używa `.github/workflows/` albo kopii wbudowanej w siebie); `.fth_build_trigger.txt`; `ANDROID_BUILD_AUDIT_2026-09-22.md`, `ANDROID_BUILD_AUDIT_FIX2.md`; `CHANGELOG_FIX8_BUILDER_COMPILE.md`, `CHANGELOG_FIX9_BUILDER_UX.md`, `CHANGELOG_ANDROID_2.3.5_DEPLOYMENT20.md` (ich treść jest teraz w archiwum `CHANGELOG.md`); `LOCAL_PACKAGE_MANIFEST.txt`, `PROJECT_STATUS.md`, `GITHUB_SETUP.md`, `BUILD_WINDOWS_BUILDER_PL.txt`; `README_EN.md`, `README_PL.md` |
| `docs/` | 30 dokumentów linii 2.x — instrukcje Buildera 2.3 i dawnej aplikacji, testy i wydanie 2.3.0, architektura, model bezpieczeństwa, aktualizacje, Meshtastic HYBRID, serwer i `server.txt`, Simple Mode; `docs/spec/` (specyfikacje 2.4), `docs/diagrams/`, `docs/assets/` |
| `examples/` | projekt przykładowy w formacie 2.x (`packageId`, `server.txt`), którego obecny Builder nie używa |
| `schemas/` | `project-v2.schema.json` (dawny plik projektu); zostają schematy formatów, które telefon nadal czyta |
| `scripts/`, `tools/` | skrypty Androida dla nieistniejącego `apps/android` (`bootstrap-android.ps1`, `build-android.ps1`, `build-all.ps1`, `make-release.ps1`, `BUILD_ALL_WINDOWS.cmd`, `BUILD_LOCAL_ALL_PL.cmd`, `BUILD_ANDROID.md`); `init-github.ps1` (jednorazowe założenie repozytorium 2.3.0); `BUILD_WINDOWS_BUILDER_LOCAL_v3.cmd` (identyczna kopia `BUILD_WINDOWS_BUILDER_LOCAL.cmd`) |
| `tests/` | 11 kontraktów `android_*.py` dawnej aplikacji — szukały plików w `apps/android` i kończyły się błędem. `full_static_gate.py` uruchamia teraz bramkę źródeł i kontrakt okna Buildera i przechodzi |
| grafiki Buildera | `Assets/field_tak_soldier.png`, `Assets/tak-field-hub-icon-1.9.png` (kopia logo) i 6 ikon `Assets/navicons/` (atak, maps, meshtastic, overlays, plugins, settings) — nic ich nie wyświetlało; plik `.exe` jest mniejszy o ok. 0,5 MB |

Zostają: `Assets/field-tak-hub-2.3-icon.png` — logo na wydruku mapy (etap 3 błędnie zaliczył je do nieużywanych),
ikony `package`, `server` i `certs` (nowa karta), `apps/mobile` (niżej, do decyzji).

Nowe albo przepisane: `README.md` (stan obecny, budowanie, struktura), `docs/README.md` (spis dokumentów),
`docs/FTAK_FORMAT.md` (paczka v3.0 i podpis zamiast opisu v2), `SECURITY.md` (klucz podpisu, co nie trafia
do repozytorium), `CHANGELOG.md` (nowe wpisy, linia 2.3.0 w archiwum), `tools/BUILD_WINDOWS.md` (bez roli
„FIELD NODE” z Buildera 2.3), `apps/builder/README.md`, `apps/android-hub/README.md`.

Paczka z poprawkami usuwa pliki porządków tylko wtedy, gdy są w wersji z repozytorium (wiersze `DELETE-IF-SAME`
w `manifest.txt`). Plik zmieniony od tego czasu zostaje, a skrypt go wypisuje — zamiast wstrzymać całą paczkę.

## Testy

- `FieldTakHub.Builder.Tests/PackageSigningStage4Tests.cs`: format listy sum (kolejność zapisu, polskie znaki
  w nazwach, odrzucane nazwy), odcisk i jego skrót w zapisie telefonu; paczka zapisana przez `FtakArchiveWriter`
  z kluczem tymczasowym przechodzi sprawdzenie przepisane z aplikacji Android, a paczka ze zmienionym albo dodanym
  plikiem — nie; jedna nazwa = jeden plik, pliki podpisu nie trafiają do paczki jako treść; podpis złego rozmiaru
  jest odrzucany; odcisk z paczki bez podpisu; teksty karty, okna „Rozdaj paczkę”, plakatu i błędów kopii klucza;
  odcisk z kopii klucza bez hasła. Testy nie dotykają klucza z komputera, na którym działają.
- `apps/android-hub/.../CoreTest.kt` — `v30SignedPackageVerifies`: podpisana paczka v3.0 przechodzi; zmieniony plik,
  dodatkowy plik, brak `publisher.pub`, usunięte pliki podpisu przy kluczu w `config.json` i inny odcisk niż
  w `config.json` — odrzucone; paczka bez podpisu i bez `security` — „BEZ PODPISU” z tym samym identyfikatorem
  wydarzenia i strony.

## Zostało do decyzji

- `apps/mobile` (stara makieta aplikacji) i workflow `android-mobile-clean.yml`, który buduje ją przy każdym pushu na `main`.
- `release.yml` (wydanie po tagu `v*`) buduje APK z `apps/mobile`, a nie z `apps/android-hub`, i nazywa pliki „2.3.0” —
  przed pierwszym wydaniem trzeba go przestawić (razem z `version.json`).
- „📴 Kod bez sieci” (JSON w kodzie QR) nadal nie ma podpisu — kod musiałby nieść podpis i klucz publiczny
  (ok. 150 znaków więcej).

## Do sprawdzenia po zbudowaniu

1. „⚡ Buduj Wszystkie Strony” — komunikat kończy się „Podpis: klucz xxxx xxxx xxxx xxxx”, a karta „Podpis paczek”
   pokazuje ten sam skrót.
2. „💾 Zapisz kopię klucza” — hasło krótsze niż 10 znaków i dwa różne hasła okno odrzuca; po zapisie jest plik
   `FieldTakHub-klucz-….fthkey`.
3. „📥 Wczytaj klucz” z tym plikiem — „Ten komputer już używa tego klucza”.
4. „📤 Rozdaj paczkę” — pod opisem paczki „Podpisana kluczem …”; zapisany plakat ma stopkę z tym samym skrótem.
5. Telefon: import paczki — „Podpis wydawcy: zgodny (…)”, w PACZKACH znacznik „PODPISANA”, w szczegółach
   „Podpis: Zgodny · klucz …” z tym samym skrótem co w Builderze.
6. Telefon: paczka zmieniona po zbudowaniu (np. plik dodany do `.ftak` w 7-Zip) — „Paczka odrzucona: Plik spoza
   podpisu: …”.
7. PL / EN w pasku bocznym — karta „Podpis paczek” zmienia język.
8. Opcjonalnie drugi komputer: „📥 Wczytaj klucz” z kopii — paczki z obu komputerów mają ten sam skrót, a telefon
   nie ostrzega o innym wydawcy.

## Pliki

| Plik | Zmiana |
|---|---|
| `Services/Shell/PackageSignatureSpec.cs` | nowy: nazwy plików podpisu, lista sum, odcisk i skrót, teksty karty, okna, plakatu i błędów |
| `Services/PackageSigning.cs` | nowy: `PackageSigner` (klucz organizatora, próbny podpis) i `FtakArchiveWriter` (sumy w trakcie zapisu, jedna nazwa = jeden plik, pliki podpisu, odcisk z gotowej paczki) |
| `Services/PackageSigningView.cs` | nowy: karta „Podpis paczek”, zapis i wczytanie kopii klucza, okno hasła |
| `Services/SigningKeyService.cs` | `HasKey`, odcisk z kopii bez hasła, kopia poprzedniego klucza przy wczytaniu innego, zakres liczby rund |
| `Services/BuilderUiSimplifier.cs` | budowanie podpisuje paczki, blok `security`, przy błędzie podpisu paczka bez podpisu i okno z powodem, skrót w komunikacie |
| `Services/PackageDistributionWindow.cs`, `Services/FactionPoster.cs` | skrót klucza w opisie paczki i stopka plakatu |
| `MainWindow.xaml`, `MainWindow.xaml.cs` | karta „Podpis paczek” |
| `Services/BuilderLocalizationAndOpordEngine.cs` | teksty karty po angielsku |
| `FieldTakHub.Builder.Tests/PackageSigningStage4Tests.cs` | nowy |
| `apps/android-hub/.../core/FtakReader.kt`, `core/FtakModel.kt` | sprawdzanie podpisu v3.0 (wspólne z v2), skrót odcisku |
| `apps/android-hub/.../data/PackageStore.kt`, `HubViewModel.kt` | wynik sprawdzenia zapisany przy paczce v3.0, zapamiętany klucz i ostrzeżenia dla każdej podpisanej paczki |
| `apps/android-hub/.../ui/screens/CheatSheetScreen.kt`, `CoreTest.kt` | tekst ściągi, test |
| dokumentacja i porządki | jak w tabelach wyżej |
