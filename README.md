<img src="Assets/Icon/AppIcon.png" width="140" alt="App-Symbol: Brummbär und Knuddel auf dem Schachbrett">

# Monster-Chess

**3D-Schach für den Mac, bei dem die Figuren Monster sind:** Sie singen, niesen und schlafen ein, wenn du zu lange überlegst, und beim Schlagen gibt es eine richtige Comic-Rauferei. Dahinter steckt ein ernsthafter Computergegner mit zwölf Stärkestufen.

*English: a 3D chess game for macOS with original cartoon monsters, slapstick capture animations and a solid built-in engine (12 levels). The interface is in German. Licensed under AGPL-3.0.*

![Ein Springer schlägt die gegnerische Dame](docs/bilder/kampf.gif)

## Herunterladen

Auf der Seite [Releases](https://github.com/murlischubert/monster-chess/releases/latest) liegt **Monster-Chess-1.0-AppleSilicon.dmg** für Macs mit Apple-Chip (M1 oder neuer), macOS 12 oder neuer.

1. Die Datei öffnen und **Monster-Chess** in den Ordner „Programme“ ziehen.
2. Doppelklicken. Beim ersten Mal meldet macOS, dass es das Programm nicht überprüfen kann, weil es nicht bei Apple registriert ist. Den Dialog schließen.
3. **Systemeinstellungen → Datenschutz & Sicherheit** öffnen, nach unten blättern und bei Monster-Chess auf **„Dennoch öffnen“** klicken. Danach startet das Spiel immer normal.

Ob der Download unverändert ist, zeigt `shasum -a 256 <Datei>` im Vergleich mit `SHA256SUMS.txt`.

## Die Monster

![Startbildschirm mit allen zwölf Monstern](docs/bilder/start.jpg)

| Figur | Monster | Attacken |
|---|---|---|
| König | Brummbär | Bauchplatscher, Königliche Ohrfeige |
| Dame | Sternfee | Sternenregen, Herzensbrecher |
| Turm | Panzerkröte | Panzerroller, Turmstampfer |
| Läufer | Uhuzauber | Zauberblitz, Hokuspokus |
| Springer | Hoppel | Hoppeltritt, Doppelhopser |
| Bauer | Knuddel | Kopfnuss, Kitzelattacke |

Team Sonne spielt Weiß, Team Mond spielt Schwarz. Wer geschlagen wird, landet schmollend auf der Bank neben dem Brett.

## Das Spiel

![Mitten in der Partie: mögliche Züge und Zugliste](docs/bilder/spiel.jpg)

- Vollständige Schachregeln mit Rochade, En passant, Umwandlung, Patt und Remis
- Gegen den Computer, zu zweit an einem Mac oder als Zuschauer
- Tipps, Zug zurücknehmen, Zugliste, vorgelesene Züge
- Kamerafahrt bei jedem Zug (abschaltbar)
- Vier Bretter und fünf Monster-Häute

![Die vier Bretter: Holz, Marmor, Metall und Wiese](docs/bilder/bretter.jpg)

Alles zur Bedienung steht in der [Anleitung](docs/ANLEITUNG.md), alles zum Nachbauen und Mitmachen in den [Technik-Notizen](docs/TECHNIK.md).

## Lizenz

Monster-Chess ist freie Software unter der **GNU Affero General Public License, Version 3** ([LICENSE](LICENSE), `AGPL-3.0-only`). Das gilt für den Quelltext ebenso wie für Figuren, Bilder und Geräusche. Das Spiel kommt ohne jede Garantie.

Das fertige Programm enthält die Laufzeit der Unity-Engine. Sie gehört Unity Technologies und steht unter deren eigenen Bedingungen. Weitere Nachweise: [CREDITS.md](CREDITS.md).
