# Field TAK Hub Builder

Program dla Windows, w którym organizator przygotowuje grę: paczki `.ftak` dla stron konfliktu, mapę taktyczną 1:1,
rozkaz OPORD i płytki Meshtastic. Telefon z aplikacją Field TAK Hub wgrywa paczkę swojej strony ze skanu kodu QR.

## Moduły

Pasek boczny po lewej (Alt+1 … Alt+4):

| Moduł | Co robi |
|---|---|
| Generator Paczek (.ftak) | strony konfliktu i ich paczki: serwer TAK, kanał Meshtastic, kanały głosowe, telefon SOS; rozdawanie przez Wi-Fi z tego komputera, link z chmury, plik albo plakat A4 |
| Generator Map 1:1 | mapa do druku i mapa offline (.mbtiles) do paczek |
| Generator OPORD | rozkaz dla każdej strony, dołączany do jej paczki |
| Programator Płytek USB | kanał strony wgrywany do płytek Meshtastic przez USB |

Projekt zapisuje się w pliku `.fthproj` (Ctrl+S, Ctrl+O, Ctrl+N; F1 — wszystkie skróty). Przycisk PL / EN
w pasku bocznym przełącza język.

## Foldery projektu

- `source\` — pliki do paczek: aplikacje `.apk`, mapy `.mbtiles` / `.sqlite`, nakładki `.kml` / `.kmz` / `.gpx` i inne.
  Co dokładnie trafia do paczki, opisuje plik `source\README-WRZUC-PLIKI-TUTAJ.txt`, który zapisuje tam Builder.
- `out\<STRONA>\` — gotowe paczki, plakaty i rozkazy każdej strony.

Domyślny projekt roboczy: `Dokumenty\FieldTAKHub\Projects\Field-TAK-Package`.

## Kod

- `MainWindow.xaml` — ekran generatora paczek: nagłówek, wydarzenie, `FactionsHost` na strony konfliktu, status,
  ostatnie paczki i podpis paczek. Pasek boczny, karty stron i pozostałe moduły dokłada po starcie
  `Services/TacticalConfigPanel.AttachToMainWindow`.
- `Services/Shell/` — reguły bez WPF, z testami: pola stron, status paczki, rozdawanie paczek, stan projektu.
- Teksty okna są po polsku; wersję angielską podstawia `BuilderI18n` (słownik w `Services/BuilderLocalizationAndOpordEngine.cs`).
- Opis kolejnych zmian: `docs/BUILDER_GENERATOR_PACZEK_ETAP*.md`, `docs/BUILDER_GENERATOR_MAP_ETAP*.md`,
  `docs/BUILDER_GLOWNE_OKNO_ETAP4.md`.

## Kompilacja i testy

```text
python tests/source_gate.py
dotnet test apps/builder/FieldTakHub.Builder.Tests/FieldTakHub.Builder.Tests.csproj -c Release
dotnet publish apps/builder/FieldTakHub.Builder/FieldTakHub.Builder.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

Rozwiązanie: `apps\builder\FieldTakHub.Builder.sln`. Skrypt lokalny: `tools\BUILD_WINDOWS_BUILDER_LOCAL.cmd`.
Gdy `dotnet publish` kończy się błędem, `tools\BUILD_WINDOWS_BUILDER_LOCAL_DIAGNOSTIC.cmd` zapisuje pełne logi
w `artifacts\windows\logs\` (restore, build, publish).

## Podpis paczek

Builder podpisuje każdą paczkę strony kluczem Ed25519 organizatora (`Services/PackageSigning.cs`,
`Services/SigningKeyService.cs`); telefon sprawdza podpis przy imporcie. Karta „Podpis paczek” po prawej pokazuje
skrót klucza — ten sam pokazuje telefon w szczegółach paczki, okno „Rozdaj paczkę” i stopka plakatu — i zapisuje albo
wczytuje kopię klucza (`.fthkey`, chronioną hasłem). Format: `docs/FTAK_FORMAT.md`.

## Bezpieczeństwo

Paczka strony zawiera klucz jej kanału Meshtastic — rozdawaj ją tylko graczom tej strony. Nie wrzucaj do
folderu `source\` haseł ani prywatnych kluczy. Kopię klucza podpisu trzymaj poza tym komputerem (`SECURITY.md`).

## Autor

Jakub /Qbcol/ Baron

Field TAK Hub — connect · deploy · operate
