// SPDX-License-Identifier: AGPL-3.0-only
// Erzeugt alle Bilder des Spiels rechnerisch (keine fremden Vorlagen): Bretter, Monster-Häute, Pfeil-Umriss, Auswahlring.
// Aufruf: Unity -batchmode -quit -nographics -projectPath . -executeMethod MakeTextures.Run
using System;
using System.IO;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

public static class MakeTextures
{
    const string Dir = "Assets/Resources/Textures";
    const int BoardSize = 2048;
    const float FieldFrom = 0.125f, FieldTo = 0.875f; // Spielfläche in der Textur, passend zu MeshGen.Board

    public static void Run()
    {
        try
        {
            Directory.CreateDirectory(Dir);
            Board("BoardWood", Wood);
            Board("BoardMarble", Marble);
            Board("BoardMetal", Metal);
            Board("BoardGrass", Meadow);

            Skin("SkinWoodWhite", (u, v) => WoodGrain(u, v, 3, C(0.90f, 0.77f, 0.56f), C(0.74f, 0.57f, 0.36f), 11));
            Skin("SkinWoodBlack", (u, v) => WoodGrain(u, v, 3, C(0.47f, 0.30f, 0.19f), C(0.28f, 0.16f, 0.10f), 23));
            Skin("SkinMarbleWhite", (u, v) => MarbleVeins(u, v, 3, C(0.96f, 0.93f, 0.90f), C(0.78f, 0.62f, 0.58f), 31));
            Skin("SkinMarbleBlack", (u, v) => MarbleVeins(u, v, 3, C(0.24f, 0.28f, 0.40f), C(0.62f, 0.70f, 0.86f), 37));
            Skin("SkinMetalWhite", (u, v) => Brushed(u, v, C(0.90f, 0.78f, 0.52f), 41));
            Skin("SkinMetalBlack", (u, v) => Brushed(u, v, C(0.42f, 0.48f, 0.60f), 43));
            Skin("SkinFurWhite", (u, v) => Fur(u, v, C(0.98f, 0.82f, 0.58f), C(0.86f, 0.46f, 0.22f), true, 47));
            Skin("SkinFurBlack", (u, v) => Fur(u, v, C(0.30f, 0.30f, 0.56f), C(0.74f, 0.78f, 0.96f), false, 53));

            Save("ArrowOutline.png", 256, ArrowOutline);
            Save("SelectionRing.png", 256, SelectionRing);
            AssetDatabase.Refresh();
            Debug.Log("Bilder erzeugt in " + Dir);
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            EditorApplication.Exit(1);
        }
    }

    // ---------------- Ausgabe ----------------

    static Color C(float r, float g, float b, float a = 1f) => new Color(r, g, b, a);

    static Color32[] Render(int size, Func<float, float, Color> f)
    {
        var px = new Color32[size * size];
        Parallel.For(0, size, y =>
        {
            for (int x = 0; x < size; x++) px[y * size + x] = f((x + 0.5f) / size, (y + 0.5f) / size);
        });
        return px;
    }

    static void Save(string file, int size, Func<float, float, Color> f)
    {
        var px = Render(size, f);
        byte[] bytes = file.EndsWith(".jpg")
            ? ImageConversion.EncodeArrayToJPG(px, GraphicsFormat.R8G8B8A8_SRGB, (uint)size, (uint)size, 0, 90)
            : ImageConversion.EncodeArrayToPNG(px, GraphicsFormat.R8G8B8A8_SRGB, (uint)size, (uint)size);
        File.WriteAllBytes(Path.Combine(Dir, file), bytes);
    }

    static void Skin(string name, Func<float, float, Color> f) => Save(name + ".png", 512, f);

    delegate Color Material(float u, float v, int part, int file, int rank); // part: 0 dunkles Feld, 1 helles Feld, 2 Rand

    /// Das Spiellicht hellt deutlich auf, deshalb werden die Brettfarben hier gedämpft gespeichert.
    static void Board(string name, Material m) => Save(name + ".jpg", BoardSize, (u, v) => { var c = BoardPixel(u, v, m); return C(c.r * 0.70f, c.g * 0.70f, c.b * 0.70f); });

    /// Gemeinsamer Aufbau: 8×8 Felder, Zierleiste, Rand mit Sonnen (Seite von Weiß) und Monden (Seite von Schwarz).
    static Color BoardPixel(float u, float v, Material m)
    {
        float fu = (u - FieldFrom) / (FieldTo - FieldFrom) * 8f, fv = (v - FieldFrom) / (FieldTo - FieldFrom) * 8f;
        if (fu >= 0 && fu < 8 && fv >= 0 && fv < 8)
        {
            int file = (int)fu, rank = (int)fv;
            float ex = Mathf.Min(fu - file, 1 - (fu - file)), ey = Mathf.Min(fv - rank, 1 - (fv - rank));
            var c = m(u, v, (file + rank) % 2 == 0 ? 0 : 1, file, rank);
            return c * Mathf.Lerp(0.82f, 1f, Mathf.Clamp01(Mathf.Min(ex, ey) / 0.025f)); // feine Fuge
        }
        float outside = Mathf.Max(Mathf.Max(FieldFrom - u, u - FieldTo), Mathf.Max(FieldFrom - v, v - FieldTo));
        var border = m(u, v, 2, 0, 0);
        if (outside < 0.0055f) return C(0.10f, 0.08f, 0.14f);
        if (outside < 0.0095f) return Color.Lerp(border, C(0.96f, 0.80f, 0.42f), 0.85f); // Goldleiste

        // Ecken: Sonne unten, Mond oben
        float cu = u < 0.5f ? 0.0625f : 0.9375f, cv = v < 0.5f ? 0.0625f : 0.9375f;
        float dx = (u - cu) / 0.036f, dy = (v - cv) / 0.036f;
        float mark = v < 0.5f ? Sun(dx, dy) : Moon(dx, dy);
        if (mark > 0) border = Color.Lerp(border, v < 0.5f ? C(1f, 0.72f, 0.22f) : C(0.72f, 0.76f, 1f), mark * 0.9f);
        return border;
    }

    static float Sun(float x, float y)
    {
        float r = Mathf.Sqrt(x * x + y * y), a = Mathf.Atan2(y, x);
        float disc = Soft(0.48f - r);
        float ray = Mathf.Abs(Mathf.Repeat(a / (Mathf.PI / 4f) + 0.5f, 1f) - 0.5f) * 2f; // 0 = Strahlmitte
        float rays = r > 0.58f ? Soft((1f - r) * 0.42f - ray * r * 0.39f) : 0f;
        return Mathf.Max(disc, rays);
    }

    static float Moon(float x, float y)
    {
        float outer = 0.85f - Mathf.Sqrt(x * x + y * y);
        float inner = Mathf.Sqrt((x - 0.38f) * (x - 0.38f) + (y - 0.12f) * (y - 0.12f)) - 0.7f;
        return Soft(Mathf.Min(outer, inner));
    }

    static float Soft(float d, float w = 0.06f) => Mathf.Clamp01(0.5f + d / w);

    // ---------------- Rauschen (kachelbar, fester Samen) ----------------

    static float Hash(int x, int y, int seed)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1274126177);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / (float)0xFFFFFF;
        }
    }

    static int Mod(int a, int n) => ((a % n) + n) % n;

    /// Weiches Rauschen mit px×py Zellen über 0..1; wiederholt sich an den Kanten.
    static float Noise(float u, float v, int px, int py, int seed)
    {
        float x = u * px, y = v * py;
        int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
        float fx = x - xi, fy = y - yi;
        fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
        float a = Hash(Mod(xi, px), Mod(yi, py), seed), b = Hash(Mod(xi + 1, px), Mod(yi, py), seed);
        float c = Hash(Mod(xi, px), Mod(yi + 1, py), seed), d = Hash(Mod(xi + 1, px), Mod(yi + 1, py), seed);
        return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
    }

    static float Fbm(float u, float v, int px, int py, int octaves, int seed)
    {
        float s = 0, amp = 0.5f, norm = 0;
        for (int o = 0; o < octaves; o++)
        {
            s += Noise(u, v, px, py, seed + o * 17) * amp;
            norm += amp; amp *= 0.5f; px *= 2; py *= 2;
        }
        return s / norm;
    }

    // ---------------- Werkstoffe ----------------

    /// Maserung entlang v.
    static Color WoodGrain(float u, float v, int scale, Color light, Color dark, int seed)
    {
        float warp = Fbm(u, v, 3 * scale, scale, 3, seed) * 0.9f;
        float rings = 0.5f + 0.5f * Mathf.Sin((u * 5f * scale + warp) * Mathf.PI * 2f);
        float fibre = Fbm(u, v, 70 * scale, 3 * scale, 2, seed + 5);
        float pores = Mathf.Clamp01((Noise(u, v, 120 * scale, 8 * scale, seed + 9) - 0.78f) * 4f);
        return Color.Lerp(light, dark, Mathf.Clamp01(rings * 0.5f + fibre * 0.6f + pores * 0.35f));
    }

    static Color MarbleVeins(float u, float v, int scale, Color ground, Color vein, int seed)
    {
        float cloud = Fbm(u, v, 2 * scale, 2 * scale, 5, seed);
        float w = Fbm(u, v, 3 * scale, 3 * scale, 5, seed + 3);
        float line = Mathf.Pow(1f - Mathf.Abs(2f * Mathf.Repeat(w * 3f, 1f) - 1f), 9f);
        return Color.Lerp(ground, vein, Mathf.Clamp01(line * 0.75f + (cloud - 0.5f) * 0.45f));
    }

    static Color Brushed(float u, float v, Color c, int seed)
    {
        float streak = Fbm(u, v, 4, 256, 2, seed) - 0.5f;
        float sheen = Mathf.Sin(u * Mathf.PI * 4f + Noise(u, v, 4, 4, seed + 2) * 1.5f) * 0.07f;
        float k = 1f + streak * 0.35f + sheen;
        return C(Mathf.Clamp01(c.r * k), Mathf.Clamp01(c.g * k), Mathf.Clamp01(c.b * k));
    }

    /// Fell: Haarsträhnen; Sonnen-Team mit Wellenstreifen, Mond-Team mit hellen Sprenkeln.
    static Color Fur(float u, float v, Color ground, Color mark, bool stripes, int seed)
    {
        float hair = Fbm(u + Noise(u, v, 6, 6, seed) * 0.02f, v, 110, 14, 2, seed + 1);
        float pattern;
        if (stripes)
        {
            float w = v * 5f + Mathf.Sin(u * Mathf.PI * 4f) * 0.22f + Noise(u, v, 8, 8, seed + 4) * 0.35f;
            pattern = Mathf.Clamp01((0.30f - Mathf.Abs(Mathf.Repeat(w, 1f) - 0.5f)) * 9f) * Mathf.Clamp01(Noise(u, v, 5, 5, seed + 6) * 2.2f - 0.35f);
        }
        else
        {
            const int n = 9;
            float gx = u * n, gy = v * n;
            int ix = Mathf.FloorToInt(gx), iy = Mathf.FloorToInt(gy);
            pattern = 0;
            for (int oy = -1; oy <= 1; oy++)
                for (int ox = -1; ox <= 1; ox++)
                {
                    int cx = Mod(ix + ox, n), cy = Mod(iy + oy, n);
                    float px = ix + ox + 0.2f + 0.6f * Hash(cx, cy, seed + 7), py = iy + oy + 0.2f + 0.6f * Hash(cx, cy, seed + 8);
                    float r = 0.08f + 0.14f * Hash(cx, cy, seed + 9);
                    float d = Mathf.Sqrt((gx - px) * (gx - px) + (gy - py) * (gy - py));
                    pattern = Mathf.Max(pattern, Mathf.Clamp01((r - d) * 14f));
                }
        }
        var c = Color.Lerp(ground, mark, pattern * 0.85f);
        return Color.Lerp(c * 0.72f, c * 1.08f, hair);
    }

    // ---------------- Bretter ----------------

    static Color Wood(float u, float v, int part, int file, int rank)
    {
        if (part == 2)
        {
            // Rahmen aus vier Leisten: Maserung läuft jeweils längs, Stoß auf Gehrung
            bool side = Mathf.Abs(u - 0.5f) > Mathf.Abs(v - 0.5f);
            return side ? WoodGrain(u, v, 4, C(0.50f, 0.24f, 0.14f), C(0.33f, 0.14f, 0.09f), 3)
                        : WoodGrain(v, u, 4, C(0.48f, 0.23f, 0.13f), C(0.31f, 0.13f, 0.08f), 5);
        }
        int seed = 60 + file * 8 + rank; // jedes Feld ist ein eigenes Holzstück
        float ou = u + Hash(file, rank, 1), ov = v + Hash(file, rank, 2);
        return part == 1 ? WoodGrain(ou, ov, 4, C(0.78f, 0.66f, 0.46f), C(0.64f, 0.50f, 0.32f), seed)
                         : WoodGrain(ov, ou, 4, C(0.42f, 0.25f, 0.15f), C(0.27f, 0.15f, 0.09f), seed);
    }

    static Color Marble(float u, float v, int part, int file, int rank)
    {
        float ou = u + Hash(file, rank, 3), ov = v + Hash(file, rank, 4);
        if (part == 2) return MarbleVeins(u, v, 3, C(0.30f, 0.20f, 0.28f), C(0.60f, 0.46f, 0.52f), 71);
        return part == 1 ? MarbleVeins(ou, ov, 4, C(0.80f, 0.77f, 0.74f), C(0.62f, 0.52f, 0.52f), 73)
                         : MarbleVeins(ou, ov, 4, C(0.26f, 0.36f, 0.42f), C(0.50f, 0.62f, 0.66f), 79);
    }

    static Color Metal(float u, float v, int part, int file, int rank)
    {
        if (part == 2)
        {
            var c = Brushed(u, v, C(0.30f, 0.31f, 0.38f), 83);
            // Nieten entlang des Rahmens, Ecken bleiben für Sonne und Mond frei
            const float step = 0.75f / 8f;
            bool side = Mathf.Abs(u - 0.5f) > Mathf.Abs(v - 0.5f);
            float along = side ? v : u, across = side ? u : v;
            if (along > FieldFrom && along < FieldTo)
            {
                float da = (Mathf.Repeat((along - FieldFrom) / step, 1f) - 0.5f) * step;
                float dc = across - (across < 0.5f ? 0.022f : 0.978f);
                float d = Mathf.Sqrt(da * da + dc * dc) / 0.0075f;
                if (d < 1f) c = Color.Lerp(C(0.80f, 0.78f, 0.72f), C(0.34f, 0.33f, 0.36f), d * 0.6f + (dc * 60f));
            }
            return c;
        }
        // Schliffrichtung wechselt von Feld zu Feld
        return part == 1 ? Brushed(u * 2f, v * 2f, C(0.70f, 0.72f, 0.74f), 89) : Brushed(v * 2f, u * 2f, C(0.30f, 0.37f, 0.46f), 97);
    }

    static Color Meadow(float u, float v, int part, int file, int rank)
    {
        float blades = Fbm(u + Noise(u, v, 40, 40, 101) * 0.004f, v, 420, 90, 2, 103);
        float patch = Fbm(u, v, 14, 14, 3, 107);
        Color a, b;
        if (part == 1) { a = C(0.42f, 0.60f, 0.22f); b = C(0.62f, 0.76f, 0.34f); }
        else if (part == 0) { a = C(0.14f, 0.36f, 0.17f); b = C(0.26f, 0.50f, 0.22f); }
        else { a = C(0.10f, 0.26f, 0.20f); b = C(0.18f, 0.40f, 0.26f); }
        var c = Color.Lerp(a, b, Mathf.Clamp01(blades * 0.75f + patch * 0.35f));

        // Streublümchen: auf dem Rand viele, auf den Feldern nur ein paar
        int n = part == 2 ? 42 : 34;
        float chance = part == 2 ? 0.62f : 0.90f;
        int gx = (int)(u * n), gy = (int)(v * n);
        if (Hash(gx, gy, 113) > chance)
        {
            float cx = (gx + 0.35f + 0.3f * Hash(gx, gy, 127)) / n, cy = (gy + 0.35f + 0.3f * Hash(gx, gy, 131)) / n;
            float dx = (u - cx) * n, dy = (v - cy) * n;
            float r = Mathf.Sqrt(dx * dx + dy * dy), ang = Mathf.Atan2(dy, dx) + Hash(gx, gy, 137) * 6f;
            float petal = 0.15f + 0.11f * Mathf.Abs(Mathf.Cos(ang * 2.5f));
            float kind = Hash(gx, gy, 139);
            var pc = kind < 0.4f ? C(0.97f, 0.96f, 0.92f) : kind < 0.7f ? C(0.98f, 0.70f, 0.80f) : C(0.80f, 0.74f, 0.98f);
            c = Color.Lerp(c, pc, Soft(petal - r, 0.05f));
            c = Color.Lerp(c, C(0.98f, 0.78f, 0.22f), Soft(0.07f - r, 0.04f));
        }
        return c;
    }

    // ---------------- Zeichen ----------------

    /// Dunkler, runder Umriss um das Pfeilspitzen-Dreieck aus BoardView.ArrowHeadMesh (gleiche Eckpunkte).
    static Color ArrowOutline(float u, float v)
    {
        var p = new Vector2(u - 0.5f, v - 0.5f);
        Vector2 a = new Vector2(0f, 0.40f), b = new Vector2(0.38f, -0.16f), c = new Vector2(-0.38f, -0.16f);
        float d = Mathf.Min(Seg(p, a, b), Mathf.Min(Seg(p, b, c), Seg(p, c, a)));
        return C(0.14f, 0.10f, 0.24f, Soft(0.032f - d, 0.012f));
    }

    static float Seg(Vector2 p, Vector2 a, Vector2 b)
    {
        float t = Mathf.Clamp01(Vector2.Dot(p - a, b - a) / (b - a).sqrMagnitude);
        return Vector2.Distance(p, a + t * (b - a));
    }

    /// Leuchtring mit zwölf Strahlen (Sonne um das ausgewählte Monster).
    static Color SelectionRing(float u, float v)
    {
        float x = u * 2 - 1, y = v * 2 - 1;
        float r = Mathf.Sqrt(x * x + y * y), a = Mathf.Atan2(y, x);
        float ring = Soft(0.045f - Mathf.Abs(r - 0.74f), 0.03f);
        float glow = Mathf.Exp(-Mathf.Pow((r - 0.74f) / 0.09f, 2f)) * 0.45f;
        float ray = Mathf.Abs(Mathf.Repeat(a / (Mathf.PI / 6f) + 0.5f, 1f) - 0.5f) * 2f;
        float rays = r > 0.82f ? Soft((0.97f - r) * 0.55f - ray * r * 0.26f, 0.03f) : 0f;
        float alpha = r < 0.99f ? Mathf.Clamp01(Mathf.Max(Mathf.Max(ring, rays), glow)) : 0f;
        return C(1f, 1f, 1f, alpha);
    }
}
