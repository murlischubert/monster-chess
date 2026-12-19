// SPDX-License-Identifier: AGPL-3.0-only
// Lässt den Computer in einem eigenen Thread nachdenken, damit die Animationen flüssig bleiben.
using System;
using System.Threading;

namespace MonsterChess.Engine
{
    public sealed class EngineRunner
    {
        /// Zwölf Stufen: 1–10 = so viele Halbzüge Suchtiefe, 11 = 20, 12 = 30; jede Stufe rechnet höchstens 6,5 s.
        public const int MinLevel = 1, MaxLevel = 12;
        public const int EngineMoveTimeMs = 6500;

        public static int DepthForLevel(int level)
        {
            if (level < 11) return Math.Max(1, level);
            return level == 11 ? 20 : 30;
        }

        public static string LevelText(int level) => "Stärke " + level + " von " + MaxLevel + " · denkt bis zu " + DepthForLevel(level) + (DepthForLevel(level) == 1 ? " Halbzug voraus" : " Halbzüge voraus");
        public const string LevelDetail = "Höchstens 6,5 Sekunden pro Zug";

        readonly Searcher searcher = new Searcher();
        readonly Random rnd = new Random();
        Thread thread;
        volatile bool busy;
        volatile int result;
        volatile bool hasResult;
        int jobId;
        int resultJob;
        public volatile int InfoDepth;
        public volatile int InfoScore;
        public bool UseBook = true;

        public bool Busy => busy;

        public EngineRunner()
        {
            searcher.OnInfo = info => { InfoDepth = info.Depth; InfoScore = info.Score; };
        }

        public void NewGame() { if (!busy) searcher.NewGame(); }

        /// Startet die Suche. Liefert eine Job-Nummer; das Ergebnis holt man mit TryGetResult ab.
        public int Start(Position pos, int level, int extraMinMs = 0)
        {
            Cancel();
            var copy = pos.Clone();
            int job = ++jobId;
            hasResult = false;
            busy = true;
            InfoDepth = 0;
            int depth = Math.Min(Searcher.MaxPly - 1, DepthForLevel(level));
            int ms = EngineMoveTimeMs;
            bool book = UseBook;
            thread = new Thread(() =>
            {
                int m = 0;
                try
                {
                    if (book) m = Book.Probe(copy, rnd);
                    bool fromBook = m != 0;
                    if (m == 0) m = searcher.Think(copy, depth, ms);
                    // erwartete Antwort merken (für den Tipp); Buchzüge haben keine
                    int ponder = fromBook ? 0 : searcher.PonderAfter(copy, m);
                    lastPonder = ponder;
                    if (m != 0)
                    {
                        copy.MakeMove(m);
                        lastPonderHash = copy.Hash;
                        copy.UnmakeMove();
                    }
                    if (m != 0 && extraMinMs > 0) Thread.Sleep(Math.Max(0, extraMinMs));
                }
                catch (Exception e)
                {
                    UnityEngine.Debug.LogException(e);
                    var legal = copy.LegalMoves();
                    m = legal.Count > 0 ? legal[0] : 0;
                }
                lock (this)
                {
                    if (job == jobId)
                    {
                        result = m;
                        resultJob = job;
                        hasResult = true;
                        busy = false;
                    }
                }
            });
            thread.IsBackground = true;
            thread.Priority = ThreadPriority.BelowNormal;
            thread.Start();
            return job;
        }

        public bool TryGetResult(out int move, out int job)
        {
            lock (this)
            {
                if (hasResult)
                {
                    hasResult = false;
                    move = result;
                    job = resultJob;
                    return true;
                }
            }
            move = 0; job = 0;
            return false;
        }

        public void Cancel()
        {
            lock (this) { jobId++; hasResult = false; }
            if (thread != null && thread.IsAlive)
            {
                searcher.Stop();
                thread.Join(2000);
            }
            busy = false;
        }

        /// Synchron (für Tests): bester Zug in fester Tiefe.
        public int SearchNow(Position pos, int depth, int ms)
        {
            Cancel();
            return searcher.Think(pos.Clone(), depth, ms);
        }

        volatile int lastPonder;
        ulong lastPonderHash;

        /// Tipp: der Zug, den die Engine als Antwort erwartet hat – nur wenn die Stellung noch passt.
        public int PonderFor(Position p)
        {
            lock (this)
            {
                if (lastPonder == 0 || p.Hash != lastPonderHash) return 0;
                return p.IsLegal(lastPonder) ? lastPonder : 0;
            }
        }

        public int LastDepth => searcher.LastDepth;
        public int LastScore => searcher.LastScore;
        public long LastNodes => searcher.Nodes;
    }
}
