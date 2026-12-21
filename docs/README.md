# Dokumentacja Field TAK Hub

## Programy

- [Builder dla Windows](../apps/builder/README.md) — moduły, foldery projektu, kod, kompilacja i testy.
- [Aplikacja Android](../apps/android-hub/README.md) — ekrany, zgodność z Builderem, budowanie, ograniczenia Androida.
- [Format paczki `.ftak`](FTAK_FORMAT.md) — zawartość paczki strony, `config.json`, podpis organizatora i to,
  jak telefon go sprawdza.

## Zmiany w programach, krok po kroku

Generator paczek `.ftak` (moduł 1):

1. [Etap 1](BUILDER_GENERATOR_PACZEK_ETAP1.md) — paczka zgodna z ekranem, bez atrap.
2. [Etap 2](BUILDER_GENERATOR_PACZEK_ETAP2.md) — okno „Rozdaj paczkę” i plakat z wybranym kodem.
3. [Etap 3](BUILDER_GENERATOR_PACZEK_ETAP3.md) — bez ukrytego układu 2.3 i jego silnika.
4. [Etap 4](BUILDER_GENERATOR_PACZEK_ETAP4.md) — podpis paczek stron i porządki w repozytorium.
5. [Etap 5](BUILDER_GENERATOR_PACZEK_ETAP5.md) — ekran w kolorach reszty Buildera: trzy kroki, „Gotowość”
   i „Paczki stron” z nieaktualnymi paczkami.
6. [Etap 6](BUILDER_GENERATOR_PACZEK_ETAP6.md) — przeciąganie plików: Builder sam rozkłada je do folderów `source\`,
   a pliki upuszczone na kartę strony trafiają tylko do jej paczki.

Generator OPORD:

1. [Etap 1](BUILDER_OPORD_ETAP1.md) — rozkazy w pliku projektu `.fthproj`, nowy ekran z dniami i spisem rozkazu,
   teksty przykładowe i rozkaz do wysłania bez ukrytych wzorów.
2. [Etap 2](BUILDER_OPORD_ETAP2.md) — rozkaz przez Wi-Fi na serwerze paczek, pod adresem z tokenem strony; bez osobnego
   serwera `:8769`.
3. [Etap 3](BUILDER_OPORD_ETAP3.md) — silnik rozkazu w sześciu plikach tematycznych (tłumaczenia, SARNEG, pogoda,
   modele rozkazu, rozkazy w pamięci), bez zmiany działania.
4. [Etap 4](BUILDER_OPORD_ETAP4.md) — pliki silnika rozkazu bez wyłączonych ostrzeżeń kompilatora; przy okazji
   „🎲 Nowy klucz” w karcie strony generatora paczek pyta przed zmianą i pokazuje odcisk nowego klucza.
5. [FRAGO](FRAGO.md) — „📣 Wydaj FRAGO”: numerowana zmiana rozkazu z listą zmian, na wydruku i w `opord.json`.
6. [Elementy na ptaszek i data z kalendarza](OPORD_ELEMENTY_I_DATA.md) — każdy punkt rozkazu można wyłączyć
   ptaszkiem dla wszystkich dni rozkazu strony; data dnia DD-MM-RRRR z kalendarzem, dzisiejsza dla nowego rozkazu.

Programator płytek USB:

1. [Etap 1](BUILDER_PROGRAMATOR_USB_ETAP1.md) — ekran z projektu, tryb taśmowy, płytka sprawdzana po restarcie,
   kanał i radio jak w linku paczki strony, lista płytek w folderze strony.

Aplikacja Android:

1. [Etap 1](ANDROID_ETAP1.md) — rozkaz w układzie wydruku z Buildera, kanały dnia bez powtórzeń, rozkaz przez Wi-Fi
   z dokumentem i mapą; grafiki z paczki w aplikacji i w Builderze.
2. [Wersja 1.1.1](ANDROID_1_1_1.md) — ATAK pyta o ustawienia tylko raz.
3. [Wersja 1.1.2](ANDROID_1_1_2.md) — warstwy GPX, KML i KMZ importują się w ATAK pod własną nazwą; kolor zespołu
   w ATAK z karty strony w Builderze („Kolor w ATAK”).
4. [Wersja 1.1.3](ANDROID_1_1_3.md) — pełny rozkaz drukuje się i zapisuje jako PDF; „Udostępnij rozkaz”: PDF, plik
   dokumentu do innej aplikacji, kod QR dla drugiego telefonu (rozkaz idzie z dokumentem i mapą).
5. [Wersja 1.2.0](FRAGO.md) — pasek FRAGO w zakładce OPORD i oznaczone zmiany rozkazu; bez bloku kanałów, gdy
   rozkaz go wyłączył ([elementy na ptaszek](OPORD_ELEMENTY_I_DATA.md)).

Generator map:

- [Etap 1](BUILDER_GENERATOR_MAP_ETAP1.md) — praca na mapie.
- [Etap 2](BUILDER_GENERATOR_MAP_ETAP2.md) — cofanie zmian i jedna lista obiektów.
- [Etap 3](BUILDER_GENERATOR_MAP_ETAP3.md) — panel w zakładkach i menu „Eksport…”.
- [Opisy siatki](BUILDER_GENERATOR_MAP_OPISY_SIATKI.md) — opisy przy dowolnych krawędziach.
- [Geoportal i wydruk](BUILDER_GEOPORTAL_I_WYDRUK.md) — szybszy Geoportal i ramka kartograficzna.
- [Opis siatki w KMZ](BUILDER_GENERATOR_MAP_OPIS_SIATKI_W_KMZ.md) — plik `fth_grid.json` w mapie dla asystenta SZTAB-AI.

Okno główne:

- [Projekt, skróty i status paczki](BUILDER_GLOWNE_OKNO_ETAP4.md).

## Audyt

- [Audyt kodu Buildera](AUDYT_KODU_BUILDERA.md) — problemy znalezione w kodzie i reguły, które pilnuje
  `tests/source_gate.py`.

Dokumenty linii 2.x (stary Builder, stara aplikacja Android, specyfikacje 2.4) usunięto w etapie 4 — opisywały program,
którego już nie ma. Są w historii repozytorium.
