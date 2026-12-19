// SPDX-License-Identifier: AGPL-3.0-only
// Suche: iterative Vertiefung, Hauptvarianten-Suche mit Alpha-Beta, Transpositionstabelle,
// Ruhesuche, Nullzug, späte Zugreduktion, Killer- und History-Sortierung, Abtausch-Bewertung (SEE).
using System;
using System.Diagnostics;

namespace MonsterChess.Engine
{
    public sealed class TranspositionTable
    {
        public const int Exact = 1, Lower = 2, Upper = 3;
        readonly ulong[] keys;
        readonly ulong[] data;
        readonly int mask;

        public TranspositionTable(int bits = 21)
        {
            keys = new ulong[1 << bits];
            data = new ulong[1 << bits];
            mask = (1 << bits) - 1;
        }

        public void Clear()
        {
            Array.Clear(keys, 0, keys.Length);
            Array.Clear(data, 0, data.Length);
        }

        public bool Probe(ulong key, out int move, out int score, out int depth, out int flag)
        {
            int i = (int)(key & (ulong)mask);
            if (keys[i] == key && data[i] != 0)
            {
                ulong d = data[i];
                move = (int)(d & 0xFFFF);
                score = (short)((d >> 16) & 0xFFFF);
                depth = (int)((d >> 32) & 0xFF);
                flag = (int)((d >> 40) & 0x3);
                return true;
            }
            move = score = depth = flag = 0;
            return false;
        }

        public void Store(ulong key, int move, int score, int depth, int flag)
        {
            int i = (int)(key & (ulong)mask);
            if (keys[i] == key && move == 0) move = (int)(data[i] & 0xFFFF);
            if (keys[i] != key || depth >= (int)((data[i] >> 32) & 0xFF) - 2 || flag == Exact)
            {
                keys[i] = key;
                data[i] = (ulong)(move & 0xFFFF) | ((ulong)(ushort)(short)score << 16) | ((ulong)(depth & 0xFF) << 32) | ((ulong)flag << 40);
            }
        }
    }

    public struct SearchInfo
    {
        public int Depth, Score, BestMove;
        public long Nodes, Millis;
    }

    public sealed class Searcher
    {
        public const int Inf = 32000, Mate = 31000, MateBound = 30000, MaxPly = 100;

        Position pos;
        readonly TranspositionTable tt = new TranspositionTable();
        readonly int[,] killers = new int[MaxPly + 2, 2];
        readonly int[] history = new int[2 * 64 * 64];
        readonly int[][] moves = new int[MaxPly + 2][];
        readonly int[][] scores = new int[MaxPly + 2][];
        readonly int[] evalStack = new int[MaxPly + 2];
        readonly int[] seeGain = new int[40];
        static readonly int[,] Lmr = new int[64, 64];

        public long Nodes;
        Stopwatch watch = new Stopwatch();
        long timeLimitMs;
        volatile bool stop;
        int rootBest, rootScore;
        public int LastDepth, LastScore;
        public Action<SearchInfo> OnInfo;

        static Searcher()
        {
            for (int d = 1; d < 64; d++)
                for (int m = 1; m < 64; m++)
                    Lmr[d, m] = (int)(0.75 + Math.Log(d) * Math.Log(m) / 2.25);
        }

        public Searcher()
        {
            for (int i = 0; i < moves.Length; i++) { moves[i] = new int[256]; scores[i] = new int[256]; }
        }

        public void Stop() { stop = true; }

        /// Erwartete Antwort des Gegners nach "m" aus der Transpositionstabelle.
        public int PonderAfter(Position p, int m)
        {
            if (m == 0) return 0;
            var q = p.Clone();
            q.MakeMove(m);
            if (!tt.Probe(q.Hash, out int pm, out _, out _, out _) || pm == 0) return 0;
            return q.IsLegal(pm) ? pm : 0;
        }
        public void NewGame() { tt.Clear(); Array.Clear(history, 0, history.Length); }

        /// Sucht den besten Zug. maxDepth begrenzt die Tiefe (Halbzüge), timeMs die Zeit (0 = unbegrenzt).
        public int Think(Position p, int maxDepth, int timeMs)
        {
            pos = p;
            stop = false;
            Nodes = 0;
            timeLimitMs = timeMs;
            watch.Restart();
            Array.Clear(killers, 0, killers.Length);
            for (int i = 0; i < history.Length; i++) history[i] /= 8;

            var legal = pos.LegalMoves();
            if (legal.Count == 0) return 0;
            rootBest = legal[0];
            rootScore = 0;
            if (legal.Count == 1 && timeMs > 0) { LastDepth = 0; return rootBest; }

            int bestMove = legal[0];
            int prevScore = 0;
            for (int depth = 1; depth <= maxDepth && depth < MaxPly; depth++)
            {
                int score;
                if (depth >= 5)
                {
                    int window = 30;
                    int alpha = prevScore - window, beta = prevScore + window;
                    while (true)
                    {
                        score = AlphaBeta(depth, alpha, beta, 0, true);
                        if (stop) break;
                        if (score <= alpha) { alpha = Math.Max(-Inf, alpha - window * 3); window *= 3; }
                        else if (score >= beta) { beta = Math.Min(Inf, beta + window * 3); window *= 3; }
                        else break;
                    }
                }
                else score = AlphaBeta(depth, -Inf, Inf, 0, true);

                if (stop)
                {
                    // Teilergebnis nur übernehmen, wenn der erste (beste) Zug fertig durchsucht war
                    if (rootBest != 0 && depth > 1) bestMove = rootBest;
                    break;
                }
                bestMove = rootBest;
                prevScore = score;
                LastDepth = depth;
                LastScore = score;
                OnInfo?.Invoke(new SearchInfo { Depth = depth, Score = score, BestMove = bestMove, Nodes = Nodes, Millis = watch.ElapsedMilliseconds });
                if (timeMs > 0)
                {
                    long el = watch.ElapsedMilliseconds;
                    if (el > timeMs * 0.55) break; // nächste Iteration würde nicht fertig
                    if (Math.Abs(score) > MateBound && depth > 6) break;
                }
            }
            return bestMove;
        }

        void CheckTime()
        {
            if (timeLimitMs > 0 && watch.ElapsedMilliseconds >= timeLimitMs) stop = true;
        }

        int ScoreToTT(int s, int ply) => s > MateBound ? s + ply : s < -MateBound ? s - ply : s;
        int ScoreFromTT(int s, int ply) => s > MateBound ? s - ply : s < -MateBound ? s + ply : s;

        int AlphaBeta(int depth, int alpha, int beta, int ply, bool doNull)
        {
            if ((++Nodes & 2047) == 0) CheckTime();
            if (stop) return 0;
            bool pvNode = beta - alpha > 1;
            bool root = ply == 0;

            if (!root)
            {
                if (pos.IsDrawInSearch()) return 0;
                alpha = Math.Max(alpha, -Mate + ply);
                beta = Math.Min(beta, Mate - ply - 1);
                if (alpha >= beta) return alpha;
            }

            bool inCheck = pos.InCheck();
            if (inCheck) depth++;
            if (depth <= 0) return QSearch(alpha, beta, ply);
            if (ply >= MaxPly) return Eval.Evaluate(pos);

            int ttMove = 0;
            if (tt.Probe(pos.Hash, out int tMove, out int tScore, out int tDepth, out int tFlag))
            {
                ttMove = tMove;
                if (!pvNode && tDepth >= depth)
                {
                    int s = ScoreFromTT(tScore, ply);
                    if (tFlag == TranspositionTable.Exact) return s;
                    if (tFlag == TranspositionTable.Lower && s >= beta) return s;
                    if (tFlag == TranspositionTable.Upper && s <= alpha) return s;
                }
            }

            int staticEval = inCheck ? -Inf : Eval.Evaluate(pos);
            evalStack[ply] = staticEval;
            bool improving = !inCheck && ply >= 2 && staticEval > evalStack[ply - 2];

            if (!pvNode && !inCheck)
            {
                // Statischer Nullzug (Rückwärts-Futility)
                if (depth <= 6 && Math.Abs(beta) < MateBound && staticEval - (improving ? 60 : 80) * depth >= beta)
                    return staticEval;

                // Nullzug
                if (doNull && depth >= 3 && staticEval >= beta && pos.HasNonPawn(pos.Side))
                {
                    int r = 3 + depth / 4 + Math.Min(3, (staticEval - beta) / 200);
                    pos.MakeNull();
                    int s = -AlphaBeta(depth - 1 - r, -beta, -beta + 1, ply + 1, false);
                    pos.UnmakeNull();
                    if (stop) return 0;
                    if (s >= beta) return s >= MateBound ? beta : s;
                }
            }

            // Interne iterative Reduktion
            if (depth >= 4 && ttMove == 0) depth--;

            int[] list = moves[ply];
            int[] sc = scores[ply];
            int n = pos.Generate(list, false);
            int us = pos.Side;
            for (int i = 0; i < n; i++) sc[i] = ScoreMove(list[i], ttMove, ply, us);

            int best = -Inf, bestMove = 0, legal = 0, quietsSeen = 0;
            int origAlpha = alpha;
            Span<int> quiets = stackalloc int[64];
            int quietCount = 0;

            for (int i = 0; i < n; i++)
            {
                // Auswahl-Sortierung
                int bi = i;
                for (int j = i + 1; j < n; j++) if (sc[j] > sc[bi]) bi = j;
                int m = list[bi]; list[bi] = list[i]; list[i] = m;
                int ms = sc[bi]; sc[bi] = sc[i]; sc[i] = ms;

                bool tactical = Mv.IsCapture(m) || Mv.IsPromo(m);

                if (!root && !inCheck && legal > 0 && best > -MateBound)
                {
                    if (!tactical)
                    {
                        // Späte Zugkürzung
                        if (depth <= 4 && quietsSeen >= (improving ? 5 + depth * depth : 3 + depth * depth / 2)) continue;
                        // Futility
                        if (depth <= 3 && staticEval + 90 + 110 * depth <= alpha) continue;
                    }
                    else if (depth <= 4 && ms < 100000 && Mv.IsCapture(m) && See(m) < -90 * depth) continue;
                }

                pos.MakeMove(m);
                if (pos.InCheck(us)) { pos.UnmakeMove(); continue; }
                legal++;
                if (!tactical) quietsSeen++;
                bool givesCheck = pos.InCheck();
                int newDepth = depth - 1;
                int score;
                if (legal == 1)
                {
                    score = -AlphaBeta(newDepth, -beta, -alpha, ply + 1, true);
                }
                else
                {
                    int r = 0;
                    if (depth >= 3 && !tactical && !inCheck && !givesCheck && legal > (pvNode ? 3 : 2))
                    {
                        r = Lmr[Math.Min(depth, 63), Math.Min(legal, 63)];
                        if (pvNode) r--;
                        if (!improving) r++;
                        if (ms >= 80000) r--; // Killerzug
                        r -= history[(us << 12) | (m & 4095)] / 6000;
                        if (r < 0) r = 0;
                        if (r > newDepth - 1) r = Math.Max(0, newDepth - 1);
                    }
                    score = -AlphaBeta(newDepth - r, -alpha - 1, -alpha, ply + 1, true);
                    if (score > alpha && r > 0) score = -AlphaBeta(newDepth, -alpha - 1, -alpha, ply + 1, true);
                    if (score > alpha && score < beta) score = -AlphaBeta(newDepth, -beta, -alpha, ply + 1, true);
                }
                pos.UnmakeMove();
                if (stop) return 0;

                if (score > best)
                {
                    best = score;
                    bestMove = m;
                    if (score > alpha)
                    {
                        if (root) { rootBest = m; rootScore = score; }
                        alpha = score;
                        if (alpha >= beta)
                        {
                            if (!tactical)
                            {
                                if (killers[ply, 0] != m) { killers[ply, 1] = killers[ply, 0]; killers[ply, 0] = m; }
                                int bonus = Math.Min(depth * depth * 16, 4000);
                                UpdateHistory(us, m, bonus);
                                for (int q = 0; q < quietCount; q++) UpdateHistory(us, quiets[q], -bonus);
                            }
                            break;
                        }
                    }
                }
                if (!tactical && quietCount < 64) quiets[quietCount++] = m;
            }

            if (legal == 0) return inCheck ? -Mate + ply : 0;

            int flag = best >= beta ? TranspositionTable.Lower : best > origAlpha ? TranspositionTable.Exact : TranspositionTable.Upper;
            tt.Store(pos.Hash, bestMove, ScoreToTT(best, ply), depth, flag);
            return best;
        }

        void UpdateHistory(int us, int m, int bonus)
        {
            int idx = (us << 12) | (m & 4095);
            history[idx] += bonus - history[idx] * Math.Abs(bonus) / 16384;
        }

        int ScoreMove(int m, int ttMove, int ply, int us)
        {
            if (m == ttMove) return 2000000;
            if (Mv.IsCapture(m))
            {
                int victim = Mv.Flags(m) == Mv.EpCapture ? C.Pawn : C.TypeOf(pos.Board[Mv.To(m)]);
                int attacker = C.TypeOf(pos.Board[Mv.From(m)]);
                int mvv = victim * 10 - attacker;
                if (Mv.IsPromo(m)) mvv += 50;
                int see = (victim >= attacker) ? 0 : See(m);
                return see >= 0 ? 1000000 + mvv : 50000 + mvv;
            }
            if (Mv.IsPromo(m)) return Mv.PromoType(m) == C.Queen ? 900000 : -1000;
            if (killers[ply, 0] == m) return 90000;
            if (killers[ply, 1] == m) return 80000;
            return history[(us << 12) | (m & 4095)];
        }

        int QSearch(int alpha, int beta, int ply)
        {
            if ((++Nodes & 2047) == 0) CheckTime();
            if (stop) return 0;
            if (ply >= MaxPly) return Eval.Evaluate(pos);

            bool inCheck = pos.InCheck();
            int best, stand = 0;
            if (!inCheck)
            {
                stand = Eval.Evaluate(pos);
                if (stand >= beta) return stand;
                if (stand > alpha) alpha = stand;
                best = stand;
            }
            else best = -Mate + ply;

            int[] list = moves[ply];
            int[] sc = scores[ply];
            int n = pos.Generate(list, !inCheck);
            int us = pos.Side;
            for (int i = 0; i < n; i++)
            {
                int m = list[i];
                if (Mv.IsCapture(m))
                {
                    int victim = Mv.Flags(m) == Mv.EpCapture ? C.Pawn : C.TypeOf(pos.Board[Mv.To(m)]);
                    sc[i] = victim * 10 - C.TypeOf(pos.Board[Mv.From(m)]) + 1000;
                }
                else sc[i] = Mv.IsPromo(m) ? 900 : 0;
            }
            int legal = 0;
            for (int i = 0; i < n; i++)
            {
                int bi = i;
                for (int j = i + 1; j < n; j++) if (sc[j] > sc[bi]) bi = j;
                int m = list[bi]; list[bi] = list[i]; list[i] = m;
                int ms = sc[bi]; sc[bi] = sc[i]; sc[i] = ms;

                if (!inCheck)
                {
                    if (Mv.IsCapture(m) && !Mv.IsPromo(m))
                    {
                        int victim = Mv.Flags(m) == Mv.EpCapture ? C.Pawn : C.TypeOf(pos.Board[Mv.To(m)]);
                        if (stand + Eval.SeeValue[victim] + 200 < alpha) continue;
                        if (See(m) < 0) continue;
                    }
                }
                pos.MakeMove(m);
                if (pos.InCheck(us)) { pos.UnmakeMove(); continue; }
                legal++;
                int score = -QSearch(-beta, -alpha, ply + 1);
                pos.UnmakeMove();
                if (stop) return 0;
                if (score > best)
                {
                    best = score;
                    if (score > alpha)
                    {
                        alpha = score;
                        if (alpha >= beta) break;
                    }
                }
            }
            if (inCheck && legal == 0) return -Mate + ply;
            return best;
        }

        /// Statische Abtauschbewertung für einen Schlagzug.
        public int See(int m)
        {
            int from = Mv.From(m), to = Mv.To(m);
            if (Mv.Flags(m) == Mv.EpCapture) return 0;
            int mover = pos.Board[from];
            int side = C.ColorOf(mover);
            int d = 0;
            ulong occ = pos.All;
            ulong attadef = pos.AttackersTo(to, occ);
            ulong bq = pos.BB[3] | pos.BB[11] | pos.BB[5] | pos.BB[13];
            ulong rq = pos.BB[4] | pos.BB[12] | pos.BB[5] | pos.BB[13];
            seeGain[0] = Eval.SeeValue[C.TypeOf(pos.Board[to])];
            int aType = C.TypeOf(mover);
            ulong fromSet = C.Bit(from);
            do
            {
                d++;
                seeGain[d] = Eval.SeeValue[aType] - seeGain[d - 1];
                if (Math.Max(-seeGain[d - 1], seeGain[d]) < 0) break;
                attadef ^= fromSet;
                occ ^= fromSet;
                attadef |= (Attacks.Bishop(to, occ) & bq | Attacks.Rook(to, occ) & rq) & occ;
                int col = side ^ (d & 1);
                fromSet = 0;
                for (int t = C.Pawn; t <= C.King; t++)
                {
                    ulong s = attadef & pos.BB[C.Piece(col, t)];
                    if (s != 0) { fromSet = s & (ulong)-(long)s; aType = t; break; }
                }
            } while (fromSet != 0 && d < 38);
            while (--d > 0) seeGain[d - 1] = -Math.Max(-seeGain[d - 1], seeGain[d]);
            return seeGain[0];
        }
    }
}
