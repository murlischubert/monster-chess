// SPDX-License-Identifier: AGPL-3.0-only
// Einfache Grundformen, aus denen die Monster zusammengesetzt werden.
using System.Collections.Generic;
using UnityEngine;

namespace MonsterChess
{
    public static class MeshGen
    {
        static readonly Dictionary<string, Mesh> cache = new Dictionary<string, Mesh>();

        static Mesh Cached(string key, System.Func<Mesh> make)
        {
            if (!cache.TryGetValue(key, out var m) || m == null)
            {
                m = make();
                m.name = key;
                cache[key] = m;
            }
            return m;
        }

        static Mesh Finish(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t, bool recalcNormals = false)
        {
            var m = new Mesh();
            m.SetVertices(v);
            if (n != null && !recalcNormals) m.SetNormals(n);
            m.SetUVs(0, uv);
            var cols = new Color[v.Count];
            for (int i = 0; i < cols.Length; i++) cols[i] = Color.white;
            m.colors = cols;
            m.SetTriangles(t, 0);
            if (n == null || recalcNormals) m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// Viereck mit Umlaufsinn passend zur gewünschten Normalen (Unity: im Uhrzeigersinn = vorne).
        static void AddQuad(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t,
            Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, Vector3 nn)
        {
            int s = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            uv.Add(ua); uv.Add(ub); uv.Add(uc); uv.Add(ud);
            for (int i = 0; i < 4; i++) n.Add(nn);
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), nn) >= 0)
            { t.Add(s); t.Add(s + 1); t.Add(s + 2); t.Add(s); t.Add(s + 2); t.Add(s + 3); }
            else
            { t.Add(s); t.Add(s + 2); t.Add(s + 1); t.Add(s); t.Add(s + 3); t.Add(s + 2); }
        }

        /// Kugel mit Radius 0,5 um den Ursprung.
        public static Mesh Sphere => Cached("sphere", () => MakeSphere(24, 16, false));
        /// Halbkugel (y >= 0).
        public static Mesh Dome => Cached("dome", () => MakeSphere(24, 8, true));

        static Mesh MakeSphere(int lon, int lat, bool half)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            int latMax = lat;
            for (int y = 0; y <= latMax; y++)
            {
                float a = half ? (Mathf.PI * 0.5f) * y / latMax : Mathf.PI * y / latMax;
                float yy = half ? Mathf.Sin(a) : -Mathf.Cos(a);
                float r = half ? Mathf.Cos(a) : Mathf.Sin(a);
                for (int x = 0; x <= lon; x++)
                {
                    float b = 2 * Mathf.PI * x / lon;
                    var p = new Vector3(Mathf.Cos(b) * r, yy, Mathf.Sin(b) * r);
                    v.Add(p * 0.5f);
                    n.Add(p.normalized);
                    uv.Add(new Vector2((float)x / lon, (float)y / latMax));
                }
            }
            for (int y = 0; y < latMax; y++)
                for (int x = 0; x < lon; x++)
                {
                    int i0 = y * (lon + 1) + x, i1 = i0 + 1, i2 = i0 + lon + 1, i3 = i2 + 1;
                    t.Add(i0); t.Add(i2); t.Add(i1);
                    t.Add(i1); t.Add(i2); t.Add(i3);
                }
            return Finish(v, n, uv, t);
        }

        /// Kegel: Grundfläche Radius 0,5 bei y=0, Spitze bei y=1.
        public static Mesh Cone => Cached("cone", () => MakeFrustum(20, 0.5f, 0f));
        /// Zylinder: Radius 0,5 von y=0 bis y=1.
        public static Mesh Cylinder => Cached("cyl", () => MakeFrustum(24, 0.5f, 0.5f));
        /// Kegelstumpf (oben schmaler).
        public static Mesh Frustum => Cached("frustum", () => MakeFrustum(24, 0.5f, 0.32f));

        static Mesh MakeFrustum(int seg, float rBottom, float rTop)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            float slope = (rBottom - rTop);
            for (int i = 0; i <= seg; i++)
            {
                float a = 2 * Mathf.PI * i / seg;
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                var nn = new Vector3(dir.x, slope, dir.z).normalized;
                v.Add(dir * rBottom); n.Add(nn); uv.Add(new Vector2((float)i / seg, 0));
                v.Add(dir * rTop + Vector3.up); n.Add(nn); uv.Add(new Vector2((float)i / seg, 1));
            }
            for (int i = 0; i < seg; i++)
            {
                int a = i * 2, b = a + 1, c = a + 2, d = a + 3;
                t.Add(a); t.Add(b); t.Add(c);
                t.Add(c); t.Add(b); t.Add(d);
            }
            // Böden
            int baseC = v.Count;
            v.Add(Vector3.zero); n.Add(Vector3.down); uv.Add(new Vector2(0.5f, 0.5f));
            for (int i = 0; i <= seg; i++)
            {
                float a = 2 * Mathf.PI * i / seg;
                v.Add(new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * rBottom); n.Add(Vector3.down);
                uv.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
            }
            for (int i = 0; i < seg; i++) { t.Add(baseC); t.Add(baseC + 1 + i); t.Add(baseC + 2 + i); }
            if (rTop > 0.001f)
            {
                int topC = v.Count;
                v.Add(Vector3.up); n.Add(Vector3.up); uv.Add(new Vector2(0.5f, 0.5f));
                for (int i = 0; i <= seg; i++)
                {
                    float a = 2 * Mathf.PI * i / seg;
                    v.Add(new Vector3(Mathf.Cos(a) * rTop, 1, Mathf.Sin(a) * rTop)); n.Add(Vector3.up);
                    uv.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
                }
                for (int i = 0; i < seg; i++) { t.Add(topC); t.Add(topC + 2 + i); t.Add(topC + 1 + i); }
            }
            return Finish(v, n, uv, t);
        }

        /// Ring um die y-Achse, großer Radius 0,5.
        public static Mesh Torus => Cached("torus", () => MakeTorus(28, 10, 0.5f, 0.12f));

        static Mesh MakeTorus(int seg, int side, float R, float r)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = 2 * Mathf.PI * i / seg;
                var c = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                for (int j = 0; j <= side; j++)
                {
                    float b = 2 * Mathf.PI * j / side;
                    var nn = c * Mathf.Cos(b) + Vector3.up * Mathf.Sin(b);
                    v.Add(c * R + nn * r); n.Add(nn); uv.Add(new Vector2((float)i / seg, (float)j / side));
                }
            }
            for (int i = 0; i < seg; i++)
                for (int j = 0; j < side; j++)
                {
                    int a = i * (side + 1) + j, b = a + side + 1;
                    t.Add(a); t.Add(a + 1); t.Add(b);
                    t.Add(b); t.Add(a + 1); t.Add(b + 1);
                }
            return Finish(v, n, uv, t);
        }

        /// Würfel mit Kantenlänge 1 um den Ursprung.
        public static Mesh Box => Cached("box", () =>
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            Vector3[] dirs = { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back };
            foreach (var d in dirs)
            {
                Vector3 a = d == Vector3.up || d == Vector3.down ? Vector3.right : Vector3.up;
                Vector3 b = Vector3.Cross(d, a);
                AddQuad(v, n, uv, t, (d - a - b) * 0.5f, (d + a - b) * 0.5f, (d + a + b) * 0.5f, (d - a + b) * 0.5f,
                    new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1), d);
            }
            return Finish(v, n, uv, t);
        });

        /// Flaches Quadrat in der xz-Ebene (Kantenlänge 1, zeigt nach oben).
        public static Mesh Quad => Cached("quad", () =>
        {
            var v = new List<Vector3> { new Vector3(-0.5f, 0, -0.5f), new Vector3(0.5f, 0, -0.5f), new Vector3(0.5f, 0, 0.5f), new Vector3(-0.5f, 0, 0.5f) };
            var n = new List<Vector3> { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            var uv = new List<Vector2> { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            var t = new List<int> { 0, 2, 1, 0, 3, 2 };
            return Finish(v, n, uv, t);
        });

        /// Schachbrett: Felder bis ±4, Rand bis ±5, 0,4 hoch
        /// (1 Einheit = 1 Feld). UV: Felder 0,125..0,875 wie in MakeTextures.
        public static Mesh Board => Cached("board", () =>
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            const float inner = 4f, outer = 5f, depth = 0.4f;
            const float uIn = 0.125f;
            void Quad4(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, Vector3 nn)
                => AddQuad(v, n, uv, t, a, b, c, d, ua, ub, uc, ud, nn);
            Vector2 UV(float x, float z, bool isInner) =>
                isInner ? new Vector2(0.5f + x / inner * (0.5f - uIn), 0.5f + z / inner * (0.5f - uIn))
                        : new Vector2(0.5f + x / outer * 0.5f, 0.5f + z / outer * 0.5f);
            // Spielfläche
            Quad4(new Vector3(-inner, 0, -inner), new Vector3(-inner, 0, inner), new Vector3(inner, 0, inner), new Vector3(inner, 0, -inner),
                  UV(-inner, -inner, true), UV(-inner, inner, true), UV(inner, inner, true), UV(inner, -inner, true), Vector3.up);
            // Rahmen oben (vier Trapeze)
            Vector3[] innerC = { new Vector3(-inner, 0, -inner), new Vector3(-inner, 0, inner), new Vector3(inner, 0, inner), new Vector3(inner, 0, -inner) };
            Vector3[] outerC = { new Vector3(-outer, 0, -outer), new Vector3(-outer, 0, outer), new Vector3(outer, 0, outer), new Vector3(outer, 0, -outer) };
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4;
                Quad4(outerC[i], outerC[j], innerC[j], innerC[i],
                      UV(outerC[i].x, outerC[i].z, false), UV(outerC[j].x, outerC[j].z, false),
                      UV(innerC[j].x, innerC[j].z, true), UV(innerC[i].x, innerC[i].z, true), Vector3.up);
            }
            // Seiten
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4;
                Vector3 a = outerC[i], b = outerC[j];
                Vector3 mid = (a + b) * 0.5f;
                Vector3 nn = new Vector3(mid.x, 0, mid.z).normalized;
                Quad4(a + Vector3.down * depth, b + Vector3.down * depth, b, a,
                      new Vector2(0.02f, 0.002f), new Vector2(0.98f, 0.002f), new Vector2(0.98f, 0.012f), new Vector2(0.02f, 0.012f), nn);
            }
            return Finish(v, n, uv, t);
        });

        /// Pfeil auf dem Brett, Länge 1 entlang +z, Breite 1.
        public static Mesh ArrowStem => Quad;
    }
}
