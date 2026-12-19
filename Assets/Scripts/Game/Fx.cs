// SPDX-License-Identifier: AGPL-3.0-only
// Leichtgewichtiges Partikelsystem: Sterne, Herzen, Funken, Rauchwölkchen, Noten, Schweißtropfen.
using System.Collections.Generic;
using UnityEngine;

namespace MonsterChess
{
    public class Fx : MonoBehaviour
    {
        public static Fx I;

        struct P
        {
            public Vector3 pos, vel;
            public float life, max, size, endSize, rot, spin, gravity, drag;
            public Color col;
            public int kind;
            public bool add;
        }

        readonly List<P> parts = new List<P>(1024);
        Mesh meshAlpha, meshAdd;
        Material matAlpha, matAdd;
        readonly List<Vector3> va = new List<Vector3>(), vb = new List<Vector3>();
        readonly List<Vector2> ua = new List<Vector2>(), ub = new List<Vector2>();
        readonly List<Color> ca = new List<Color>(), cb = new List<Color>();
        readonly List<int> ta = new List<int>(), tb = new List<int>();
        public float TimeScale = 1f;

        void Awake()
        {
            I = this;
            meshAlpha = new Mesh(); meshAlpha.MarkDynamic();
            meshAdd = new Mesh(); meshAdd.MarkDynamic();
            matAlpha = Mats.Unlit(FxTex.Atlas, Color.white, false, false, 10);
            matAdd = Mats.Unlit(FxTex.Atlas, Color.white, true, false, 11);
        }

        public void Spawn(Vector3 pos, Vector3 vel, Color col, int kind, float size, float life,
            float gravity = 0f, float endSize = -1f, bool additive = false, float spin = 0f, float drag = 0f)
        {
            if (parts.Count > 1500) return;
            parts.Add(new P
            {
                pos = pos, vel = vel, col = col, kind = kind, size = size, endSize = endSize < 0 ? size : endSize,
                life = 0, max = Mathf.Max(0.05f, life), gravity = gravity, add = additive, rot = Random.Range(0f, 360f),
                spin = spin, drag = drag
            });
        }

        /// Explosion aus Sternen und Funken.
        public void Burst(Vector3 pos, Color col, int count = 18, float speed = 3f, int kind = FxTex.Star, float size = 0.25f, float life = 0.9f, bool additive = false)
        {
            for (int i = 0; i < count; i++)
            {
                var dir = Random.onUnitSphere;
                dir.y = Mathf.Abs(dir.y) * 0.8f + 0.2f;
                Spawn(pos, dir * speed * Random.Range(0.5f, 1.1f), col, kind, size * Random.Range(0.7f, 1.3f), life * Random.Range(0.7f, 1.2f),
                    6f, 0f, additive, Random.Range(-360f, 360f), 1.5f);
            }
        }

        public void Ring(Vector3 pos, Color col, int count = 24, float speed = 3.5f, int kind = FxTex.Circle, float size = 0.22f, float life = 0.6f, bool additive = true)
        {
            for (int i = 0; i < count; i++)
            {
                float a = i * Mathf.PI * 2 / count;
                var dir = new Vector3(Mathf.Cos(a), 0.05f, Mathf.Sin(a));
                Spawn(pos, dir * speed, col, kind, size, life, 0f, size * 0.3f, additive, 0f, 2.5f);
            }
        }

        public void Smoke(Vector3 pos, int count = 10, float radius = 0.35f, Color? col = null, float size = 0.45f)
        {
            var c = col ?? new Color(1f, 1f, 1f, 0.9f);
            for (int i = 0; i < count; i++)
            {
                var off = Random.insideUnitSphere * radius;
                off.y = Mathf.Abs(off.y);
                Spawn(pos + off, off * 1.5f + Vector3.up * Random.Range(0.3f, 0.9f), c, FxTex.Puff, size * Random.Range(0.7f, 1.2f),
                    Random.Range(0.5f, 0.9f), -0.3f, size * 1.6f, false, Random.Range(-90f, 90f), 2f);
            }
        }

        public void Hearts(Vector3 pos, int count = 6)
        {
            for (int i = 0; i < count; i++)
                Spawn(pos + Random.insideUnitSphere * 0.2f, new Vector3(Random.Range(-0.4f, 0.4f), Random.Range(0.8f, 1.6f), Random.Range(-0.4f, 0.4f)),
                    new Color(1f, 0.35f, 0.55f), FxTex.Heart, Random.Range(0.15f, 0.28f), Random.Range(0.9f, 1.4f), -0.4f, 0.05f, false, Random.Range(-40f, 40f));
        }

        public void Notes(Vector3 pos, int count = 3)
        {
            for (int i = 0; i < count; i++)
                Spawn(pos + Random.insideUnitSphere * 0.15f, new Vector3(Random.Range(-0.5f, 0.5f), Random.Range(0.6f, 1.1f), Random.Range(-0.5f, 0.5f)),
                    Color.HSVToRGB(Random.value, 0.6f, 1f), FxTex.Note, Random.Range(0.16f, 0.24f), Random.Range(0.9f, 1.3f), -0.2f, 0.12f, false, Random.Range(-60f, 60f));
        }

        public void Confetti(Vector3 pos, int count = 60, float spread = 4f)
        {
            for (int i = 0; i < count; i++)
            {
                var p = pos + new Vector3(Random.Range(-spread, spread), Random.Range(2f, 4f), Random.Range(-spread, spread));
                Spawn(p, new Vector3(Random.Range(-0.5f, 0.5f), Random.Range(-0.5f, 0.5f), Random.Range(-0.5f, 0.5f)),
                    Color.HSVToRGB(Random.value, 0.75f, 1f), Random.value < 0.5f ? FxTex.Star : FxTex.Sparkle,
                    Random.Range(0.12f, 0.22f), Random.Range(2.0f, 3.2f), 1.2f, -1f, false, Random.Range(-500f, 500f), 0.8f);
            }
        }

        public void Trail(Vector3 pos, Color col, int kind = FxTex.Sparkle, float size = 0.18f)
        {
            Spawn(pos + Random.insideUnitSphere * 0.08f, Random.insideUnitSphere * 0.3f + Vector3.up * 0.2f, col, kind, size, 0.5f, 0f, 0f, true, Random.Range(-200f, 200f));
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime * TimeScale;
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 right = cam.transform.right, up = cam.transform.up;

            va.Clear(); ua.Clear(); ca.Clear(); ta.Clear();
            vb.Clear(); ub.Clear(); cb.Clear(); tb.Clear();

            for (int i = parts.Count - 1; i >= 0; i--)
            {
                var p = parts[i];
                p.life += dt;
                if (p.life >= p.max) { parts.RemoveAt(i); continue; }
                p.vel += Vector3.down * p.gravity * dt;
                p.vel *= Mathf.Clamp01(1f - p.drag * dt);
                p.pos += p.vel * dt;
                p.rot += p.spin * dt;
                parts[i] = p;

                float t = p.life / p.max;
                float size = Mathf.Lerp(p.size, p.endSize, t);
                if (t < 0.12f) size *= t / 0.12f;
                var col = p.col;
                col.a *= t > 0.6f ? (1 - t) / 0.4f : 1f;

                float rr = p.rot * Mathf.Deg2Rad;
                Vector3 rx = (right * Mathf.Cos(rr) + up * Mathf.Sin(rr)) * size * 0.5f;
                Vector3 ry = (-right * Mathf.Sin(rr) + up * Mathf.Cos(rr)) * size * 0.5f;
                Rect uv = FxTex.UV(p.kind);
                var v = p.add ? vb : va; var u = p.add ? ub : ua; var c = p.add ? cb : ca; var tr = p.add ? tb : ta;
                int s = v.Count;
                v.Add(p.pos - rx - ry); v.Add(p.pos - rx + ry); v.Add(p.pos + rx + ry); v.Add(p.pos + rx - ry);
                u.Add(new Vector2(uv.xMin, uv.yMin)); u.Add(new Vector2(uv.xMin, uv.yMax)); u.Add(new Vector2(uv.xMax, uv.yMax)); u.Add(new Vector2(uv.xMax, uv.yMin));
                c.Add(col); c.Add(col); c.Add(col); c.Add(col);
                tr.Add(s); tr.Add(s + 1); tr.Add(s + 2); tr.Add(s); tr.Add(s + 2); tr.Add(s + 3);
            }
            Upload(meshAlpha, va, ua, ca, ta);
            Upload(meshAdd, vb, ub, cb, tb);
            if (va.Count > 0) Graphics.DrawMesh(meshAlpha, Matrix4x4.identity, matAlpha, 0);
            if (vb.Count > 0) Graphics.DrawMesh(meshAdd, Matrix4x4.identity, matAdd, 0);
        }

        static void Upload(Mesh m, List<Vector3> v, List<Vector2> u, List<Color> c, List<int> t)
        {
            m.Clear();
            if (v.Count == 0) return;
            m.SetVertices(v); m.SetUVs(0, u); m.SetColors(c); m.SetTriangles(t, 0);
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 200f);
        }

        public int Count => parts.Count;
    }
}
