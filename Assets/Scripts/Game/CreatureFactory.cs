// SPDX-License-Identifier: AGPL-3.0-only
// Baut die sechs eigenen Monster-Arten aus Grundformen zusammen (zwei Teams: Sonne = Weiß, Mond = Schwarz).
using MonsterChess.Engine;
using UnityEngine;

namespace MonsterChess
{
    public static class CreatureFactory
    {
        public static readonly string[] SkinNames = { "Bunt", "Holz", "Marmor", "Metall", "Fell" };
        static readonly string[] SkinFiles = { null, "Wood", "Marble", "Metal", "Fur" };
        public static int Skin = 0;

        public static readonly string[] Nicknames = { "", "Knuddel", "Hoppel", "Uhuzauber", "Panzerkröte", "Sternfee", "Brummbär" };

        struct Pal
        {
            public Color Body, Belly, Accent, Accent2, Cheek, Dark, Gold;
            public Texture Tex;
        }

        /// Körperfarben je Monster-Art: Sonnen-Team (Weiß) warm, Mond-Team (Schwarz) kühl und dunkler.
        static readonly Color[] SunBody =
        {
            default, new Color(1.0f, 0.84f, 0.3f), new Color(1.0f, 0.66f, 0.36f), new Color(0.98f, 0.76f, 0.5f),
            new Color(1.0f, 0.56f, 0.3f), new Color(1.0f, 0.7f, 0.72f), new Color(0.98f, 0.6f, 0.22f)
        };
        static readonly Color[] MoonBody =
        {
            default, new Color(0.36f, 0.5f, 0.9f), new Color(0.42f, 0.34f, 0.8f), new Color(0.3f, 0.42f, 0.7f),
            new Color(0.2f, 0.58f, 0.66f), new Color(0.55f, 0.36f, 0.82f), new Color(0.3f, 0.24f, 0.58f)
        };

        static Pal Palette(int team, int type)
        {
            Pal p;
            if (team == C.White)
            {
                p.Body = SunBody[type];
                p.Belly = new Color(1.0f, 0.95f, 0.76f);
                p.Accent = new Color(0.98f, 0.36f, 0.1f);
                p.Accent2 = new Color(1.0f, 0.78f, 0.12f);
                p.Cheek = new Color(1.0f, 0.36f, 0.36f);
                p.Dark = new Color(0.42f, 0.22f, 0.1f);
            }
            else
            {
                p.Body = MoonBody[type];
                p.Belly = new Color(0.84f, 0.82f, 0.96f);
                p.Accent = new Color(0.1f, 0.8f, 0.82f);
                p.Accent2 = new Color(0.65f, 0.45f, 1f);
                p.Cheek = new Color(0.98f, 0.45f, 0.75f);
                p.Dark = new Color(0.1f, 0.08f, 0.22f);
            }
            p.Gold = new Color(1f, 0.8f, 0.22f);
            p.Tex = null;
            if (Skin > 0 && Skin < SkinFiles.Length)
                p.Tex = Mats.Load("Skin" + SkinFiles[Skin] + (team == C.White ? "White" : "Black"));
            return p;
        }

        static Material BodyMat(Pal p, Color c)
        {
            if (p.Tex == null) return Mats.Toon(c, null, 0, 0.35f, 0.18f, 1f, null, Line);
            return Mats.Toon(Color.Lerp(Color.white, c, 0.45f), p.Tex, 0.85f, 0.45f, 0.25f, 1.25f, null, Line);
        }

        const float Line = 0.0032f;
        static Material Plain(Color c, float gloss = 0.35f, float rim = 0.18f, Color? emission = null, float outline = Line) => Mats.Toon(c, null, 0, gloss, rim, 1f, emission, outline);

        static Transform Node(Transform parent, string name, Vector3 pos, Vector3 euler = default)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            return go.transform;
        }

        static Transform Part(Transform parent, Mesh mesh, Material mat, Vector3 pos, Vector3 scale, Vector3 euler = default, bool shadows = true)
        {
            var go = new GameObject(mesh.name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = true;
            return go.transform;
        }

        /// Gesicht: Augen (mit Pupillen und Glanzpunkt), Bäckchen, Mund, Augenbrauen, X-Augen, Träne.
        static void Face(Creature c, Pal p, Transform head, float eyeY, float eyeX, float eyeZ, float eyeSize, float mouthY, float mouthZ, float cheekX)
        {
            var white = Plain(Color.white, 0.8f, 0.1f);
            var black = Plain(new Color(0.07f, 0.05f, 0.12f), 0.9f, 0.0f);
            var glint = Plain(Color.white, 0, 0, Color.white, 0f);
            for (int s = -1; s <= 1; s += 2)
            {
                var eye = Part(head, MeshGen.Sphere, white, new Vector3(eyeX * s, eyeY, eyeZ), new Vector3(eyeSize, eyeSize * 1.25f, eyeSize * 0.7f), new Vector3(0, -12f * s, 0), false);
                var pupil = Part(eye, MeshGen.Sphere, black, new Vector3(0.03f * s, -0.04f, 0.33f), new Vector3(0.74f, 0.76f, 0.55f), default, false);
                Part(pupil, MeshGen.Sphere, glint, new Vector3(0.2f, 0.24f, 0.42f), Vector3.one * 0.4f, default, false);
                Part(pupil, MeshGen.Sphere, glint, new Vector3(-0.18f, -0.22f, 0.44f), Vector3.one * 0.18f, default, false);
                if (s < 0) { c.EyeL = eye; c.PupilL = pupil; } else { c.EyeR = eye; c.PupilR = pupil; }

                var brow = Part(head, MeshGen.Box, Plain(p.Dark), new Vector3(eyeX * s, eyeY + eyeSize * 0.85f, eyeZ + 0.01f), new Vector3(eyeSize * 1.1f, eyeSize * 0.18f, eyeSize * 0.2f), default, false);
                var x = Node(head, "x", new Vector3(eyeX * s, eyeY, eyeZ + eyeSize * 0.3f));
                Part(x, MeshGen.Box, black, Vector3.zero, new Vector3(eyeSize * 0.9f, eyeSize * 0.16f, 0.02f), new Vector3(0, 0, 45), false);
                Part(x, MeshGen.Box, black, Vector3.zero, new Vector3(eyeSize * 0.9f, eyeSize * 0.16f, 0.02f), new Vector3(0, 0, -45), false);
                if (s < 0) { c.BrowL = brow.gameObject; c.XL = x.gameObject; } else { c.BrowR = brow.gameObject; c.XR = x.gameObject; }

                Part(head, MeshGen.Sphere, Plain(p.Cheek, 0.2f, 0.1f, null, 0f), new Vector3(cheekX * s, mouthY + 0.02f, mouthZ - 0.03f), new Vector3(eyeSize * 0.8f, eyeSize * 0.5f, eyeSize * 0.3f), default, false);
            }
            c.Mouth = Part(head, MeshGen.Sphere, Plain(new Color(0.62f, 0.14f, 0.2f), 0.5f, 0, null, 0f), new Vector3(0, mouthY, mouthZ), new Vector3(eyeSize * 0.75f, eyeSize * 0.32f, eyeSize * 0.3f), default, false);
            Part(c.Mouth, MeshGen.Sphere, Plain(new Color(1f, 0.55f, 0.6f), 0.3f, 0, null, 0f), new Vector3(0, -0.22f, 0.12f), new Vector3(0.55f, 0.4f, 0.9f), default, false);
            c.Tear = Part(head, MeshGen.Sphere, Plain(new Color(0.55f, 0.85f, 1f), 0.9f, 0.4f, null, 0f), new Vector3(eyeX + 0.02f, eyeY - eyeSize * 0.9f, eyeZ), new Vector3(eyeSize * 0.3f, eyeSize * 0.45f, eyeSize * 0.3f), default, false).gameObject;
        }

        static Transform Arm(Transform parent, Material mat, Vector3 shoulder, Vector3 size, int side)
        {
            var pivot = Node(parent, side < 0 ? "armL" : "armR", shoulder, new Vector3(0, 0, side * -25f));
            Part(pivot, MeshGen.Sphere, mat, new Vector3(0.02f * side, -size.y * 0.4f, 0), size);
            return pivot;
        }

        public static Creature Build(int type, int team, Transform parent)
        {
            var p = Palette(team, type);
            var root = new GameObject((team == C.White ? "W" : "B") + Nicknames[type]);
            root.transform.SetParent(parent, false);
            var c = root.AddComponent<Creature>();
            c.Type = type; c.Team = team;
            c.Nick = Nicknames[type];
            c.Bob = Node(root.transform, "bob", Vector3.zero);
            var body = BodyMat(p, p.Body);
            var belly = BodyMat(p, p.Belly);
            var accent = Plain(p.Accent);
            var accent2 = Plain(p.Accent2);
            var dark = Plain(p.Dark);
            var gold = Plain(p.Gold, 0.9f, 0.4f, new Color(0.15f, 0.1f, 0f));
            var b = c.Bob;

            switch (type)
            {
                case C.Pawn:
                    {
                        Part(b, MeshGen.Sphere, body, new Vector3(0, 0.25f, 0), new Vector3(0.46f, 0.44f, 0.44f));
                        Part(b, MeshGen.Sphere, belly, new Vector3(0, 0.2f, 0.09f), new Vector3(0.3f, 0.28f, 0.3f));
                        for (int s = -1; s <= 1; s += 2)
                            Part(b, MeshGen.Sphere, accent, new Vector3(0.1f * s, 0.035f, 0.07f), new Vector3(0.14f, 0.07f, 0.19f));
                        c.Head = Node(b, "head", new Vector3(0, 0.27f, 0));
                        Face(c, p, c.Head, 0.05f, 0.085f, 0.18f, 0.115f, -0.035f, 0.205f, 0.15f);
                        c.ArmL = Arm(b, body, new Vector3(-0.2f, 0.25f, 0), new Vector3(0.09f, 0.13f, 0.09f), -1);
                        c.ArmR = Arm(b, body, new Vector3(0.2f, 0.25f, 0), new Vector3(0.09f, 0.13f, 0.09f), 1);
                        if (team == C.White)
                        {
                            // Flammen-Schopf
                            c.Hat = Node(c.Head, "tuft", new Vector3(0, 0.19f, -0.02f));
                            Part(c.Hat, MeshGen.Cone, accent, Vector3.zero, new Vector3(0.12f, 0.2f, 0.12f), new Vector3(-10, 0, 0));
                            Part(c.Hat, MeshGen.Cone, accent2, new Vector3(0.05f, -0.02f, 0.01f), new Vector3(0.08f, 0.13f, 0.08f), new Vector3(0, 0, -30));
                            Part(c.Hat, MeshGen.Cone, accent2, new Vector3(-0.05f, -0.02f, 0.01f), new Vector3(0.08f, 0.13f, 0.08f), new Vector3(0, 0, 30));
                        }
                        else
                        {
                            // Sternen-Fühler
                            c.Hat = Node(c.Head, "antenna", new Vector3(0, 0.18f, 0));
                            Part(c.Hat, MeshGen.Cylinder, dark, Vector3.zero, new Vector3(0.025f, 0.14f, 0.025f), new Vector3(-12, 0, 0));
                            Part(c.Hat, MeshGen.Sphere, Plain(p.Accent, 0.6f, 0.3f, p.Accent * 0.4f), new Vector3(0, 0.15f, -0.03f), Vector3.one * 0.07f);
                        }
                        c.Tail = Node(b, "tail", new Vector3(0, 0.15f, -0.21f));
                        Part(c.Tail, MeshGen.Sphere, accent2, Vector3.zero, Vector3.one * 0.08f);
                        c.HeadTop = 0.62f;
                        c.VoicePitch = 1.7f;
                        break;
                    }
                case C.Rook:
                    {
                        for (int sx = -1; sx <= 1; sx += 2)
                            for (int sz = -1; sz <= 1; sz += 2)
                                Part(b, MeshGen.Sphere, body, new Vector3(0.17f * sx, 0.05f, 0.12f * sz), new Vector3(0.14f, 0.12f, 0.14f));
                        // Panzer als Burgturm
                        var shell = Node(b, "shell", new Vector3(0, 0.06f, -0.04f));
                        Part(shell, MeshGen.Frustum, accent2, Vector3.zero, new Vector3(0.6f, 0.5f, 0.56f));
                        Part(shell, MeshGen.Cylinder, accent, new Vector3(0, 0.44f, 0), new Vector3(0.48f, 0.1f, 0.46f));
                        for (int i = 0; i < 6; i++)
                        {
                            float a = i * Mathf.PI * 2 / 6 + 0.3f;
                            Part(shell, MeshGen.Box, accent, new Vector3(Mathf.Cos(a) * 0.19f, 0.6f, Mathf.Sin(a) * 0.18f), new Vector3(0.1f, 0.12f, 0.1f), new Vector3(0, -a * Mathf.Rad2Deg, 0));
                        }
                        Part(shell, MeshGen.Box, dark, new Vector3(0, 0.22f, -0.27f), new Vector3(0.1f, 0.16f, 0.04f));
                        Part(b, MeshGen.Sphere, belly, new Vector3(0, 0.2f, 0.16f), new Vector3(0.36f, 0.26f, 0.16f));
                        c.Head = Node(b, "head", new Vector3(0, 0.38f, 0.2f));
                        Part(c.Head, MeshGen.Sphere, body, Vector3.zero, new Vector3(0.34f, 0.29f, 0.29f));
                        Face(c, p, c.Head, 0.04f, 0.075f, 0.12f, 0.1f, -0.05f, 0.14f, 0.12f);
                        c.ArmL = Arm(b, body, new Vector3(-0.27f, 0.26f, 0.1f), new Vector3(0.1f, 0.15f, 0.1f), -1);
                        c.ArmR = Arm(b, body, new Vector3(0.27f, 0.26f, 0.1f), new Vector3(0.1f, 0.15f, 0.1f), 1);
                        c.Tail = Node(b, "tail", new Vector3(0, 0.1f, -0.3f));
                        Part(c.Tail, MeshGen.Cone, body, Vector3.zero, new Vector3(0.08f, 0.14f, 0.08f), new Vector3(-100, 0, 0));
                        c.HeadTop = 0.78f;
                        c.VoicePitch = 0.75f;
                        break;
                    }
                case C.Knight:
                    {
                        Part(b, MeshGen.Sphere, body, new Vector3(0, 0.3f, 0), new Vector3(0.36f, 0.44f, 0.38f));
                        Part(b, MeshGen.Sphere, belly, new Vector3(0, 0.27f, 0.09f), new Vector3(0.24f, 0.32f, 0.24f));
                        for (int s = -1; s <= 1; s += 2)
                            Part(b, MeshGen.Sphere, accent, new Vector3(0.12f * s, 0.04f, 0.04f), new Vector3(0.14f, 0.08f, 0.28f));
                        c.Head = Node(b, "head", new Vector3(0, 0.6f, 0.05f));
                        Part(c.Head, MeshGen.Sphere, body, Vector3.zero, new Vector3(0.34f, 0.31f, 0.34f));
                        Part(c.Head, MeshGen.Sphere, belly, new Vector3(0, -0.05f, 0.15f), new Vector3(0.21f, 0.15f, 0.17f));
                        Part(c.Head, MeshGen.Sphere, dark, new Vector3(0, -0.02f, 0.235f), new Vector3(0.06f, 0.035f, 0.04f));
                        Face(c, p, c.Head, 0.05f, 0.085f, 0.148f, 0.1f, -0.09f, 0.22f, 0.13f);
                        // Lange Ohren
                        c.EarL = Node(c.Head, "earL", new Vector3(-0.07f, 0.13f, -0.03f), new Vector3(0, 0, 14));
                        Part(c.EarL, MeshGen.Sphere, body, new Vector3(0, 0.15f, 0), new Vector3(0.09f, 0.32f, 0.06f));
                        Part(c.EarL, MeshGen.Sphere, Plain(p.Cheek, 0.2f, 0.1f), new Vector3(0, 0.15f, 0.02f), new Vector3(0.05f, 0.24f, 0.04f));
                        c.EarR = Node(c.Head, "earR", new Vector3(0.07f, 0.13f, -0.03f), new Vector3(0, 0, -14));
                        Part(c.EarR, MeshGen.Sphere, body, new Vector3(0, 0.15f, 0), new Vector3(0.09f, 0.32f, 0.06f));
                        Part(c.EarR, MeshGen.Sphere, Plain(p.Cheek, 0.2f, 0.1f), new Vector3(0, 0.15f, 0.02f), new Vector3(0.05f, 0.24f, 0.04f));
                        // Mähne
                        for (int i = 0; i < 4; i++)
                            Part(c.Head, MeshGen.Sphere, accent, new Vector3(0, 0.12f - i * 0.07f, -0.14f - i * 0.02f), Vector3.one * (0.11f - i * 0.012f));
                        c.ArmL = Arm(b, body, new Vector3(-0.17f, 0.36f, 0.05f), new Vector3(0.08f, 0.15f, 0.08f), -1);
                        c.ArmR = Arm(b, body, new Vector3(0.17f, 0.36f, 0.05f), new Vector3(0.08f, 0.15f, 0.08f), 1);
                        c.Tail = Node(b, "tail", new Vector3(0, 0.2f, -0.2f));
                        Part(c.Tail, MeshGen.Sphere, accent2, new Vector3(0, 0, -0.03f), Vector3.one * 0.14f);
                        c.HeadTop = 1.05f;
                        c.VoicePitch = 1.3f;
                        break;
                    }
                case C.Bishop:
                    {
                        Part(b, MeshGen.Sphere, body, new Vector3(0, 0.32f, 0), new Vector3(0.42f, 0.56f, 0.4f));
                        Part(b, MeshGen.Sphere, belly, new Vector3(0, 0.27f, 0.1f), new Vector3(0.3f, 0.4f, 0.24f));
                        for (int s = -1; s <= 1; s += 2)
                            Part(b, MeshGen.Cone, accent, new Vector3(0.09f * s, 0.0f, 0.1f), new Vector3(0.09f, 0.08f, 0.12f), new Vector3(80, 0, 0));
                        c.Head = Node(b, "head", new Vector3(0, 0.5f, 0.03f));
                        Part(c.Head, MeshGen.Sphere, body, Vector3.zero, new Vector3(0.38f, 0.34f, 0.34f));
                        for (int s = -1; s <= 1; s += 2)
                            Part(c.Head, MeshGen.Sphere, accent2, new Vector3(0.095f * s, 0.06f, 0.15f), new Vector3(0.17f, 0.17f, 0.06f), new Vector3(0, -12f * s, 0));
                        Face(c, p, c.Head, 0.06f, 0.095f, 0.17f, 0.12f, -0.07f, 0.17f, 0.17f);
                        Part(c.Head, MeshGen.Cone, accent, new Vector3(0, -0.0f, 0.19f), new Vector3(0.07f, 0.1f, 0.07f), new Vector3(110, 0, 0));
                        // Zauberhut
                        c.Hat = Node(c.Head, "hat", new Vector3(0, 0.13f, -0.02f), new Vector3(-12, 0, 6));
                        Part(c.Hat, MeshGen.Cylinder, accent2, Vector3.zero, new Vector3(0.44f, 0.03f, 0.44f));
                        Part(c.Hat, MeshGen.Cone, Plain(team == C.White ? new Color(0.95f, 0.35f, 0.2f) : new Color(0.25f, 0.2f, 0.55f)), new Vector3(0, 0.02f, 0), new Vector3(0.3f, 0.42f, 0.3f));
                        Part(c.Hat, MeshGen.Torus, gold, new Vector3(0, 0.06f, 0), new Vector3(0.27f, 0.25f, 0.27f));
                        Part(c.Hat, MeshGen.Sphere, Plain(p.Gold, 0.9f, 0.3f, p.Gold * 0.6f), new Vector3(0, 0.22f, 0.11f), Vector3.one * 0.06f);
                        c.ArmL = Arm(b, body, new Vector3(-0.2f, 0.38f, 0), new Vector3(0.08f, 0.24f, 0.15f), -1);
                        c.ArmR = Arm(b, body, new Vector3(0.2f, 0.38f, 0), new Vector3(0.08f, 0.24f, 0.15f), 1);
                        c.Tail = Node(b, "tail", new Vector3(0, 0.12f, -0.18f));
                        Part(c.Tail, MeshGen.Cone, accent2, Vector3.zero, new Vector3(0.14f, 0.16f, 0.06f), new Vector3(-120, 0, 0));
                        c.HeadTop = 1.2f;
                        c.VoicePitch = 1.0f;
                        break;
                    }
                case C.Queen:
                    {
                        Part(b, MeshGen.Dome, accent2, new Vector3(0, 0.0f, 0), new Vector3(0.5f, 0.3f, 0.48f));
                        Part(b, MeshGen.Sphere, body, new Vector3(0, 0.32f, 0), new Vector3(0.34f, 0.5f, 0.32f));
                        Part(b, MeshGen.Sphere, belly, new Vector3(0, 0.33f, 0.08f), new Vector3(0.22f, 0.36f, 0.2f));
                        c.Head = Node(b, "head", new Vector3(0, 0.63f, 0.02f));
                        Part(c.Head, MeshGen.Sphere, body, Vector3.zero, new Vector3(0.35f, 0.31f, 0.3f));
                        Part(c.Head, MeshGen.Sphere, belly, new Vector3(0, -0.05f, 0.12f), new Vector3(0.17f, 0.12f, 0.12f));
                        Part(c.Head, MeshGen.Sphere, dark, new Vector3(0, -0.03f, 0.18f), new Vector3(0.05f, 0.035f, 0.035f));
                        Face(c, p, c.Head, 0.04f, 0.085f, 0.133f, 0.1f, -0.09f, 0.17f, 0.13f);
                        c.EarL = Node(c.Head, "earL", new Vector3(-0.1f, 0.1f, -0.01f), new Vector3(0, 0, 18));
                        Part(c.EarL, MeshGen.Cone, body, Vector3.zero, new Vector3(0.12f, 0.2f, 0.08f));
                        Part(c.EarL, MeshGen.Cone, Plain(p.Cheek, 0.2f, 0.1f), new Vector3(0, 0.01f, 0.02f), new Vector3(0.07f, 0.14f, 0.05f));
                        c.EarR = Node(c.Head, "earR", new Vector3(0.1f, 0.1f, -0.01f), new Vector3(0, 0, -18));
                        Part(c.EarR, MeshGen.Cone, body, Vector3.zero, new Vector3(0.12f, 0.2f, 0.08f));
                        Part(c.EarR, MeshGen.Cone, Plain(p.Cheek, 0.2f, 0.1f), new Vector3(0, 0.01f, 0.02f), new Vector3(0.07f, 0.14f, 0.05f));
                        // Diadem
                        c.Hat = Node(c.Head, "tiara", new Vector3(0, 0.14f, 0.02f));
                        Part(c.Hat, MeshGen.Torus, gold, Vector3.zero, new Vector3(0.2f, 0.18f, 0.2f));
                        for (int i = -1; i <= 1; i++)
                            Part(c.Hat, MeshGen.Cone, gold, new Vector3(i * 0.06f, 0.01f, 0.08f - Mathf.Abs(i) * 0.02f), new Vector3(0.045f, i == 0 ? 0.12f : 0.08f, 0.045f));
                        Part(c.Hat, MeshGen.Sphere, Plain(new Color(1f, 0.3f, 0.6f), 0.9f, 0.4f, new Color(0.4f, 0.05f, 0.2f)), new Vector3(0, 0.03f, 0.1f), Vector3.one * 0.05f);
                        c.ArmL = Arm(b, body, new Vector3(-0.15f, 0.42f, 0.02f), new Vector3(0.07f, 0.17f, 0.07f), -1);
                        c.ArmR = Arm(b, body, new Vector3(0.15f, 0.42f, 0.02f), new Vector3(0.07f, 0.17f, 0.07f), 1);
                        // Buschiger Schwanz
                        c.Tail = Node(b, "tail", new Vector3(0, 0.18f, -0.16f));
                        for (int i = 0; i < 4; i++)
                        {
                            float k = i / 3f;
                            Part(c.Tail, MeshGen.Sphere, i == 3 ? belly : body, new Vector3(0, k * 0.32f, -0.08f - Mathf.Sin(k * 2.2f) * 0.12f), Vector3.one * (0.17f - i * 0.02f));
                        }
                        c.HeadTop = 1.0f;
                        c.VoicePitch = 1.45f;
                        break;
                    }
                default: // König
                    {
                        Part(b, MeshGen.Sphere, Plain(p.Accent), new Vector3(0, 0.42f, -0.1f), new Vector3(0.58f, 0.56f, 0.4f));
                        Part(b, MeshGen.Sphere, body, new Vector3(0, 0.37f, 0.02f), new Vector3(0.56f, 0.64f, 0.5f));
                        Part(b, MeshGen.Sphere, belly, new Vector3(0, 0.32f, 0.13f), new Vector3(0.38f, 0.42f, 0.32f));
                        for (int s = -1; s <= 1; s += 2)
                            Part(b, MeshGen.Sphere, body, new Vector3(0.15f * s, 0.045f, 0.09f), new Vector3(0.18f, 0.09f, 0.22f));
                        c.Head = Node(b, "head", new Vector3(0, 0.74f, 0.05f));
                        Part(c.Head, MeshGen.Sphere, body, Vector3.zero, new Vector3(0.44f, 0.39f, 0.4f));
                        Part(c.Head, MeshGen.Sphere, belly, new Vector3(0, -0.07f, 0.15f), new Vector3(0.2f, 0.14f, 0.14f));
                        Part(c.Head, MeshGen.Sphere, dark, new Vector3(0, -0.035f, 0.215f), new Vector3(0.075f, 0.05f, 0.05f));
                        Face(c, p, c.Head, 0.05f, 0.1f, 0.178f, 0.11f, -0.11f, 0.2f, 0.16f);
                        c.EarL = Node(c.Head, "earL", new Vector3(-0.16f, 0.13f, -0.02f));
                        Part(c.EarL, MeshGen.Sphere, body, Vector3.zero, new Vector3(0.13f, 0.13f, 0.08f));
                        Part(c.EarL, MeshGen.Sphere, Plain(p.Cheek, 0.2f, 0.1f), new Vector3(0, 0, 0.02f), new Vector3(0.07f, 0.07f, 0.06f));
                        c.EarR = Node(c.Head, "earR", new Vector3(0.16f, 0.13f, -0.02f));
                        Part(c.EarR, MeshGen.Sphere, body, Vector3.zero, new Vector3(0.13f, 0.13f, 0.08f));
                        Part(c.EarR, MeshGen.Sphere, Plain(p.Cheek, 0.2f, 0.1f), new Vector3(0, 0, 0.02f), new Vector3(0.07f, 0.07f, 0.06f));
                        // Krone
                        c.Hat = Node(c.Head, "crown", new Vector3(0, 0.15f, 0), new Vector3(0, 0, 4));
                        Part(c.Hat, MeshGen.Cylinder, gold, Vector3.zero, new Vector3(0.26f, 0.1f, 0.26f));
                        for (int i = 0; i < 5; i++)
                        {
                            float a = i * Mathf.PI * 2 / 5 + Mathf.PI / 2;
                            Part(c.Hat, MeshGen.Cone, gold, new Vector3(Mathf.Cos(a) * 0.11f, 0.09f, Mathf.Sin(a) * 0.11f), new Vector3(0.06f, 0.1f, 0.06f));
                        }
                        Part(c.Hat, MeshGen.Sphere, Plain(new Color(0.95f, 0.15f, 0.25f), 0.9f, 0.3f, new Color(0.3f, 0, 0.05f)), new Vector3(0, 0.05f, 0.13f), Vector3.one * 0.06f);
                        Part(c.Hat, MeshGen.Sphere, Plain(new Color(0.2f, 0.5f, 1f), 0.9f, 0.3f, new Color(0, 0.1f, 0.3f)), new Vector3(0.1f, 0.05f, 0.08f), Vector3.one * 0.045f);
                        Part(c.Hat, MeshGen.Sphere, Plain(new Color(0.2f, 0.9f, 0.4f), 0.9f, 0.3f, new Color(0, 0.2f, 0.05f)), new Vector3(-0.1f, 0.05f, 0.08f), Vector3.one * 0.045f);
                        c.ArmL = Arm(b, body, new Vector3(-0.27f, 0.46f, 0.04f), new Vector3(0.13f, 0.22f, 0.13f), -1);
                        c.ArmR = Arm(b, body, new Vector3(0.27f, 0.46f, 0.04f), new Vector3(0.13f, 0.22f, 0.13f), 1);
                        c.Tail = Node(b, "tail", new Vector3(0, 0.18f, -0.26f));
                        Part(c.Tail, MeshGen.Sphere, body, Vector3.zero, Vector3.one * 0.1f);
                        c.HeadTop = 1.22f;
                        c.VoicePitch = 0.6f;
                        break;
                    }
            }

            // Schattenfleck am Boden
            var sh = Part(root.transform, MeshGen.Quad, Mats.Unlit(FxTex.Round, new Color(0, 0, 0, 0.38f), false, false, -50), new Vector3(0, 0.012f, 0), Vector3.one * 0.62f, default, false);
            sh.GetComponent<MeshRenderer>().receiveShadows = false;
            c.Shadow = sh;
            c.Init();
            return c;
        }
    }
}
