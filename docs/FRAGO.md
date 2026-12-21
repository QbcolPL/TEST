# FRAGO: zmiana rozkazu w trakcie gry (Builder i aplikacja Android 1.2.0)

Organizator wydaje w Builderze numerowaną zmianę rozkazu strony. Telefon pokazuje na górze rozkazu pasek
„FRAGO nr 2 · 13:20” ze zdaniem organizatora i oznacza zmienione miejsca. Gracz nie ma nowych kroków: FRAGO dociera
tymi samymi drogami co rozkaz. To paczki 2.2 i 2.3 planu wdrożenia nowych funkcji.

## W Builderze

- Na ekranie rozkazu strony, obok „🖨 Drukuj / PDF”, jest przycisk „📣 Wydaj FRAGO”.
- Builder porównuje rozkaz strony z ostatnio wydanym: dni z ✓, dzień po dniu, punkt po punkcie. Okno FRAGO pokazuje
  listę zmian i proponuje zdanie dla graczy („Zmiany: Kanały łączności, Harmonogram dnia”), które można poprawić
  (do 160 znaków).
- „Wydaj FRAGO nr N” zapisuje w rozkazie kolejny numer, czas wydania, zdanie i listę zmian. Ten stan staje się nowym
  wydanym rozkazem. Obok przycisków rozkazu widać „📣 FRAGO nr N · data godzina”.
- Skutki wydania:
  - kod „📡 Udostępnij przez Wi-Fi” od razu wydaje nową wersję rozkazu;
  - paczka strony staje się nieaktualna (zmienia się znacznik rozkazu); po przebudowie FRAGO jest w paczce;
  - wydruk A4 i PDF mają nad pierwszym dniem ramkę FRAGO z tabelą „Dzień · Punkt rozkazu · Było · Jest”;
  - „Kopiuj na Discorda” zaczyna się od FRAGO i do 15 zmian.
- Rozkaz bez zmian od ostatniego wydania: Builder mówi, że nie ma czego wydać.

### Który rozkaz jest „wydany”

- Kopia rozkazu każdej strony w pliku projektu, w polu `opord.issued` (nazwa strony → kopia). Nie trafia do paczki.
- Dopóki strona nie ma FRAGO, kopię odświeża budowa paczki strony: wydany rozkaz to ostatnio zbudowana paczka.
  Po pierwszym FRAGO kopię zmieniają już tylko kolejne FRAGO, więc paczka zbudowana później nie ukrywa zmian przed
  następnym FRAGO.
- Strona bez kopii (np. rozkaz rozdany tylko kodem Wi-Fi, bez budowy paczki): „Wydaj FRAGO” pyta, czy zapamiętać bieżący
  rozkaz jako wydany. Zmiany od tej chwili pokaże FRAGO nr 1.
- „Nowa gra: zacznij numerację od nowa” w oknie FRAGO kasuje FRAGO strony i zapamiętuje bieżący rozkaz jako wydany —
  np. w projekcie skopiowanym z poprzedniej edycji.
- Zmiany wprowadzone po budowie paczki i rozdane kodem Wi-Fi przed pierwszym FRAGO pojawią się też w FRAGO nr 1.

## Porównanie

- Punkty jak na wydruku: nagłówek dnia (nazwa dnia, data, klauzula, numer rozkazu, sztab, DTG, rejon, mapy, pogoda
  i światło, harmonogram dnia), rozdziały 1–5 z punktami A–F i załączniki 1–3.
- Tekst: zmiana, gdy różni się treść (spacje na końcach wierszy się nie liczą). Krótkie wartości (jedna linia,
  do 60 znaków) mają „było → jest”; dłuższy tekst jest tylko oznaczony.
- Tabele — kanały dnia (własna tabela dnia albo kanały strony z karty generatora paczek), skład oddziału, słowa kodowe,
  role: wiersz obecny w obu wersjach jest bez zmian. Usunięte i dodane wiersze idą w pary „było → jest”; sama zmiana
  kolejności to jedna oznaczona zmiana.
- Dzień dodany do rozkazu albo z niego usunięty to zmiana punktu „Dzień”.

## Na telefonie (aplikacja 1.2.0)

- Zakładka OPORD: pod nazwą operacji żółty pasek „FRAGO nr N · godzina” (z datą, gdy FRAGO wydano innego dnia),
  zdanie organizatora i lista zmian — cztery, reszta pod „Pokaż wszystkie”.
- Dzień ze zmianami ma kropkę w pasku dni. Zmieniony rozdział ma żółtą ramkę i znacznik „ZMIANA” i otwiera się sam;
  zmieniony punkt ma żółtą nazwę z „· ZMIANA”, a krótkie wartości „było → jest”. Zmiany nagłówka dnia są w jego ramce.
- Nic nie trzeba potwierdzać: ściąga tylko pokazuje.
- FRAGO dociera jak rozkaz: kod „Rozkaz przez Wi-Fi”, przebudowana paczka albo „Udostępnij rozkaz” z telefonu dowódcy.
- Aplikacja 1.1.3 i starsze pokazują rozkaz z FRAGO bez paska i oznaczeń, bez błędów.

## Format w `opord.json`

Pole `Frago` rozkazu strony; bez FRAGO — `null`. Ten sam opis przyda się asystentowi SZTAB-AI.

```json
"Frago": {
  "Number": 2,
  "IssuedAt": "2027-02-14T13:20:00+01:00",
  "Summary": "Kanał dowodzenia zmieniony",
  "Changes": [
    { "Day": "Dzień 2", "DateIso": "2027-02-14", "Section": 4, "Item": "A. Kanały łączności",
      "Old": "Dowodzenie · PMR · 446.00625 MHz", "New": "Dowodzenie · PMR · 446.03125 MHz" },
    { "Day": "Dzień 2", "DateIso": "2027-02-14", "Section": 0, "Item": "Harmonogram dnia", "Old": "", "New": "" }
  ]
}
```

| Pole | Znaczenie |
| --- | --- |
| `Number` | numer FRAGO strony, od 1 |
| `IssuedAt` | czas wydania z przesunięciem strefy |
| `Summary` | zdanie organizatora, jedna linia |
| `Changes[].Day`, `DateIso` | nazwa i data dnia; po nich telefon znajduje dzień |
| `Changes[].Section` | 0 — nagłówek dnia, 1–5 — rozdziały rozkazu, 6 — załączniki |
| `Changes[].Item` | punkt rozkazu po polsku, jak na wydruku i w telefonie |
| `Changes[].Old`, `New` | stara i nowa wartość, gdy obie są krótkie; inaczej obie puste |

## Testy

- Builder, `OpordFragoTests`: brak zmian, krótka i długa zmiana, zmiana kanału strony, kolejność wierszy, dni dodane
  i usunięte, numeracja i czas, zdanie podsumowania, ramka wydruku i Discord, kopia bez FRAGO, wydany rozkaz
  w projekcie, nazwy punktów takie jak na wydruku.
- Aplikacja, `OpordFragoTest`: odczyt FRAGO, zmiany przypisane do dnia, tytuł z godziną, rozkaz bez FRAGO, numery
  rozdziałów, nazwy punktów takie same jak w `OpordFrago.cs` Buildera.

## Jak sprawdzić

1. Builder: projekt ze stroną i rozkazem, „Zbuduj paczkę” (Builder zapamiętuje wydany rozkaz). Telefon z 1.2.0 skanuje
   kod „📡 Udostępnij przez Wi-Fi”.
2. W rozkazie zmień kanał w karcie strony i harmonogram dnia, potem „📣 Wydaj FRAGO”. Okno pokazuje obie zmiany;
   wpisz zdanie i wydaj FRAGO nr 1.
3. Telefon skanuje ten sam kod. Zakładka OPORD ma pasek „FRAGO nr 1”, kropkę przy dniu, „ZMIANA” przy „4. Łączność
   i sygnały” i starą oraz nową wartość kanału.
4. „🖨 Drukuj / PDF” w Builderze i „Pełny rozkaz” w telefonie: ramka FRAGO z tabelą zmian nad pierwszym dniem.
5. Drugi telefon dostaje rozkaz przez „Udostępnij rozkaz” i widzi te same oznaczenia.
6. Telefon z 1.1.3 importuje ten rozkaz bez błędu, bez paska FRAGO.
7. „📣 Wydaj FRAGO” bez kolejnej zmiany: Builder mówi, że rozkaz się nie zmienił.

## Wersje

- Aplikacja 1.2.0 (kod 6).
