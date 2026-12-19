# Nachweise

This build uses none of the original game's own files.

## Selbst gemacht
- **Figuren, Animationen, Geräusche:** entstehen vollständig aus dem Quelltext (`Assets/Scripts/Game`).
- **Alle Bilder** in `Assets/Resources/Textures`: rechnerisch erzeugt von `Assets/Editor/MakeTextures.cs`, ohne fremde Vorlagen.
- **App-Symbol** `Assets/Icon/AppIcon.png`: vom Spiel selbst gezeichnet (`--icon`).
- **Schach-Engine** in `Assets/Scripts/Engine`: eigene Umsetzung bekannter Verfahren.

## Von anderen
- **Feldtabellen der Stellungsbewertung:** PeSTO-Werte von Ronald Friederich, dokumentiert im [Chess Programming Wiki](https://www.chessprogramming.org/PeSTO%27s_Evaluation_Function).
- **Unity 6** als Spiel-Engine: © Unity Technologies, eigene Lizenzbedingungen.
- **Vorlesen der Züge:** Systemstimmen von macOS über den Befehl `say`.

## Anregung
Kameraansicht und Bedienung lehnen sich an klassische 3D-Schachprogramme für den Mac an. Dateien daraus sind nicht enthalten.
