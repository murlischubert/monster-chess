// SPDX-License-Identifier: AGPL-3.0-only
// Stellungsbewertung: verjüngte Figur-Feld-Tabellen (PeSTO-Werte, öffentlich auf chessprogramming.org)
// plus Bauernstruktur, Beweglichkeit, Turm auf offener Linie, Königssicherheit und Matt-Hilfe im Endspiel.
using System;

namespace MonsterChess.Engine
{
    public static class Eval
    {
        // Indizes 1..6 = Bauer..König.
        // Materialwerte in Hundertstel Bauern: Bauer 100, Springer 310, Läufer 325, Turm 500, Dame 900, König 4000.
        public static readonly int[] MgValue = { 0, 100, 310, 325, 500, 900, 0 };
        public static readonly int[] EgValue = { 0, 100, 310, 325, 500, 900, 0 };
        public static readonly int[] PhaseInc = { 0, 0, 1, 1, 2, 4, 0 };
        public static readonly int[] SeeValue = { 0, 100, 310, 325, 500, 900, 4000 };

        // Tabellen von a8 (Index 0) bis h1 (Index 63), aus Sicht von Weiß.
        static readonly int[] MgPawn = {
              0,   0,   0,   0,   0,   0,  0,   0,
             98, 134,  61,  95,  68, 126, 34, -11,
             -6,   7,  26,  31,  65,  56, 25, -20,
            -14,  13,   6,  21,  23,  12, 17, -23,
            -27,  -2,  -5,  12,  17,   6, 10, -25,
            -26,  -4,  -4, -10,   3,   3, 33, -12,
            -35,  -1, -20, -23, -15,  24, 38, -22,
              0,   0,   0,   0,   0,   0,  0,   0 };
        static readonly int[] EgPawn = {
              0,   0,   0,   0,   0,   0,   0,   0,
            178, 173, 158, 134, 147, 132, 165, 187,
             94, 100,  85,  67,  56,  53,  82,  84,
             32,  24,  13,   5,  -2,   4,  17,  17,
             13,   9,  -3,  -7,  -7,  -8,   3,  -1,
              4,   7,  -6,   1,   0,  -5,  -1,  -8,
             13,   8,   8,  10,  13,   0,   2,  -7,
              0,   0,   0,   0,   0,   0,   0,   0 };
        static readonly int[] MgKnight = {
            -167, -89, -34, -49,  61, -97, -15, -107,
             -73, -41,  72,  36,  23,  62,   7,  -17,
             -47,  60,  37,  65,  84, 129,  73,   44,
              -9,  17,  19,  53,  37,  69,  18,   22,
             -13,   4,  16,  13,  28,  19,  21,   -8,
             -23,  -9,  12,  10,  19,  17,  25,  -16,
             -29, -53, -12,  -3,  -1,  18, -14,  -19,
            -105, -21, -58, -33, -17, -28, -19,  -23 };
        static readonly int[] EgKnight = {
            -58, -38, -13, -28, -31, -27, -63, -99,
            -25,  -8, -25,  -2,  -9, -25, -24, -52,
            -24, -20,  10,   9,  -1,  -9, -19, -41,
            -17,   3,  22,  22,  22,  11,   8, -18,
            -18,  -6,  16,  25,  16,  17,   4, -18,
            -23,  -3,  -1,  15,  10,  -3, -20, -22,
            -42, -20, -10,  -5,  -2, -20, -23, -44,
            -29, -51, -23, -15, -22, -18, -50, -64 };
        static readonly int[] MgBishop = {
            -29,   4, -82, -37, -25, -42,   7,  -8,
            -26,  16, -18, -13,  30,  59,  18, -47,
            -16,  37,  43,  40,  35,  50,  37,  -2,
             -4,   5,  19,  50,  37,  37,   7,  -2,
             -6,  13,  13,  26,  34,  12,  10,   4,
              0,  15,  15,  15,  14,  27,  18,  10,
              4,  15,  16,   0,   7,  21,  33,   1,
            -33,  -3, -14, -21, -13, -12, -39, -21 };
        static readonly int[] EgBishop = {
            -14, -21, -11,  -8, -7,  -9, -17, -24,
             -8,  -4,   7, -12, -3, -13,  -4, -14,
              2,  -8,   0,  -1, -2,   6,   0,   4,
             -3,   9,  12,   9, 14,  10,   3,   2,
             -6,   3,  13,  19,  7,  10,  -3,  -9,
            -12,  -3,   8,  10, 13,   3,  -7, -15,
            -14, -18,  -7,  -1,  4,  -9, -15, -27,
            -23,  -9, -23,  -5, -9, -16,  -5, -17 };
        static readonly int[] MgRook = {
             32,  42,  32,  51, 63,  9,  31,  43,
             27,  32,  58,  62, 80, 67,  26,  44,
             -5,  19,  26,  36, 17, 45,  61,  16,
            -24, -11,   7,  26, 24, 35,  -8, -20,
            -36, -26, -12,  -1,  9, -7,   6, -23,
            -45, -25, -16, -17,  3,  0,  -5, -33,
            -44, -16, -20,  -9, -1, 11,  -6, -71,
            -19, -13,   1,  17, 16,  7, -37, -26 };
        static readonly int[] EgRook = {
            13, 10, 18, 15, 12,  12,   8,   5,
            11, 13, 13, 11, -3,   3,   8,   3,
             7,  7,  7,  5,  4,  -3,  -5,  -3,
             4,  3, 13,  1,  2,   1,  -1,   2,
             3,  5,  8,  4, -5,  -6,  -8, -11,
            -4,  0, -5, -1, -7, -12,  -8, -16,
            -6, -6,  0,  2, -9,  -9, -11,  -3,
            -9,  2,  3, -1, -5, -13,   4, -20 };
        static readonly int[] MgQueen = {
            -28,   0,  29,  12,  59,  44,  43,  45,
            -24, -39,  -5,   1, -16,  57,  28,  54,
            -13, -17,   7,   8,  29,  56,  47,  57,
            -27, -27, -16, -16,  -1,  17,  -2,   1,
             -9, -26,  -9, -10,  -2,  -4,   3,  -3,
            -14,   2, -11,  -2,  -5,   2,  14,   5,
            -35,  -8,  11,   2,   8,  15,  -3,   1,
             -1, -18,  -9,  10, -15, -25, -31, -50 };
        static readonly int[] EgQueen = {
             -9,  22,  22,  27,  27,  19,  10,  20,
            -17,  20,  32,  41,  58,  25,  30,   0,
            -20,   6,   9,  49,  47,  35,  19,   9,
              3,  22,  24,  45,  57,  40,  57,  36,
            -18,  28,  19,  47,  31,  34,  39,  23,
            -16, -27,  15,   6,   9,  17,  10,   5,
            -22, -23, -30, -16, -16, -23, -36, -32,
            -33, -28, -22, -43,  -5, -32, -20, -41 };
        static readonly int[] MgKing = {
            -65,  23,  16, -15, -56, -34,   2,  13,
             29,  -1, -20,  -7,  -8,  -4, -38, -29,
             -9,  24,   2, -16, -20,   6,  22, -22,
            -17, -20, -12, -27, -30, -25, -14, -36,
            -49,  -1, -27, -39, -46, -44, -33, -51,
            -14, -14, -22, -46, -44, -30, -15, -27,
              1,   7,  -8, -64, -43, -16,   9,   8,
            -15,  36,  12, -54,   8, -28,  24,  14 };
        static readonly int[] EgKing = {
            -74, -35, -18, -18, -11,  15,   4, -17,
            -12,  17,  14,  17,  17,  38,  23,  11,
             10,  17,  23,  15,  20,  45,  44,  13,
             -8,  22,  24,  27,  26,  33,  26,   3,
            -18,  -4,  21,  24,  27,  23,   9, -11,
            -19,  -3,  11,  21,  23,  16,   7,  -9,
            -27, -11,   4,  13,  14,   4,  -5, -17,
            -53, -34, -21, -11, -28, -14, -24, -43 };

        /// [Figurcode 0..15, Feld a1=0] -> Wert inkl. Materialwert
        public static readonly int[,] MgTable = new int[16, 64];
        public static readonly int[,] EgTable = new int[16, 64];

        static readonly int[] PassedMg = { 0, 5, 10, 15, 25, 45, 70, 0 };
        static readonly int[] PassedEg = { 0, 10, 20, 35, 60, 100, 160, 0 };

        static Eval()
        {
            int[][] mg = { null, MgPawn, MgKnight, MgBishop, MgRook, MgQueen, MgKing };
            int[][] eg = { null, EgPawn, EgKnight, EgBishop, EgRook, EgQueen, EgKing };
            for (int t = 1; t <= 6; t++)
            {
                for (int sq = 0; sq < 64; sq++)
                {
                    int w = C.Piece(C.White, t), b = C.Piece(C.Black, t);
                    MgTable[w, sq] = MgValue[t] + mg[t][sq ^ 56];
                    EgTable[w, sq] = EgValue[t] + eg[t][sq ^ 56];
                    MgTable[b, sq] = MgValue[t] + mg[t][sq];
                    EgTable[b, sq] = EgValue[t] + eg[t][sq];
                }
            }
        }

        /// Bewertung in Centipawns aus Sicht der Seite am Zug.
        public static int Evaluate(Position p)
        {
            int mg = p.Mg[0] - p.Mg[1];
            int eg = p.Eg[0] - p.Eg[1];
            int phase = Math.Min(p.Phase, 24);

            ulong all = p.All;
            for (int us = 0; us < 2; us++)
            {
                int them = us ^ 1;
                int sign = us == 0 ? 1 : -1;
                int smg = 0, seg = 0;
                ulong ourPawns = p.BB[C.Piece(us, C.Pawn)];
                ulong theirPawns = p.BB[C.Piece(them, C.Pawn)];
                ulong own = p.Occ[us];

                // Läuferpaar
                if (Bits.Count(p.BB[C.Piece(us, C.Bishop)]) >= 2) { smg += 30; seg += 50; }

                // Bauernstruktur
                ulong pw = ourPawns;
                while (pw != 0)
                {
                    int sq = Bits.PopLsb(ref pw);
                    int f = C.File(sq);
                    if ((Attacks.AdjacentFiles[f] & ourPawns) == 0) { smg -= 10; seg -= 15; }
                    if ((Attacks.ForwardFile[us, sq] & ourPawns) != 0) { smg -= 8; seg -= 18; }
                    if ((Attacks.PassedMask[us, sq] & theirPawns) == 0 && (Attacks.ForwardFile[us, sq] & ourPawns) == 0)
                    {
                        int rel = us == 0 ? C.Rank(sq) : 7 - C.Rank(sq);
                        smg += PassedMg[rel];
                        seg += PassedEg[rel];
                        // Gegnerischer König weit weg vom Umwandlungsfeld hilft
                        int promo = us == 0 ? C.Sq(f, 7) : C.Sq(f, 0);
                        seg += 4 * Attacks.Distance[p.KingSq[them], promo] - 3 * Attacks.Distance[p.KingSq[us], promo];
                    }
                }

                // Angriffe der gegnerischen Bauern meiden
                ulong theirPawnAtt = 0;
                ulong tp = theirPawns;
                while (tp != 0) theirPawnAtt |= Attacks.Pawn[them, Bits.PopLsb(ref tp)];
                ulong safe = ~own & ~theirPawnAtt;

                int kingZoneSq = p.KingSq[them];
                ulong kingZone = Attacks.King[kingZoneSq] | C.Bit(kingZoneSq);
                int attackUnits = 0, attackers = 0;

                ulong bb = p.BB[C.Piece(us, C.Knight)];
                while (bb != 0)
                {
                    int sq = Bits.PopLsb(ref bb);
                    ulong a = Attacks.Knight[sq];
                    int n = Bits.Count(a & safe);
                    smg += 4 * (n - 4); seg += 4 * (n - 4);
                    if ((a & kingZone) != 0) { attackUnits += 2 * Bits.Count(a & kingZone); attackers++; }
                }
                bb = p.BB[C.Piece(us, C.Bishop)];
                while (bb != 0)
                {
                    int sq = Bits.PopLsb(ref bb);
                    ulong a = Attacks.Bishop(sq, all);
                    int n = Bits.Count(a & safe);
                    smg += 5 * (n - 7); seg += 5 * (n - 7);
                    if ((a & kingZone) != 0) { attackUnits += 2 * Bits.Count(a & kingZone); attackers++; }
                }
                bb = p.BB[C.Piece(us, C.Rook)];
                while (bb != 0)
                {
                    int sq = Bits.PopLsb(ref bb);
                    ulong a = Attacks.Rook(sq, all);
                    int n = Bits.Count(a & safe);
                    smg += 2 * (n - 7); seg += 4 * (n - 7);
                    ulong file = Attacks.FileMask[C.File(sq)];
                    if ((file & ourPawns) == 0)
                    {
                        if ((file & theirPawns) == 0) { smg += 25; seg += 10; }
                        else { smg += 12; seg += 5; }
                    }
                    if ((a & kingZone) != 0) { attackUnits += 3 * Bits.Count(a & kingZone); attackers++; }
                }
                bb = p.BB[C.Piece(us, C.Queen)];
                while (bb != 0)
                {
                    int sq = Bits.PopLsb(ref bb);
                    ulong a = Attacks.Queen(sq, all);
                    int n = Bits.Count(a & safe);
                    smg += 1 * (n - 14); seg += 2 * (n - 14);
                    if ((a & kingZone) != 0) { attackUnits += 5 * Bits.Count(a & kingZone); attackers++; }
                }
                if (attackers >= 2 && p.BB[C.Piece(us, C.Queen)] != 0)
                {
                    smg += Math.Min(attackUnits * attackUnits / 2, 400);
                }

                // Bauernschild vor dem eigenen König (nur Mittelspiel)
                int ksq = p.KingSq[us];
                int kf = C.File(ksq);
                int kr = us == 0 ? C.Rank(ksq) : 7 - C.Rank(ksq);
                if (kr <= 1 && (kf <= 2 || kf >= 5))
                {
                    int shield = 0;
                    for (int df = -1; df <= 1; df++)
                    {
                        int f = kf + df;
                        if (f < 0 || f > 7) continue;
                        int r1 = us == 0 ? 1 : 6, r2 = us == 0 ? 2 : 5;
                        if ((ourPawns & C.Bit(C.Sq(f, r1))) != 0) shield += 2;
                        else if ((ourPawns & C.Bit(C.Sq(f, r2))) != 0) shield += 1;
                    }
                    smg += (shield - 6) * 8;
                }

                mg += sign * smg;
                eg += sign * seg;
            }

            // Matt-Hilfe: Gegnerkönig an den Rand treiben, wenn eine Seite klar vorne liegt und keine Bauern hat
            int material = (p.Eg[0] - p.Eg[1]);
            if (phase <= 8)
            {
                int strong = material > 0 ? 0 : 1;
                int weak = strong ^ 1;
                if (Math.Abs(material) > 350 && p.BB[C.Piece(weak, C.Pawn)] == 0)
                {
                    int wk = p.KingSq[weak], sk = p.KingSq[strong];
                    int fx = C.File(wk), ry = C.Rank(wk);
                    int center = Math.Max(3 - fx, fx - 4) + Math.Max(3 - ry, ry - 4);
                    int bonus = 12 * center + 5 * (14 - Attacks.Distance[wk, sk] * 2);
                    eg += strong == 0 ? bonus : -bonus;
                }
            }

            int score = (mg * phase + eg * (24 - phase)) / 24;

            // Remis-Tendenz: Seite vorne ohne Bauern und weniger als ein Turm mehr
            int lead = score > 0 ? 0 : 1;
            if (p.BB[C.Piece(lead, C.Pawn)] == 0)
            {
                int diff = Math.Abs(p.NonPawnMaterial(0) - p.NonPawnMaterial(1));
                if (diff < 400) score /= 4;
            }

            score += p.Side == 0 ? 10 : -10; // Anzugsvorteil
            return p.Side == 0 ? score : -score;
        }
    }
}
