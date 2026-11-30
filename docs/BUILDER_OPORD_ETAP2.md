# Generator OPORD: rozkaz przez Wi-Fi z tokenem strony (etap 2 porządkowania modułu OPORD)

Do etapu 2 przycisk „📡 Udostępnij przez Wi-Fi” na ekranie rozkazu włączał osobny serwer `:8769` (albo 8770, 8771).
Adres rozkazu miał nazwę strony: `http://<IP>:8769/opord/BLUFOR.html`. Serwer wydawał rozkaz każdej strony każdemu
w tej samej sieci — wystarczyło wpisać w adresie nazwę strony przeciwnika, a adres bez nazwy dawał rozkaz strony
otwartej na ekranie. Serwera nie dało się wyłączyć inaczej niż zamykając Buildera.

Serwer paczek `:8766` miał już adres rozkazu z tokenem strony (`/opord/<token>.html`, od etapu 1 generatora paczek),
ale ekran rozkazu z niego nie korzystał, a serwer wydawał rozkaz tylko stronie ze zbudowaną paczką.

## Co się zmienia

- **Jeden serwer.** „📡 Udostępnij przez Wi-Fi” włącza serwer paczek tego komputera (`:8766`; gdy port jest zajęty —
  8767 albo 8768), ten sam co w oknie „Rozdaj paczkę”. Osobny serwer `:8769` zniknął, a dawne kody z nazwą strony już
  nie działają.
- **Adres z tokenem strony:** `http://<IP>:8766/opord/<token>.html` — ten sam losowy token (32 znaki) co adres paczki
  strony. Kto nie ma kodu tej strony, nie pobierze jej rozkazu, także przeciwnik w tej samej sieci; adres z nazwą
  strony daje 404. Strona bez adresu Wi-Fi dostaje token przy pierwszym udostępnieniu i zapisuje go w projekcie
  (jak w oknie „Rozdaj paczkę”), więc kod działa także po ponownym uruchomieniu Buildera. „🔄 Nowy adres” w oknie
  „Rozdaj paczkę” unieważnia stare kody strony — paczki i rozkazu.
- **Rozkaz także bez paczki.** Serwer wydaje rozkaz strony, która nie ma jeszcze zbudowanej paczki, więc rozkaz można
  rozesłać przed „⚡ Zbuduj paczki”. Token sprawdza na bieżącej liście stron projektu: po zmianie nazwy strony kod dalej
  działa, a ten sam token u dwóch stron (np. po ręcznej edycji pliku projektu) nie daje rozkazu żadnej z nich.
- **Kod z siecią Wi-Fi.** Gdy w oknie „Rozdaj paczkę” są wpisane nazwa i hasło sieci, kod rozkazu jest linkiem
  Field TAK jak kod paczki: telefon sam połączy się z siecią i zapisze rozkaz w zakładce „Rozkaz”. Bez sieci kod to
  adres strony rozkazu: aplikacja Field TAK Hub zapisze rozkaz, a aparat telefonu otworzy go w przeglądarce (telefon
  musi być wtedy w tej samej sieci co komputer). Telefon czyta oba rodzaje kodów od dawna, więc aplikacja jest bez zmian.
- **Okno „Rozkaz przez Wi-Fi”:** stan serwera z przyciskiem „■ Wyłącz serwer” / „▶ Włącz serwer Wi-Fi”, kod QR, adres
  strony rozkazu z „📋 Kopiuj adres” i „🌐 Otwórz w przeglądarce”, ostrzeżenie, gdy komputer nie ma sieci, i liczba
  pobrań tego rozkazu od uruchomienia Buildera. Serwer działa, dopóki go nie wyłączysz (tu albo w oknie „Rozdaj
  paczkę”) albo nie zamkniesz Buildera.
- **Odpowiedź serwera:** rozkaz (strona i JSON) nie zostaje w pamięci podręcznej przeglądarki (`Cache-Control:
  no-store`), linki z rozkazu nie wysyłają adresu z tokenem (`Referrer-Policy: no-referrer`), a strona rozkazu nie może
  wczytać niczego z innych serwerów (`Content-Security-Policy`: tylko własny styl, przycisk „Drukuj” i obraz mapy
  z treści).
- Telefon pobiera rozkaz w chwili skanowania — zmiany w rozkazie zobaczy po ponownym zeskanowaniu kodu. Rozkaz ma dni
  zaznaczone ✓, te same co wydruk i paczka.

## Usunięte

- Z `BuilderLocalizationAndOpordEngine.cs`: serwer `:8769` (`EnsureOpordLanServerStarted`, pętla połączeń, obsługa
  żądań, wybór strony po nazwie, `GetLocalLanIp`), treść rozkazu dla serwerów LAN (`BuildOpordLanPayloadOnUiThread` —
  teraz `OpordWifi.Payload`) i zapamiętywanie okna dla dawnego serwera.

## Kod

- `Services/OpordWifi.cs` — strona z tokenu (bieżąca lista stron, wątek interfejsu), rozkaz do wysłania dla serwera,
  licznik pobrań.
- `Services/Shell/PackageDistributionSpec.cs` — `WifiServerSpec.OpordUrl`, `OpordRequest` (adres rozkazu z tokenem
  strony), `OpordCode` (kod QR z siecią albo bez).
- `Services/LanNetwork.cs` — `LanHttp.WriteOrderResponse` (nagłówki odpowiedzi z rozkazem).
- `Services/BuilderUiSimplifier.cs` — serwer `:8766`: rozkaz po tokenie strony, także bez zbudowanej paczki.
- `Services/OpordView.Share.cs` — okno „Rozkaz przez Wi-Fi”.
- Testy: `OpordStage2Tests` — adres rozkazu i rozpoznanie żądań (dawny adres z nazwą strony — nie), kod QR z siecią
  i bez, strona z tokenu (nazwa strony, zmiana nazwy, ten sam token u dwóch stron), nagłówki odpowiedzi, strona rozkazu
  bez zasobów z innych serwerów, brak serwera `:8769` w kodzie. Testy etapów 1 i 2 OPORD idą po kolei (wspólna
  kolekcja „OPORD”), bo zmieniają wspólną listę stron i rozkazów.

## Na później

- ✅ Etap 3: podział `BuilderLocalizationAndOpordEngine.cs` (tłumaczenia, SARNEG, pogoda, modele rozkazu) —
  `docs/BUILDER_OPORD_ETAP3.md`.
