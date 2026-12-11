# Aplikacja Android 1.1.3: rozkaz — drukowanie, PDF i udostępnianie

Dwie sprawy zgłoszone po testach wersji 1.1.2.

## Przycisk „Drukuj / zapisz jako PDF” w pełnym rozkazie nic nie robił

**Przyczyna.** „Pełny rozkaz (dokument)” to plik `opord.html` z Buildera — ten sam wydruk A4 co w przeglądarce.
Jego przycisk wywołuje `window.print()`. Aplikacja pokazuje dokument z wyłączonym JavaScriptem (dokument przychodzi
z paczki albo z sieci, więc nie uruchamia się w nim kodu), a WebView Androida i tak nie obsługuje `window.print()`.
Przycisk nie mógł zadziałać.

**Poprawka.**

- Przycisk w dokumencie działa bez JavaScriptu: przy wyświetlaniu aplikacja zamienia go w link `fth-print:dokument`,
  który otwiera okno drukowania Androida (`OpordDocument.forViewer`). Wygląda tak samo i, jak wcześniej, nie trafia
  na wydruk. Plik wysyłany do innych aplikacji zostaje taki, jak go zapisał Builder.
- Nad dokumentem są przyciski „Drukuj / PDF” i „Udostępnij”, widoczne bez przewijania.
- Okno drukowania Androida: drukarka w sieci albo „Zapisz jako PDF”. Strona A4 jak w Builderze, każdy dzień od nowej
  strony, mapa Załącznika 3 z dokumentu. Proponowana nazwa pliku: „OPORD ‹wydarzenie› ‹strona›”.
- Telefon bez usługi drukowania dostaje komunikat z podpowiedzią „Udostępnij” → „Wyślij dokument” (przeglądarka
  wydrukuje plik albo zapisze PDF).
- Dokument (kilka MB z mapą) wczytuje się poza wątkiem ekranu i nie pobiera niczego z sieci — jak strona rozkazu
  z Buildera, której reguły nie pozwalają na nic spoza samej strony.

## Nie było jak udostępnić rozkazu

**Jak było.** Zakładka OPORD nie miała udostępniania. Rozkaz dało się wysłać tylko z zakładki PACZKI („Udostępnij”,
„Plik”), a rozkaz zaimportowany sam (kod „Rozkaz przez Wi-Fi” z Buildera) szedł wtedy bez dokumentu: drugi telefon
dostawał rozdziały, ale nie miał pełnego dokumentu ani mapy Załącznika 3.

**Teraz.** „Udostępnij rozkaz” pod rozkazem w zakładce OPORD i „Udostępnij” nad pełnym dokumentem otwierają okno:

| Opcja | Co robi |
|---|---|
| Zapisz PDF lub drukuj | otwiera dokument i od razu okno drukowania Androida |
| Wyślij dokument | plik `OPORD_‹wydarzenie›_‹strona›.html` z mapą przez okno „Udostępnij” Androida (komunikator, e-mail, Dysk, Quick Share); otwiera się w każdej przeglądarce, a jego przycisk tam drukuje i zapisuje PDF |
| Na telefon z Field TAK Hub | kod QR przez hotspot, jak „Udostępnij” w PACZKACH. Rozkaz z paczki strony — idzie cała paczka (okno to mówi). Rozkaz zaimportowany sam — idzie rozkaz z dokumentem i mapą |

Rozkaz bez dokumentu (np. z kodu QR offline albo z pliku `opord.json`) ma zamiast dwóch pierwszych opcji „Wyślij
plik rozkazu” (`.json` do zaimportowania w Field TAK Hub; paczka bez dokumentu — „Wyślij paczkę z rozkazem”, plik
`.ftak`) i informację, skąd wziąć dokument.

**Rozkaz z dokumentem przez hotspot.** Telefon wystawia rozkaz i jego dokument pod jednym adresem z tokenem:
`http://‹IP›:‹port›/p/‹token›/opord/rozkaz.json` i `…/opord/rozkaz.html` — w tym samym układzie co „Rozkaz przez
Wi-Fi” w Builderze (`/opord/‹kod›.json` i `.html`). Telefon, który skanuje kod, pobiera rozkaz (suma SHA-256 z kodu
QR), a dokument znajduje obok według tej samej reguły co przy Builderze (`NetRules.opordHtmlUrl`). Tak działa już
aplikacja 1.1.0, więc drugi telefon nie musi mieć wersji 1.1.3. Licznik „Pobrania” liczy pobrania rozkazu. Paczki
`.ftak` idą jak dotąd — dokument jest w paczce.

Przy okazji: „Udostępnij” w szczegółach paczki pyta o zgodę na hotspot tak jak lista paczek. Wcześniej bez tej zgody
hotspot się nie włączał i zostawał komunikat o błędzie.

## Jak sprawdzić

1. Na telefonie z 1.1.3 zaimportuj rozkaz z dokumentem: kod „📡 Udostępnij przez Wi-Fi” z ekranu rozkazu w Builderze
   albo paczkę strony z rozkazem.
2. OPORD → „Pełny rozkaz (dokument)” → przycisk „🖨️ Drukuj / zapisz jako PDF (A4)” w dokumencie: otwiera się okno
   drukowania Androida. „Zapisz jako PDF” daje plik z dniami na osobnych stronach A4 i z mapą, bez przycisku
   drukowania. To samo robi „Drukuj / PDF” nad dokumentem.
3. OPORD → „Udostępnij rozkaz” → „Wyślij dokument” → np. e-mail do siebie: przychodzi plik `OPORD_….html`. Otwarty
   w przeglądarce na komputerze pokazuje rozkaz z mapą, a jego przycisk drukuje.
4. OPORD → „Udostępnij rozkaz” → „Zapisz PDF lub drukuj”: dokument otwiera się od razu z oknem drukowania.
5. Rozkaz zaimportowany sam (kod z Buildera, krok 1): „Udostępnij rozkaz” → „Na telefon z Field TAK Hub”, drugi
   telefon skanuje kod. Na drugim telefonie zakładka OPORD ma „Pełny rozkaz (dokument)”, a zakładka „Mapa” — mapę.
6. Rozkaz z paczki strony: opcja „Na telefon z Field TAK Hub” mówi, że idzie cała paczka; drugi telefon dostaje ją
   jak przez PACZKI → „Udostępnij”.

## Kod

- `core/OpordDocument.kt` — przycisk drukowania dokumentu jako link (`forViewer`, `isPrintLink`), nazwy wydruku
  i pliku, adresy rozkazu i dokumentu przy udostępnianiu; test `OpordDocumentTest` (przycisk z Buildera, inne
  zapisy przycisku, kod QR udostępnienia → adres dokumentu).
- `platform/Printing.kt` — okno drukowania Androida dla WebView (A4, wywołane z aktywności).
- `platform/LocalServer.kt` — dodatkowe pliki pod tym samym tokenem (`Share.extras`, nazwy z folderami); test
  `LocalServerTest` (rozkaz i dokument pod jednym tokenem, licznik pobrań, dawne adresy bez zmian).
- `HubViewModel.kt` — `shareOpordDocument`, `showOpordShare`, `showDocument(…, print)`, rozkaz z dokumentem
  w `startShare`; `HubState.kt` — `documentPrint`, `opordShareOpen`, `ShareState.order` i `withDocument`.
- `ui/screens/Dialogs.kt` — dokument z przyciskami i obsługą linku drukowania, okno „Udostępnij rozkaz”,
  `rememberPhoneShare` (zgoda na hotspot) dla listy paczek, szczegółów paczki i rozkazu; `OpordScreen.kt` —
  „Udostępnij rozkaz”; `PackagesScreen.kt` — wspólna obsługa zgody; `platform/Integrations.kt` — temat wiadomości
  przy wysyłaniu pliku.
- Wersja aplikacji 1.1.3 (kod 5).
