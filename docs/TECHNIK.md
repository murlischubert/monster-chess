# Technik-Notizen

## Aufbau
| Ordner | Inhalt |
|---|---|
| `Assets/Scripts/Engine` | Regeln, Zuggenerator (Bitboards), Suche, Bewertung, Eröffnungen; ohne Unity nutzbar, außer `EngineRunner.cs` |
| `Assets/Scripts/Game` | Monster, Kämpfe, Brett, Kamera, Anzeige, Geräusche |
| `Assets/Editor` | `CraftBuild.cs` baut Programm und Pakete, `MakeTextures.cs` erzeugt alle Bilder |
| `Tools/enginetest` | Prüfprogramm für Zuggenerator und Suche |

Modelle, Geräusche und Szene entstehen beim Start beziehungsweise beim Bauen aus dem Quelltext.

## Bauen
Nötig ist Unity `6000.6.11f1` mit macOS-Unterstützung. Im Projektordner:

```sh
UNITY="/Applications/Unity/Hub/Editor/6000.6.11f1/Unity.app/Contents/MacOS/Unity"
"$UNITY" -batchmode -quit -nographics -projectPath . -executeMethod CraftBuild.Build -logFile Logs/build.log
```

| Ergebnis | Inhalt |
|---|---|
| `Build/Game.app` | das Spiel für Apple-Chip und Intel |
| `Build/Release/` | Download nur für Apple-Chips (`.dmg`, `.zip`, `SHA256SUMS.txt`) |
| `Build/Monster-Chess.dmg`, `.zip` | Paket für Apple-Chip und Intel |

Die Pakete sind ad hoc signiert, nicht notarisiert. Bilder neu erzeugen: derselbe Aufruf mit `-executeMethod MakeTextures.Run`.

## Startoptionen
`Build/Game.app/Contents/MacOS/Monster-Chess` versteht:

| Option | Wirkung |
|---|---|
| `--self-test <datei.json>` | spielt Züge, Schlagen, Rücknahme, Umwandlung und Matt durch und schreibt das Ergebnis |
| `--screenshot <datei.png>` | Foto des Startbildschirms |
| `--doc-shots <ordner>` | alle Fotos für diese Dokumentation |
| `--icon <datei.png>` | zeichnet das App-Symbol |

## Engine
Alpha-Beta-Suche mit Hauptvariante, Transpositionstabelle (2²¹ Einträge), Ruhesuche, Nullzug, späten Zugreduktionen und statischer Abtauschbewertung. Bewertet werden Material, Feldtabellen, Bauernstruktur, Beweglichkeit, offene Linien und Königssicherheit. Dazu kommt ein kleines Eröffnungsbuch aus 33 Hauptvarianten.

`Tools/enginetest/EngineTest.cs` vergleicht den Zuggenerator mit bekannten Perft-Zahlen aus fünf Stellungen und löst vier Mattaufgaben.
