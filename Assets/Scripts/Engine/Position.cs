// SPDX-License-Identifier: AGPL-3.0-only
// Schachstellung mit Bitboards: Züge ausführen/zurücknehmen, Zuggenerierung, FEN, Notation, Remis-Regeln.
using System;
using System.Collections.Generic;
using System.Text;

namespace MonsterChess.Engine
{
    public sealed class Position
    {
        public const int MaxGamePly = 2048;

        public int[] Board = new int[64];
        public ulong[] BB = new ulong[16];
        public ulong[] Occ = new ulong[2];
        public ulong All;
        public int Side;
        public int Castle; // 1=WK 2=WQ 4=BK 8=BQ
        public int Ep = -1;
        public int Halfmove;
        public int Fullmove = 1;
        public ulong Hash;
        public int[] KingSq = new int[2];
        public int[] Mg = new int[2], Eg = new int[2];
        public int Phase;

        struct Undo
        {
            public int Move, Captured, Castle, Ep, Halfmove, Fullmove;
            public ulong Hash;
        }

        Undo[] stack = new Undo[MaxGamePly];
        public ulong[] HashHistory = new ulong[MaxGamePly];
        public int Ply; // Anzahl gemachter Züge (Partie + Suche)

        static readonly int[] CastleMask = new int[64];

        static Position()
        {
            for (int i = 0; i < 64; i++) CastleMask[i] = 15;
            CastleMask[0] = 15 & ~2;
            CastleMask[4] = 15 & ~3;
            CastleMask[7] = 15 & ~1;
            CastleMask[56] = 15 & ~8;
            CastleMask[60] = 15 & ~12;
            CastleMask[63] = 15 & ~4;
        }

        public Position() { SetFen(C.StartFen); }
        public Position(string fen) { SetFen(fen); }

        public Position Clone()
        {
            var p = (Position)MemberwiseClone();
            p.Board = (int[])Board.Clone();
            p.BB = (ulong[])BB.Clone();
            p.Occ = (ulong[])Occ.Clone();
            p.KingSq = (int[])KingSq.Clone();
            p.Mg = (int[])Mg.Clone();
            p.Eg = (int[])Eg.Clone();
            p.stack = (Undo[])stack.Clone();
            p.HashHistory = (ulong[])HashHistory.Clone();
            return p;
        }

        void Put(int sq, int pc)
        {
            Board[sq] = pc;
            ulong b = C.Bit(sq);
            BB[pc] |= b;
            int col = C.ColorOf(pc);
            Occ[col] |= b;
            All |= b;
            Hash ^= Zobrist.Piece[pc, sq];
            Mg[col] += Eval.MgTable[pc, sq];
            Eg[col] += Eval.EgTable[pc, sq];
            Phase += Eval.PhaseInc[C.TypeOf(pc)];
            if (C.TypeOf(pc) == C.King) KingSq[col] = sq;
        }

        void Remove(int sq)
        {
            int pc = Board[sq];
            Board[sq] = 0;
            ulong b = C.Bit(sq);
            BB[pc] &= ~b;
            int col = C.ColorOf(pc);
            Occ[col] &= ~b;
            All &= ~b;
            Hash ^= Zobrist.Piece[pc, sq];
            Mg[col] -= Eval.MgTable[pc, sq];
            Eg[col] -= Eval.EgTable[pc, sq];
            Phase -= Eval.PhaseInc[C.TypeOf(pc)];
        }

        void MovePiece(int from, int to)
        {
            int pc = Board[from];
            Remove(from);
            Put(to, pc);
        }

        public bool SetFen(string fen)
        {
            Array.Clear(Board, 0, 64);
            Array.Clear(BB, 0, 16);
            Occ[0] = Occ[1] = All = 0;
            Mg[0] = Mg[1] = Eg[0] = Eg[1] = 0;
            Phase = 0;
            Hash = 0;
            Ply = 0;
            var parts = fen.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2) return false;
            int rank = 7, file = 0;
            foreach (char ch in parts[0])
            {
                if (ch == '/') { rank--; file = 0; continue; }
                if (char.IsDigit(ch)) { file += ch - '0'; continue; }
                int color = char.IsUpper(ch) ? C.White : C.Black;
                int type = "pnbrqk".IndexOf(char.ToLower(ch)) + 1;
                if (type <= 0 || file > 7 || rank < 0) return false;
                Put(C.Sq(file, rank), C.Piece(color, type));
                file++;
            }
            Side = parts[1] == "b" ? C.Black : C.White;
            Castle = 0;
            if (parts.Length > 2)
            {
                foreach (char ch in parts[2])
                {
                    if (ch == 'K') Castle |= 1;
                    if (ch == 'Q') Castle |= 2;
                    if (ch == 'k') Castle |= 4;
                    if (ch == 'q') Castle |= 8;
                }
            }
            Ep = parts.Length > 3 ? C.ParseSq(parts[3]) : -1;
            Halfmove = parts.Length > 4 ? int.Parse(parts[4]) : 0;
            Fullmove = parts.Length > 5 ? int.Parse(parts[5]) : 1;
            if (Side == C.Black) Hash ^= Zobrist.Side;
            Hash ^= Zobrist.Castle[Castle];
            if (Ep >= 0) Hash ^= Zobrist.EpFile[C.File(Ep)];
            return true;
        }

        public string ToFen()
        {
            var sb = new StringBuilder();
            for (int r = 7; r >= 0; r--)
            {
                int empty = 0;
                for (int f = 0; f < 8; f++)
                {
                    int pc = Board[C.Sq(f, r)];
                    if (pc == 0) { empty++; continue; }
                    if (empty > 0) { sb.Append(empty); empty = 0; }
                    char ch = " pnbrqk"[C.TypeOf(pc)];
                    sb.Append(C.ColorOf(pc) == C.White ? char.ToUpper(ch) : ch);
                }
                if (empty > 0) sb.Append(empty);
                if (r > 0) sb.Append('/');
            }
            sb.Append(Side == C.White ? " w " : " b ");
            string cs = "";
            if ((Castle & 1) != 0) cs += "K";
            if ((Castle & 2) != 0) cs += "Q";
            if ((Castle & 4) != 0) cs += "k";
            if ((Castle & 8) != 0) cs += "q";
            sb.Append(cs.Length > 0 ? cs : "-");
            sb.Append(' ').Append(Ep >= 0 ? C.SqName(Ep) : "-");
            sb.Append(' ').Append(Halfmove).Append(' ').Append(Fullmove);
            return sb.ToString();
        }

        // ---------------- Angriffe ----------------

        public bool IsAttacked(int sq, int by)
        {
            if ((Attacks.Pawn[by ^ 1, sq] & BB[C.Piece(by, C.Pawn)]) != 0) return true;
            if ((Attacks.Knight[sq] & BB[C.Piece(by, C.Knight)]) != 0) return true;
            if ((Attacks.King[sq] & BB[C.Piece(by, C.King)]) != 0) return true;
            ulong bq = BB[C.Piece(by, C.Bishop)] | BB[C.Piece(by, C.Queen)];
            if (bq != 0 && (Attacks.Bishop(sq, All) & bq) != 0) return true;
            ulong rq = BB[C.Piece(by, C.Rook)] | BB[C.Piece(by, C.Queen)];
            if (rq != 0 && (Attacks.Rook(sq, All) & rq) != 0) return true;
            return false;
        }

        public ulong AttackersTo(int sq, ulong occ)
        {
            return (Attacks.Pawn[C.Black, sq] & BB[C.Piece(C.White, C.Pawn)])
                 | (Attacks.Pawn[C.White, sq] & BB[C.Piece(C.Black, C.Pawn)])
                 | (Attacks.Knight[sq] & (BB[2] | BB[10]))
                 | (Attacks.King[sq] & (BB[6] | BB[14]))
                 | (Attacks.Bishop(sq, occ) & (BB[3] | BB[11] | BB[5] | BB[13]))
                 | (Attacks.Rook(sq, occ) & (BB[4] | BB[12] | BB[5] | BB[13]));
        }

        public bool InCheck() => IsAttacked(KingSq[Side], Side ^ 1);
        public bool InCheck(int color) => IsAttacked(KingSq[color], color ^ 1);

        public int NonPawnMaterial(int color)
        {
            return Bits.Count(BB[C.Piece(color, C.Knight)]) * 320 + Bits.Count(BB[C.Piece(color, C.Bishop)]) * 330
                 + Bits.Count(BB[C.Piece(color, C.Rook)]) * 500 + Bits.Count(BB[C.Piece(color, C.Queen)]) * 900;
        }

        public bool HasNonPawn(int color) =>
            (BB[C.Piece(color, C.Knight)] | BB[C.Piece(color, C.Bishop)] | BB[C.Piece(color, C.Rook)] | BB[C.Piece(color, C.Queen)]) != 0;

        // ---------------- Züge ----------------

        public void MakeMove(int m)
        {
            ref Undo u = ref stack[Ply];
            u.Move = m; u.Castle = Castle; u.Ep = Ep; u.Halfmove = Halfmove; u.Fullmove = Fullmove; u.Hash = Hash; u.Captured = 0;
            HashHistory[Ply] = Hash;

            int from = Mv.From(m), to = Mv.To(m), fl = Mv.Flags(m);
            int pc = Board[from];
            int us = Side, them = us ^ 1;

            if (Ep >= 0) { Hash ^= Zobrist.EpFile[C.File(Ep)]; Ep = -1; }
            Halfmove++;

            if (fl == Mv.EpCapture)
            {
                int capSq = to + (us == C.White ? -8 : 8);
                u.Captured = Board[capSq];
                Remove(capSq);
            }
            else if (Mv.IsCapture(m))
            {
                u.Captured = Board[to];
                Remove(to);
            }
            if (u.Captured != 0 || C.TypeOf(pc) == C.Pawn) Halfmove = 0;

            MovePiece(from, to);

            if (Mv.IsPromo(m))
            {
                Remove(to);
                Put(to, C.Piece(us, Mv.PromoType(m)));
            }
            else if (fl == Mv.DoublePush)
            {
                int epSq = (from + to) >> 1;
                if ((Attacks.Pawn[us, epSq] & BB[C.Piece(them, C.Pawn)]) != 0)
                {
                    Ep = epSq;
                    Hash ^= Zobrist.EpFile[C.File(epSq)];
                }
            }
            else if (fl == Mv.KingCastle)
            {
                if (us == C.White) MovePiece(7, 5); else MovePiece(63, 61);
            }
            else if (fl == Mv.QueenCastle)
            {
                if (us == C.White) MovePiece(0, 3); else MovePiece(56, 59);
            }

            Hash ^= Zobrist.Castle[Castle];
            Castle &= CastleMask[from] & CastleMask[to];
            Hash ^= Zobrist.Castle[Castle];

            if (us == C.Black) Fullmove++;
            Side = them;
            Hash ^= Zobrist.Side;
            Ply++;
        }

        public void UnmakeMove()
        {
            Ply--;
            Undo u = stack[Ply];
            int m = u.Move;
            int from = Mv.From(m), to = Mv.To(m), fl = Mv.Flags(m);
            Side ^= 1;
            int us = Side;

            if (Mv.IsPromo(m))
            {
                Remove(to);
                Put(to, C.Piece(us, C.Pawn));
            }
            else if (fl == Mv.KingCastle)
            {
                if (us == C.White) MovePiece(5, 7); else MovePiece(61, 63);
            }
            else if (fl == Mv.QueenCastle)
            {
                if (us == C.White) MovePiece(3, 0); else MovePiece(59, 56);
            }
            MovePiece(to, from);
            if (fl == Mv.EpCapture)
            {
                int capSq = to + (us == C.White ? -8 : 8);
                Put(capSq, u.Captured);
            }
            else if (u.Captured != 0)
            {
                Put(to, u.Captured);
            }
            Castle = u.Castle; Ep = u.Ep; Halfmove = u.Halfmove; Fullmove = u.Fullmove; Hash = u.Hash;
        }

        public void MakeNull()
        {
            ref Undo u = ref stack[Ply];
            u.Move = 0; u.Castle = Castle; u.Ep = Ep; u.Halfmove = Halfmove; u.Fullmove = Fullmove; u.Hash = Hash; u.Captured = 0;
            HashHistory[Ply] = Hash;
            if (Ep >= 0) { Hash ^= Zobrist.EpFile[C.File(Ep)]; Ep = -1; }
            Halfmove++;
            Side ^= 1;
            Hash ^= Zobrist.Side;
            Ply++;
        }

        public void UnmakeNull()
        {
            Ply--;
            Undo u = stack[Ply];
            Side ^= 1;
            Castle = u.Castle; Ep = u.Ep; Halfmove = u.Halfmove; Fullmove = u.Fullmove; Hash = u.Hash;
        }

        public int LastMove => Ply > 0 ? stack[Ply - 1].Move : 0;
        public int LastCaptured => Ply > 0 ? stack[Ply - 1].Captured : 0;

        /// Pseudo-legale Züge. capturesOnly: nur Schlagzüge und Damen-Umwandlungen.
        public int Generate(int[] list, bool capturesOnly)
        {
            int n = 0;
            int us = Side, them = us ^ 1;
            ulong own = Occ[us], enemy = Occ[them], empty = ~All;
            ulong targets = capturesOnly ? enemy : ~own;

            // Bauern
            ulong pawns = BB[C.Piece(us, C.Pawn)];
            int up = us == C.White ? 8 : -8;
            int promoRank = us == C.White ? 7 : 0;
            int startRank = us == C.White ? 1 : 6;
            ulong p = pawns;
            while (p != 0)
            {
                int from = Bits.PopLsb(ref p);
                int to = from + up;
                if (to >= 0 && to < 64 && (empty & C.Bit(to)) != 0)
                {
                    if (C.Rank(to) == promoRank)
                    {
                        list[n++] = Mv.Make(from, to, Mv.PromoQ);
                        if (!capturesOnly)
                        {
                            list[n++] = Mv.Make(from, to, Mv.PromoN);
                            list[n++] = Mv.Make(from, to, Mv.PromoR);
                            list[n++] = Mv.Make(from, to, Mv.PromoB);
                        }
                    }
                    else if (!capturesOnly)
                    {
                        list[n++] = Mv.Make(from, to, Mv.Quiet);
                        if (C.Rank(from) == startRank)
                        {
                            int to2 = to + up;
                            if ((empty & C.Bit(to2)) != 0) list[n++] = Mv.Make(from, to2, Mv.DoublePush);
                        }
                    }
                }
                ulong caps = Attacks.Pawn[us, from] & enemy;
                while (caps != 0)
                {
                    int t = Bits.PopLsb(ref caps);
                    if (C.Rank(t) == promoRank)
                    {
                        list[n++] = Mv.Make(from, t, Mv.PromoCapQ);
                        list[n++] = Mv.Make(from, t, Mv.PromoCapN);
                        list[n++] = Mv.Make(from, t, Mv.PromoCapR);
                        list[n++] = Mv.Make(from, t, Mv.PromoCapB);
                    }
                    else list[n++] = Mv.Make(from, t, Mv.Capture);
                }
                if (Ep >= 0 && (Attacks.Pawn[us, from] & C.Bit(Ep)) != 0)
                    list[n++] = Mv.Make(from, Ep, Mv.EpCapture);
            }

            for (int type = C.Knight; type <= C.King; type++)
            {
                ulong pcs = BB[C.Piece(us, type)];
                while (pcs != 0)
                {
                    int from = Bits.PopLsb(ref pcs);
                    ulong att;
                    switch (type)
                    {
                        case C.Knight: att = Attacks.Knight[from]; break;
                        case C.Bishop: att = Attacks.Bishop(from, All); break;
                        case C.Rook: att = Attacks.Rook(from, All); break;
                        case C.Queen: att = Attacks.Queen(from, All); break;
                        default: att = Attacks.King[from]; break;
                    }
                    att &= targets;
                    while (att != 0)
                    {
                        int to = Bits.PopLsb(ref att);
                        list[n++] = Mv.Make(from, to, (enemy & C.Bit(to)) != 0 ? Mv.Capture : Mv.Quiet);
                    }
                }
            }

            // Rochade
            if (!capturesOnly)
            {
                if (us == C.White)
                {
                    if ((Castle & 1) != 0 && (All & 0x60UL) == 0 && Board[4] == 6 && Board[7] == 4 &&
                        !IsAttacked(4, them) && !IsAttacked(5, them) && !IsAttacked(6, them))
                        list[n++] = Mv.Make(4, 6, Mv.KingCastle);
                    if ((Castle & 2) != 0 && (All & 0x0EUL) == 0 && Board[4] == 6 && Board[0] == 4 &&
                        !IsAttacked(4, them) && !IsAttacked(3, them) && !IsAttacked(2, them))
                        list[n++] = Mv.Make(4, 2, Mv.QueenCastle);
                }
                else
                {
                    if ((Castle & 4) != 0 && (All & (0x60UL << 56)) == 0 && Board[60] == 14 && Board[63] == 12 &&
                        !IsAttacked(60, them) && !IsAttacked(61, them) && !IsAttacked(62, them))
                        list[n++] = Mv.Make(60, 62, Mv.KingCastle);
                    if ((Castle & 8) != 0 && (All & (0x0EUL << 56)) == 0 && Board[60] == 14 && Board[56] == 12 &&
                        !IsAttacked(60, them) && !IsAttacked(59, them) && !IsAttacked(58, them))
                        list[n++] = Mv.Make(60, 58, Mv.QueenCastle);
                }
            }
            return n;
        }

        public List<int> LegalMoves()
        {
            var buf = new int[256];
            int n = Generate(buf, false);
            var res = new List<int>(n);
            for (int i = 0; i < n; i++)
            {
                int us = Side;
                MakeMove(buf[i]);
                if (!InCheck(us)) res.Add(buf[i]);
                UnmakeMove();
            }
            return res;
        }

        public bool IsLegal(int m)
        {
            foreach (int x in LegalMoves()) if (x == m) return true;
            return false;
        }

        public int FindMove(int from, int to, int promoType = C.Queen)
        {
            int found = 0;
            foreach (int m in LegalMoves())
            {
                if (Mv.From(m) != from || Mv.To(m) != to) continue;
                if (Mv.IsPromo(m) && Mv.PromoType(m) != promoType) continue;
                found = m;
            }
            return found;
        }

        public int ParseUci(string s)
        {
            if (s == null || s.Length < 4) return 0;
            int from = C.ParseSq(s, 0), to = C.ParseSq(s, 2);
            if (from < 0 || to < 0) return 0;
            int promo = C.Queen;
            if (s.Length > 4) promo = "nbrq".IndexOf(s[4]) + C.Knight;
            return FindMove(from, to, promo);
        }

        // ---------------- Remis-Regeln ----------------

        public bool OnlyKings() => All == (BB[6] | BB[14]);

        public bool InsufficientMaterial()
        {
            if ((BB[1] | BB[9] | BB[4] | BB[12] | BB[5] | BB[13]) != 0) return false;
            int minors = Bits.Count(BB[2] | BB[10] | BB[3] | BB[11]);
            if (minors <= 1) return true;
            // nur Läufer auf gleichfarbigen Feldern
            if ((BB[2] | BB[10]) == 0)
            {
                const ulong dark = 0xAA55AA55AA55AA55UL;
                ulong b = BB[3] | BB[11];
                if ((b & dark) == 0 || (b & ~dark) == 0) return true;
            }
            return false;
        }

        /// Wiederholung seit dem letzten unumkehrbaren Zug; count = wie oft die Stellung schon da war.
        public int RepetitionCount()
        {
            int count = 0;
            int stop = Math.Max(0, Ply - Halfmove);
            for (int i = Ply - 2; i >= stop; i -= 2)
                if (HashHistory[i] == Hash) count++;
            return count;
        }

        public bool IsDrawInSearch()
        {
            if (Halfmove >= 100) return true;
            if (InsufficientMaterial()) return true;
            int stop = Math.Max(0, Ply - Halfmove);
            for (int i = Ply - 4; i >= stop; i -= 2)
                if (HashHistory[i] == Hash) return true;
            return false;
        }

        // ---------------- Notation ----------------

        static readonly string Letters = " BSLTDK";

        /// Lange Notation für die Zugliste (z. B. "Sg1-f3", "e4xd5", "O-O").
        /// Muss VOR dem Zug aufgerufen werden.
        public string MoveText(int m)
        {
            int fl = Mv.Flags(m);
            string s;
            if (fl == Mv.KingCastle) s = "O-O";
            else if (fl == Mv.QueenCastle) s = "O-O-O";
            else
            {
                int pc = Board[Mv.From(m)];
                int t = C.TypeOf(pc);
                s = (t == C.Pawn ? "" : Letters[t].ToString()) + C.SqName(Mv.From(m)) + (Mv.IsCapture(m) ? "x" : "-") + C.SqName(Mv.To(m));
                if (Mv.IsPromo(m)) s += "=" + Letters[Mv.PromoType(m)];
            }
            MakeMove(m);
            if (InCheck())
            {
                bool mate = LegalMoves().Count == 0;
                s += mate ? "#" : "+";
            }
            UnmakeMove();
            return s;
        }
    }
}
