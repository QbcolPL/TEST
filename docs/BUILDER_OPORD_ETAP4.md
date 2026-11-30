# Generator OPORD: silnik rozkazu bez wyłączonych ostrzeżeń (etap 4 porządkowania modułu OPORD)

Sześć plików z podziału silnika rozkazu (etap 3) zaczynało się od wiersza
`#pragma warning disable CS0414, CS0649, CS8600, CS8601, CS8602, CS8603, CS8604, CS8618, CS8625`. Wiersz przeszedł bez
zmian z dawnego pliku `BuilderLocalizationAndOpordEngine.cs` i wyłączał ostrzeżenia kompilatora o miejscach, w których
kod może dostać `null` (CS86xx), i o polach bez użycia (CS0414, CS0649). Przy okazji etap poprawia przycisk
„🎲 Nowy klucz” w karcie strony generatora paczek.

## Co się zmienia

- **Bez wyłączonych ostrzeżeń** w `Services/BuilderI18n.cs`, `SarnegDictionaryService.cs`,
  `OpordMetocWeatherService.cs`, `OpordModels.cs`, `OpordBuilderManager.cs` i `V34CleanOpordDataEngine.cs`. Poprawione
  miejsca, które kompilator by wskazał:
  - `BuilderI18n` — zdarzenie `LanguageChanged` może nie mieć odbiorców (`Action<string>?`); zapamiętane teksty
    oryginalne kontrolek (`as string`) i dziecko w drzewie okna mogą być puste i zmienne mówią to wprost.
  - `SarnegDictionaryService.DrawRandomSarnegWord` — słowo do pominięcia ma domyślnie `null`.
  - `OpordMetocWeatherService` — odczyty z odpowiedzi Open-Meteo przyjmują brakujące pole (`JsonNode?`), a szukanie
    miejscowości — pustą nazwę.
  - `OpordBuilderManager.ReplaceModels` — pusty wpis na liście rozkazów z pliku pomija jawnym warunkiem (wcześniej przez
    `model?.` i pusty klucz, z tym samym skutkiem).
  - `V34CleanOpordDataEngine.GetCleanFactionNames` — wywołanie `RefreshCachedFactions` bez jawnego `null`; ta metoda
    (`BuilderCoreSidebarAndProjectEngine.cs`) ma w podpisie to, co już robiła: przyjmuje brak okna i brak listy kontrolek.
  - Metody, które same sprawdzają `null` (np. `MissionSentence`, `EnsureDayShape`, `CreateNextDay`, `DuplicateDay`,
    `RenameModel`, `IsGarbageFactionName`, `NormalizePolishChars`), mają to w podpisie (`?`).
- **Działanie bez zmian.** Zmieniły się adnotacje typów i jeden warunek. Pól bez użycia (CS0414, CS0649) w tych plikach
  nie było.

## „🎲 Nowy klucz” w karcie strony

Przycisk zmieniał klucz kanału, ale karta wyglądała potem tak samo: klucz widać tylko pod „zmień” przy „Radio LoRa”,
a znacznik w nagłówku karty dalej mówił „klucz prywatny”. Wyglądało to tak, jakby przycisk nie działał. Przy kanale
z własnego linku nowy klucz w ogóle nie trafiał do paczki, bo klucz jest wtedy w linku.

- **Pytanie przed zmianą.** Gdy strona ma już klucz prywatny, Builder pyta, czy wylosować nowy (domyślnie „Nie”):
  telefony i płytki z obecnym kluczem przestaną słyszeć kanał. Przy braku klucza, złym albo publicznym kluczu — bez
  pytania, bo nowy klucz jest wtedy poprawką.
- **Widać, że klucz jest nowy.** Pod kanałem pojawia się wiersz „✓ Nowy klucz kanału (odcisk 7F3A-91C2). Zbuduj
  i rozdaj paczkę tej strony ponownie; płytki USB zaprogramuj jeszcze raz.” Odcisk to pierwsze 4 bajty SHA-256 klucza:
  inny dla każdego klucza, a samego klucza nie zdradza. „Paczki stron” po chwili pokazują paczkę strony jako
  nieaktualną (tak było już wcześniej).
- **Kanał z linku.** Przycisk jest nieaktywny, a podpowiedź mówi dlaczego i co zrobić: usunąć link pod „zmień”.

## Sprawdzenie

Sześć plików przejrzano pod kątem wyłączonych ostrzeżeń bez kompilatora. Gdyby któreś zostało, pokaże je CI na liście
ostrzeżeń kompilacji — ostrzeżenie nie przerywa budowania.

## Kod

- Sześć plików wyżej — bez `#pragma warning disable`, poprawki adnotacji.
- `Services/BuilderCoreSidebarAndProjectEngine.cs` — podpis `RefreshCachedFactions(Window?, List<DependencyObject>?)`.
- `Services/TacticalConfigPanel.FactionCards.cs` — „Nowy klucz”: pytanie, wiersz z odciskiem, nieaktywny przy kanale
  z linku; wiersz potwierdzenia w kolorze „gotowe” (`ShowNote`).
- `Services/Shell/PackageGeneratorSpec.cs` — `ChannelKeySpec.Fingerprint`;
  `Services/Shell/PackageGeneratorScreenSpec.cs` — teksty `FactionCardSpec.NewKeyQuestion`, `NewKeyNote`,
  `NewKeyToolTip`.
- Testy: `OpordStage4Tests` — brak wyłączonych ostrzeżeń w plikach silnika, pomijanie pustych wpisów rozkazów, metody
  przyjmujące `null` jak dotąd. `PackageGeneratorNewKeyTests` — odcisk klucza (wektory testowe, tylko klucze prywatne),
  teksty karty, pytanie przed zastąpieniem klucza prywatnego, przycisk nieaktywny przy kanale z linku.

## Na później

- Wyłączone ostrzeżenia zostają w 12 innych plikach Buildera (w 10 — ostrzeżenia o `null`), m.in. `BuilderCoreSidebarAndProjectEngine.cs`
  (2 345 linii), `TacticalMapGeneratorView.RangeSectors.cs` (2 049), `TacticalConfigPanel.cs` (1 505),
  `GeoportalLidarEngine.cs` (1 415), `MeshtasticUsbProvisionerView.cs` (1 165), `PackageDistributionWindow.cs` (1 158)
  i `BuilderUiSimplifier.cs` (1 067) — najlepiej razem z porządkami w modułach, do których należą.
- Nazwa `V34CleanOpordDataEngine` (warstwa łatek z audytu) zostaje.
