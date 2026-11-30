# Programator płytek USB, etap 1: ekran z projektu, płytka sprawdzana po restarcie

Programator wyglądał inaczej niż w projekcie ekranu i nie wiedział, co płytka naprawdę zapisała: wysyłał polecenia
na wybrany z listy port i kończył komunikatem „wysłano konfigurację — potwierdź w aplikacji Meshtastic”. Brakowało
też części ustawień z karty strony: kanału z linku, presetów `VERY_LONG_SLOW` i `LONG_MODERATE`, limitu 11 bajtów
nazwy kanału. Ten etap przebudowuje moduł według projektu („Programator płytek USB” i „Stany płytki na liście”).

## Ekran

Po lewej trzy karty, po prawej płytki:

- **1. Strona** — przyciski stron w ich kolorach. Pod nimi kanał, klucz (plakietka „prywatny” i odcisk, np.
  `6668-7AAD`, ten sam co w karcie strony) i radio („EU 868 · Short fast · 3 skoki”). Strona bez klucza ma
  plakietkę „brak klucza”, ostrzeżenie i wyłączone programowanie, dopóki w karcie strony nie klikniesz
  „🎲 Nowy klucz”. Odnośnik „zmień w karcie strony ›” otwiera kartę tej strony w generatorze paczek.
- **2. Nazwy płytek** — prefiks (domyślnie nazwa strony, najwyżej 12 znaków, bez polskich liter) i numer
  następnej płytki; pod spodem „Następna płytka BLUFOR-07, krótka BL07”. Krótka nazwa ma 4 znaki: 2 litery
  i 2 cyfry, od numeru 100 — 1 litera i 3 cyfry. „Po każdej płytce numer +1” liczy osobno dla każdej strony.
- **3. Rola płytki** — „Z telefonem (ATAK)”, „Lokalizator bez telefonu”, „Zwykły klient”, „Przekaźnik stały”
  z podpowiedzią; przy przekaźniku ostrzeżenie, że noszony przez gracza zapycha sieć strony. Rola zapisuje się
  w karcie strony (projekt), więc następnym razem jest ta sama. „Na płytce zostaje tylko kanał strony” wyłącza
  kanały z poprzednich gier.
- **Podłączone płytki** — każdy port USB ma wiersz: port, model płytki i układ USB („Heltec V3 · CP210x”),
  numer węzła i stan. **Tryb taśmowy** (domyślnie włączony): każda płytka podłączona przy otwartym programatorze
  dostaje profil strony sama, jedna po drugiej. Płytki podłączone już wcześniej (np. czyjś węzeł na ładowaniu)
  czekają na przycisk — programator nie zmieni ich bez kliknięcia. Wyłączony: przycisk „Zaprogramuj jako
  BLUFOR-07” w wierszu każdej płytki. Porty Bluetooth i wbudowane są pomijane (lista pod wierszami).
- **Zaprogramowane w tej sesji** — godzina, strona, nazwa, krótka nazwa, węzeł i wynik. „Zapisz listę (.csv)”
  zapisuje całą listę sesji, „Skrypt Meshtastic CLI” — plik `.bat` z ustawieniami wybranej strony na komputer
  bez Buildera (zawiera klucz kanału).
- **Szczegóły połączenia (log portu)** — co programator wysłał i co odpowiedziała płytka.

## Stany wiersza płytki

| Stan | Co widać |
|---|---|
| Uruchamia się | „Płytka dopiero dostała zasilanie — pytam o nią co sekundę (4 z 10 s).” |
| Gotowa | „Gotowa — Meshtastic 2.5, nazwa „Meshtastic 2c90”, węzeł !5a7e2c90” |
| Programowanie | krok z sześciu (połączenie, nazwa, kanał i klucz, radio, rola, zapis) z paskiem postępu |
| Restart | płytka zapisała ustawienia i się restartuje; programator czeka do 30 s |
| Sprawdzona | „✓ BLUFOR-06 — odczytana po restarcie: kanał …, klucz …, EU 868 / Short fast, 3 skoki, rola z telefonem” |
| Inne ustawienia | „! BLUFOR-04: płytka ma region US, a strona EU 868. Reszta się zgadza.” i „Zaprogramuj ponownie” |
| Ta sama płytka | płytka z tej sesji wróciła na port — w trybie taśmowym nie jest programowana drugi raz |
| Brak odpowiedzi | 10 s bez odpowiedzi: kabel tylko do ładowania albo płytka bez Meshtastic; nic nie zapisano |
| Port zajęty | port trzyma inny program (Meshtastic Web, monitor portu) — programator próbuje co kilka sekund |

## Jak programuje

1. Pyta płytkę o ustawienia (`want_config`) co sekundę, do 10 s — płytka zaraz po podłączeniu jeszcze się
   uruchamia. Z odpowiedzi bierze numer węzła, firmware, model, nazwę, kanały, radio i rolę.
2. Wysyła wszystko w jednej transakcji (`begin_edit_settings` … `commit_edit_settings`): nazwę, kanał strony
   (z linku — wszystkie kanały linku), wyłączenie kanałów z poprzednich gier, radio i rolę.
3. **Kanał i radio są bajt w bajt takie jak w linku kanału paczki strony** — tym samym, który dostają telefony.
   Kanał z linku w karcie strony idzie na płytkę tak, jak jest w linku; link bez regionu albo skoków dostaje je
   z karty. W ustawieniach urządzenia zmienia się tylko rola — strefa czasowa, przycisk i brzęczyk zostają.
4. Po zapisie płytka się restartuje. Programator rozpoznaje restart po liczniku uruchomień płytki, odczytuje
   ustawienia jeszcze raz i porównuje je ze stroną: nazwy, kanał i klucz, dodatkowe kanały, region, preset,
   skoki i rolę. Płytki z USB w procesorze (RAK4631, T-Echo, ESP32-S3) znikają na chwilę z listy portów — to
   normalne.
5. Wynik trafia do tabeli i do pliku `out\<STRONA>\plytki-usb.csv` (kolejne sesje dopisują się na końcu). Numer
   następnej płytki przy pierwszym wyborze strony w sesji jest o jeden większy od najwyższego numeru z tej listy.

Port jest otwierany jak w Meshtastic CLI (115200, DTR i RTS włączone), tylko gdy programator jest na ekranie —
programator nie zajmuje portów innym programom w tle.

## Kod

- `Services/MeshtasticUsbProvisionerView.cs` — ekran i wiersze płytek; wejścia z reszty Buildera bez zmian
  (`AttachUsbTab`, `ShowUsbProvisionerTab`, `HideUsbTabOnly`, `ShowUsbProvisionerForFaction` — przycisk w karcie
  strony przełącza teraz także pasek boczny).
- `Services/Usb/MeshtasticWire.cs` — ramki portu, protobuf, wiadomości do płytki i odczyt odpowiedzi.
- `Services/Usb/UsbBoardSpec.cs` — reguły i teksty: role, nazwy, kanał strony (także z linku), porównanie,
  porty i modele płytek, lista `.csv`, skrypt Meshtastic CLI.
- `Services/Usb/UsbSerialLink.cs` — port szeregowy Windows; `Services/Usb/UsbBoardWorker.cs` — praca na porcie
  w tle (odczyt, programowanie, restart).
- `LoraRegionSpec.NameOf` — nazwa regionu z numeru odczytanego z płytki.
- Usunięty `V34CleanUsbProgrammerBridge`, który po przełączeniu modułu przeszukiwał okno i dopisywał strony do list
  dawnego programatora.
- Testy: `FieldTakHub.Builder.Tests/UsbProgrammerTests.cs` — m.in. kanał i radio płytki równe bajtom linku paczki.

## Ograniczenia

- Programator nie wgrywa firmware — płytka musi już mieć Meshtastic (np. z flasher.meshtastic.org).
- Ekran jest po polsku; wersja angielska Buildera tłumaczy go tylko częściowo.
- Działanie z prawdziwymi płytkami trzeba sprawdzić na sprzęcie: tego nie da się zrobić w testach.
