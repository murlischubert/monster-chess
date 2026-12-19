// SPDX-License-Identifier: AGPL-3.0-only
// Spielablauf: Spieler und Computer, Maus-Bedienung (Klicken oder Ziehen), Rücknahme, Hinweis, Spielende, Gags.
using System.Collections;
using System.Collections.Generic;
using MonsterChess.Engine;
using UnityEngine;

namespace MonsterChess
{
    public class GameController : MonoBehaviour
    {
        public static GameController I;

        public BoardView Board;
        public Battle Battle;
        public EngineRunner Engine = new EngineRunner();

        public Position Pos = new Position();
        public readonly List<int> Moves = new List<int>();
        public readonly List<string> MoveTexts = new List<string>();
        public bool[] Human = { true, false };

        public bool Animating;
        public bool Thinking => Engine.Busy && !hintPending;
        public int Result; // 0 läuft, 1 Weiß gewinnt, 2 Schwarz gewinnt, 3 Remis
        public string ResultText = "";
        public string ResultReason = "";
        public string Message = "";
        public float MessageUntil;
        public int Hints, Undos;
        public int PendingPromoFrom = -1, PendingPromoTo = -1;
        public int Selected = -1;
        public int HoverSq = -1;
        public bool InputBlocked; // Dialog offen
        public bool FastForward;  // Selbsttest: Animationen schneller
        public int ComputerMovesPlayed, HumanMovesPlayed;

        readonly List<int> targets = new List<int>();
        readonly List<int> legalFromSelected = new List<int>();
        bool hintPending;
        float gagTimer = 3f;
        float thinkStart;
        float thinkBubbleTimer;
        Vector3 mouseDownPos, lastMouse;
        float mouseDownTime;
        int pressRegion = 0xff;
        bool mouseDownOnBoard, dragging, orbiting;
        int dragFrom = -1;
        Coroutine moveRoutine;
        int gameId;

        void Awake() { I = this; }

        // ------------------------------------------------------------------
        // Neues Spiel
        // ------------------------------------------------------------------

        public void NewGame(int mode, int level, bool entrance = true) => NewGameFromFen(C.StartFen, mode, level, entrance);

        public void NewGameFromFen(string fen, int mode, int level, bool entrance = true)
        {
            gameId++;
            Settings.Mode = mode;
            Settings.Level = level;
            Settings.Save();
            Engine.Cancel();
            Engine.NewGame();
            hintPending = false;
            if (moveRoutine != null) StopCoroutine(moveRoutine);
            StopAllCoroutines();
            Animating = false;
            Pos = new Position(fen);
            Moves.Clear(); MoveTexts.Clear();
            Result = 0; ResultText = ""; ResultReason = "";
            Hints = 0; Undos = 0;
            PendingPromoFrom = PendingPromoTo = -1;
            ClearSelection();
            Human[0] = mode == 0 || mode == 2;
            Human[1] = mode == 1 || mode == 2;
            Board.ShowLastMove(0);
            Board.ShowHint(0);
            Board.ShowCheck(-1);
            Board.ClearAll();
            Anim.Speed = 1f;
            CameraRig.I?.SetSide(mode == 1 ? 1 : 0, false);
            for (int sq = 0; sq < 64; sq++)
                if (Pos.Board[sq] != 0) Board.Spawn(Pos.Board[sq], sq);
            PromoType[0] = PromoType[1] = C.Queen;
            Board.ShowPromotionSelector(C.White, C.Queen, Human[C.White]);
            Board.ShowPromotionSelector(C.Black, C.Queen, Human[C.Black]);
            if (entrance) StartCoroutine(Entrance());
            ShowMessage("Neue Partie", 1.5f);
        }

        IEnumerator Entrance()
        {
            Animating = true;
            var list = new List<Creature>();
            foreach (var c in Board.Grid) if (c != null) list.Add(c);
            foreach (var c in list) { c.Hop = 8f; c.Busy = true; c.transform.position = BoardView.SquarePos(c.Square); }
            Sfx.I?.Play("whoosh", 0.5f);
            int i = 0;
            foreach (var c in list)
            {
                StartCoroutine(DropIn(c, (i % 16) * 0.04f + (c.Team == C.Black ? 0.35f : 0f)));
                i++;
            }
            yield return Anim.Wait(1.5f);
            Animating = false;
        }

        IEnumerator DropIn(Creature c, float delay)
        {
            yield return Anim.Wait(delay);
            float h0 = c.Hop;
            yield return Anim.Tween(0.45f, k => c.Hop = h0 * (1 - Anim.EaseIn(k)));
            c.Hop = 0;
            if (Random.value < 0.25f) Sfx.I?.Play("boing", 0.35f, Random.Range(0.9f, 1.3f));
            yield return c.Squish(0.35f, 0.25f);
            c.Busy = false;
            if (Random.value < 0.15f) c.Say(Creature.Pick("Hallo!", "Los geht's!", "Bereit!", "Juhu!"), 1.2f);
        }

        // ------------------------------------------------------------------
        // Ablauf
        // ------------------------------------------------------------------

        public bool HumanToMove => Result == 0 && Human[Pos.Side] && !Animating;

        void Update()
        {
            // Vorspulen: Leertaste halten
            Anim.Speed = ((Input.GetKey(KeyCode.Space) || FastForward) && Animating) ? 3.5f : 1f;
            if (Fx.I != null) Fx.I.TimeScale = Anim.Speed;

            HandleInput();

            if (Result == 0 && !Animating && PendingPromoFrom < 0)
            {
                if (!Human[Pos.Side] && !Engine.Busy && pendingComputerMove == 0) StartThinking();
            }
            if (Engine.TryGetResult(out int m, out _))
            {
                if (hintPending)
                {
                    hintPending = false;
                    if (m != 0 && HumanToMove) PresentHint(m);
                }
                else if (m != 0 && Result == 0 && !Human[Pos.Side] && Pos.IsLegal(m))
                {
                    pendingComputerMove = m;
                }
            }
            if (pendingComputerMove != 0 && !Animating && Result == 0)
            {
                int cm = pendingComputerMove;
                pendingComputerMove = 0;
                if (!Human[Pos.Side] && Pos.IsLegal(cm))
                {
                    ComputerMovesPlayed++;
                    moveRoutine = StartCoroutine(DoMove(cm, true));
                }
            }

            UpdateThinkingBubbles();
            UpdateGags();
        }

        int pendingComputerMove;

        void StartThinking()
        {
            if (Result != 0) return;
            hintPending = false;
            Engine.UseBook = true;
            Engine.Start(Pos, Settings.Level);
            thinkStart = Time.time;
            thinkBubbleTimer = 1.2f;
        }

        void UpdateThinkingBubbles()
        {
            if (!Thinking || Animating) return;
            thinkBubbleTimer -= Time.deltaTime;
            if (thinkBubbleTimer > 0) return;
            thinkBubbleTimer = Random.Range(2.5f, 4f);
            int side = Pos.Side;
            var king = FindKing(side);
            if (king != null && king.IsIdle)
            {
                float waited = Time.time - thinkStart;
                king.Say(waited > 8f ? Creature.Pick("Hmm… schwierig…", "Moment noch…", "Ich hab's gleich!") : Creature.Pick("Hmm…", "Lass mich überlegen…", "Grübel…", "…"), 1.6f, new Color(0.95f, 0.95f, 1f), false);
            }
        }

        Creature FindKing(int side)
        {
            for (int sq = 0; sq < 64; sq++)
            {
                var c = Board.Grid[sq];
                if (c != null && c.Type == C.King && c.Team == side) return c;
            }
            return null;
        }

        IEnumerator DoMove(int m, bool byComputer)
        {
            Animating = true;
            int myGame = gameId;
            ClearSelection();
            Board.ShowHint(0);
            Board.ShowLastMove(0);
            Board.ShowCheck(-1);
            var info = Battle.Describe(Pos, m);
            string text = Pos.MoveText(m);
            string spoken = Speech.Describe(Pos.Clone(), m);
            Pos.MakeMove(m);
            Moves.Add(m);
            MoveTexts.Add(text);
            foreach (var c in Board.Grid) if (c != null) c.MarkActive();
            if ((byComputer && Settings.SpeakComputer) || (!byComputer && Settings.SpeakHuman)) Speech.Say(spoken);

            CheckGameEnd();
            // Der Computer denkt schon nach, während die Monster noch kämpfen
            if (Result == 0 && !Human[Pos.Side]) StartThinking();

            // Kamerafahrt nach dem Setzen: zur Figur heran, den Zug begleiten, zurück in die Hubschrauber-Ansicht
            bool ride = Settings.CameraRide && CameraRig.I != null && Board.Grid[info.From] != null;
            if (ride)
            {
                CameraRig.I.FocusOn(Board.Grid[info.From].transform);
                yield return Anim.Wait(0.65f);
            }
            yield return Battle.PlayMove(info);
            if (ride)
            {
                var landed = Board.Grid[info.To];
                if (landed != null) CameraRig.I.FocusOn(landed.transform);
                yield return Anim.Wait(0.35f);
                CameraRig.I.ReleaseFocus();
            }
            if (myGame != gameId) yield break;

            bool inCheck = Pos.InCheck();
            if (Result == 0 && inCheck)
            {
                Board.ShowCheck(Pos.KingSq[Pos.Side]);
                ShowMessage("Schach!", 1.6f);
                yield return Battle.CheckReaction(Pos.KingSq[Pos.Side]);
            }
            else if (Result == 1 || Result == 2)
            {
                Board.ShowCheck(Pos.KingSq[Pos.Side]);
                ShowMessage(ResultText, 9999f);
                yield return Battle.MateCelebration(Result == 1 ? C.White : C.Black, inCheck ? Pos.KingSq[Pos.Side] : -1);
            }
            else if (Result == 3)
            {
                ShowMessage(ResultText, 9999f);
                yield return Battle.DrawReaction();
            }
            if (myGame == gameId) Animating = false;
        }

        void CheckGameEnd()
        {
            var legal = Pos.LegalMoves();
            if (legal.Count == 0)
            {
                if (Pos.InCheck())
                {
                    Result = Pos.Side == C.White ? 2 : 1;
                    ResultText = Result == 1 ? "Weiß gewinnt!" : "Schwarz gewinnt!";
                    if (Settings.SpeakComputer || Settings.SpeakHuman) Invoke(nameof(SpeakResult), 2.5f);
                }
                else { Result = 3; ResultText = "Remis!"; ResultReason = "Patt"; }
            }
            // Remis durch Material nur bei König gegen König
            else if (Pos.OnlyKings()) { Result = 3; ResultText = "Remis!"; ResultReason = "nur noch die Könige"; }
            // 50-Züge-Regel und dreifache Wiederholung gelten, sobald der Computer am Zug ist
            else if (!Human[Pos.Side] && Pos.Halfmove >= 101) { Result = 3; ResultText = "Remis!"; ResultReason = "50-Züge-Regel"; }
            else if (!Human[Pos.Side] && Pos.Halfmove >= 4 && Pos.RepetitionCount() >= 2) { Result = 3; ResultText = "Remis!"; ResultReason = "dreimal dieselbe Stellung"; }
            if (Result != 0) Engine.Cancel();
        }

        void SpeakResult() { Speech.Say(ResultText); }

        public void ShowMessage(string text, float seconds)
        {
            Message = text;
            MessageUntil = Time.time + seconds;
        }

        public string StatusLine
        {
            get
            {
                if (Result != 0) return ResultText;
                string side = Pos.Side == C.White ? "Weiß ist am Zug" : "Schwarz ist am Zug";
                if (Pos.InCheck()) side += " – Schach!";
                return side;
            }
        }

        public string PlayersLine
        {
            get
            {
                string w = Human[0] ? "Spieler:in" : "Computer";
                string b = Human[1] ? "Spieler:in" : "Computer";
                return w + " – " + b;
            }
        }

        // ------------------------------------------------------------------
        // Menübefehle
        // ------------------------------------------------------------------

        public bool CanUndo => !Animating && Moves.Count > 0 && !(Settings.Mode == 3);

        public void Undo()
        {
            if (!CanUndo) return;
            Engine.Cancel();
            hintPending = false;
            pendingComputerMove = 0;
            int n = 1;
            // Gegen den Computer: auch dessen Antwort zurücknehmen
            if (Settings.Mode < 2)
            {
                int humanSide = Human[0] ? C.White : C.Black;
                n = Pos.Side == humanSide ? 2 : 1;
                if (n > Moves.Count) n = Moves.Count;
            }
            for (int i = 0; i < n; i++)
            {
                Pos.UnmakeMove();
                Moves.RemoveAt(Moves.Count - 1);
                MoveTexts.RemoveAt(MoveTexts.Count - 1);
            }
            Undos++;
            Result = 0; ResultText = "";
            Message = "";
            ClearSelection();
            Board.ShowHint(0); Board.ShowLastMove(0);
            Board.ShowCheck(Pos.InCheck() ? Pos.KingSq[Pos.Side] : -1);
            StartCoroutine(SyncBoard());
            ShowMessage("Zurückgenommen", 1.5f);
        }

        /// Bringt die Monster nach einer Rücknahme in die Stellung von Pos.
        IEnumerator SyncBoard()
        {
            Animating = true;
            var pool = new List<Creature>();
            for (int sq = 0; sq < 64; sq++)
            {
                var c = Board.Grid[sq];
                if (c == null) continue;
                int want = Pos.Board[sq];
                if (want != 0 && C.TypeOf(want) == c.Type && C.ColorOf(want) == c.Team) continue;
                pool.Add(c);
                Board.Grid[sq] = null;
            }
            var routines = new List<IEnumerator>();
            for (int sq = 0; sq < 64; sq++)
            {
                int want = Pos.Board[sq];
                if (want == 0 || Board.Grid[sq] != null) continue;
                Creature found = pool.Find(c => c.Type == C.TypeOf(want) && c.Team == C.ColorOf(want));
                if (found != null) pool.Remove(found);
                else
                {
                    var bench = Board.Bench[C.ColorOf(want)];
                    for (int i = bench.Count - 1; i >= 0; i--)
                        if (bench[i].Type == C.TypeOf(want)) { found = bench[i]; break; }
                    if (found != null)
                    {
                        Board.RemoveFromBench(found);
                        found.Scale = 1f; found.Sad = false; found.Dizzy = false; found.XEyes = false;
                    }
                }
                if (found == null)
                {
                    found = Board.Spawn(want, sq);
                    Fx.I?.Smoke(found.transform.position + Vector3.up * 0.3f, 6, 0.2f);
                    Sfx.I?.Play("pop", 0.6f);
                    continue;
                }
                Board.Grid[sq] = found;
                found.Square = sq;
                found.Busy = true;
                var target = BoardView.SquarePos(sq);
                var dist = Vector3.Distance(found.transform.position, target);
                routines.Add(found.Jump(target, Mathf.Clamp(dist * 0.25f, 0.3f, 1.6f), 0.45f));
            }
            foreach (var c in pool)
            {
                Fx.I?.Smoke(c.transform.position + Vector3.up * 0.3f, 6, 0.2f);
                Destroy(c.gameObject);
            }
            Sfx.I?.Play("whoosh", 0.5f, 0.7f);
            if (routines.Count > 0) yield return Anim.All(this, routines.ToArray());
            foreach (var c in Board.Grid) if (c != null) { c.Busy = false; c.AutoFace = true; }
            Board.ReflowBench();
            Animating = false;
        }

        public bool CanHint => HumanToMove && !hintPending && PendingPromoFrom < 0;

        public void ShowHint()
        {
            if (!CanHint) return;
            // Tipp = der Zug, den der Computer bei seiner letzten Suche als Antwort erwartet hat.
            int ponder = Settings.Mode < 2 ? Engine.PonderFor(Pos) : 0;
            if (ponder != 0) { PresentHint(ponder); return; }
            // Kein Ponder-Zug vorhanden (z. B. erster Zug, Buchzug, Mensch gegen Mensch): kurze Suche statt leerem Hinweis 
            hintPending = true;
            Engine.UseBook = false;
            Engine.Start(Pos, Mathf.Min(Settings.Level, 6));
        }

        void PresentHint(int m)
        {
            Hints++;
            Board.ShowHint(m);
            string text = Pos.MoveText(m);
            ShowMessage("Tipp: " + text, 3f);
            var c = Board.Grid[Mv.From(m)];
            if (c != null && c.IsIdle) { c.Say(Creature.Pick("Nimm mich!", "Ich, ich!", "Hier!"), 1.6f); StartCoroutine(c.Jump(c.transform.position, 0.3f, 0.25f)); }
            if (Settings.SpeakComputer) Speech.Say("Mein Tipp: " + Speech.Describe(Pos.Clone(), m).Replace(", Schach!", ""));
        }

        public void ShowLastMoveArrow()
        {
            if (Moves.Count == 0) return;
            int m = Moves[Moves.Count - 1];
            Board.ShowLastMove(m);
            ShowMessage("Zuletzt gezogen: " + MoveTexts[MoveTexts.Count - 1], 3f);
            CancelInvoke(nameof(HideLastMove));
            Invoke(nameof(HideLastMove), 3f);
            var c = Board.Grid[Mv.To(m)];
            if (c != null && c.IsIdle) c.Say(Creature.Pick("Das war ich!", "Ich bin hier!", "Tadaa!"), 1.4f);
        }

        void HideLastMove() { Board.ShowLastMove(0); }

        public bool CanResign => Result == 0 && !Animating && (Human[0] || Human[1]);

        public void Resign()
        {
            if (!CanResign) return;
            int loser = Human[Pos.Side] ? Pos.Side : (Human[0] ? C.White : C.Black);
            Engine.Cancel();
            Result = loser == C.White ? 2 : 1;
            ResultText = (Result == 1 ? "Weiß gewinnt!" : "Schwarz gewinnt!") + " (Aufgabe)";
            ShowMessage(ResultText, 9999f);
            StartCoroutine(ResignRoutine(loser));
        }

        IEnumerator ResignRoutine(int loser)
        {
            Animating = true;
            var king = FindKing(loser);
            if (king != null) king.Say("Ich gebe auf…", 1.6f);
            yield return Battle.MateCelebration(loser ^ 1, king != null ? king.Square : -1);
            Animating = false;
        }

        public void OfferDraw()
        {
            if (Result != 0 || Animating) return;
            if (Settings.Mode == 2)
            {
                // Die Gegenseite entscheidet im Dialog
                HUD.I?.OpenDrawOffer();
                return;
            }
            // Der Computer nimmt Remisangebote nie an.
            {
                ShowMessage("Der Computer will weiterspielen!", 2.5f);
                var king = FindKing(Human[0] ? C.Black : C.White);
                if (king != null && king.IsIdle) king.Say(Creature.Pick("Niemals!", "Kommt nicht in Frage!", "Nö!"), 1.6f);
            }
        }

        public void AcceptDraw()
        {
            if (Result != 0) return;
            Result = 3; ResultText = "Remis!"; ResultReason = "vereinbart";
            ShowMessage(ResultText, 9999f);
            StartCoroutine(Battle.DrawReaction());
        }

        public void ChoosePromotion(int type)
        {
            if (PendingPromoFrom < 0) return;
            int m = Pos.FindMove(PendingPromoFrom, PendingPromoTo, type);
            PendingPromoFrom = PendingPromoTo = -1;
            if (m != 0) { HumanMovesPlayed++; moveRoutine = StartCoroutine(DoMove(m, false)); }
        }

        public void CancelPromotion()
        {
            PendingPromoFrom = PendingPromoTo = -1;
            ClearSelection();
        }

        // ------------------------------------------------------------------
        // Maus und Tastatur
        // ------------------------------------------------------------------

        void HandleInput()
        {
            var cam = CameraRig.I != null ? CameraRig.I.Cam : null;
            if (cam == null) return;
            Vector3 mp = Input.mousePosition;
            bool overUi = HUD.I != null && HUD.I.IsOverUI(mp);

            int sqUnder = InputBlocked || overUi ? -1 : ScreenToSquare(mp);
            HoverSq = sqUnder;
            Board.ShowHover(HumanToMove && sqUnder >= 0 && (Selected >= 0 || IsOwnPiece(sqUnder)) ? sqUnder : -1);

            // Was unter der Maus liegt, entscheidet:
            // Feld → Auswahl/Ziehen, Brettrand (Region 0x73) → Brett drehen, Umwandlungs-Wähler (0x71/0x72), sonst nichts.
            if (Input.GetMouseButtonDown(0) && !overUi && !InputBlocked)
            {
                mouseDownPos = mp;
                mouseDownTime = Time.unscaledTime;
                dragFrom = -1;
                dragging = false;
                orbiting = false;
                pressRegion = RegionAt(mp);
                mouseDownOnBoard = sqUnder >= 0;
                if (pressRegion == RegionBorder) orbiting = true;
                else if (mouseDownOnBoard) ClickSquare(sqUnder, true);
            }
            // Ziehen beginnt nach mehr als 5 Pixeln oder nach mehr als 1 Pixel und 0,02 s
            if (Input.GetMouseButton(0) && mouseDownOnBoard && dragFrom >= 0 && !dragging)
            {
                float moved2 = (mp - mouseDownPos).sqrMagnitude;
                if (moved2 > 25f || (moved2 > 1f && Time.unscaledTime - mouseDownTime > 0.02f))
                {
                    dragging = true;
                    var dc = Board.Grid[dragFrom];
                    if (dc != null) dc.Busy = true;
                }
            }
            if (dragging && dragFrom >= 0)
            {
                var c = Board.Grid[dragFrom];
                if (c != null)
                {
                    var p = ScreenToBoardPoint(mp);
                    if (p.HasValue) { c.transform.position = new Vector3(p.Value.x, 0, p.Value.z); c.Hop = 0.45f; c.AutoFace = true; }
                }
            }
            if (orbiting && Input.GetMouseButton(0))
            {
                var delta = mp - lastMouse;
                CameraRig.I.Orbit(delta.x, delta.y, Time.unscaledDeltaTime);
            }
            if (Input.GetMouseButtonUp(0))
            {
                if (dragging && dragFrom >= 0)
                {
                    var c = Board.Grid[dragFrom];
                    if (c != null) { c.transform.position = BoardView.SquarePos(dragFrom); c.Hop = 0; c.Busy = false; }
                    dragging = false;
                    if (sqUnder >= 0 && sqUnder != dragFrom) ClickSquare(sqUnder, false);
                }
                else if (!overUi && !InputBlocked && (pressRegion == RegionPromoWhite || pressRegion == RegionPromoBlack) && RegionAt(mp) == pressRegion)
                {
                    CyclePromotion(pressRegion == RegionPromoWhite ? C.White : C.Black);
                }
                dragFrom = -1;
                orbiting = false;
                pressRegion = RegionNone;
            }
            lastMouse = mp;

            if (InputBlocked) return;
            // Tastenkürzel (Befehlstaste oder Strg)
            bool cmd = Input.GetKey(KeyCode.LeftCommand) || Input.GetKey(KeyCode.RightCommand) || Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            if (cmd && Input.GetKeyDown(KeyCode.N)) HUD.I?.OpenNewGame();
            if (cmd && Input.GetKeyDown(KeyCode.Z)) Undo();
            // Kürzel: ⌘] Hinweis, ⌘[ letzter Zug, ⌘L Spielprotokoll, ⌃⌘F Vollbild
            if (cmd && Input.GetKeyDown(KeyCode.RightBracket)) ShowHint();
            if (cmd && Input.GetKeyDown(KeyCode.LeftBracket)) ShowLastMoveArrow();
            if (cmd && Input.GetKeyDown(KeyCode.L)) { Settings.ShowLog = !Settings.ShowLog; Settings.Save(); }
            bool ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            bool command = Input.GetKey(KeyCode.LeftCommand) || Input.GetKey(KeyCode.RightCommand);
            if (ctrl && command && Input.GetKeyDown(KeyCode.F)) Screen.fullScreen = !Screen.fullScreen;
            if (cmd && Input.GetKeyDown(KeyCode.Comma)) HUD.I?.OpenPrefs();
            if (cmd && Input.GetKeyDown(KeyCode.Q)) Application.Quit();
            if (Input.GetKeyDown(KeyCode.Escape)) ClearSelection();
        }

        public const int RegionNone = 0xff, RegionBorder = 0x73, RegionPromoWhite = 0x71, RegionPromoBlack = 0x72, RegionSquare = 0;

        /// Bereich unter dem Mauszeiger (Maße in Feldern):
        /// Umwandlungs-Wähler im Radius 0,8 um (−5, 3,5) für Weiß und (5, −3,5) für Schwarz, Rand bis ±5,01, Felder ±4.
        public int RegionAt(Vector3 screen)
        {
            var p = ScreenToBoardPoint(screen);
            if (!p.HasValue) return RegionNone;
            float x = p.Value.x, z = p.Value.z;
            if (Mathf.Abs(x - BoardView.PromoSelectorPos(C.White).x) < 0.8f && Mathf.Abs(z - BoardView.PromoSelectorPos(C.White).z) < 0.8f) return RegionPromoWhite;
            if (Mathf.Abs(x - BoardView.PromoSelectorPos(C.Black).x) < 0.8f && Mathf.Abs(z - BoardView.PromoSelectorPos(C.Black).z) < 0.8f) return RegionPromoBlack;
            if (Mathf.Abs(x) <= 4f && Mathf.Abs(z) <= 4f) return RegionSquare;
            if (Mathf.Abs(x) <= 5.01f && Mathf.Abs(z) <= 5.01f) return RegionBorder;
            return RegionNone;
        }

        // ------------------------------------------------------------------
        // Umwandlungs-Wähler: Klick wechselt Dame → Springer → Turm → Läufer → Dame
        // ------------------------------------------------------------------

        public readonly int[] PromoType = { C.Queen, C.Queen };

        public static int NextPromotion(int t)
        {
            switch (t)
            {
                case C.Queen: return C.Knight;
                case C.Knight: return C.Rook;
                case C.Rook: return C.Bishop;
                default: return C.Queen;
            }
        }

        public void CyclePromotion(int side)
        {
            PromoType[side] = NextPromotion(PromoType[side]);
            Board.ShowPromotionSelector(side, PromoType[side], Human[side]);
            Sfx.I?.Play("pop", 0.6f);
        }

        bool IsOwnPiece(int sq) => sq >= 0 && Pos.Board[sq] != 0 && C.ColorOf(Pos.Board[sq]) == Pos.Side;

        public int ScreenToSquare(Vector3 screen)
        {
            var p = ScreenToBoardPoint(screen);
            return p.HasValue ? BoardView.SquareAt(p.Value) : -1;
        }

        public Vector3? ScreenToBoardPoint(Vector3 screen)
        {
            var cam = CameraRig.I.Cam;
            var ray = cam.ScreenPointToRay(screen);
            if (Mathf.Abs(ray.direction.y) < 1e-4f) return null;
            float t = -ray.origin.y / ray.direction.y;
            if (t < 0) return null;
            return ray.origin + ray.direction * t;
        }

        /// Klick (oder Loslassen nach Ziehen) auf ein Feld – genau wie ein Mensch es macht.
        public void ClickSquare(int sq, bool isPress)
        {
            if (!HumanToMove || sq < 0 || PendingPromoFrom >= 0) return;
            if (IsOwnPiece(sq))
            {
                if (Selected != sq) Select(sq);
                if (isPress) dragFrom = sq;
                return;
            }
            if (Selected < 0) return;
            if (targets.Contains(sq))
            {
                int from = Selected;
                bool promo = false;
                foreach (int m in legalFromSelected) if (Mv.To(m) == sq && Mv.IsPromo(m)) promo = true;
                // Umwandlung ohne Rückfrage in die am Rand gewählte Figur
                int mv = Pos.FindMove(from, sq, promo ? PromoType[Pos.Side] : C.Queen);
                if (mv != 0)
                {
                    HumanMovesPlayed++;
                    moveRoutine = StartCoroutine(DoMove(mv, false));
                }
            }
            else
            {
                ShowMessage("Das geht nicht!", 1.4f);
                Sfx.I?.Play("illegal", 0.5f);
                var c = Board.Grid[Selected];
                if (c != null && c.IsIdle) { c.Say(Creature.Pick("Da darf ich nicht hin!", "Nö!", "Geht nicht!"), 1.3f); StartCoroutine(HeadShake(c)); }
            }
        }

        IEnumerator HeadShake(Creature c)
        {
            yield return Anim.Tween(0.5f, k => c.HeadTilt = Mathf.Sin(k * Mathf.PI * 4) * 18f);
            c.HeadTilt = 0;
        }

        void Select(int sq)
        {
            Selected = sq;
            Board.ShowSelection(sq);
            legalFromSelected.Clear();
            targets.Clear();
            var caps = new List<bool>();
            foreach (int m in Pos.LegalMoves())
            {
                if (Mv.From(m) != sq) continue;
                legalFromSelected.Add(m);
                if (!targets.Contains(Mv.To(m))) { targets.Add(Mv.To(m)); caps.Add(Mv.IsCapture(m)); }
            }
            if (Settings.ShowMoves) Board.ShowTargets(targets, caps); else Board.ShowTargets(new List<int>(), null);
            Sfx.I?.Play("select", 0.5f);
            var c = Board.Grid[sq];
            if (c != null && c.IsIdle)
            {
                c.MarkActive();
                if (targets.Count == 0) c.Say(Creature.Pick("Ich stecke fest!", "Kein Platz…"), 1.3f);
                else if (Random.value < 0.5f) c.Say(Creature.Pick("Ich?", "Ja?", "Bereit!", "Wohin?", "Los!"), 1f);
                StartCoroutine(c.Jump(c.transform.position, 0.22f, 0.2f, 0f, false));
            }
        }

        public void ClearSelection()
        {
            Selected = -1;
            targets.Clear();
            legalFromSelected.Clear();
            if (Board != null)
            {
                Board.ShowSelection(-1);
                Board.ShowTargets(new List<int>(), null);
            }
        }

        // ------------------------------------------------------------------
        // Gags im Leerlauf
        // ------------------------------------------------------------------

        void UpdateGags()
        {
            if (Animating || InputBlocked) return;
            gagTimer -= Time.deltaTime;
            // Lange nichts passiert: einzelne Monster schlafen ein
            if (Result == 0)
            {
                foreach (var c in Board.Grid)
                {
                    if (c == null || !c.IsIdle || c.Sleeping) continue;
                    if (c.IdleFor > 30f + (c.Square % 7) * 4f)
                    {
                        c.Sleeping = true;
                        c.Say("Zzz", 3f, new Color(0.85f, 0.9f, 1f), false);
                    }
                }
            }
            if (gagTimer > 0) return;
            float[] lo = { 6f, 2.2f, 0.7f }, hi = { 11f, 4.5f, 1.8f };
            int g = Mathf.Clamp(Settings.Gags, 0, 2);
            gagTimer = Random.Range(lo[g], hi[g]);
            var idle = new List<Creature>();
            foreach (var c in Board.Grid) if (c != null && c.IsIdle && !c.Sleeping) idle.Add(c);
            if (idle.Count == 0) return;
            var pick = idle[Random.Range(0, idle.Count)];
            Creature neighbour = null;
            foreach (var c in idle)
            {
                if (c == pick || c.Team != pick.Team) continue;
                if (Vector3.Distance(c.transform.position, pick.transform.position) < 1.2f) { neighbour = c; break; }
            }
            StartCoroutine(pick.Gag(neighbour));
        }

        // ------------------------------------------------------------------
        // Haut wechseln: alle Monster neu bauen
        // ------------------------------------------------------------------

        bool rebuildPending;
        public void RebuildCreatures() { rebuildPending = true; }

        void LateUpdate()
        {
            if (!rebuildPending || Animating) return;
            rebuildPending = false;
            for (int sq = 0; sq < 64; sq++)
            {
                var c = Board.Grid[sq];
                if (c == null) continue;
                int pc = C.Piece(c.Team, c.Type);
                Destroy(c.gameObject);
                Board.Grid[sq] = null;
                Board.Spawn(pc, sq);
            }
            for (int col = 0; col < 2; col++)
            {
                var bench = Board.Bench[col];
                var types = new List<int>();
                foreach (var c in bench) { types.Add(c.Type); Board.CapturedBy.Remove(c); Destroy(c.gameObject); }
                bench.Clear();
                foreach (int t in types)
                {
                    var nc = CreatureFactory.Build(t, col, Board.CreatureRoot);
                    nc.Scale = 0.55f;
                    nc.transform.position = Board.NextBenchSlot(col);
                    Board.AddToBench(nc);
                }
            }
            Fx.I?.Burst(Vector3.up, Color.white, 30, 4f, FxTex.Sparkle, 0.25f, 0.8f, true);
            Sfx.I?.Play("sparkle", 0.6f);
        }

        // ------------------------------------------------------------------
        // Für Selbsttest
        // ------------------------------------------------------------------

        public bool IsIdleState => !Animating && !Engine.Busy && pendingComputerMove == 0;
        public bool HintVisible => Board.ArrowsVisible;
        public bool BenchHas(int color) => Board.Bench[color].Count > 0;
    }
}
