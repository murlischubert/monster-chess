// SPDX-License-Identifier: AGPL-3.0-only
// Brett, Boden, Markierungen (Auswahl, Zielfelder, Pfeile, Schach-Leuchten) und die Bank für geschlagene Monster.
using System.Collections.Generic;
using MonsterChess.Engine;
using UnityEngine;

namespace MonsterChess
{
    public class BoardView : MonoBehaviour
    {
        public static readonly string[] StyleNames = { "Holz", "Marmor", "Metall", "Wiese" };
        static readonly string[] StyleFiles = { "BoardWood", "BoardMarble", "BoardMetal", "BoardGrass" };

        public readonly Creature[] Grid = new Creature[64];
        public readonly List<Creature> CapturedBy = new List<Creature>(); // alle geschlagenen
        public readonly List<Creature>[] Bench = { new List<Creature>(), new List<Creature>() }; // [Farbe des Geschlagenen]
        public Transform CreatureRoot;

        MeshRenderer boardRenderer;
        Transform selRing, checkGlow, hover;
        readonly List<Transform> dots = new List<Transform>();
        GameObject lastArrow, hintArrow;
        float pulse;

        public const float FloorY = -0.4f;

        public static Vector3 SquarePos(int sq) => new Vector3(C.File(sq) - 3.5f, 0, C.Rank(sq) - 3.5f);

        public static int SquareAt(Vector3 world)
        {
            int f = Mathf.FloorToInt(world.x + 4f), r = Mathf.FloorToInt(world.z + 4f);
            if (f < 0 || f > 7 || r < 0 || r > 7) return -1;
            return C.Sq(f, r);
        }

        public void Build(int style)
        {
            CreatureRoot = new GameObject("creatures").transform;
            CreatureRoot.SetParent(transform, false);

            var board = new GameObject("board");
            board.transform.SetParent(transform, false);
            board.AddComponent<MeshFilter>().sharedMesh = MeshGen.Board;
            boardRenderer = board.AddComponent<MeshRenderer>();
            boardRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            SetStyle(style);

            // Boden
            var floor = new GameObject("floor");
            floor.transform.SetParent(transform, false);
            floor.transform.localPosition = new Vector3(0, FloorY, 0);
            floor.transform.localScale = new Vector3(80, 1, 80);
            floor.AddComponent<MeshFilter>().sharedMesh = MeshGen.Quad;
            var fr = floor.AddComponent<MeshRenderer>();
            fr.sharedMaterial = Mats.Toon(new Color(0.55f, 0.77f, 0.62f), null, 0, 0.0f, 0.0f);
            fr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // weicher Schatten unter dem Brett
            var sh = Flat("boardShadow", Mats.Unlit(FxTex.Round, new Color(0.1f, 0.1f, 0.25f, 0.35f), false, false, -60), new Vector3(0, FloorY + 0.01f, 0), new Vector3(15, 1, 15));
            sh.GetComponent<MeshRenderer>().receiveShadows = false;

            selRing = Flat("selection", Mats.Unlit(Mats.Load("SelectionRing"), new Color(1f, 0.95f, 0.5f, 1f), true, false, -40), Vector3.zero, Vector3.one * 1.1f);
            selRing.gameObject.SetActive(false);
            checkGlow = Flat("check", Mats.Unlit(FxTex.Round, new Color(1f, 0.15f, 0.1f, 0.9f), true, false, -41), Vector3.zero, Vector3.one * 1.5f);
            checkGlow.gameObject.SetActive(false);
            hover = Flat("hover", Mats.Unlit(FxTex.White, new Color(1f, 1f, 1f, 0.16f), false, false, -45), Vector3.zero, Vector3.one * 0.98f);
            hover.gameObject.SetActive(false);
        }

        public void SetStyle(int style)
        {
            style = Mathf.Clamp(style, 0, StyleFiles.Length - 1);
            var tex = Mats.Load(StyleFiles[style]);
            boardRenderer.sharedMaterial = Mats.Toon(Color.white, tex, 1f, style == 1 || style == 2 ? 0.5f : 0.15f, 0.05f);
        }

        Transform Flat(string name, Material mat, Vector3 pos, Vector3 scale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = MeshGen.Quad;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go.transform;
        }

        // ---------------- Markierungen ----------------

        public void ShowSelection(int sq)
        {
            selRing.gameObject.SetActive(sq >= 0);
            if (sq >= 0) selRing.localPosition = SquarePos(sq) + Vector3.up * 0.02f;
        }

        public void ShowTargets(IList<int> squares, IList<bool> captures)
        {
            while (dots.Count < squares.Count)
                dots.Add(Flat("dot", Mats.Unlit(FxTex.Dot, new Color(0.2f, 0.85f, 0.45f, 0.55f), false, false, -42), Vector3.zero, Vector3.one * 0.3f));
            for (int i = 0; i < dots.Count; i++)
            {
                bool on = i < squares.Count;
                dots[i].gameObject.SetActive(on);
                if (!on) continue;
                dots[i].localPosition = SquarePos(squares[i]) + Vector3.up * 0.018f;
                bool cap = captures != null && i < captures.Count && captures[i];
                dots[i].localScale = Vector3.one * (cap ? 0.95f : 0.3f);
                dots[i].GetComponent<MeshRenderer>().sharedMaterial = cap
                    ? Mats.Unlit(Mats.Load("SelectionRing"), new Color(1f, 0.35f, 0.3f, 1f), true, false, -42)
                    : Mats.Unlit(FxTex.Dot, new Color(0.2f, 0.85f, 0.45f, 0.55f), false, false, -42);
            }
        }

        public void ShowHover(int sq)
        {
            hover.gameObject.SetActive(sq >= 0);
            if (sq >= 0) hover.localPosition = SquarePos(sq) + Vector3.up * 0.015f;
        }

        public void ShowCheck(int kingSq)
        {
            checkGlow.gameObject.SetActive(kingSq >= 0);
            if (kingSq >= 0) checkGlow.localPosition = SquarePos(kingSq) + Vector3.up * 0.016f;
        }

        GameObject MakeArrow(int from, int to, Color fill, string outlineTex)
        {
            var root = new GameObject("arrow");
            root.transform.SetParent(transform, false);
            Vector3 a = SquarePos(from), b = SquarePos(to);
            var d = b - a;
            float len = d.magnitude;
            root.transform.localPosition = a + Vector3.up * 0.03f;
            root.transform.localRotation = Quaternion.Euler(0, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 0);
            const float head = 0.62f;
            // Schaft
            var stem = new GameObject("stem");
            stem.transform.SetParent(root.transform, false);
            stem.transform.localPosition = new Vector3(0, 0, (len - head * 0.56f) * 0.5f);
            stem.transform.localScale = new Vector3(0.2f, 1, Mathf.Max(0.05f, len - head * 0.56f));
            stem.AddComponent<MeshFilter>().sharedMesh = MeshGen.Quad;
            stem.AddComponent<MeshRenderer>().sharedMaterial = Mats.Unlit(FxTex.White, fill, false, false, -30);
            // Kopf: gefülltes Dreieck mit dunklem Umriss
            var headGo = new GameObject("head");
            headGo.transform.SetParent(root.transform, false);
            headGo.transform.localPosition = new Vector3(0, 0.002f, len - head * 0.40f);
            headGo.transform.localScale = Vector3.one * head;
            headGo.AddComponent<MeshFilter>().sharedMesh = ArrowHeadMesh;
            headGo.AddComponent<MeshRenderer>().sharedMaterial = Mats.Unlit(FxTex.White, fill, false, false, -29);
            var outline = new GameObject("outline");
            outline.transform.SetParent(headGo.transform, false);
            outline.transform.localPosition = new Vector3(0, 0.003f, 0);
            outline.AddComponent<MeshFilter>().sharedMesh = MeshGen.Quad;
            outline.AddComponent<MeshRenderer>().sharedMaterial = Mats.Unlit(Mats.Load(outlineTex), new Color(1, 1, 1, 0.9f), false, false, -28);
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>())
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            return root;
        }

        static Mesh arrowHead;
        static Mesh ArrowHeadMesh
        {
            get
            {
                if (arrowHead != null) return arrowHead;
                arrowHead = new Mesh();
                // Dreieck, Spitze = +z; gleiche Eckpunkte wie MakeTextures.ArrowOutline
                var v = new[] { new Vector3(0, 0, 0.40f), new Vector3(0.38f, 0, -0.16f), new Vector3(-0.38f, 0, -0.16f) };
                arrowHead.vertices = v;
                var cols = new Color[v.Length];
                for (int i = 0; i < cols.Length; i++) cols[i] = Color.white;
                arrowHead.colors = cols;
                arrowHead.uv = new Vector2[v.Length];
                arrowHead.triangles = new[] { 0, 1, 2 };
                return arrowHead;
            }
        }

        public void ShowLastMove(int move)
        {
            if (lastArrow != null) Destroy(lastArrow);
            lastArrow = move != 0 ? MakeArrow(Mv.From(move), Mv.To(move), new Color(0.35f, 0.6f, 1f, 0.55f), "ArrowOutline") : null;
        }

        public void ShowHint(int move)
        {
            if (hintArrow != null) Destroy(hintArrow);
            hintArrow = move != 0 ? MakeArrow(Mv.From(move), Mv.To(move), new Color(0.3f, 1f, 0.45f, 0.6f), "ArrowOutline") : null;
        }

        public bool ArrowsVisible => lastArrow != null || hintArrow != null;

        void Update()
        {
            pulse += Time.deltaTime;
            if (selRing.gameObject.activeSelf)
                selRing.localScale = Vector3.one * (1.05f + Mathf.Sin(pulse * 5f) * 0.06f);
            if (checkGlow.gameObject.activeSelf)
                checkGlow.localScale = Vector3.one * (1.4f + Mathf.Sin(pulse * 8f) * 0.25f);
        }

        // ---------------- Umwandlungs-Wähler ----------------

        readonly Creature[] promoShow = new Creature[2];

        /// Weiß: linker Rand neben Reihe 8, Schwarz: rechter Rand neben Reihe 1
        public static Vector3 PromoSelectorPos(int color) => color == C.White ? new Vector3(-5f, 0f, 3.5f) : new Vector3(5f, 0f, -3.5f);

        public void ShowPromotionSelector(int color, int type, bool visible)
        {
            if (promoShow[color] != null) Destroy(promoShow[color].gameObject);
            promoShow[color] = null;
            if (!visible) return;
            var c = CreatureFactory.Build(type, color, CreatureRoot);
            c.Scale = 0.42f;
            c.Busy = true;
            c.transform.position = PromoSelectorPos(color);
            c.Say(CreatureFactory.Nicknames[type], 1.2f, null, false);
            promoShow[color] = c;
        }

        public Creature PromotionSelector(int color) => promoShow[color];

        // ---------------- Monster verwalten ----------------

        public Creature Spawn(int piece, int sq)
        {
            var c = CreatureFactory.Build(C.TypeOf(piece), C.ColorOf(piece), CreatureRoot);
            c.Square = sq;
            c.transform.position = SquarePos(sq);
            c.Yaw = c.TargetYaw = C.ColorOf(piece) == C.White ? 0 : 180;
            Grid[sq] = c;
            return c;
        }

        public void ClearAll()
        {
            for (int i = 0; i < 64; i++) { if (Grid[i] != null) Destroy(Grid[i].gameObject); Grid[i] = null; }
            foreach (var b in Bench) { foreach (var c in b) if (c != null) Destroy(c.gameObject); b.Clear(); }
            CapturedBy.Clear();
        }

        /// Platz auf der Bank neben dem Brett für das n-te geschlagene Monster dieser Farbe.
        public Vector3 BenchSlot(int color, int index)
        {
            float side = color == C.Black ? 1f : -1f;
            int col = index / 8, row = index % 8;
            float x = side * (6.0f + col * 0.7f);
            float z = (color == C.Black ? 3.3f - row * 0.9f : -3.3f + row * 0.9f);
            return new Vector3(x, FloorY, z);
        }

        public Vector3 NextBenchSlot(int color) => BenchSlot(color, Bench[color].Count);

        public void AddToBench(Creature c)
        {
            c.Captured = true;
            c.Square = -1;
            Bench[c.Team].Add(c);
            CapturedBy.Add(c);
        }

        public void RemoveFromBench(Creature c)
        {
            Bench[c.Team].Remove(c);
            CapturedBy.Remove(c);
            c.Captured = false;
        }

        public void ReflowBench()
        {
            for (int col = 0; col < 2; col++)
                for (int i = 0; i < Bench[col].Count; i++)
                    Bench[col][i].transform.position = BenchSlot(col, i);
        }
    }
}
