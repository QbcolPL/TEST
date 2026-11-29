# Generator paczek .ftak: okno „Rozdaj paczkę” i plakat z wybranym kodem (etap 2 porządkowania modułu 1)

Etap 1 uporządkował to, co trafia do paczki. Etap 2 porządkuje to, jak paczka trafia do telefonów.
Wszystkie sposoby rozdania paczki jednej strony są teraz w jednym oknie, a plakat A4 powstaje z tych samych
ustawień co paczka i ma taki kod, jaki wybierze organizator.

## Okno „Rozdaj paczkę”

Otwierają je dwa przyciski:

- **„📤 Rozdaj paczkę”** w karcie strony — otwiera okno tej strony (zastępuje „🖨️ Plakat + QR”);
- **„📤 Rozdaj paczki”** na górnym pasku generatora — buduje paczki wszystkich stron z tego, co widać na ekranie,
  i otwiera okno pierwszej strony (zastępuje „📡 Dystrybucja LAN/WIFI Hotspot”).

U góry okna jest wybór strony, stan jej paczki (plik, rozmiar, data zbudowania) i „⚡ Zbuduj paczkę tej strony”.
Niżej są cztery sposoby rozdania i plakat A4.

Wcześniej po „Dystrybucji LAN/WIFI” pojawiało się okno z kodem QR tylko ostatniej zbudowanej strony.
Kod dla innej strony wymagał zbudowania jej paczki osobno.

### 📡 Wi-Fi z tego komputera

- **„▶ Włącz serwer Wi-Fi”** — serwer paczek startuje dopiero po tym kliknięciu i działa do „■ Wyłącz serwer”
  albo do zamknięcia Buildera. Gdy działa, górny pasek generatora pokazuje jego adres i liczbę pobrań.
- **Sieć Wi-Fi w kodzie** (nazwa, hasło, WPA3) — nieobowiązkowa, zapisywana w projekcie. Z nią telefon po zeskanowaniu
  sam łączy się z siecią (Android pyta o zgodę). Gdy adres laptopa w kodzie jest nieaktualny, telefon łączy się z bramą
  tej sieci — przy Hotspocie mobilnym Windows bramą jest właśnie laptop.
- **Stały adres strony** — losowy token w adresie (`/deploy/<token>.ftak`) zapisuje się w projekcie przy pierwszym
  użyciu. Kod i plakat Wi-Fi działają też po ponownym uruchomieniu Buildera. Token stron usuniętych z projektu przestaje działać.
  **„🔄 Nowy adres”** losuje nowy token — wtedy dotychczasowe kody i plakaty Wi-Fi tej strony przestają działać.
- **„📋 Kopiuj link”**, **„💾 Zapisz kod QR”** — link do wklejenia i obraz kodu (PNG w folderze paczki) do wysłania w komunikatorze.
- Licznik pobrań paczki tej strony.

Serwer wydaje też paczki zbudowane wcześniej (sprzed ponownego uruchomienia Buildera) — szuka najnowszego pliku
`.ftak` w `out\<STRONA>\`. Wcześniej znał tylko paczki zbudowane w bieżącej sesji.

### ☁️ Link z chmury

1. **„📂 Pokaż plik paczki”** otwiera folder z zaznaczonym plikiem — wgraj go do chmury i udostępnij każdemu, kto ma link.
2. Wklej link udostępniania. Link zapisuje się w projekcie, osobno dla każdej strony.

Builder zamienia link na adres, pod którym telefon dostanie sam plik:

| Link | Co robi Builder |
|---|---|
| Dysk Google (`/file/d/…`, `open?id=…`, `uc?id=…`) | adres pobierania bez strony „nie można sprawdzić wirusów” (ten sam, który tworzy telefon) |
| Dropbox (`/s/…`, `/scl/fi/…`) | `dl=0` → `dl=1`; pozostałe parametry (np. `rlkey`) zostają |
| OneDrive, SharePoint | uwaga: te linki często otwierają stronę WWW — sprawdź link; do SharePoint dopisuje `download=1` |
| folder (Dysk Google, Dropbox), dokument Google, link do konta | błąd z podpowiedzią, kod się nie pokazuje |
| `http://`, adres w sieci lokalnej | uwaga, kod się pokazuje |
| własny serwer `https://…` | bez zmian |

**„🔎 Sprawdź link”** pobiera pierwsze bajty pliku spod adresu i mówi, co dostanie telefon:

- działający link do paczki `.ftak`;
- stronę WWW zamiast pliku (np. plik nie jest udostępniony);
- inny plik niż paczka;
- paczkę o innym rozmiarze niż ostatnio zbudowana (czyli starą wersję);
- błąd serwera.

Po przebudowaniu paczki wgraj nowy plik pod ten sam link (Dysk Google: „Zarządzaj wersjami”; Dropbox: zastąp plik
o tej samej nazwie) — kody i wydrukowane plakaty dalej działają. Kod nie zawiera sumy SHA-256 ani rozmiaru paczki,
więc nowa wersja pod tym samym adresem go nie unieważnia.

### 📄 Plik paczki

Ścieżka pliku, „Pokaż plik w folderze” i „Kopiuj ścieżkę” — do skopiowania na telefon kablem USB, kartą albo komunikatorem.
W telefonie plik otwiera się aplikacją Field TAK Hub.

### 📴 Kod bez sieci

Dawny tryb „QR Offline (JSON)”: same ustawienia strony (kanał i klucz Meshtastic, serwer TAK, kanały głosowe, SOS),
bez map, wtyczek i APK. Okno ostrzega, że kod zawiera klucz kanału i nie nadaje się na plakat.

Tryb „Sam OPORD (LAN)” z dawnego okna kodu nie wrócił — rozkaz udostępnia się w zakładce rozkazu
(„📡 Udostępnij OPORD”).

## Plakat A4

Ustawienia plakatu przeniosły się z karty strony do okna „Rozdaj paczkę”. Kod QR na plakacie — do wyboru:

- **Plakat bez kodu paczki: tabela łączności, SOS i instrukcja** — instrukcja mówi, że paczkę daje organizator;
- **Kod z linkiem z chmury** — wymaga poprawnego linku z części „☁️”;
- **Kod Wi-Fi do Buildera — działa tylko wtedy, gdy laptop organizatora jest w tej samej sieci.**

Wybór i trzy przełączniki (tabela kanałów i SOS, parametry radia, instrukcja) zapisują się w projekcie dla każdej strony.
Starsze projekty zaczynają od plakatu bez kodu, bo dawny kod niczego nie pobierał.

Co się zmieniło w samym plakacie:

- **Nie podmienia paczki.** Dawny „Plakat + QR” budował przy okazji starą paczkę v2.4 pod tą samą nazwą co paczka strony
  (`out\<STRONA>\<operacja>_<STRONA>.ftak`) i zapisywał ustawienia strony do `source\tactical_config.json`.
  Teraz plakat tylko czyta ustawienia, a kod prowadzi do paczki v3.0.
- **Kod, który coś pobiera.** Dawny kod (`ftak://provision?event=…&sha256=…`) nie miał adresu paczki, a przy wpisanym
  linku rejestracji pokazywał link do serwera TAK zamiast paczki. Teraz to `fieldtak://provision?packageUrl=…` z nazwą
  wydarzenia i strony (i siecią Wi-Fi w kodzie Wi-Fi) — ten sam format, który telefon tworzy przy udostępnianiu przez
  hotspot. Aparat telefonu, który rozpoznaje takie linki, otwiera kod od razu w aplikacji Field TAK Hub.
- Pod kodem jest podpis: skąd telefon pobierze paczkę, a przy kodzie Wi-Fi — nazwa i hasło sieci.
- Pierwszy krok instrukcji zależy od wybranego kodu; długie zdania łamią się w ramce zamiast wychodzić poza plakat.
- W parametrach radia jest nazwa kanału taka, jaką dostaną urządzenia (najwyżej 11 bajtów), i serwer TAK, jeśli jest wpisany.
  Zniknęła suma SHA-256 paczki.
- Plakat zapisuje się jako `out\<STRONA>\Plakat_A4_<operacja>_<STRONA>.png` i otwiera.
- Teksty plakatu idą za językiem Buildera (polski albo angielski).

Plakat z kodem Wi-Fi zadziała w dniu gry, gdy Builder jest uruchomiony, serwer Wi-Fi włączony, a telefony są w tej
samej sieci co laptop. Najpewniej: Hotspot mobilny Windows (adres 192.168.137.1 się nie zmienia) i jego nazwa oraz hasło
wpisane w oknie. Okno ostrzega, gdy kod ma adres, który może się zmienić, albo gdy port 8766 zajmuje inny program.

## Serwer paczek

- Paczka idzie do telefonu strumieniem. Wcześniej każde pobranie wczytywało cały plik do pamięci — z APK to setki MB,
  więc kilkanaście telefonów naraz mogło zapchać laptop. Przebudowa paczki w trakcie pobierania nie czeka na telefon.
- Nazwa pliku w odpowiedzi jest bez polskich liter — telefon pokazywał je jako krzaczki.
- Po „Wyłącz → Włącz” stara pętla serwera kończy się. Wcześniej kręciłaby się bez końca na zamkniętym gnieździe
  (do etapu 2 serwera nie dało się wyłączyć bez zamykania Buildera).

## Do sprawdzenia

1. Karta strony → „📤 Rozdaj paczkę” → okno tej strony. Lista u góry przełącza strony.
2. „▶ Włącz serwer Wi-Fi” → kod na ekranie; telefon w tej samej sieci pobiera paczkę, licznik pobrań rośnie,
   górny pasek generatora pokazuje adres serwera.
3. Wpisz nazwę i hasło hotspotu → telefon spoza sieci po zeskanowaniu prosi o zgodę na połączenie i pobiera paczkę.
4. Zamknij i otwórz Buildera, włącz serwer bez budowania → ten sam adres (token) działa, paczka się pobiera.
5. „🔄 Nowy adres” → stary kod daje 404, nowy działa.
6. Link Dysku Google „Udostępnij → Kopiuj link” → pod polem adres `drive.usercontent.google.com/download…`;
   „🔎 Sprawdź link” → „✓ Link działa”. Plik nieudostępniony publicznie → komunikat o stronie WWW.
7. Link Dropboxa z `dl=0` → w kodzie `dl=1`. Link do folderu → błąd, brak kodu.
8. Plakat w trzech wariantach → bez kodu: instrukcja „Paczkę dostaniesz od organizatora”; z chmury: podpis pod kodem;
   Wi-Fi: nazwa i hasło sieci pod kodem. Paczka w `out\<STRONA>\` po zapisaniu plakatu jest ta sama (data pliku bez zmian).
9. Zeskanuj kod z plakatu aparatem telefonu (nie z aplikacji) → jeśli aparat rozpoznaje takie linki, otwiera się
   Field TAK Hub i pobiera paczkę (skaner w aplikacji działa zawsze).
10. „📤 Rozdaj paczki” na górnym pasku → budowa wszystkich stron i okno pierwszej strony.
11. Przełącz język na angielski → okno i plakat po angielsku.

## Pliki

| Plik | Zmiana |
|---|---|
| `Services/PackageDistributionWindow.cs` | nowy: okno „Rozdaj paczkę” |
| `Services/FactionPoster.cs` | nowy: plakat A4 i obraz kodu QR (zastępuje rysowanie plakatu w `TacticalConfigPanel`) |
| `Services/Shell/PackageDistributionSpec.cs` | nowy: wybór kodu na plakacie, linki z chmury, „Sprawdź link”, sieć Wi-Fi w kodzie, treść kodu, teksty plakatu |
| `Services/Shell/PackageGeneratorSpec.cs` | tokeny Wi-Fi z projektu (`LanShareTokens.ReplaceAll`, `IsWellFormed`) |
| `Services/TacticalConfigPanel.cs` | pola rozdawania w projekcie, przycisk „📤 Rozdaj paczkę”, usunięty stary plakat i budowa paczki v2.4 |
| `Services/BuilderUiSimplifier.cs` | serwer: tokeny z projektu, paczki sprzed restartu, strumień, licznik pobrań; przycisk „📤 Rozdaj paczki” i stan serwera na pasku; usunięte stare okno kodu QR |
| `Services/BuilderLocalizationAndOpordEngine.cs` | tłumaczenia nowych napisów karty |
| `FieldTakHub.Builder.Tests/PackageDistributionStage2Tests.cs` | testy reguł etapu 2 |
