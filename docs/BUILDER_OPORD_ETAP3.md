# Generator OPORD: silnik rozkazu w plikach tematycznych (etap 3 porządkowania modułu OPORD)

Do etapu 3 plik `Services/BuilderLocalizationAndOpordEngine.cs` (1 439 linii) mieścił sześć niezależnych części:
tłumaczenia całego okna Buildera, klucze SARNEG, pogodę, modele rozkazu, rozkazy stron w pamięci i przejście na ekran
rozkazu z paska bocznego. Nazwa pliku nie mówiła, gdzie jest słownik tłumaczeń, a etapy 1–5 generatora paczek
zmieniały plik z rozkazami tylko z powodu tłumaczeń.

## Co się zmienia

- **Builder działa tak samo.** Kod przeniesiono bez zmian, znak w znak — inne są tylko nagłówki plików i lista
  `using`. Klasy mają te same nazwy, tę samą przestrzeń nazw (`FieldTakHub.Builder.Services`) i te same metody,
  więc reszta Buildera i testy wołają je jak dotąd.
- **Jeden temat — jeden plik.** Dawny plik zniknął, a jego treść leży w sześciu plikach:

| Plik | Zawartość | Linie |
|---|---|---|
| `Services/BuilderI18n.cs` | tłumaczenia okna PL ↔ EN: słownik napisów, `BuilderI18n.T`, przełączanie języka z zapamiętaniem wyboru (`%LOCALAPPDATA%\FieldTakHub\ui_lang.txt`), tłumaczenie napisów w oknie | 467 |
| `Services/SarnegDictionaryService.cs` | klucze SARNEG: słowa z 10 różnymi literami, losowanie innego słowa niż poprzednie, litery bez ogonków | 79 |
| `Services/OpordMetocWeatherService.cs` | pogoda i światło dnia: szukanie miejscowości, prognoza albo archiwum Open-Meteo, Słońce i Księżyc liczone w Builderze | 236 |
| `Services/OpordModels.cs` | modele rozkazu: strona z dniami (`OpordParagraphModel`), dzień z sekcjami rozkazu (`OpordDayPlanModel`) i wiersze tabel — skład, role, słowa kodowe, kanały | 204 |
| `Services/OpordBuilderManager.cs` | rozkazy stron w pamięci, zmiana nazwy strony, nowy dzień, duplikat, czyszczenie pogody, dni do wydruku i paczki, wzory PL/EN | 436 |
| `Services/V34CleanOpordDataEngine.cs` | przejście na ekran rozkazu z paska bocznego i nazwy stron dla paska | 56 |

- Zmiana tłumaczeń nie dotyka już pliku z rozkazami, a poprawka pogody — tłumaczeń.

## Dlaczego nazwy klas zostają

Z `BuilderI18n` korzysta 13 innych plików Buildera (ponad 100 wywołań `BuilderI18n.T`), z `OpordBuilderManager` — 7.
Zmiana nazw nie mieści się w etapie „bez zmiany działania”, więc zostają nazwy z dawnego kodu, także
`V34CleanOpordDataEngine`, z której korzysta pasek boczny. Każdy plik nosi nazwę swojej klasy (modele — `OpordModels.cs`), żeby było jasne, gdzie
jej szukać.

## Sprawdzenie

- Przeniesiony kod porównano wiersz po wierszu z dawnym plikiem: 1 282 niepuste wiersze, bez różnic. Nowe są tylko
  nagłówki plików i listy `using`.
- Każdy plik ma te `using` z dawnego pliku, których potrzebuje jego kod, i ten sam wiersz `#pragma warning disable`,
  więc wyłączone ostrzeżenia są te same co w dawnym pliku.

## Nakładanie paczki

Paczka usuwa `Services/BuilderLocalizationAndOpordEngine.cs`. Jeśli ten plik był zmieniany u Ciebie, paczka nie nałoży
niczego i wypisze go na liście różnic — przenieś wtedy swoje zmiany do nowych plików albo cofnij je i uruchom paczkę
jeszcze raz. Zostawiony stary plik nie skompilowałby się obok nowych (te same klasy dwa razy).

## Kod

- Nowe pliki — tabela wyżej. Usunięty: `Services/BuilderLocalizationAndOpordEngine.cs`.
- `MainWindow.xaml` (komentarz), `apps/builder/README.md` — słownik tłumaczeń w `Services/BuilderI18n.cs`, pliki
  modułu OPORD.
- Testy: `OpordStage3Tests` — dawnego pliku nie ma i nic go nie wskazuje, każda klasa w pliku swojego tematu i w tej
  samej przestrzeni nazw, modele rozkazu, SARNEG i pogoda bez WPF, z modułu OPORD z internetem łączy się tylko pogoda.
  `PackageGeneratorStage5Tests` i `OpordStage2Tests` czytają teraz `BuilderI18n.cs` i `OpordBuilderManager.cs`.

## Na później

- ✅ Wyłączone ostrzeżenia `CS86xx` na początku plików — usunięte w etapie 4 (`docs/BUILDER_OPORD_ETAP4.md`).
- Nazwa `V34CleanOpordDataEngine` (jedna z warstw łatek z audytu) została z dawnego kodu — jej zmiana wymaga zmian
  w wywołaniach.
