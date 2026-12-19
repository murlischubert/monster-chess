// SPDX-License-Identifier: AGPL-3.0-only
// Vorlesen der Züge über den macOS-Befehl "say".
using System;
using System.Diagnostics;
using MonsterChess.Engine;

namespace MonsterChess
{
    public static class Speech
    {
        public static bool Muted; // z. B. bei Bildschirmfoto und Selbsttest
        static Process current;
        static readonly string[] PieceNames = { "", "Bauer", "Springer", "Läufer", "Turm", "Dame", "König" };

        /// Zug als gesprochener Satz, z. B. „Springer G 1 nach F 3“.
        public static string Describe(Position before, int m)
        {
            int from = Mv.From(m), to = Mv.To(m);
            int pc = before.Board[from];
            string s;
            if (Mv.Flags(m) == Mv.KingCastle) s = "kleine Rochade";
            else if (Mv.Flags(m) == Mv.QueenCastle) s = "große Rochade";
            else
            {
                string piece = PieceNames[C.TypeOf(pc)];
                string f1 = ((char)('A' + C.File(from))).ToString(), r1 = (C.Rank(from) + 1).ToString();
                string f2 = ((char)('A' + C.File(to))).ToString(), r2 = (C.Rank(to) + 1).ToString();
                s = piece + " " + f1 + " " + r1 + (Mv.IsCapture(m) ? " schlägt " : " nach ") + f2 + " " + r2;
                if (Mv.IsPromo(m)) s += ", umwandeln in " + PieceNames[Mv.PromoType(m)];
            }
            before.MakeMove(m);
            if (before.InCheck())
                s += before.LegalMoves().Count == 0 ? ", Schachmatt!" : ", Schach!";
            before.UnmakeMove();
            return s;
        }

        public static void Say(string text)
        {
            if (Muted || string.IsNullOrEmpty(text)) return;
            try
            {
                if (current != null && !current.HasExited) current.Kill();
            }
            catch { }
            try
            {
                var psi = new ProcessStartInfo("/usr/bin/say", "-v Anna \"" + text.Replace("\"", "") + "\"")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                };
                current = Process.Start(psi);
            }
            catch (Exception e)
            {
                UnityEngine.Debug.Log("Sprachausgabe nicht möglich: " + e.Message);
                Muted = true;
            }
        }
    }
}
