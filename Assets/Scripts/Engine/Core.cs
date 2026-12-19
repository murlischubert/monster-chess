// SPDX-License-Identifier: AGPL-3.0-only
// Grundlagen der Schach-Engine: Farben, Figuren, Zug-Kodierung, Bit-Werkzeuge, Angriffstabellen.
using System;

namespace MonsterChess.Engine
{
    public static class C
    {
        public const int White = 0, Black = 1;
        public const int None = 0, Pawn = 1, Knight = 2, Bishop = 3, Rook = 4, Queen = 5, King = 6;

        public static int Piece(int color, int type) => type | (color << 3);
        public static int TypeOf(int p) => p & 7;
        public static int ColorOf(int p) => p >> 3;
        public static int Sq(int file, int rank) => rank * 8 + file;
        public static int File(int sq) => sq & 7;
        public static int Rank(int sq) => sq >> 3;
        public static ulong Bit(int sq) => 1UL << sq;

        public static string SqName(int sq) => "" + (char)('a' + File(sq)) + (char)('1' + Rank(sq));

        public static int ParseSq(string s, int at = 0)
        {
            if (s == null || s.Length < at + 2) return -1;
            int f = s[at] - 'a', r = s[at + 1] - '1';
            if (f < 0 || f > 7 || r < 0 || r > 7) return -1;
            return Sq(f, r);
        }

        public const string StartFen = "rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq - 0 1";
    }

    /// Zug als int: Bits 0-5 von, 6-11 nach, 12-15 Art.
    public static class Mv
    {
        public const int Quiet = 0, DoublePush = 1, KingCastle = 2, QueenCastle = 3, Capture = 4, EpCapture = 5;
        public const int PromoN = 8, PromoB = 9, PromoR = 10, PromoQ = 11;
        public const int PromoCapN = 12, PromoCapB = 13, PromoCapR = 14, PromoCapQ = 15;

        public static int Make(int from, int to, int flags) => from | (to << 6) | (flags << 12);
        public static int From(int m) => m & 63;
        public static int To(int m) => (m >> 6) & 63;
        public static int Flags(int m) => (m >> 12) & 15;
        public static bool IsCapture(int m) => (Flags(m) & 4) != 0;
        public static bool IsPromo(int m) => (Flags(m) & 8) != 0;
        public static bool IsCastle(int m) { int f = Flags(m); return f == KingCastle || f == QueenCastle; }
        public static int PromoType(int m) => (Flags(m) & 3) + C.Knight;

        public static string ToUci(int m)
        {
            if (m == 0) return "0000";
            string s = C.SqName(From(m)) + C.SqName(To(m));
            if (IsPromo(m)) s += "nbrq"[PromoType(m) - C.Knight];
            return s;
        }
    }

    public static class Bits
    {
        const ulong DeBruijn = 0x03f79d71b4cb0a89UL;
        static readonly int[] Index = new int[64];

        static Bits()
        {
            for (int i = 0; i < 64; i++) Index[((1UL << i) * DeBruijn) >> 58] = i;
        }

        public static int Lsb(ulong b) => Index[((b & (ulong)-(long)b) * DeBruijn) >> 58];

        public static int PopLsb(ref ulong b)
        {
            int s = Lsb(b);
            b &= b - 1;
            return s;
        }

        public static int Count(ulong x)
        {
            x -= (x >> 1) & 0x5555555555555555UL;
            x = (x & 0x3333333333333333UL) + ((x >> 2) & 0x3333333333333333UL);
            x = (x + (x >> 4)) & 0x0f0f0f0f0f0f0f0fUL;
            return (int)((x * 0x0101010101010101UL) >> 56);
        }
    }

    /// Angriffstabellen; Läufer/Turm über "magische" Bitboards, beim Start mit festem Zufallssamen gesucht.
    public static class Attacks
    {
        public static readonly ulong[] Knight = new ulong[64];
        public static readonly ulong[] King = new ulong[64];
        public static readonly ulong[,] Pawn = new ulong[2, 64];
        public static readonly ulong[] FileMask = new ulong[8];
        public static readonly ulong[] AdjacentFiles = new ulong[8];
        public static readonly ulong[,] PassedMask = new ulong[2, 64];
        public static readonly ulong[,] ForwardFile = new ulong[2, 64];
        public static readonly int[,] Distance = new int[64, 64];

        static readonly ulong[] rookMask = new ulong[64], bishopMask = new ulong[64];
        static readonly ulong[] rookMagic = new ulong[64], bishopMagic = new ulong[64];
        static readonly int[] rookShift = new int[64], bishopShift = new int[64];
        static readonly ulong[][] rookTable = new ulong[64][], bishopTable = new ulong[64][];

        static readonly int[,] RookDirs = { { 1, 0 }, { -1, 0 }, { 0, 1 }, { 0, -1 } };
        static readonly int[,] BishopDirs = { { 1, 1 }, { 1, -1 }, { -1, 1 }, { -1, -1 } };

        static ulong rngState = 0x9E3779B97F4A7C15UL;
        static ulong Rand()
        {
            rngState ^= rngState << 13; rngState ^= rngState >> 7; rngState ^= rngState << 17;
            return rngState;
        }

        static Attacks()
        {
            for (int f = 0; f < 8; f++)
            {
                for (int r = 0; r < 8; r++) FileMask[f] |= C.Bit(C.Sq(f, r));
            }
            for (int f = 0; f < 8; f++)
            {
                if (f > 0) AdjacentFiles[f] |= FileMask[f - 1];
                if (f < 7) AdjacentFiles[f] |= FileMask[f + 1];
            }
            int[] kn = { 1, 2, 2, 1, -1, -2, -2, -1, 2, 1, -1, -2, -2, -1, 1, 2 };
            for (int sq = 0; sq < 64; sq++)
            {
                int f = C.File(sq), r = C.Rank(sq);
                for (int i = 0; i < 8; i++)
                {
                    int nf = f + kn[i], nr = r + kn[i + 8];
                    if (nf >= 0 && nf < 8 && nr >= 0 && nr < 8) Knight[sq] |= C.Bit(C.Sq(nf, nr));
                }
                for (int df = -1; df <= 1; df++)
                    for (int dr = -1; dr <= 1; dr++)
                    {
                        if (df == 0 && dr == 0) continue;
                        int nf = f + df, nr = r + dr;
                        if (nf >= 0 && nf < 8 && nr >= 0 && nr < 8) King[sq] |= C.Bit(C.Sq(nf, nr));
                    }
                if (r < 7)
                {
                    if (f > 0) Pawn[C.White, sq] |= C.Bit(C.Sq(f - 1, r + 1));
                    if (f < 7) Pawn[C.White, sq] |= C.Bit(C.Sq(f + 1, r + 1));
                }
                if (r > 0)
                {
                    if (f > 0) Pawn[C.Black, sq] |= C.Bit(C.Sq(f - 1, r - 1));
                    if (f < 7) Pawn[C.Black, sq] |= C.Bit(C.Sq(f + 1, r - 1));
                }
                for (int rr = r + 1; rr < 8; rr++)
                {
                    ForwardFile[C.White, sq] |= C.Bit(C.Sq(f, rr));
                    PassedMask[C.White, sq] |= C.Bit(C.Sq(f, rr));
                    if (f > 0) PassedMask[C.White, sq] |= C.Bit(C.Sq(f - 1, rr));
                    if (f < 7) PassedMask[C.White, sq] |= C.Bit(C.Sq(f + 1, rr));
                }
                for (int rr = r - 1; rr >= 0; rr--)
                {
                    ForwardFile[C.Black, sq] |= C.Bit(C.Sq(f, rr));
                    PassedMask[C.Black, sq] |= C.Bit(C.Sq(f, rr));
                    if (f > 0) PassedMask[C.Black, sq] |= C.Bit(C.Sq(f - 1, rr));
                    if (f < 7) PassedMask[C.Black, sq] |= C.Bit(C.Sq(f + 1, rr));
                }
                for (int s2 = 0; s2 < 64; s2++)
                    Distance[sq, s2] = Math.Max(Math.Abs(C.File(sq) - C.File(s2)), Math.Abs(C.Rank(sq) - C.Rank(s2)));
            }
            for (int sq = 0; sq < 64; sq++)
            {
                InitMagic(sq, true);
                InitMagic(sq, false);
            }
        }

        static ulong SlowAttack(int sq, ulong occ, int[,] dirs)
        {
            ulong att = 0;
            int f0 = C.File(sq), r0 = C.Rank(sq);
            for (int d = 0; d < 4; d++)
            {
                int f = f0 + dirs[d, 0], r = r0 + dirs[d, 1];
                while (f >= 0 && f < 8 && r >= 0 && r < 8)
                {
                    int s = C.Sq(f, r);
                    att |= C.Bit(s);
                    if ((occ & C.Bit(s)) != 0) break;
                    f += dirs[d, 0]; r += dirs[d, 1];
                }
            }
            return att;
        }

        static ulong MaskFor(int sq, int[,] dirs)
        {
            ulong m = 0;
            int f0 = C.File(sq), r0 = C.Rank(sq);
            for (int d = 0; d < 4; d++)
            {
                int f = f0 + dirs[d, 0], r = r0 + dirs[d, 1];
                while (true)
                {
                    int nf = f + dirs[d, 0], nr = r + dirs[d, 1];
                    if (f < 0 || f > 7 || r < 0 || r > 7) break;
                    if (nf < 0 || nf > 7 || nr < 0 || nr > 7) break;
                    m |= C.Bit(C.Sq(f, r));
                    f = nf; r = nr;
                }
            }
            return m;
        }

        static void InitMagic(int sq, bool rook)
        {
            int[,] dirs = rook ? RookDirs : BishopDirs;
            ulong mask = MaskFor(sq, dirs);
            int n = Bits.Count(mask);
            int size = 1 << n;
            var occs = new ulong[size];
            var atts = new ulong[size];
            ulong sub = 0;
            int i = 0;
            do
            {
                occs[i] = sub;
                atts[i] = SlowAttack(sq, sub, dirs);
                i++;
                sub = (sub - mask) & mask;
            } while (sub != 0);

            var table = new ulong[size];
            var epoch = new int[size];
            int attempt = 0;
            ulong magic;
            while (true)
            {
                magic = Rand() & Rand() & Rand();
                if (Bits.Count((mask * magic) >> 56) < 6) continue;
                attempt++;
                bool ok = true;
                for (int k = 0; k < size; k++)
                {
                    int idx = (int)((occs[k] * magic) >> (64 - n));
                    if (epoch[idx] != attempt)
                    {
                        epoch[idx] = attempt;
                        table[idx] = atts[k];
                    }
                    else if (table[idx] != atts[k])
                    {
                        ok = false;
                        break;
                    }
                }
                if (ok) break;
            }
            if (rook)
            {
                rookMask[sq] = mask; rookMagic[sq] = magic; rookShift[sq] = 64 - n; rookTable[sq] = table;
            }
            else
            {
                bishopMask[sq] = mask; bishopMagic[sq] = magic; bishopShift[sq] = 64 - n; bishopTable[sq] = table;
            }
        }

        public static void Warmup() { }

        public static ulong Rook(int sq, ulong occ) =>
            rookTable[sq][(int)(((occ & rookMask[sq]) * rookMagic[sq]) >> rookShift[sq])];

        public static ulong Bishop(int sq, ulong occ) =>
            bishopTable[sq][(int)(((occ & bishopMask[sq]) * bishopMagic[sq]) >> bishopShift[sq])];

        public static ulong Queen(int sq, ulong occ) => Rook(sq, occ) | Bishop(sq, occ);
    }

    public static class Zobrist
    {
        public static readonly ulong[,] Piece = new ulong[16, 64];
        public static readonly ulong[] Castle = new ulong[16];
        public static readonly ulong[] EpFile = new ulong[8];
        public static readonly ulong Side;

        static Zobrist()
        {
            ulong s = 0x2545F4914F6CDD1DUL;
            ulong R()
            {
                s ^= s << 13; s ^= s >> 7; s ^= s << 17;
                return s;
            }
            for (int p = 0; p < 16; p++)
                for (int q = 0; q < 64; q++) Piece[p, q] = R();
            for (int i = 0; i < 16; i++) Castle[i] = R();
            for (int i = 0; i < 8; i++) EpFile[i] = R();
            Side = R();
        }
    }
}
