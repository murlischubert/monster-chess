// SPDX-License-Identifier: AGPL-3.0-only
// --doc-shots <Ordner>: macht die Bildschirmfotos für die Dokumentation und beendet sich.
using System.Collections;
using System.Collections.Generic;
using System.IO;
using MonsterChess.Engine;
using UnityEngine;

namespace MonsterChess
{
    public class DocShots : MonoBehaviour
    {
        GameController gc;

        IEnumerator Start()
        {
            gc = GameController.I;
            Directory.CreateDirectory(Boot.DocShotsDir);
            yield return FixedWindow.Enter();
            yield return Frames(60);
            yield return Shot("start");
            AlbumView.I?.Close();
            while (gc.Animating) yield return null;

            // Mitten im Spiel: Springer ausgewählt, Zugliste offen
            const string opening = "r1bqkbnr/pppp1ppp/2n5/4p3/4P3/5N2/PPPP1PPP/RNBQKB1R w KQkq - 2 3";
            gc.NewGame(2, Settings.Level, false);
            Settings.ShowLog = true;
            Settings.CameraRide = false;
            gc.FastForward = true;
            foreach (var mv in new[] { "e2e4", "e7e5", "g1f3", "b8c6", "f1c4", "g8f6" }) yield return Play(mv);
            gc.FastForward = false;
            yield return Frames(130);
            gc.ClickSquare(C.ParseSq("f3"), true);
            yield return Frames(30);
            yield return Shot("spiel");
            gc.ClearSelection();
            gc.ShowLastMoveArrow();
            gc.Board.ShowHint(gc.Pos.FindMove(C.ParseSq("f3"), C.ParseSq("g5")));
            yield return Frames(20);
            yield return Shot("pfeile");
            Settings.ShowLog = false;
            Settings.CameraRide = true;

            // Zwei Kämpfe als Bildfolge (12 Bilder je Spielsekunde, unabhängig von der Rechnergeschwindigkeit)
            Battle.ForceVariant = 0;
            yield return Film("springer", "r1b1kbnr/ppp2ppp/2n5/3qp3/8/2N2N2/PPPP1PPP/R1BQKB1R w KQkq - 0 1", "c3d5");
            yield return Film("laeufer", "r1bqkb1r/pppp1ppp/2n2n2/4p3/2B1P3/5N2/PPPP1PPP/RNBQK2R w KQkq - 4 4", "c4f7");
            Battle.ForceVariant = -1;

            // Die vier Bretter mit je einer passenden Haut
            for (int i = 0; i < BoardView.StyleNames.Length; i++)
            {
                gc.Board.SetStyle(i);
                CreatureFactory.Skin = i + 1;
                gc.NewGameFromFen(opening, 2, Settings.Level, false);
                yield return Frames(110);
                yield return Shot("brett" + (i + 1));
            }
            gc.Board.SetStyle(0);
            CreatureFactory.Skin = 0;
            gc.NewGameFromFen(opening, 2, Settings.Level, false);
            yield return Frames(110);
            HUD.I.OpenPrefs();
            yield return Frames(10);
            yield return Shot("einstellungen");
            HUD.I.OpenAbout();
            yield return Frames(10);
            yield return Shot("info");

            yield return FixedWindow.Leave();
            Application.Quit();
        }

        IEnumerator Play(string mv)
        {
            gc.ClickSquare(C.ParseSq(mv), true);
            yield return null;
            gc.ClickSquare(C.ParseSq(mv, 2), false);
            yield return null;
            while (gc.Animating) yield return null;
        }

        IEnumerator Film(string name, string fen, string mv)
        {
            string dir = Path.Combine(Boot.DocShotsDir, name);
            Directory.CreateDirectory(dir);
            gc.NewGameFromFen(fen, 2, Settings.Level, false);
            yield return Frames(110);
            Time.captureFramerate = 24;
            gc.ClickSquare(C.ParseSq(mv), true);
            for (int i = 0; i < 12; i++) yield return null;
            gc.ClickSquare(C.ParseSq(mv, 2), false);
            for (int n = 0, tail = 0; n < 400 && tail < 24; n++)
            {
                if (n % 2 == 0) ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"{n / 2:000}.png"));
                if (!gc.Animating) tail++;
                yield return null;
            }
            Time.captureFramerate = 0;
        }

        static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

        static IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(Boot.DocShotsDir, name + ".png"), tex.EncodeToPNG());
            Destroy(tex);
            yield return null;
        }
    }
}
