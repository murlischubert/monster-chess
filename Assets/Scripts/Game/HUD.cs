// SPDX-License-Identifier: AGPL-3.0-only
// Bildschirm-Anzeigen: Menüleiste (Spiel, Züge, Darstellung), Titel/Status, Spielprotokoll,
// Dialoge (Neues Spiel, Einstellungen, Umwandlung), Sprechblasen und Comic-Wörter.
using System.Collections.Generic;
using MonsterChess.Engine;
using UnityEngine;

namespace MonsterChess
{
    public class HUD : MonoBehaviour
    {
        public static HUD I;
        enum Dlg { None, NewGame, Prefs, Promotion, DrawOffer, About }
        Dlg dialog = Dlg.None;
        int openMenu = -1;
        readonly List<Rect> uiRects = new List<Rect>();
        float s = 1f;
        Vector2 logScroll;
        int newMode, newLevel;

        // Für den Selbsttest: was zuletzt gezeichnet wurde
        public string LastTitleDrawn = "";
        public int FramesDrawn;
        public int BubblesDrawn, PopupsDrawn, LabelsDrawn;
        public bool LogDrawn, MenuDrawn;

        struct PopupItem { public string Text; public Vector3 World; public float T0, Dur, Size; public Color Col; }
        readonly List<PopupItem> popups = new List<PopupItem>();

        GUIStyle toggle, checkOn, checkOff, shadowBox, bar, menuBtn, menuBtnOpen, item, itemOff, title, bubble, comic, big, panel, label, small, header, btn, btnSel, logRow, tail, hint;
        Texture2D texRound, texFlat, texDark, texTail;
        bool stylesReady;

        void Awake() { I = this; }


        public void Popup(string text, Vector3 world, Color col, float size = 1f)
        {
            popups.Add(new PopupItem { Text = text, World = world, T0 = Time.time, Dur = 1.1f / Mathf.Max(0.5f, Anim.Speed), Size = size, Col = col });
            if (popups.Count > 12) popups.RemoveAt(0);
        }

        public bool DialogOpen => dialog != Dlg.None;

        public bool IsOverUI(Vector3 mouse)
        {
            if (dialog != Dlg.None) return true;
            if (AlbumView.I != null && AlbumView.I.Open) return true;
            var p = new Vector2(mouse.x / s, (Screen.height - mouse.y) / s);
            foreach (var r in uiRects) if (r.Contains(p)) return true;
            return false;
        }

        public void OpenNewGame()
        {
            newMode = Settings.Mode;
            newLevel = Settings.Level;
            dialog = Dlg.NewGame;
            openMenu = -1;
        }

        public void OpenPrefs() { dialog = Dlg.Prefs; openMenu = -1; }
        public void OpenPromotion() { dialog = Dlg.Promotion; openMenu = -1; }
        public void OpenAbout() { dialog = Dlg.About; openMenu = -1; }
        public void OpenDrawOffer() { dialog = Dlg.DrawOffer; openMenu = -1; }

        static Texture2D RoundTex(Color c, int size = 32, int radius = 10)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0, Mathf.Max(radius - x - 0.5f, x + 0.5f - (size - radius)));
                    float dy = Mathf.Max(0, Mathf.Max(radius - y - 0.5f, y + 0.5f - (size - radius)));
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    var cc = c; cc.a *= Mathf.Clamp01(radius - d + 0.5f);
                    px[y * size + x] = cc;
                }
            t.SetPixels(px); t.Apply();
            return t;
        }

        static Texture2D Flat(Color c)
        {
            var t = new Texture2D(2, 2);
            t.SetPixels(new[] { c, c, c, c }); t.Apply();
            return t;
        }

        void Styles()
        {
            if (stylesReady) return;
            stylesReady = true;
            texRound = RoundTex(Color.white);
            texFlat = Flat(new Color(1, 1, 1, 0.93f));
            texDark = RoundTex(new Color(0.2f, 0.45f, 0.95f, 1f));
            texTail = Flat(Color.white);
            var dark = new Color(0.16f, 0.15f, 0.22f);

            bar = new GUIStyle { normal = { background = texFlat } };
            menuBtn = new GUIStyle(GUI.skin.label) { fontSize = 14, alignment = TextAnchor.MiddleCenter, padding = new RectOffset(10, 10, 2, 2), normal = { textColor = dark }, hover = { textColor = new Color(0.1f, 0.35f, 0.9f) } };
            menuBtnOpen = new GUIStyle(menuBtn) { normal = { background = texDark, textColor = Color.white } };
            item = new GUIStyle(GUI.skin.label) { fontSize = 14, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(14, 10, 2, 2), normal = { textColor = dark }, hover = { background = texDark, textColor = Color.white } };
            itemOff = new GUIStyle(item) { normal = { textColor = new Color(0.6f, 0.6f, 0.65f) }, hover = { textColor = new Color(0.6f, 0.6f, 0.65f), background = null } };
            title = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, normal = { textColor = dark } };
            hint = new GUIStyle(GUI.skin.label) { fontSize = 12, alignment = TextAnchor.MiddleLeft, normal = { textColor = new Color(0.25f, 0.25f, 0.35f) } };
            bubble = new GUIStyle { normal = { background = texRound, textColor = dark }, border = new RectOffset(12, 12, 12, 12), padding = new RectOffset(10, 10, 5, 6), fontSize = 14, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false };
            comic = new GUIStyle(GUI.skin.label) { fontSize = 40, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            big = new GUIStyle(GUI.skin.label) { fontSize = 30, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            panel = new GUIStyle { normal = { background = texRound }, border = new RectOffset(12, 12, 12, 12), padding = new RectOffset(18, 18, 14, 14) };
            label = new GUIStyle(GUI.skin.label) { fontSize = 14, normal = { textColor = dark }, wordWrap = true };
            small = new GUIStyle(label) { fontSize = 12, normal = { textColor = new Color(0.35f, 0.35f, 0.45f) } };
            header = new GUIStyle(label) { fontSize = 18, fontStyle = FontStyle.Bold };
            var texBtn = RoundTex(new Color(0.87f, 0.89f, 0.95f));
            var texBtnHover = RoundTex(new Color(0.76f, 0.82f, 0.96f));
            btn = new GUIStyle(GUI.skin.button) { fontSize = 14, padding = new RectOffset(10, 10, 6, 6), border = new RectOffset(12, 12, 12, 12), normal = { background = texBtn, textColor = dark }, hover = { background = texBtnHover, textColor = dark }, active = { background = texBtnHover, textColor = dark } };
            btnSel = new GUIStyle(btn) { fontStyle = FontStyle.Bold, normal = { background = texDark, textColor = Color.white }, hover = { background = texDark, textColor = Color.white }, active = { background = texDark, textColor = Color.white } };
            logRow = new GUIStyle(label) { fontSize = 13, wordWrap = false };
            tail = new GUIStyle { normal = { background = texTail } };
            shadowBox = new GUIStyle { normal = { background = texRound }, border = new RectOffset(12, 12, 12, 12) };
            // Schalter mit dunkler Schrift (die Standardschrift war auf dem weißen Dialog zu hell)
            toggle = new GUIStyle(GUI.skin.toggle) { fontSize = 14 };
            toggle.normal.textColor = toggle.onNormal.textColor = dark;
            toggle.hover.textColor = toggle.onHover.textColor = new Color(0.1f, 0.3f, 0.8f);
            toggle.active.textColor = toggle.onActive.textColor = dark;
            toggle.focused.textColor = toggle.onFocused.textColor = dark;
            checkOff = new GUIStyle(label) { fontSize = 14, padding = new RectOffset(4, 4, 3, 3), wordWrap = false, normal = { textColor = dark }, hover = { textColor = new Color(0.1f, 0.3f, 0.8f) } };
            checkOn = new GUIStyle(checkOff) { fontStyle = FontStyle.Bold, normal = { textColor = new Color(0.1f, 0.42f, 0.2f) }, hover = { textColor = new Color(0.1f, 0.3f, 0.8f) } };
        }

        void OnGUI()
        {
            Styles();
            var gc = GameController.I;
            if (gc == null) return;
            s = Mathf.Clamp(Screen.height / 800f, 0.85f, 2.2f);
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(s, s, 1));
            float W = Screen.width / s, H = Screen.height / s;
            if (Event.current.type == EventType.Layout) { uiRects.Clear(); }
            if (Event.current.type == EventType.Repaint) FramesDrawn++;

            if (AlbumView.I != null && AlbumView.I.Open)
            {
                gc.InputBlocked = true;
                DrawAlbum(W, H);
                return;
            }
            gc.InputBlocked = dialog != Dlg.None;
            if (gc.PendingPromoFrom >= 0 && dialog != Dlg.Promotion) dialog = Dlg.Promotion;

            DrawEdgeLabels(gc);
            DrawBubbles(gc);
            DrawPopups();
            DrawMessage(gc, W);
            DrawTopBar(gc, W);
            if (Settings.ShowLog) DrawLog(gc, W, H);
            DrawFooter(gc, W, H);
            if (openMenu >= 0) DrawMenu(gc, W);
            if (dialog != Dlg.None) DrawDialog(gc, W, H);
        }

        void AddRect(Rect r) { uiRects.Add(r); }

        Vector2? ToGui(Vector3 world)
        {
            var cam = CameraRig.I != null ? CameraRig.I.Cam : null;
            if (cam == null) return null;
            var sp = cam.WorldToScreenPoint(world);
            if (sp.z < 0) return null;
            return new Vector2(sp.x / s, (Screen.height - sp.y) / s);
        }

        void Outlined(Rect r, string text, GUIStyle st, Color col, Color outline, float w = 2f)
        {
            var c0 = st.normal.textColor;
            st.normal.textColor = outline;
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4;
                GUI.Label(new Rect(r.x + Mathf.Cos(a) * w, r.y + Mathf.Sin(a) * w, r.width, r.height), text, st);
            }
            st.normal.textColor = col;
            GUI.Label(r, text, st);
            st.normal.textColor = c0;
        }

        // ---------------- Welt-Beschriftungen ----------------

        void DrawEdgeLabels(GameController gc)
        {
            if (!Settings.EdgeLabels) return;
            var st = small;
            int fs = st.fontSize;
            st.fontSize = 13;
            st.alignment = TextAnchor.MiddleCenter;
            for (int i = 0; i < 8; i++)
            {
                bool flip = CameraRig.I != null && CameraRig.I.SpinBase > 90f;
                var a = ToGui(new Vector3(i - 3.5f, 0, flip ? 4.3f : -4.3f));
                var b = ToGui(new Vector3(flip ? 4.3f : -4.3f, 0, i - 3.5f));
                if (a.HasValue) { Outlined(new Rect(a.Value.x - 15, a.Value.y - 10, 30, 20), ((char)('a' + i)).ToString(), st, Color.white, new Color(0, 0, 0, 0.6f), 1.2f); LabelsDrawn++; }
                if (b.HasValue) { Outlined(new Rect(b.Value.x - 15, b.Value.y - 10, 30, 20), (i + 1).ToString(), st, Color.white, new Color(0, 0, 0, 0.6f), 1.2f); LabelsDrawn++; }
            }
            st.fontSize = fs;
            st.alignment = TextAnchor.UpperLeft;
        }

        void DrawBubbles(GameController gc)
        {
            float now = Time.time;
            var list = new List<Creature>();
            foreach (var c in gc.Board.Grid) if (c != null && c.Bubble != null && c.BubbleUntil > now) list.Add(c);
            foreach (var c in gc.Board.CapturedBy) if (c != null && c.Bubble != null && c.BubbleUntil > now) list.Add(c);
            foreach (var c in list)
            {
                var p = ToGui(c.TopWorld);
                if (!p.HasValue) continue;
                var size = bubble.CalcSize(new GUIContent(c.Bubble));
                var r = new Rect(p.Value.x - size.x / 2, Mathf.Max(38f, p.Value.y - size.y - 12), size.x, size.y);
                var col = GUI.color;
                float remain = c.BubbleUntil - now;
                GUI.color = new Color(c.BubbleColor.r, c.BubbleColor.g, c.BubbleColor.b, Mathf.Clamp01(remain * 4));
                var bc = GUI.color;
                GUI.color = new Color(0.15f, 0.1f, 0.3f, 0.35f * bc.a);
                GUI.Box(new Rect(r.x - 1.5f, r.y - 1.5f, r.width + 3f, r.height + 3f), GUIContent.none, shadowBox);
                GUI.Box(new Rect(p.Value.x - 5, r.yMax - 4, 10, 11), GUIContent.none, tail);
                GUI.color = bc;
                GUI.Box(new Rect(p.Value.x - 4, r.yMax - 4, 8, 10), GUIContent.none, tail);
                GUI.Box(r, c.Bubble, bubble);
                GUI.color = col;
                BubblesDrawn++;
            }
        }

        void DrawPopups()
        {
            float now = Time.time;
            for (int i = popups.Count - 1; i >= 0; i--)
            {
                var pp = popups[i];
                float k = (now - pp.T0) / pp.Dur;
                if (k >= 1) { popups.RemoveAt(i); continue; }
                var p = ToGui(pp.World + Vector3.up * k * 0.6f);
                if (!p.HasValue) continue;
                float pop = Anim.BackOut(Mathf.Clamp01(k * 4f));
                int size = Mathf.RoundToInt(38 * pp.Size * Mathf.Lerp(0.3f, 1f, pop));
                comic.fontSize = Mathf.Max(8, size);
                var r = new Rect(p.Value.x - 200, p.Value.y - 40, 400, 80);
                var col = Color.Lerp(pp.Col, Color.white, 0.25f);
                col.a = k > 0.75f ? (1 - k) / 0.25f : 1f;
                var m = GUI.matrix;
                GUIUtility.RotateAroundPivot(Mathf.Sin(pp.T0 * 7f) * 10f, p.Value * s);
                Outlined(r, pp.Text, comic, col, new Color(0.15f, 0.05f, 0.1f, col.a), 3f);
                GUI.matrix = m;
                PopupsDrawn++;
            }
        }

        void DrawMessage(GameController gc, float W)
        {
            string msg = null;
            if (gc.Result != 0) msg = gc.ResultText;
            else if (Time.time < gc.MessageUntil) msg = gc.Message;
            if (string.IsNullOrEmpty(msg)) return;
            Outlined(new Rect(0, 44, W, 50), msg, big, new Color(1f, 0.97f, 0.85f), new Color(0.2f, 0.1f, 0.3f, 0.9f), 2.5f);
            if (gc.Result == 3 && !string.IsNullOrEmpty(gc.ResultReason))
            {
                var st = new GUIStyle(big) { fontSize = 16 };
                Outlined(new Rect(0, 90, W, 26), "(" + gc.ResultReason + ")", st, new Color(1f, 0.97f, 0.85f), new Color(0.2f, 0.1f, 0.3f, 0.9f), 1.5f);
            }
        }

        // ---------------- Monster-Album ----------------

        void DrawAlbum(float W, float H)
        {
            var album = AlbumView.I;
            Vector2 G(Vector3 world)
            {
                var sp = album.Cam.WorldToScreenPoint(world);
                return new Vector2(sp.x / s, (Screen.height - sp.y) / s);
            }

            // Titel "Monster-Chess" in bunten Comic-Buchstaben
            const string title = "Monster-Chess";
            Color[] cols =
            {
                new Color(1f, 0.55f, 0.15f), new Color(1f, 0.78f, 0.15f), new Color(0.35f, 0.62f, 1f), new Color(0.62f, 0.42f, 0.98f),
                new Color(0.15f, 0.8f, 0.8f), new Color(1f, 0.45f, 0.65f)
            };
            var ts = new GUIStyle(comic) { fontSize = Mathf.RoundToInt(Mathf.Clamp(H * 0.085f, 34f, 76f)), alignment = TextAnchor.MiddleCenter };
            float total = 0;
            var widths = new float[title.Length];
            for (int i = 0; i < title.Length; i++) { widths[i] = ts.CalcSize(new GUIContent(title[i].ToString())).x * 0.92f; total += widths[i]; }
            float x = W / 2 - total / 2;
            float ty = H * 0.035f;
            for (int i = 0; i < title.Length; i++)
            {
                float bob = Mathf.Sin(Time.time * 3f + i * 0.6f) * 3f;
                Outlined(new Rect(x - 10, ty + bob, widths[i] + 20, ts.fontSize * 1.3f), title[i].ToString(), ts, cols[i % cols.Length], new Color(0.16f, 0.09f, 0.16f), 3.5f);
                x += widths[i];
            }
            var sub = new GUIStyle(label) { fontSize = Mathf.RoundToInt(Mathf.Clamp(H * 0.024f, 13f, 22f)), alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, normal = { textColor = new Color(0.32f, 0.3f, 0.42f) }, wordWrap = false };
            GUI.Label(new Rect(0, ty + ts.fontSize * 1.25f, W, 28), "Die Monster und ihre Schachfiguren – klick sie an!", sub);

            // Team-Überschriften
            var cap = new GUIStyle(label) { fontSize = 15, fontStyle = FontStyle.Bold, wordWrap = false };
            string[] caps = { "Team Sonne · spielt Weiß", "Team Mond · spielt Schwarz" };
            Color[] capCols = { new Color(0.85f, 0.42f, 0.05f), new Color(0.42f, 0.28f, 0.8f) };
            for (int r = 0; r < 2; r++)
            {
                var p = G(album.TeamCaptionWorld[r]);
                cap.normal.textColor = capCols[r];
                GUI.Label(new Rect(p.x, p.y - 12, 400, 24), caps[r], cap);
            }

            // Namen unter den Monstern
            var nameSt = new GUIStyle(label) { fontSize = 14, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperCenter, wordWrap = false, normal = { textColor = new Color(0.2f, 0.18f, 0.28f) } };
            var pieceSt = new GUIStyle(label) { fontSize = 12, alignment = TextAnchor.UpperCenter, wordWrap = false, normal = { textColor = new Color(0.42f, 0.4f, 0.52f) } };
            for (int i = 0; i < album.Names.Length; i++)
            {
                if (album.Names[i] == null) continue;
                var p = G(album.LabelWorld[i]);
                GUI.Label(new Rect(p.x - 90, p.y, 180, 26), album.Names[i], nameSt);
                GUI.Label(new Rect(p.x - 90, p.y + 16, 180, 24), album.Pieces[i], pieceSt);
            }

            // Sprechblasen der Album-Monster
            float now = Time.time;
            foreach (var c in album.Creatures)
            {
                if (c == null || c.Bubble == null || c.BubbleUntil <= now) continue;
                var p = G(c.transform.position + Vector3.up * (c.HeadTop * c.Scale + c.Hop + 0.05f));
                var size = bubble.CalcSize(new GUIContent(c.Bubble));
                var r = new Rect(Mathf.Clamp(p.x - size.x / 2, 4, W - size.x - 4), Mathf.Max(4f, p.y - size.y - 10), size.x, size.y);
                GUI.Box(new Rect(r.x - 1.5f, r.y - 1.5f, r.width + 3f, r.height + 3f), GUIContent.none, shadowBox);
                GUI.Box(r, c.Bubble, bubble);
            }

            var bs = new GUIStyle(btnSel) { fontSize = 20, fontStyle = FontStyle.Bold };
            if (GUI.Button(new Rect(W / 2 - 120, H - H * 0.1f - 8, 240, 48), "Los geht's!", bs) ||
                (Event.current.type == EventType.KeyDown && (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.Escape)))
            {
                album.Close();
            }
        }

        // ---------------- Menüleiste ----------------

        static readonly string[] MenuNames = { "Spiel", "Züge", "Darstellung" };

        void DrawTopBar(GameController gc, float W)
        {
            var r = new Rect(0, 0, W, 32);
            GUI.Box(r, GUIContent.none, bar);
            AddRect(r);
            float x = 8;
            for (int i = 0; i < MenuNames.Length; i++)
            {
                var size = menuBtn.CalcSize(new GUIContent(MenuNames[i]));
                var br = new Rect(x, 3, size.x + 6, 26);
                if (GUI.Button(br, MenuNames[i], openMenu == i ? menuBtnOpen : menuBtn))
                    openMenu = openMenu == i ? -1 : i;
                x += br.width + 2;
            }
            MenuDrawn = true;
            string t = "Monster-Chess  ·  " + gc.PlayersLine + "  ·  " + gc.StatusLine;
            LastTitleDrawn = t;
            GUI.Label(new Rect(0, 0, W, 32), t, title);

            if (gc.Thinking && gc.Result == 0)
            {
                int dots = (int)(Time.time * 3) % 4;
                var tr = new Rect(W - 230, 0, 220, 32);
                var st = new GUIStyle(hint) { alignment = TextAnchor.MiddleRight, fontStyle = FontStyle.Italic };
                GUI.Label(tr, "Computer denkt nach" + new string('.', dots), st);
            }
            else
            {
                var tr = new Rect(W - 430, 0, 420, 32);
                var st = new GUIStyle(hint) { alignment = TextAnchor.MiddleRight };
                GUI.Label(tr, EngineRunner.LevelText(Settings.Level), st);
            }
        }

        void DrawMenu(GameController gc, float W)
        {
            var items = new List<(string text, bool enabled, System.Action act)>();
            switch (openMenu)
            {
                case 0:
                    items.Add(("Neu …                 ⌘N", true, () => OpenNewGame()));
                    items.Add(("Remis anbieten", gc.Result == 0 && !gc.Animating, () => gc.OfferDraw()));
                    items.Add(("Aufgeben", gc.CanResign, () => gc.Resign()));
                    items.Add(("Einstellungen …       ⌘,", true, () => OpenPrefs()));
                    items.Add(("Über Monster-Chess …", true, () => OpenAbout()));
                    items.Add(("„Monster-Chess“ beenden   ⌘Q", true, () => Application.Quit()));
                    break;
                case 1:
                    items.Add(("Zug zurücknehmen        ⌘Z", gc.CanUndo, () => gc.Undo()));
                    items.Add(("Tipp zeigen             ⌘]", gc.CanHint, () => gc.ShowHint()));
                    items.Add(("Letzten Zug zeigen      ⌘[", gc.Moves.Count > 0, () => gc.ShowLastMoveArrow()));
                    break;
                default:
                    items.Add(((Settings.ShowLog ? "✓ " : "    ") + "Zugliste               ⌘L", true, () => { Settings.ShowLog = !Settings.ShowLog; Settings.Save(); }));
                    items.Add(("    Vollbildmodus         ⌃⌘F", true, () => Screen.fullScreen = !Screen.fullScreen));
                    items.Add(((Settings.EdgeLabels ? "✓ " : "    ") + "Feldnamen am Rand", true, () => { Settings.EdgeLabels = !Settings.EdgeLabels; Settings.Save(); }));
                    items.Add(("    Brett umdrehen", true, () => CameraRig.I.SetSide(CameraRig.I.SpinBase < 90 ? 1 : 0, false)));
                    items.Add(("    Kamera zurücksetzen", true, () => CameraRig.I.ResetView()));
                    items.Add(("    Monster-Album …", true, () => AlbumView.I?.Show()));
                    break;
            }
            float x = 8;
            for (int i = 0; i < openMenu; i++) x += menuBtn.CalcSize(new GUIContent(MenuNames[i])).x + 8;
            var r = new Rect(x, 32, 270, items.Count * 28 + 12);
            GUI.Box(r, GUIContent.none, panel);
            AddRect(r);
            for (int i = 0; i < items.Count; i++)
            {
                var ir = new Rect(r.x + 4, r.y + 6 + i * 28, r.width - 8, 28);
                if (GUI.Button(ir, items[i].text, items[i].enabled ? item : itemOff) && items[i].enabled)
                {
                    openMenu = -1;
                    items[i].act();
                }
            }
            if (Event.current.type == EventType.MouseDown && !r.Contains(Event.current.mousePosition) && Event.current.mousePosition.y > 32)
            {
                openMenu = -1;
            }
        }

        // ---------------- Spielprotokoll ----------------

        void DrawLog(GameController gc, float W, float H)
        {
            var r = new Rect(W - 250, 44, 240, H - 44 - 40);
            GUI.Box(r, GUIContent.none, panel);
            AddRect(r);
            GUI.Label(new Rect(r.x + 14, r.y + 6, r.width - 28, 30), "Zugliste", header);
            int rows = (gc.MoveTexts.Count + 1) / 2;
            var view = new Rect(r.x + 8, r.y + 38, r.width - 16, r.height - 70);
            var content = new Rect(0, 0, view.width - 18, Mathf.Max(view.height, rows * 22 + 6));
            if (Event.current.type == EventType.Layout && gc.MoveTexts.Count != lastLogCount) { logScroll.y = 99999; lastLogCount = gc.MoveTexts.Count; }
            logScroll = GUI.BeginScrollView(view, logScroll, content);
            for (int i = 0; i < rows; i++)
            {
                GUI.Label(new Rect(4, i * 22, 34, 22), (i + 1) + ".", logRow);
                GUI.Label(new Rect(38, i * 22, 90, 22), gc.MoveTexts[i * 2], logRow);
                if (i * 2 + 1 < gc.MoveTexts.Count) GUI.Label(new Rect(124, i * 22, 90, 22), gc.MoveTexts[i * 2 + 1], logRow);
            }
            GUI.EndScrollView();
            string foot = "Tipps: " + gc.Hints + "   ·   Zurückgenommen: " + gc.Undos;
            GUI.Label(new Rect(r.x + 14, r.yMax - 30, r.width - 20, 22), foot, small);
            LogDrawn = true;
        }

        int lastLogCount = -1;

        void DrawFooter(GameController gc, float W, float H)
        {
            var r = new Rect(0, H - 26, W, 26);
            GUI.Box(r, GUIContent.none, bar);
            string text = gc.Animating ? "Leertaste halten: Kampf vorspulen"
                : "Monster anklicken (oder ziehen), dann Zielfeld  ·  Am Brettrand ziehen: Brett drehen  ·  Mini-Monster am Rand anklicken: Umwandlungsfigur wählen";
            GUI.Label(new Rect(10, H - 26, W - 20, 26), text, hint);
            AddRect(r);
        }

        // ---------------- Dialoge ----------------

        void DrawDialog(GameController gc, float W, float H)
        {
            var dim = GUI.color;
            GUI.color = new Color(0.1f, 0.1f, 0.2f, 0.45f);
            GUI.DrawTexture(new Rect(0, 0, W, H), Texture2D.whiteTexture);
            GUI.color = dim;
            switch (dialog)
            {
                case Dlg.NewGame: DrawNewGame(gc, W, H); break;
                case Dlg.Prefs: DrawPrefs(gc, W, H); break;
                case Dlg.Promotion: DrawPromotion(gc, W, H); break;
                case Dlg.DrawOffer: DrawDrawOffer(gc, W, H); break;
                case Dlg.About: DrawAbout(W, H); break;
            }
        }

        void DrawNewGame(GameController gc, float W, float H)
        {
            var r = new Rect(W / 2 - 230, H / 2 - 190, 460, 380);
            GUILayout.BeginArea(r, panel);
            GUILayout.Label("Neue Partie", header);
            GUILayout.Space(8);
            GUILayout.Label("Wer spielt?", label);
            for (int row = 0; row < 2; row++)
            {
                GUILayout.BeginHorizontal();
                for (int col = 0; col < 2; col++)
                {
                    int i = row * 2 + col;
                    if (GUILayout.Button(Settings.ModeNames[i], newMode == i ? btnSel : btn, GUILayout.Width(205))) newMode = i;
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.Space(8);
            LevelSlider(ref newLevel);
            GUILayout.FlexibleSpace();
            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Abbrechen", btn, GUILayout.Width(120))) dialog = Dlg.None;
            if (GUILayout.Button("Starten", btnSel, GUILayout.Width(120)))
            {
                dialog = Dlg.None;
                gc.NewGame(newMode, newLevel);
            }
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        void LevelSlider(ref int level)
        {
            GUILayout.Label(EngineRunner.LevelText(level), label);
            GUILayout.Label(EngineRunner.LevelDetail, small);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Leicht", small, GUILayout.Width(70));
            level = Mathf.RoundToInt(GUILayout.HorizontalSlider(level, EngineRunner.MinLevel, EngineRunner.MaxLevel, GUILayout.Width(260)));
            GUILayout.Label("Schwer", small, GUILayout.Width(60));
            GUILayout.EndHorizontal();
        }

        /// Gut lesbarer Schalter: dunkle Schrift, deutlich ✓ (an) oder ○ (aus).
        bool Check(bool value, string text)
        {
            var st = value ? checkOn : checkOff;
            if (GUILayout.Button((value ? "✓  " : "○  ") + text, st)) value = !value;
            return value;
        }

        int Choice(string[] names, int current, float width)
        {
            GUILayout.BeginHorizontal();
            for (int i = 0; i < names.Length; i++)
                if (GUILayout.Button(names[i], current == i ? btnSel : btn, GUILayout.Width(width))) current = i;
            GUILayout.EndHorizontal();
            return current;
        }

        void DrawPrefs(GameController gc, float W, float H)
        {
            var r = new Rect(W / 2 - 270, H / 2 - 295, 540, 590);
            GUILayout.BeginArea(r, panel);
            GUILayout.Label("Einstellungen", header);
            GUILayout.Space(6);
            GUILayout.Label("Brett:", label);
            int b = Choice(BoardView.StyleNames, Settings.BoardStyle, 110);
            if (b != Settings.BoardStyle) { Settings.BoardStyle = b; gc.Board.SetStyle(b); Settings.Save(); }
            GUILayout.Label("Monster-Haut:", label);
            int sk = Choice(CreatureFactory.SkinNames, Settings.Skin, 88);
            if (sk != Settings.Skin) { Settings.Skin = sk; CreatureFactory.Skin = sk; gc.RebuildCreatures(); Settings.Save(); }
            GUILayout.Space(6);
            int lv = Settings.Level;
            LevelSlider(ref lv);
            if (lv != Settings.Level) { Settings.Level = lv; Settings.Save(); }
            GUILayout.Space(6);
            GUILayout.Label("Vorlesen:", label);
            Settings.SpeakComputer = Check(Settings.SpeakComputer, "Computerzüge vorlesen");
            Settings.SpeakHuman = Check(Settings.SpeakHuman, "Eigene Züge vorlesen");
            GUILayout.Space(6);
            GUILayout.Label("Spaß:", label);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Gags:", small, GUILayout.Width(50));
            Settings.Gags = Choice(Settings.GagNames, Settings.Gags, 90);
            GUILayout.EndHorizontal();
            Settings.LongFights = Check(Settings.LongFights, "Lange Kampf-Animationen");
            Settings.ShowMoves = Check(Settings.ShowMoves, "Mögliche Züge anzeigen");
            Settings.Sound = Check(Settings.Sound, "Geräusche");
            Settings.ShowAlbum = Check(Settings.ShowAlbum, "Monster-Album beim Start zeigen");
            Settings.CameraRide = Check(Settings.CameraRide, "Kamerafahrt bei jedem Zug");
            if (Sfx.I != null) Sfx.I.Enabled = Settings.Sound;
            if (Battle.I != null) Battle.I.LongFights = Settings.LongFights;
            GUILayout.FlexibleSpace();
            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("OK", btnSel, GUILayout.Width(120))) { Settings.Save(); dialog = Dlg.None; }
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        public const string SourceUrl = "https://github.com/murlischubert/monster-chess";

        /// Rechtliche Hinweise nach Abschnitt 5 der AGPL: Urheberrecht, keine Garantie, Lizenz, Quelltext.
        void DrawAbout(float W, float H)
        {
            var r = new Rect(W / 2 - 250, H / 2 - 150, 500, 300);
            GUILayout.BeginArea(r, panel);
            GUILayout.Label("Monster-Chess " + Application.version, header);
            GUILayout.Space(6);
            GUILayout.Label("Copyright © 2026 Monster-Chess-Mitwirkende", label);
            GUILayout.Space(6);
            GUILayout.Label("Freie Software unter der GNU Affero General Public License, Version 3. Du darfst das Spiel nach den Bedingungen dieser Lizenz weitergeben und verändern. Es kommt ohne jede Garantie.", label);
            GUILayout.Space(6);
            GUILayout.Label("Quelltext und Lizenztext:", label);
            if (GUILayout.Button(SourceUrl, btn)) Application.OpenURL(SourceUrl);
            GUILayout.FlexibleSpace();
            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("OK", btnSel, GUILayout.Width(120))) dialog = Dlg.None;
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        void DrawDrawOffer(GameController gc, float W, float H)
        {
            var r = new Rect(W / 2 - 200, H / 2 - 70, 400, 140);
            GUILayout.BeginArea(r, panel);
            GUILayout.Label("Unentschieden – einverstanden?", header);
            GUILayout.FlexibleSpace();
            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Weiterspielen", btn, GUILayout.Width(120))) { dialog = Dlg.None; gc.ShowMessage("Weiter geht's!", 2f); }
            if (GUILayout.Button("Einverstanden", btnSel, GUILayout.Width(120))) { dialog = Dlg.None; gc.AcceptDraw(); }
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        void DrawPromotion(GameController gc, float W, float H)
        {
            var r = new Rect(W / 2 - 250, H / 2 - 95, 500, 190);
            GUILayout.BeginArea(r, panel);
            GUILayout.Label("Bauer umwandeln in:", header);
            GUILayout.Space(10);
            GUILayout.BeginHorizontal();
            int[] types = { C.Queen, C.Rook, C.Bishop, C.Knight };
            string[] names = { "Dame", "Turm", "Läufer", "Springer" };
            for (int i = 0; i < 4; i++)
            {
                if (GUILayout.Button(names[i] + "\n" + CreatureFactory.Nicknames[types[i]], i == 0 ? btnSel : btn, GUILayout.Width(110), GUILayout.Height(60)))
                {
                    dialog = Dlg.None;
                    gc.ChoosePromotion(types[i]);
                }
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(8);
            if (GUILayout.Button("Abbrechen", btn, GUILayout.Width(120))) { dialog = Dlg.None; gc.CancelPromotion(); }
            GUILayout.EndArea();
        }
    }
}
