// SPDX-License-Identifier: AGPL-3.0-only
// Monster-Album (Startbildschirm): alle zwölf eigenen Monster vollständig auf Karten – oben das Sonnen-Team (Weiß),
// unten das Mond-Team (Schwarz), je Spalte eine Schachfigur. Sticker-Stil auf Karopapier wie das Wunschbild der Person.
using System.Collections;
using MonsterChess.Engine;
using UnityEngine;

namespace MonsterChess
{
    public class AlbumView : MonoBehaviour
    {
        public static AlbumView I;
        public bool Open { get; private set; }
        public Camera Cam;

        static readonly Vector3 StageOrigin = new Vector3(500f, 0f, 0f);
        public static readonly int[] Order = { C.King, C.Queen, C.Rook, C.Bishop, C.Knight, C.Pawn };
        public static readonly string[] PieceNames = { "", "Bauer", "Springer", "Läufer", "Turm", "Dame", "König" };
        const int Cols = 6, Rows = 2;
        const float ColW = 1.0f, RowH = 1.36f;
        const float CardW = 0.9f, CardH = 1.1f;
        const float ContentTop = Rows * RowH;

        Transform root;
        public readonly Creature[] Creatures = new Creature[Cols * Rows];
        public readonly Vector3[] LabelWorld = new Vector3[Cols * Rows];
        public readonly string[] Names = new string[Cols * Rows];
        public readonly string[] Pieces = new string[Cols * Rows];
        public readonly Vector3[] TeamCaptionWorld = new Vector3[Rows];
        float bounceTimer = 3f;

        void Awake() { I = this; }

        public void Build()
        {
            root = new GameObject("Album").transform;
            root.position = StageOrigin;

            var camGo = new GameObject("AlbumKamera");
            camGo.transform.SetParent(root, false);
            Cam = camGo.AddComponent<Camera>();
            Cam.orthographic = true;
            Cam.clearFlags = CameraClearFlags.SolidColor;
            Cam.backgroundColor = new Color(0.985f, 0.985f, 0.99f);
            Cam.nearClipPlane = 0.1f;
            Cam.farClipPlane = 40f;
            Cam.enabled = false;

            // Karopapier als Hintergrund
            var paper = new GameObject("Karopapier");
            paper.transform.SetParent(root, false);
            float w = 24f, h = 12f;
            paper.transform.localPosition = new Vector3(0f, ContentTop * 0.5f, 3f);
            paper.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            paper.transform.localScale = new Vector3(w, 1f, h);
            paper.AddComponent<MeshFilter>().sharedMesh = MeshGen.Quad;
            var pr = paper.AddComponent<MeshRenderer>();
            var mat = new Material(Mats.UnlitShader);
            mat.SetTexture("_MainTex", GridTexture());
            const float grid = 0.17f;
            mat.SetTextureScale("_MainTex", new Vector2(w / grid, h / grid));
            mat.SetColor("_Color", Color.white);
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
            mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.Zero);
            mat.SetFloat("_ZWrite", 1);
            mat.renderQueue = 2000;
            pr.sharedMaterial = mat;
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pr.receiveShadows = false;

            var cardTex = CardTexture(false);
            var shadowTex = CardTexture(true);
            for (int row = 0; row < Rows; row++)
            {
                int team = row == 0 ? C.White : C.Black;
                float rowBottom = (Rows - 1 - row) * RowH;
                TeamCaptionWorld[row] = StageOrigin + new Vector3(-Cols * ColW * 0.5f + 0.06f, rowBottom + CardH + 0.2f, -1f);
                for (int col = 0; col < Cols; col++)
                {
                    int i = row * Cols + col;
                    int type = Order[col];
                    float x = -Cols * ColW * 0.5f + ColW * (col + 0.5f);
                    var cardCenter = new Vector3(x, rowBottom + 0.08f + CardH * 0.5f, 0.9f);
                    var tint = team == C.White ? new Color(1f, 0.975f, 0.92f) : new Color(0.94f, 0.945f, 1f);
                    Card(shadowTex, new Color(0.2f, 0.15f, 0.3f, 0.22f), cardCenter + new Vector3(0.03f, -0.04f, 0.05f), 1.06f, 2990);
                    Card(cardTex, tint, cardCenter, 1f, 2991);

                    var c = CreatureFactory.Build(type, team, root);
                    if (c.Shadow != null) { c.Shadow.gameObject.SetActive(false); c.Shadow = null; }
                    float feet = rowBottom + 0.34f;
                    c.Scale = Mathf.Min(0.74f / c.HeadTop, 0.66f / 0.62f);
                    c.Busy = true;
                    c.AutoFace = false;
                    c.Yaw = c.TargetYaw = 180f + (col % 2 == 0 ? 22f : -22f);
                    c.ArmLUp = c.ArmRUp = 0.35f;
                    if ((col + row) % 3 == 0) c.HappyEyes = true;
                    if (col == 1 && row == 0) { c.ArmRUp = 0.9f; c.Wave = 1f; }
                    if (col == 5 && row == 1) { c.ArmLUp = c.ArmRUp = 0.9f; c.MouthOpen = 0.5f; }
                    c.transform.position = StageOrigin + new Vector3(x, feet, 0f);
                    Creatures[i] = c;
                    LabelWorld[i] = StageOrigin + new Vector3(x, rowBottom + 0.3f, -1f);
                    Names[i] = CreatureFactory.Nicknames[type];
                    Pieces[i] = PieceNames[type];
                }
            }
            SetVisible(false);
        }

        void Card(Texture tex, Color col, Vector3 localCenter, float scale, int queue)
        {
            var go = new GameObject("Karte");
            go.transform.SetParent(root, false);
            go.transform.localPosition = localCenter;
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            go.transform.localScale = new Vector3(CardW * scale, 1f, CardH * scale);
            go.AddComponent<MeshFilter>().sharedMesh = MeshGen.Quad;
            var r = go.AddComponent<MeshRenderer>();
            var m = Mats.Unlit(tex, col, false, false, queue - 3000);
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        static Texture2D GridTexture()
        {
            const int S = 64;
            var t = new Texture2D(S, S, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear };
            var px = new Color[S * S];
            var paper = new Color(0.99f, 0.99f, 0.995f);
            var line = new Color(0.9f, 0.9f, 0.93f);
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                    px[y * S + x] = (x < 2 || y < 2) ? line : paper;
            t.SetPixels(px);
            t.Apply(true);
            return t;
        }

        /// Karte mit abgerundeten Ecken (oder weicher Schatten), Seitenverhältnis wie CardW:CardH.
        static Texture2D CardTexture(bool soft)
        {
            const int W = 180, H = 220;
            var t = new Texture2D(W, H, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[W * H];
            float rad = 26f, feather = soft ? 14f : 1.2f, inset = soft ? 10f : 2f;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float dx = Mathf.Max(0, Mathf.Max(inset + rad - x, x - (W - inset - rad)));
                    float dy = Mathf.Max(0, Mathf.Max(inset + rad - y, y - (H - inset - rad)));
                    float d = Mathf.Sqrt(dx * dx + dy * dy) - rad;
                    float a = Mathf.Clamp01(0.5f - d / feather);
                    // feiner Rand innen
                    float edge = (!soft && d > -3.5f && d <= 0f) ? 0.9f : 1f;
                    px[y * W + x] = new Color(edge, edge, edge, a);
                }
            t.SetPixels(px);
            t.Apply(true);
            return t;
        }

        /// Kamera so, dass alle Karten vollständig zwischen Titel (oben 21 %) und Knopf (unten 14 %) passen.
        void PlaceCamera()
        {
            if (Cam == null || Screen.height <= 0) return;
            float aspect = (float)Screen.width / Screen.height;
            const float topFrac = 0.21f, bottomFrac = 0.14f;
            float contentW = Cols * ColW + 0.2f, contentH = ContentTop + 0.15f;
            float avail = 1f - topFrac - bottomFrac;
            float halfH = Mathf.Max(contentH / avail * 0.5f, contentW / 0.94f / aspect * 0.5f);
            Cam.orthographicSize = halfH;
            float centerFromTop = topFrac + avail * 0.5f;
            float camY = contentH * 0.5f - 0.05f + (centerFromTop - 0.5f) * 2f * halfH;
            Cam.transform.position = StageOrigin + new Vector3(0f, camY, -12f);
            Cam.transform.rotation = Quaternion.identity;
        }

        void SetVisible(bool on)
        {
            if (root == null) return;
            foreach (Transform child in root)
                if (child != Cam.transform) child.gameObject.SetActive(on);
        }

        public void Show()
        {
            if (root == null) Build();
            Open = true;
            bounceTimer = 3f;
            Shader.SetGlobalFloat("_OutlineScale", 1.9f);
            Shader.SetGlobalFloat("_StickerMode", 1f);
            SetVisible(true);
            PlaceCamera();
            Cam.enabled = true;
            Cam.tag = "MainCamera";
            if (CameraRig.I != null) CameraRig.I.Cam.enabled = false;
        }

        public void Close()
        {
            Open = false;
            Shader.SetGlobalFloat("_OutlineScale", 1f);
            Shader.SetGlobalFloat("_StickerMode", 0f);
            if (Cam != null) { Cam.enabled = false; Cam.tag = "Untagged"; }
            if (CameraRig.I != null) CameraRig.I.Cam.enabled = true;
            SetVisible(false);
            Sfx.I?.Play("pop", 0.6f);
        }

        void LateUpdate() { if (Open) PlaceCamera(); }

        void Update()
        {
            if (!Open) return;
            // Klick auf ein Monster: es hüpft und stellt sich vor
            if (Input.GetMouseButtonDown(0))
            {
                Vector3 mp = Input.mousePosition;
                for (int i = 0; i < Creatures.Length; i++)
                {
                    var c = Creatures[i];
                    if (c == null) continue;
                    var sp = Cam.WorldToScreenPoint(c.transform.position + Vector3.up * c.HeadTop * c.Scale * 0.5f);
                    if (Mathf.Abs(sp.x - mp.x) < Screen.height * 0.07f && Mathf.Abs(sp.y - mp.y) < Screen.height * 0.12f)
                    {
                        StartCoroutine(Hello(c, i));
                        break;
                    }
                }
            }
            // ab und zu hüpft ein Monster
            bounceTimer -= Time.deltaTime;
            if (bounceTimer <= 0f)
            {
                bounceTimer = Random.Range(0.9f, 2f);
                var c = Creatures[Random.Range(0, Creatures.Length)];
                if (c != null && c.gameObject.activeInHierarchy) StartCoroutine(c.Squish(0.2f, 0.3f));
            }
        }

        IEnumerator Hello(Creature c, int i)
        {
            c.Say("Ich bin " + Names[i] + ", " + (Pieces[i] == "Dame" ? "die " : "der ") + Pieces[i] + "!", 1.8f);
            var p = c.transform.position;
            yield return Anim.Tween(0.35f, k => c.Hop = 0.25f * Anim.Arc(k));
            c.Hop = 0;
            c.transform.position = p;
        }
    }
}
