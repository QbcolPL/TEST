# Aplikacja Android 1.1.1: ATAK pyta tylko raz, warstwy GPX/KML/KMZ trafiają do ATAK

Dwie poprawki zgłoszone po testach etapu 1.

## Pytanie o zewnętrzną konfigurację po każdym powrocie do ATAK

**Objaw.** Po „Wyślij do ATAK” ATAK pytał o zastosowanie konfiguracji z zewnętrznego źródła nie raz, ale po każdym
zminimalizowaniu i powrocie.

**Przyczyna (kod ATAK 5.5, `ATAKActivity`).** ATAK zapamiętuje link `tak://`, którym go uruchomiono (`getIntent()`),
i przy każdym nowym tworzeniu ekranu przetwarza go od nowa (`onStart` zapisuje link, `onResume` go wykonuje).
Gdy ATAK był wyłączony, link z aplikacji go uruchamiał i stawał się tym zapamiętanym — więc po każdym odtworzeniu
okna ATAK przez Androida (np. gdy system zwolni pamięć zminimalizowanego ATAK) wracało pytanie. To samo dotyczyło
importu plików (`tak://…/import`).

**Poprawka.** Aplikacja otwiera ATAK zawsze najpierw zwykłym skrótem (jak ikona na ekranie), a link podaje razem
z nim jako nowe zlecenie. ATAK wykonuje je raz i niczego nie zapamiętuje. Jeśli ATAK był wyłączony, uruchamia się,
ale link przyjmie dopiero po wczytaniu mapy — wtedy trzeba wysłać go jeszcze raz (w aplikacji są o tym podpowiedzi).

**Jednorazowo po aktualizacji:** jeśli ATAK nadal pyta po każdym powrocie, zamknij go raz z listy ostatnich aplikacji
(przesuń w górę) i uruchom ponownie — zapomni stary link.

## „Nie zaimportowano nieobsługiwanego pliku: punkty_taktyczne.gpx.zip”

**Przyczyna.** Pliki do ATAK aplikacja podaje z lokalnego serwera na telefonie przez `tak://…/import?url=`. Każdy plik
szedł z typem `application/zip`, a ATAK dokleja do nazwy rozszerzenie znanego typu (`ImportFileDownloader`) — GPX
przychodził jako `punkty_taktyczne.gpx.zip` i żaden importer go nie przyjmował. Tak samo KML, KMZ, `.pref` i mapy.

**Poprawka.** Jako zip idą tylko paczki danych (`.zip`, `.dpk`); reszta jako `application/octet-stream`.
Dotyczy „Mapa: …” w oknie przekazywania do ATAK i „Do ATAK” przy warstwach mapy w rozkazie.

> **Błędna — poprawiona w 1.1.2.** `application/octet-stream` ATAK zna jako typ GML i dopisywał `.gml`
> („Nie zaimportowano nieobsługiwanego pliku: punkty_taktyczne.gpx.gml”). Opis i właściwe typy:
> [`ANDROID_1_1_2.md`](ANDROID_1_1_2.md).

## Kod

- `HubViewModel.openInAtak` — każdy link do ATAK (ustawienia, import, rejestracja na serwerze) razem ze skrótem ATAK;
  `MainActivity` uruchamia je jednym `startActivities`.
- `Atak.downloadType` — typ pliku dla importu; test `AtakImportTest`.
- Wersja aplikacji 1.1.1 (kod 3).
