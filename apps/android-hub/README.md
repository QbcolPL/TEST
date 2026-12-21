# Field TAK Hub — aplikacja Android (od zera)

Nowa aplikacja telefonu gracza. Zastępuje makietę z `apps/mobile`.

## Co robi

| Ekran | Funkcje |
|---|---|
| Onboarding (pierwsze uruchomienie, potem ŚCIĄGA → Uprawnienia) | 5 uprawnień z wyjaśnieniem, do czego służy każde; aktywny profil |
| SKANER | QR z aparatu, plik `.ftak`, obraz z kodem, wklejony link; status ATAK / Meshtastic / serwera OTS; callsign z edytowalnym skrótem Meshtastic; „Wstrzyknij do ATAK + Meshtastic” |
| PACZKI | menedżer paczek: lista, aktywacja, szczegóły, usuwanie, udostępnianie przez hotspot Wi-Fi, przez tę samą sieć albo plikiem |
| OPORD | aktywny dopiero po imporcie rozkazu; SOS MGRS (SMS do organizatora), zakładki dni (otwiera się dzisiejszy), rozdziały 1–5 i załączniki jak na wydruku z Buildera, kanały dnia, SARNEG, mapa z Załącznika 3; pełny dokument z drukowaniem i zapisem PDF; „Udostępnij rozkaz” — PDF, plik dokumentu do innej aplikacji albo kod QR dla drugiego telefonu; pasek FRAGO i oznaczone zmiany rozkazu (od 1.2.0); bez bloku kanałów, gdy rozkaz go wyłączył (od 1.2.0) |
| ŚCIĄGA | numer organizatora, kanały i hasła dnia dzisiejszego, odcisk klucza kanału, moje ustawienia |

## Zgodność z Builderem

Aplikacja czyta wszystko, co dziś produkuje Builder:

- **FTAK v3.0 frakcja** — `config.json`/`manifest.json`, `opord.json`, `opord.html`, pliki z `source/`; od etapu 4 Buildera
  z podpisem Ed25519 organizatora w tych samych plikach `META-INF/` co v2 (paczka ze zmienionym albo dodanym plikiem
  jest odrzucana; paczka bez podpisu ze starszego Buildera — „BEZ PODPISU”),
- **FTAK v2 podpisana** — `META-INF/fieldtak.json`, sumy SHA-256 i podpis Ed25519,
- **FTAK v2.4 frakcja** — `manifest.json` + `source/tactical_config.json`,
- **rozkaz OPORD** — `opord.json` z paczki albo z kodu „Rozkaz przez Wi-Fi” (razem z dokumentem `.html` i mapą),
  w układzie wydruku z Buildera (opis: `docs/ANDROID_ETAP1.md`),
- kody QR: `fieldtak://provision?url=` (LAN), `fieldtak://provision?packageUrl=&sha256=` (chmura, Dysk Google), `http://IP:8766/deploy/…ftak`, `http://IP:8766/opord/…html`, „QR offline (JSON)”, kody z plakatów v2.4, linki `tak://…/enroll` i kanały `meshtastic.org/e/#`.

Pierwsza podpisana paczka wydarzenia i strony zapamiętuje klucz organizatora; paczka tego wydarzenia i strony podpisana
innym kluczem albo bez podpisu wymaga potwierdzenia. Format i reguły: `docs/FTAK_FORMAT.md`.

Logika formatów jest w `app/src/main/java/com/fieldtakhub/hub/core` (czysty Kotlin, bez Androida) i ma testy w `app/src/test`.
Test `OpordTest.labelsAreBuildersOwn` sprawdza, że nazwy punktów rozkazu na telefonie są te same co w Builderze.

Grafiki (ikona aplikacji, emblemat, ikony, tło) pochodzą z paczki „Field TAK Hub UI Assets Pack”, w kolorach aplikacji
(`ui/theme/Theme.kt`); które i dlaczego — `docs/ANDROID_ETAP1.md`.

## Budowanie

`FTH_BUILD_ALL_IN_ONE.bat` w katalogu głównym repozytorium sam wybiera ten projekt, gdy istnieje `apps/android-hub/settings.gradle.kts`.
Lokalnie: `./gradlew assembleDebug testDebugUnitTest` (JDK 17, Android SDK 36).

Wersje: Gradle 8.14.3 (wrapper), Android Gradle Plugin 8.13.2, Kotlin 2.2.21, Compose BOM 2025.12.00, minSdk 26, targetSdk 35.

## Ograniczenia systemowe

- Każdą instalację APK i każdą zmianę ustawień ATAK / Meshtastic użytkownik potwierdza w oknie tej aplikacji — Android nie pozwala inaczej (poza telefonami zarządzanymi przez MDM).
- ATAK powtarza link `tak://`, którym go uruchomiono, przy każdym odtworzeniu okna — dlatego aplikacja otwiera ATAK
  najpierw zwykłym skrótem, a link (ustawienia, import, rejestracja) podaje jako nowe zlecenie. Wyłączony ATAK
  przyjmuje link dopiero po wczytaniu mapy; wtedy wysyła się go jeszcze raz.
- Meshtastic od 2.8 nie udostępnia innym aplikacjom zmiany nazwy radia — długą i krótką nazwę ustawia się raz ręcznie (aplikacja kopiuje skrót do schowka i otwiera Meshtastic).
- Hotspot do dzielenia się paczką tworzy system (losowa nazwa i hasło). Odbiór automatyczny działa od Androida 10; na starszych telefon łączy się ręcznie.
