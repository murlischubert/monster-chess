// SPDX-License-Identifier: AGPL-3.0-only
// Materialien und selbst gezeichnete Effekt-Texturen.
using System.Collections.Generic;
using UnityEngine;

namespace MonsterChess
{
    public static class Mats
    {
        static Shader toon, unlit;
        static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();

        public static Shader ToonShader => toon != null ? toon : (toon = Shader.Find("MonsterChess/Toon"));
        public static Shader UnlitShader => unlit != null ? unlit : (unlit = Shader.Find("MonsterChess/Unlit"));

        public static Material Toon(Color c, Texture tex = null, float texStrength = 0f, float gloss = 0.35f, float rim = 0.3f, float texBoost = 1f, Color? emission = null, float outline = 0f)
        {
            string key = "t" + c + (tex != null ? tex.name : "-") + texStrength + gloss + rim + texBoost + emission + outline;
            if (cache.TryGetValue(key, out var m) && m != null) return m;
            m = new Material(ToonShader);
            m.SetColor("_Color", c);
            if (tex != null) m.SetTexture("_MainTex", tex);
            m.SetFloat("_TexStrength", tex != null ? texStrength : 0f);
            m.SetFloat("_TexBoost", texBoost);
            m.SetFloat("_Gloss", gloss);
            m.SetColor("_RimColor", new Color(1, 1, 1, rim));
            m.SetColor("_Emission", emission ?? Color.black);
            m.SetFloat("_Outline", outline);
            cache[key] = m;
            return m;
        }

        public static Material Unlit(Texture tex, Color c, bool additive = false, bool zwrite = false, int queueOffset = 0, bool alwaysOnTop = false)
        {
            string key = "u" + (tex != null ? tex.GetHashCode().ToString() : "-") + c + additive + zwrite + queueOffset + alwaysOnTop;
            if (cache.TryGetValue(key, out var m) && m != null) return m;
            m = new Material(UnlitShader);
            if (tex != null) m.SetTexture("_MainTex", tex);
            m.SetColor("_Color", c);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", additive ? (float)UnityEngine.Rendering.BlendMode.One : (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", zwrite ? 1 : 0);
            m.SetFloat("_ZTest", alwaysOnTop ? (float)UnityEngine.Rendering.CompareFunction.Always : (float)UnityEngine.Rendering.CompareFunction.LessEqual);
            m.renderQueue = 3000 + queueOffset;
            cache[key] = m;
            return m;
        }

        public static Texture2D Load(string name)
        {
            var t = Resources.Load<Texture2D>("Textures/" + name);
            if (t == null) Debug.LogWarning("Textur fehlt: " + name);
            return t;
        }
    }

    /// Effekt-Atlas 4x2 (je 128 px): 0 weicher Kreis, 1 Stern, 2 Herz, 3 Ring, 4 Funkeln, 5 Wölkchen, 6 Tropfen, 7 Note.
    public static class FxTex
    {
        public const int Circle = 0, Star = 1, Heart = 2, Ring = 3, Sparkle = 4, Puff = 5, Drop = 6, Note = 7;
        static Texture2D atlas, white, round, dot;
        const int Cell = 128;

        public static Texture2D Atlas
        {
            get
            {
                if (atlas != null) return atlas;
                atlas = new Texture2D(Cell * 4, Cell * 2, TextureFormat.RGBA32, true);
                atlas.wrapMode = TextureWrapMode.Clamp;
                var px = new Color32[Cell * 4 * Cell * 2];
                for (int k = 0; k < 8; k++)
                {
                    int ox = (k % 4) * Cell, oy = (k / 4) * Cell;
                    for (int y = 0; y < Cell; y++)
                        for (int x = 0; x < Cell; x++)
                        {
                            float u = (x + 0.5f) / Cell * 2 - 1, v = (y + 0.5f) / Cell * 2 - 1;
                            float a = Shape(k, u, v);
                            px[(oy + y) * Cell * 4 + ox + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255));
                        }
                }
                atlas.SetPixels32(px);
                atlas.Apply(true);
                atlas.name = "FxAtlas";
                return atlas;
            }
        }

        public static Rect UV(int k) => new Rect((k % 4) * 0.25f, (k / 4) * 0.5f, 0.25f, 0.5f);

        static float Edge(float d, float soft = 0.06f) => Mathf.Clamp01(0.5f - d / soft);

        static float Shape(int k, float u, float v)
        {
            float r = Mathf.Sqrt(u * u + v * v);
            switch (k)
            {
                case Circle: return Mathf.Pow(Mathf.Clamp01(1 - r), 1.6f);
                case Star:
                    {
                        float ang = Mathf.Atan2(v, u) + Mathf.PI / 2;
                        float sector = Mathf.Repeat(ang, 2 * Mathf.PI / 5) - Mathf.PI / 5;
                        float rad = Mathf.Lerp(0.42f, 0.95f, Mathf.Pow(Mathf.Abs(Mathf.Cos(sector * 2.5f)), 6f));
                        return Edge(r - rad, 0.08f);
                    }
                case Heart:
                    {
                        float x = u * 1.15f, y = -v * 1.15f + 0.25f;
                        float a = x * x + y * y - 0.55f;
                        float d = a * a * a - x * x * y * y * y;
                        return d <= 0 ? 1f : Mathf.Clamp01(1 - d * 40);
                    }
                case Ring: return Edge(Mathf.Abs(r - 0.78f) - 0.12f, 0.1f);
                case Sparkle:
                    {
                        float d = Mathf.Min(Mathf.Abs(u) * 6 + Mathf.Abs(v), Mathf.Abs(u) + Mathf.Abs(v) * 6);
                        float glow = Mathf.Pow(Mathf.Clamp01(1 - r), 3f) * 0.6f;
                        return Mathf.Max(Edge(d - 0.9f, 0.15f), glow);
                    }
                case Puff:
                    {
                        float a = 0;
                        a = Mathf.Max(a, Edge(Vector2.Distance(new Vector2(u, v), new Vector2(-0.3f, -0.1f)) - 0.45f, 0.12f));
                        a = Mathf.Max(a, Edge(Vector2.Distance(new Vector2(u, v), new Vector2(0.3f, -0.15f)) - 0.42f, 0.12f));
                        a = Mathf.Max(a, Edge(Vector2.Distance(new Vector2(u, v), new Vector2(0.0f, 0.3f)) - 0.48f, 0.12f));
                        return a * 0.9f;
                    }
                case Drop:
                    {
                        float y = v + 0.25f;
                        float circle = Edge(Mathf.Sqrt(u * u + y * y) - 0.5f, 0.08f);
                        float tri = (v > -0.1f && Mathf.Abs(u) < (0.95f - v) * 0.5f && v < 0.9f) ? 1f : 0f;
                        return Mathf.Max(circle, tri);
                    }
                case Note:
                    {
                        float head = Edge(Vector2.Distance(new Vector2(u * 0.8f, v * 1.1f), new Vector2(-0.25f, -0.6f)) - 0.32f, 0.08f);
                        float stem = (u > 0.0f && u < 0.14f && v > -0.6f && v < 0.85f) ? 1f : 0f;
                        float flag = (u > 0.0f && u < 0.55f && v > 0.5f - u * 0.6f && v < 0.85f - u * 0.4f) ? 1f : 0f;
                        return Mathf.Max(head, Mathf.Max(stem, flag));
                    }
            }
            return 0;
        }

        public static Texture2D White
        {
            get
            {
                if (white != null) return white;
                white = new Texture2D(4, 4);
                var c = new Color[16];
                for (int i = 0; i < 16; i++) c[i] = Color.white;
                white.SetPixels(c); white.Apply();
                return white;
            }
        }

        /// Weicher runder Fleck (Schatten, Leuchten).
        public static Texture2D Round
        {
            get
            {
                if (round != null) return round;
                const int S = 64;
                round = new Texture2D(S, S, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
                var px = new Color[S * S];
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                    {
                        float u = (x + 0.5f) / S * 2 - 1, v = (y + 0.5f) / S * 2 - 1;
                        float r = Mathf.Sqrt(u * u + v * v);
                        px[y * S + x] = new Color(1, 1, 1, Mathf.SmoothStep(1, 0, r));
                    }
                round.SetPixels(px); round.Apply(true);
                return round;
            }
        }

        /// Scharfer Punkt mit weichem Rand (Zielfelder).
        public static Texture2D Dot
        {
            get
            {
                if (dot != null) return dot;
                const int S = 64;
                dot = new Texture2D(S, S, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
                var px = new Color[S * S];
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                    {
                        float u = (x + 0.5f) / S * 2 - 1, v = (y + 0.5f) / S * 2 - 1;
                        float r = Mathf.Sqrt(u * u + v * v);
                        px[y * S + x] = new Color(1, 1, 1, Mathf.Clamp01((0.9f - r) * 12f));
                    }
                dot.SetPixels(px); dot.Apply(true);
                return dot;
            }
        }
    }
}
