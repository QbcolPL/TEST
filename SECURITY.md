# Bezpieczeństwo

## Podpis paczek

- Builder podpisuje każdą paczkę strony kluczem Ed25519 organizatora. Klucz leży w
  `%APPDATA%\FieldTakHub\keys\default.ed25519.dpapi`, zaszyfrowany DPAPI dla konta Windows, na którym działa Builder —
  chroń to konto hasłem.
- Zapisz kopię klucza (karta „Podpis paczek” → „💾 Zapisz kopię klucza”) i trzymaj plik `.fthkey` oraz jego hasło
  poza komputerem z Builderem. Kto ma oba, może podpisywać paczki jak organizator. Bez kopii nowy komputer albo
  reinstalacja Windows oznacza nowy klucz — telefony graczy ostrzegą wtedy o innym wydawcy.
- Telefon zapamiętuje klucz z pierwszej podpisanej paczki wydarzenia i strony. Ostrzeżenie „Inny wydawca paczki!”
  albo „Paczka bez podpisu!” przy kolejnej paczce importuj tylko wtedy, gdy organizator potwierdził zmianę — najlepiej,
  porównując skrót klucza (np. `2d1f e846 56a8 606c`) z kartą „Podpis paczek” albo ze stopką plakatu.
- Szczegóły formatu: [`docs/FTAK_FORMAT.md`](docs/FTAK_FORMAT.md).

## Co nie trafia do repozytorium

- prawdziwe certyfikaty `.p12` / `.pfx`, klucze prywatne, hasła, tokeny i linki rejestracji ATAK z tokenami,
- kopie klucza podpisu (`.fthkey`) i klucze podpisu aplikacji Android,
- paczki `.ftak` z prawdziwego wydarzenia — zawierają klucze kanałów Meshtastic stron.

## Rozdawanie paczek

- Paczka strony zawiera klucz kanału Meshtastic tej strony — rozdawaj ją tylko jej graczom.
- Adres paczki w sieci Wi-Fi (`/deploy/<token>.ftak`) zawiera losowy token; plakat z kodem Wi-Fi działa tylko wtedy,
  gdy w dniu gry Builder ma włączony serwer w tej samej sieci.
- Rozkaz OPORD strony przez Wi-Fi (`/opord/<token>.html`) ma ten sam token co adres paczki strony — rozkazu
  przeciwnika nie da się pobrać po nazwie strony. Kod rozkazu rozdawaj tak jak kod paczki: tylko graczom tej strony.
- Link z chmury traktuj jak klucz: każdy, kto go ma, pobierze paczkę.

## Zgłaszanie problemów

Nie wklejaj prawdziwych haseł ani kluczy w publicznych zgłoszeniach. Problem z bezpieczeństwem zgłoś prywatnie:
przez GitHub Security Advisory albo bezpośrednio autorowi.
