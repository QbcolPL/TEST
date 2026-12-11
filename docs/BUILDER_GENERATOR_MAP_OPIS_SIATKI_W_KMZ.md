# Generator map: opis siatki w pliku KMZ dla asystenta SZTAB-AI

## Po co

Asystent SZTAB-AI podaje graczom pozycje w alarmach i meldunkach. Żeby pisał je tak samo jak mapa z Buildera,
musi znać arkusz: gdzie jest jego lewy górny róg, jak duże są sektory i jaki mają podział. Wcześniej plik KMZ
mapy miał tylko obraz i granice, więc kodów sektorów (A1, B2… z keypadem) nie dało się odtworzyć poza Builderem.

## Co się zmienia

- Każdy plik KMZ z generatora map dostaje plik `fth_grid.json` z opisem arkusza i siatki. Chodzi o eksport
  „⚡ Arkusz .KMZ / .GPX do paczki .ftak” (`grg_map_overlay.kmz` albo `grg_map_<strona>.kmz` w folderze `source`)
  i o „📦 Mapa .KMZ…”. Format opisuje [`FTAK_FORMAT.md`](FTAK_FORMAT.md#opis-siatki-w-pliku-mapy-fth_gridjson-od-grudnia-2026).
- Opis zawiera rozmiar i środek arkusza, skalę i powiększenie mapy, rozmiar sektora i jego bok w pikselach, liczbę
  kolumn i wierszy, podział sektora, krok i podział siatki MGRS oraz wybrany układ współrzędnych.
- Wzory są te same co przy rysowaniu arkusza: bok sektora jak w `RenderMetricSectorGridAndRulersOnContext`
  (co najmniej 24 px), krok siatki MGRS podwajany jak przy rysowaniu (oczko co najmniej 32 px).
- Builder liczy opis na wątku interfejsu, zanim zapisze KMZ w tle. Gdy się nie uda, KMZ powstaje bez opisu, jak dotąd.
- ATAK i Google Earth pomijają nowy plik. Telefon z Field TAK Hub go nie czyta. Wygląd mapy i paczki się nie zmienia.

## Do sprawdzenia po zbudowaniu

1. Generator map → Eksport → „⚡ Arkusz .KMZ / .GPX do paczki .ftak”. Otwórz `source\maps\grg_map_overlay.kmz`
   jak archiwum ZIP: obok `doc.kml` i `files\grg_overlay.png` jest `fth_grid.json`.
2. W `fth_grid.json` sprawdź `sectorGrid.sizeMeters` i `columns`: zgadzają się z rozmiarem sektora i liczbą liter
   na arkuszu.
3. Zaimportuj ten KMZ w ATAK: mapa i obiekty wyglądają jak przed zmianą.
4. Na Raspberry Pi z SZTAB-AI 1.3: `sudo sztab-ai siatka import grg_map_overlay.kmz`, potem
   `sudo sztab-ai siatka punkt C4 KP-7`. Punkt leży w sektorze C4, w polu 7 keypadu na arkuszu.

## Kod

| Plik | Zadanie |
|---|---|
| `Services/MapEditor/MapGridDefinition.cs` | opis siatki: bok sektora, podział sektora i oczka MGRS, krok siatki MGRS, JSON |
| `Services/TacticalMapGeneratorView.cs` | `BuildGridDefinitionJson` ze stanu arkusza; opis siatki w eksporcie do paczki i w „Mapa .KMZ…” |
| `Services/GeoportalLidarEngine.cs` | `TacticalVectorFileIoEngine.WriteFullKmzArchive` zapisuje `fth_grid.json`, gdy dostanie opis |
| `FieldTakHub.Builder.Tests/MapGridDefinitionTests.cs` | testy: bok sektora, podziały z list, krok MGRS, pola JSON, widoczność sektorów, KMZ z opisem i bez |
