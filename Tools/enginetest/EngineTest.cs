// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Diagnostics;
using MonsterChess.Engine;

static class EngineTest
{
    static long Perft(Position p, int d)
    {
        if (d == 0) return 1;
        var buf = new int[256];
        int n = p.Generate(buf, false);
        long c = 0;
        for (int i = 0; i < n; i++)
        {
            int us = p.Side;
            p.MakeMove(buf[i]);
            if (!p.InCheck(us)) c += Perft(p, d - 1);
            p.UnmakeMove();
        }
        return c;
    }

    static void Main(string[] args)
    {
        var sw = Stopwatch.StartNew();
        var start = new Position();
        Console.WriteLine("init ms " + sw.ElapsedMilliseconds + " book entries " + Book.Entries);
        var tests = new (string fen, int depth, long expect)[] {
            (C.StartFen, 5, 4865609),
            ("r3k2r/p1ppqpb1/bn2pnp1/3PN3/1p2P3/2N2Q1p/PPPBBPPP/R3K2R w KQkq - 0 1", 4, 4085603),
            ("8/2p5/3p4/KP5r/1R3p1k/8/4P1P1/8 w - - 0 1", 5, 674624),
            ("r3k2r/Pppp1ppp/1b3nbN/nP6/BBP1P3/q4N2/Pp1P2PP/R2Q1RK1 w kq - 0 1", 4, 422333),
            ("rnbq1k1r/pp1Pbppp/2p5/8/2B5/8/PPP1NnPP/RNBQK2R w KQ - 1 8", 4, 2103487),
        };
        foreach (var t in tests)
        {
            var p = new Position(t.fen);
            ulong h = p.Hash;
            sw.Restart();
            long n = Perft(p, t.depth);
            Console.WriteLine($"perft {t.depth} = {n} expect {t.expect} {(n == t.expect ? "OK" : "FAIL")} {sw.ElapsedMilliseconds}ms hashOK={h == p.Hash}");
        }
        var s = new Searcher();
        // Matt in 2: 
        var puzzles = new (string fen, string best)[] {
            ("r1bqkb1r/pppp1ppp/2n2n2/4p2Q/2B1P3/8/PPPP1PPP/RNB1K1NR w KQkq - 4 4", "h5f7"),
            ("6k1/5ppp/8/8/8/8/5PPP/3R2K1 w - - 0 1", "d1d8"),
            ("r2qkb1r/pp2nppp/3p4/2pNN1B1/2BnP3/3P4/PPP2PPP/R2bK2R w KQkq - 1 0", "d5f6"),
            ("2rr3k/pp3pp1/1nnqbN1p/3pN3/2pP4/2P3Q1/PPB4P/R4RK1 w - - 0 1", "g3g6"),
        };
        foreach (var pz in puzzles)
        {
            var p = new Position(pz.fen);
            sw.Restart();
            int m = s.Think(p, 64, 3000);
            Console.WriteLine($"puzzle best {Mv.ToUci(m)} expect {pz.best} depth {s.LastDepth} score {s.LastScore} nodes {s.Nodes} {sw.ElapsedMilliseconds}ms nps {(s.Nodes*1000/Math.Max(1,sw.ElapsedMilliseconds))}");
        }
        var p2 = new Position();
        sw.Restart();
        int mv = s.Think(p2, 64, 2000);
        Console.WriteLine($"start 2s: {Mv.ToUci(mv)} depth {s.LastDepth} score {s.LastScore} nodes {s.Nodes} nps {(s.Nodes*1000/Math.Max(1,sw.ElapsedMilliseconds))}");
        var p3 = new Position("r1bq1rk1/pp2bppp/2n1pn2/3p4/2PP4/2N1PN2/PP3PPP/R2QKB1R w KQ - 0 8");
        sw.Restart();
        mv = s.Think(p3, 64, 2000);
        Console.WriteLine($"middle 2s: {Mv.ToUci(mv)} depth {s.LastDepth} score {s.LastScore} nodes {s.Nodes} nps {(s.Nodes*1000/Math.Max(1,sw.ElapsedMilliseconds))}");
        // KQK conversion: play self until mate
        var p4 = new Position("8/8/8/4k3/8/8/8/4K2Q w - - 0 1");
        int moves = 0;
        while (moves < 100 && p4.LegalMoves().Count > 0 && !p4.IsDrawInSearch())
        {
            int m = s.Think(p4, 64, 300);
            p4.MakeMove(m); moves++;
        }
        Console.WriteLine($"KQK finished after {moves} plies, mate={p4.InCheck() && p4.LegalMoves().Count==0}");
    }
}
