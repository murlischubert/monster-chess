// SPDX-License-Identifier: AGPL-3.0-only
// --self-test: spielt wie ein Mensch mit Mausklicks, misst am Spielzustand, ob alles klappt, schreibt JSON und beendet.
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using MonsterChess.Engine;
using UnityEngine;

namespace MonsterChess
{
    public class SelfTest : MonoBehaviour
    {
        struct Step { public string Name, Detail; public bool Passed; }
        readonly List<Step> steps = new List<Step>();
        float measuredMove = -1f;

        IEnumerator Start()
        {
            var gc = GameController.I;
            yield return null;
            // Wie ein Mensch: im Monster-Album auf „Los geht's!“
            bool albumShown = AlbumView.I != null && AlbumView.I.Open;
            if (albumShown) AlbumView.I.Close();
            gc.FastForward = true;
            yield return WaitFor(() => !gc.Animating, 6f);

            // ---------- 1. Ziehen: Mensch gegen Computer, Bauer e2-e4 per Klick ----------
            gc.NewGame(0, 2, false);
            yield return null;
            int e2 = C.ParseSq("e2"), e4 = C.ParseSq("e4");
            var pawn = gc.Board.Grid[e2];
            Vector3 start = pawn != null ? pawn.transform.position : Vector3.zero;
            gc.FastForward = false; // Zugdauer in Echtzeit messen
            bool pickOk = ClickLikeMouse(gc, e2) & ClickLikeMouse(gc, e4);
            float clickTime = Time.unscaledTime, leaveTime = -1f, arriveTime = -1f;
            var e4Pos = BoardView.SquarePos(e4);
            while (pawn != null && Time.unscaledTime - clickTime < 5f)
            {
                if (leaveTime < 0 && Vector3.Distance(pawn.transform.position, start) > 0.001f) leaveTime = Time.unscaledTime;
                if (Vector3.Distance(pawn.transform.position, e4Pos) < 0.001f) { arriveTime = Time.unscaledTime; break; }
                yield return null;
            }
            measuredMove = leaveTime > 0 && arriveTime > 0 ? arriveTime - leaveTime : -1f;
            gc.FastForward = true;
            yield return WaitFor(() => gc.Moves.Count >= 1, 3f);
            yield return WaitFor(() => !gc.Animating, 10f);
            bool moved = pawn != null && gc.Board.Grid[e4] == pawn && gc.Pos.Board[e4] == C.Piece(C.White, C.Pawn);
            float dist = pawn != null ? Vector3.Distance(start, pawn.transform.position) : 0;
            steps.Add(new Step
            {
                Name = "move",
                Passed = moved && dist > 1.9f && pickOk,
                Detail = $"Bauer per Mausklick e2→e4 gezogen: {dist:0.00} Felder gelaufen, Feldwahl über Bildschirmpunkt {(pickOk ? "ok" : "fehlerhaft")}"
            });

            // Computer antwortet
            yield return WaitFor(() => gc.Moves.Count >= 2, 20f);
            yield return WaitFor(() => !gc.Animating, 15f);
            bool computerReplied = gc.Moves.Count >= 2;
            string reply = computerReplied ? gc.MoveTexts[1] : "-";

            // ---------- 2. Schlagen: Mensch gegen Mensch, 1.e4 d5 2.exd5 ----------
            gc.NewGame(2, Settings.Level, false);
            yield return null;
            int fightsBefore = Battle.I.FightsPlayed;
            int bubblesBefore = HUD.I.BubblesDrawn, popupsBefore = HUD.I.PopupsDrawn;
            string[] seq = { "e2", "e4", "d7", "d5", "e4", "d5" };
            for (int i = 0; i < seq.Length; i += 2)
            {
                ClickLikeMouse(gc, C.ParseSq(seq[i]));
                yield return null;
                ClickLikeMouse(gc, C.ParseSq(seq[i + 1]));
                int want = i / 2 + 1;
                yield return WaitFor(() => gc.Moves.Count >= want, 3f);
                yield return WaitFor(() => !gc.Animating, 15f);
            }
            int d5 = C.ParseSq("d5");
            var winner = gc.Board.Grid[d5];
            bool captured = gc.Board.Bench[C.Black].Count == 1 && winner != null && winner.Team == C.White && winner.Type == C.Pawn
                            && Battle.I.FightsPlayed > fightsBefore;
            var victim = captured ? gc.Board.Bench[C.Black][0] : null;
            bool onBench = victim != null && Mathf.Abs(victim.transform.position.x) > 5f;

            // ---------- 3. Spielstärke: Matt in 2 finden ----------
            var puzzle = new Position("2rr3k/pp3pp1/1nnqbN1p/3pN3/2pP4/2P3Q1/PPB4P/R4RK1 w - - 0 1");
            var sw = System.Diagnostics.Stopwatch.StartNew();
            int best = gc.Engine.SearchNow(puzzle, 64, 3000);
            bool mateFound = Mv.ToUci(best) == "g3g6" && gc.Engine.LastScore > Searcher.MateBound;

            steps.Add(new Step
            {
                Name = "act",
                Passed = computerReplied && captured && onBench && mateFound,
                Detail = $"Computer antwortete mit {reply}; Kampf beim Schlagen exd5 ({Battle.I.LastAttackName}), geschlagener Bauer sitzt auf der Bank: {(onBench ? "ja" : "nein")}; " +
                         $"Matt-in-2-Rätsel gelöst: {(mateFound ? "ja" : "nein")} ({Mv.ToUci(best)}, Tiefe {gc.Engine.LastDepth}, {sw.ElapsedMilliseconds} ms)"
            });

            string playTitle = HUD.I.LastTitleDrawn;

            // ---------- Rücknahme: Schlagzug zurücknehmen, Bauer kommt von der Bank zurück ----------
            gc.Undo();
            yield return WaitFor(() => !gc.Animating, 8f);
            bool undoOk = gc.Moves.Count == 2 && gc.Board.Bench[C.Black].Count == 0 && gc.Board.Grid[d5] != null && gc.Board.Grid[d5].Team == C.Black
                          && gc.Board.Grid[C.ParseSq("e4")] != null && gc.Pos.Board[d5] == C.Piece(C.Black, C.Pawn);
            // Hinweis
            gc.ShowHint();
            yield return WaitFor(() => gc.Hints > 0, 8f);
            bool hintOk = gc.Hints == 1 && gc.HintVisible;
            steps.Add(new Step
            {
                Name = "undo-hint",
                Passed = undoOk && hintOk,
                Detail = $"Zug rückgängig: {(undoOk ? "Stellung und Monster wiederhergestellt, Bauer von der Bank zurück" : "fehlerhaft")}; Hinweis-Pfeil: {(hintOk ? "angezeigt" : "fehlt")}"
            });

            // ---------- Umwandlung über den Wähler am Brettrand ----------
            gc.NewGameFromFen("7k/P7/8/8/8/8/8/K7 w - - 0 1", 2, Settings.Level, false);
            yield return null;
            var selScreen = CameraRig.I.Cam.WorldToScreenPoint(BoardView.PromoSelectorPos(C.White));
            bool askedPromo = gc.RegionAt(selScreen) == GameController.RegionPromoWhite;
            if (askedPromo) gc.CyclePromotion(C.White); // Dame → Springer
            askedPromo &= gc.PromoType[C.White] == C.Knight;
            ClickLikeMouse(gc, C.ParseSq("a7"));
            yield return null;
            ClickLikeMouse(gc, C.ParseSq("a8"));
            yield return WaitFor(() => gc.Moves.Count >= 1, 3f);
            yield return WaitFor(() => !gc.Animating, 12f);
            var promoted = gc.Board.Grid[C.ParseSq("a8")];
            bool promoOk = askedPromo && promoted != null && promoted.Type == C.Knight && gc.Pos.Board[C.ParseSq("a8")] == C.Piece(C.White, C.Knight);

            // ---------- Matt erkennen ----------
            gc.NewGameFromFen("6k1/5ppp/8/8/8/8/5PPP/3R2K1 w - - 0 1", 2, Settings.Level, false);
            yield return null;
            ClickLikeMouse(gc, C.ParseSq("d1"));
            yield return null;
            ClickLikeMouse(gc, C.ParseSq("d8"));
            yield return WaitFor(() => gc.Moves.Count >= 1, 3f);
            yield return WaitFor(() => !gc.Animating, 12f);
            bool mateOk = gc.Result == 1 && gc.ResultText.StartsWith("Weiß gewinnt");
            steps.Add(new Step
            {
                Name = "promotion-mate",
                Passed = promoOk && mateOk,
                Detail = $"Umwandlung a7-a8 nach einem Klick auf den Wähler am Rand (Dame → Springer): {(promoOk ? "ok" : "fehlerhaft")}; Grundreihenmatt Td1-d8#: {(mateOk ? gc.ResultText : "nicht erkannt")}"
            });

            // ---------- Stärke-Stufen messen ----------
            var startPos = new Position();
            var eng = new EngineRunner { UseBook = false };
            var sw2 = System.Diagnostics.Stopwatch.StartNew();
            eng.Start(startPos, 1);
            int mv1 = 0;
            yield return WaitFor(() => eng.TryGetResult(out mv1, out _), 5f);
            long ms1 = sw2.ElapsedMilliseconds;
            int depth1 = eng.LastDepth;
            sw2.Restart();
            eng.Start(startPos, 4);
            int mv4 = 0;
            yield return WaitFor(() => eng.TryGetResult(out mv4, out _), 5f);
            long ms4 = sw2.ElapsedMilliseconds;
            int depth4 = eng.LastDepth;
            bool levelsOk = mv1 != 0 && depth1 == EngineRunner.DepthForLevel(1) && mv4 != 0 && depth4 == EngineRunner.DepthForLevel(4) && ms4 <= EngineRunner.EngineMoveTimeMs;
            steps.Add(new Step
            {
                Name = "strength-levels",
                Passed = levelsOk,
                Detail = $"Stufe 1: Suchtiefe {depth1}, {ms1} ms; Stufe 4: Suchtiefe {depth4}, {ms4} ms (Budget {EngineRunner.EngineMoveTimeMs} ms)"
            });

            // ---------- Mechanik messen: Kamera, Zugdauer, Drehen am Rand ----------
            CameraRig.I.ResetView();
            yield return new WaitForSecondsRealtime(1.2f);
            var cam = CameraRig.I.Cam;
            float camDist = cam.transform.position.magnitude;
            float camElev = Mathf.Asin(cam.transform.position.y / Mathf.Max(0.001f, camDist)) * Mathf.Rad2Deg;
            float spin0 = CameraRig.I.Spin;
            CameraRig.I.Orbit(100f, 0f, 1f / 60f);
            float spun = Mathf.DeltaAngle(spin0, CameraRig.I.Spin);
            CameraRig.I.Orbit(0f, 10000f, 1f);
            float elevMin = CameraRig.I.Elevation;
            CameraRig.I.ResetView();
            bool camOk = Mathf.Abs(camDist - CameraRig.DefaultDistance) < 0.05f && Mathf.Abs(camElev - CameraRig.DefaultElevation) < 0.5f
                         && Mathf.Abs(cam.fieldOfView - CameraRig.FieldOfView) < 0.01f;
            bool moveOk = Mathf.Abs(measuredMove - Creature.MoveSeconds) < 0.12f;
            bool spinOk = Mathf.Abs(spun - 16f * 100f / 60f) < 0.5f && Mathf.Abs(elevMin - CameraRig.MinElevation) < 0.01f;
            steps.Add(new Step
            {
                Name = "mechanics",
                Passed = camOk && moveOk && spinOk,
                Detail = $"Kamera gemessen: Abstand {camDist:0.00} Felder (Soll 18,5), Winkel {camElev:0.0}° (60), Bildwinkel {cam.fieldOfView:0}° (35); " +
                         $"Zugdauer e2-e4 gemessen {measuredMove:0.00} s (Soll 1,0 s); Drehen am Rand: 100 px bei 1/60 s = {spun:0.0}° (16·dt·dx = 26,7°), Winkel-Untergrenze {elevMin:0}° (10)"
            });

            // ---------- 4. Anzeige ----------
            yield return null; yield return null;
            var hud = HUD.I;
            bool title = playTitle.Contains("am Zug") && hud.LastTitleDrawn.Contains("gewinnt");
            bool bubbles = hud.BubblesDrawn > bubblesBefore;
            bool popups = hud.PopupsDrawn > popupsBefore;
            steps.Add(new Step
            {
                Name = "hud",
                Passed = title && hud.MenuDrawn && hud.FramesDrawn > 10 && hud.LabelsDrawn > 0 && bubbles && popups,
                Detail = $"Titel im Spiel „{playTitle}“, am Ende „{hud.LastTitleDrawn}“, Menüleiste (Spiel/Züge/Darstellung) gezeichnet, Randbeschriftung a–h/1–8, " +
                         $"Sprechblasen: {(bubbles ? "ja" : "nein")}, Comic-Wörter im Kampf: {(popups ? "ja" : "nein")}"
            });

            Write();
            Application.Quit();
        }

        /// Projiziert die Feldmitte auf den Bildschirm und wählt das Feld über denselben Weg wie die Maus.
        static bool ClickLikeMouse(GameController gc, int sq)
        {
            var cam = CameraRig.I.Cam;
            var screen = cam.WorldToScreenPoint(BoardView.SquarePos(sq));
            int picked = gc.ScreenToSquare(screen);
            gc.ClickSquare(picked, true);
            return picked == sq;
        }

        static IEnumerator WaitFor(System.Func<bool> cond, float seconds)
        {
            float t = 0;
            while (!cond() && t < seconds) { t += Time.unscaledDeltaTime; yield return null; }
        }

        static string Esc(string s) => s.Replace("\\", "\\\\").Replace("\"", "\\\"");

        void Write()
        {
            var sb = new StringBuilder();
            sb.Append("{\"version\": 1, \"steps\": [");
            for (int i = 0; i < steps.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append("{\"step\": \"").Append(Esc(steps[i].Name)).Append("\", \"passed\": ").Append(steps[i].Passed ? "true" : "false")
                  .Append(", \"detail\": \"").Append(Esc(steps[i].Detail)).Append("\"}");
            }
            sb.Append("]}");
            try
            {
                var dir = Path.GetDirectoryName(Path.GetFullPath(Boot.SelfTestPath));
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(Boot.SelfTestPath, sb.ToString(), new UTF8Encoding(false));
            }
            catch (System.Exception e) { Debug.LogException(e); }
            Debug.Log("Selbsttest: " + sb);
        }
    }
}
