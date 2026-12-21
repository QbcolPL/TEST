# Field TAK Hub Builder

Program dla Windows, w którym organizator przygotowuje grę: paczki `.ftak` dla stron konfliktu, mapę taktyczną 1:1,
rozkaz OPORD i płytki Meshtastic. Telefon z aplikacją Field TAK Hub wgrywa paczkę swojej strony ze skanu kodu QR.

## Moduły

Pasek boczny po lewej (Alt+1 … Alt+4):

| Moduł | Co robi |
|---|---|
| Generator Paczek (.ftak) | strony konfliktu i ich paczki: serwer TAK, kanał Meshtastic, kanały głosowe, telefon SOS; rozdawanie przez Wi-Fi z tego komputera, link z chmury, plik albo plakat A4 |
| Generator Map 1:1 | mapa do druku i mapa offline (.mbtiles) do paczek |
| Generator OPORD | rozkaz dla każdej strony, dzień po dniu, zapisywany w projekcie: wydruk A4 / PDF, Discord, Wi-Fi i paczka strony |
| Programator Płytek USB | płytki Meshtastic przez USB z kanałem, kluczem, radiem i rolą strony — jak telefony z jej paczki; tryb taśmowy, sprawdzenie po restarcie, lista płytek w `out\<STRONA>\plytki-usb.csv` |

Projekt — razem z rozkazami OPORD wszystkich stron — zapisuje się w pliku `.fthproj` (Ctrl+S, Ctrl+O, Ctrl+N;
F1 — wszystkie skróty). Przycisk PL / EN
w pasku bocznym przełącza język.

## Foldery projektu

- `source\` — pliki do paczek: aplikacje `.apk`, mapy `.mbtiles` / `.sqlite`, nakładki `.kml` / `.kmz` / `.gpx` i inne.
  Co dokładnie trafia do paczki, opisuje plik `source\README-WRZUC-PLIKI-TUTAJ.txt`, który zapisuje tam Builder.
  Pliki można też przeciągnąć na ekran generatora paczek — Builder sam rozłoży je do podfolderów, a pliki upuszczone
  na kartę strony trafią tylko do jej paczki (`docs/BUILDER_GENERATOR_PACZEK_ETAP6.md`).
- `out\<STRONA>\` — gotowe paczki, plakaty i rozkazy każdej strony.

Domyślny projekt roboczy: `Dokumenty\FieldTAKHub\Projects\Field-TAK-Package`.

## Kod

- `MainWindow.xaml` — ekran generatora paczek: 1. Wydarzenie, 2. Strony konfliktu (`FactionsHost`), 3. Pliki wspólne,
  po prawej „Gotowość” i „Paczki stron”; paleta i style przycisków jak w pozostałych modułach (`TacticalConfigPanel.Brush*`).
  Pasek boczny i pozostałe moduły dokłada po starcie `Services/TacticalConfigPanel.AttachToMainWindow`, karty stron —
  `Services/TacticalConfigPanel.FactionCards.cs`, stan paczek — `Services/PackageStatusView.cs`, przeciąganie plików —
  `Services/SourceDropView.cs` (reguły: `Services/Shell/SourceDropSpec.cs`, kopiowanie: `Services/SourceDropCopier.cs`).
- Ekran rozkazu OPORD — `Services/OpordView*.cs` (reguły: `Services/Shell/OpordScreenSpec.cs`, `Services/OpordSamples.cs`;
  modele rozkazu: `Services/OpordModels.cs`; rozkazy stron w pamięci, nowe dni i wzory PL/EN:
  `Services/OpordBuilderManager.cs`; pogoda i światło dnia: `Services/OpordMetocWeatherService.cs`; klucze SARNEG:
  `Services/SarnegDictionaryService.cs`; rozkazy w pliku projektu: `Services/OpordProjectStore.cs`; wydruk, Discord
  i paczka: `Services/OpordExport.cs`; rozkaz przez Wi-Fi na serwerze paczek: `Services/OpordWifi.cs`; elementy
  rozkazu na ptaszek: `Services/OpordElements.cs`; FRAGO: `Services/OpordFrago.cs`).
- Programator płytek USB — `Services/MeshtasticUsbProvisionerView.cs` (ekran), `Services/Usb/` (protokół Meshtastic,
  port szeregowy, praca na porcie w tle, reguły i teksty: `UsbBoardSpec.cs`).
- `Services/Shell/` — reguły bez WPF, z testami: pola stron, status paczki, aktualność paczek stron, rozdawanie paczek,
  stan projektu, ekran rozkazu OPORD.
- Teksty okna są po polsku; wersję angielską podstawia `BuilderI18n` (słownik i tłumaczenie okna: `Services/BuilderI18n.cs`).
- Opis kolejnych zmian: `docs/BUILDER_GENERATOR_PACZEK_ETAP*.md`, `docs/BUILDER_GENERATOR_MAP_ETAP*.md`,
  `docs/BUILDER_OPORD_ETAP*.md`, `docs/BUILDER_PROGRAMATOR_USB_ETAP1.md`, `docs/BUILDER_GLOWNE_OKNO_ETAP4.md`.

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
`Services/SigningKeyService.cs`); telefon sprawdza podpis przy imporcie. Wiersz „Podpis paczek” w karcie „Gotowość”
pokazuje skrót klucza — ten sam pokazuje telefon w szczegółach paczki, okno „Rozdaj paczkę” i stopka plakatu —
a przyciski przy nim zapisują albo wczytują kopię klucza (`.fthkey`, chronioną hasłem). Format: `docs/FTAK_FORMAT.md`.

## Bezpieczeństwo

Paczka strony zawiera klucz jej kanału Meshtastic — rozdawaj ją tylko graczom tej strony. Nie wrzucaj do
folderu `source\` haseł ani prywatnych kluczy. Kopię klucza podpisu trzymaj poza tym komputerem (`SECURITY.md`).

## Autor

Jakub /Qbcol/ Baron

Field TAK Hub — connect · deploy · operate
