# Field TAK Hub

> **Organizator przygotowuje. Uczestnik skanuje. Field TAK Hub robi resztę.**

Field TAK Hub przygotowuje telefony graczy do gry z ATAK, OpenTAK Server i Meshtastic. Organizator w Builderze
na Windows ustawia strony konfliktu i buduje dla każdej podpisaną paczkę `.ftak`; gracz skanuje kod z plakatu
albo otwiera plik w aplikacji na telefonie, a ta instaluje aplikacje z paczki i ustawia ATAK oraz Meshtastic.

## Części

| Część | Folder | Dla kogo i co robi |
|---|---|---|
| Builder | [`apps/builder`](apps/builder/README.md) | organizator: strony konfliktu i ich paczki `.ftak` (podpisane kluczem organizatora), mapa taktyczna 1:1, rozkaz OPORD, programator płytek Meshtastic; rozdawanie paczek przez Wi-Fi z tego komputera, link z chmury, plik albo plakat A4 |
| Field TAK Hub na Androida | [`apps/android-hub`](apps/android-hub/README.md) | gracz: skan kodu albo plik `.ftak`, sprawdzenie podpisu, instalacja aplikacji z paczki, ustawienia ATAK i Meshtastic, rozkaz OPORD i ściąga |
| stara makieta | `apps/mobile` | poprzednia aplikacja-makieta, zastąpiona przez `apps/android-hub` |

Format paczki i podpisu: [`docs/FTAK_FORMAT.md`](docs/FTAK_FORMAT.md). Cała dokumentacja: [`docs/README.md`](docs/README.md).

## Budowanie

Zwykle przez GitHub Actions: **`FTH_BUILD_ALL_IN_ONE.bat`** w katalogu głównym nakłada poprawki z paczki (folder
`_fth_patch`, jeśli jest), robi commit i push (nigdy `--force`), czeka na kompilację Buildera (`windows-builder.yml`)
i aplikacji Android (`android-hub-build.yml`) i pobiera gotowe pliki. `FTH_BUILD_ALL_IN_ONE.bat help` pokazuje
wszystkie warianty.

Lokalnie:

- Builder — `BUILD_WINDOWS_BUILDER.cmd` (wymaga .NET 10 SDK; szczegóły w [`tools/BUILD_WINDOWS.md`](tools/BUILD_WINDOWS.md)),
- Android — `./gradlew assembleDebug` w `apps/android-hub` (JDK 17, Android SDK 36).

Testy:

```text
python tests/full_static_gate.py
dotnet test apps/builder/FieldTakHub.Builder.Tests/FieldTakHub.Builder.Tests.csproj -c Release
cd apps/android-hub && ./gradlew testDebugUnitTest
```

## Struktura repozytorium

```text
apps/builder/        Builder (WPF, .NET 10) i jego testy
apps/android-hub/    aplikacja Android (Kotlin, Compose) i jej testy
apps/mobile/         stara makieta aplikacji
docs/                dokumentacja: format .ftak, zmiany w Builderze etap po etapie, audyt kodu
schemas/             schematy JSON starszych formatów, które telefon nadal czyta
scripts/             skrypty pomocnicze (Builder, bramka źródeł, manifest wydania)
tests/               bramka źródeł (CI uruchamia ją przed kompilacją) i kontrakt okna Buildera
tools/               lokalna kompilacja Buildera
.github/workflows/   GitHub Actions
```

Repozytorium nie zawiera gotowych plików APK ani EXE — tworzy je GitHub Actions.

## Bezpieczeństwo

Paczka strony zawiera klucz kanału Meshtastic tej strony — rozdawaj ją tylko jej graczom. Klucz, którym Builder
podpisuje paczki, i jego kopię opisuje [`SECURITY.md`](SECURITY.md). Do repozytorium nie trafiają hasła, prywatne
klucze, certyfikaty `.p12` z prawdziwymi danymi ani linki rejestracji z tokenami.

## Autor

**Jakub /Qbcol/ Baron** · wsparcie autora: https://buycoffee.to/qbcol

Licencja: [MIT](LICENSE).
