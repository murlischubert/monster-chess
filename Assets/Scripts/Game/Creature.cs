// SPDX-License-Identifier: AGPL-3.0-only
// Ein Monster auf dem Brett: Atmen, Blinzeln, Umschauen und alle Bewegungen, Gags und Gefühle.
using System.Collections;
using System.Collections.Generic;
using MonsterChess.Engine;
using UnityEngine;

namespace MonsterChess
{
    public class Creature : MonoBehaviour
    {
        // ---- Aufbau (vom CreatureFactory gesetzt) ----
        public int Type, Team;
        public Transform Bob, Head, EyeL, EyeR, PupilL, PupilR, Mouth, ArmL, ArmR, EarL, EarR, Tail, Hat, Shadow;
        public GameObject BrowL, BrowR, XL, XR, Tear;
        public float HeadTop = 0.8f;
        public float VoicePitch = 1f;
        public string Nick = "";

        // ---- Zustand ----
        public int Square = -1;
        public bool Captured;
        public bool Busy;          // in einer Aktion (keine Gags)
        public bool AutoFace = true;
        public float Yaw, TargetYaw;
        public float FaceOffset;
        public Vector3? LookPoint;

        // ---- Animationsgrößen (von Koroutinen gesetzt) ----
        public float Hop, Squash, Spin, TiltX, TiltZ, MouthOpen, ArmLUp, ArmRUp, Wave, Shake, Flash, Scale = 1f, EyeClose, Lean;
        public bool XEyes, HappyEyes, Angry, Dizzy, Sleeping, Sad;
        public float HeadTilt, HeadNod;

        public string Bubble;
        public float BubbleUntil;
        public Color BubbleColor = Color.white;

        float t, phase, blinkTimer, blinkT = -1, earT, idleSince;
        Renderer[] rends;
        MaterialPropertyBlock mpb;
        Quaternion eyeRotL, eyeRotR;
        MeshRenderer eyeRendL, eyeRendR;
        Material eyeOpenMat;
        bool eyesClosed;
        static Material LidMat => Mats.Toon(new Color(0.10f, 0.07f, 0.14f), null, 0, 0f, 0f);
        Vector3 eyeScaleL, eyeScaleR, pupilPosL, pupilPosR, mouthScale, mouthPos;
        Quaternion armLBase, armRBase, earLBase, earRBase, tailBase, headBase;
        Transform[] stars;
        Vector3 shadowScale;
        float lastFlash = -1;

        public Vector3 HeadWorld => Head != null ? Head.position : transform.position + Vector3.up * HeadTop * 0.8f;
        public Vector3 TopWorld => transform.position + Vector3.up * (HeadTop * Scale + Hop + 0.1f);

        public void Init()
        {
            rends = GetComponentsInChildren<Renderer>(true);
            mpb = new MaterialPropertyBlock();
            phase = Random.Range(0f, 10f);
            blinkTimer = Random.Range(1f, 4f);
            FaceOffset = Random.Range(-14f, 14f);
            if (EyeL) { eyeScaleL = EyeL.localScale; eyeRotL = EyeL.localRotation; eyeRendL = EyeL.GetComponent<MeshRenderer>(); eyeOpenMat = eyeRendL.sharedMaterial; }
            if (EyeR) { eyeScaleR = EyeR.localScale; eyeRotR = EyeR.localRotation; eyeRendR = EyeR.GetComponent<MeshRenderer>(); }
            if (PupilL) pupilPosL = PupilL.localPosition;
            if (PupilR) pupilPosR = PupilR.localPosition;
            if (Mouth) { mouthScale = Mouth.localScale; mouthPos = Mouth.localPosition; }
            if (ArmL) armLBase = ArmL.localRotation;
            if (ArmR) armRBase = ArmR.localRotation;
            if (EarL) earLBase = EarL.localRotation;
            if (EarR) earRBase = EarR.localRotation;
            if (Tail) tailBase = Tail.localRotation;
            if (Head) headBase = Head.localRotation;
            if (Shadow) shadowScale = Shadow.localScale;
            SetActive(BrowL, false); SetActive(BrowR, false); SetActive(XL, false); SetActive(XR, false); SetActive(Tear, false);
            // Schwindel-Sterne
            stars = new Transform[3];
            var mat = Mats.Unlit(FxTex.Atlas, new Color(1f, 0.92f, 0.3f), false, false, 5);
            for (int i = 0; i < 3; i++)
            {
                var go = new GameObject("star");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = StarQuad;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                go.SetActive(false);
                stars[i] = go.transform;
            }
            idleSince = Time.time;
        }

        static Mesh starQuad;
        static Mesh StarQuad
        {
            get
            {
                if (starQuad != null) return starQuad;
                var uv = FxTex.UV(FxTex.Star);
                starQuad = new Mesh();
                starQuad.vertices = new[] { new Vector3(-0.5f, -0.5f, 0), new Vector3(-0.5f, 0.5f, 0), new Vector3(0.5f, 0.5f, 0), new Vector3(0.5f, -0.5f, 0) };
                starQuad.uv = new[] { new Vector2(uv.xMin, uv.yMin), new Vector2(uv.xMin, uv.yMax), new Vector2(uv.xMax, uv.yMax), new Vector2(uv.xMax, uv.yMin) };
                starQuad.colors = new[] { Color.white, Color.white, Color.white, Color.white };
                starQuad.triangles = new[] { 0, 1, 2, 0, 2, 3 };
                return starQuad;
            }
        }

        static void SetActive(GameObject g, bool on) { if (g != null && g.activeSelf != on) g.SetActive(on); }

        public bool IsIdle => !Busy && !Captured;
        public float IdleFor => Time.time - idleSince;
        public void MarkActive() { idleSince = Time.time; Sleeping = false; }

        public void Say(string text, float seconds = 1.6f, Color? color = null, bool voice = true)
        {
            Bubble = text;
            BubbleUntil = Time.time + seconds / Mathf.Max(0.5f, Anim.Speed);
            BubbleColor = color ?? Color.white;
            if (voice && Sfx.I != null) Sfx.I.Babble(VoicePitch, Mathf.Clamp(text.Length / 3, 1, 4), 0.55f);
        }

        void LateUpdate()
        {
            float dt = Anim.Dt;
            t += dt;

            // Blickrichtung: im Ruhezustand schauen alle zur Kamera
            var cam = Camera.main;
            if (AutoFace && cam != null)
            {
                var d = cam.transform.position - transform.position;
                TargetYaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg + FaceOffset;
            }
            Yaw = Mathf.LerpAngle(Yaw, TargetYaw, 1f - Mathf.Exp(-7f * dt));
            transform.rotation = Quaternion.Euler(0, Yaw + Spin, 0);

            float breathe = Mathf.Sin(t * (Sleeping ? 1.4f : 2.4f) + phase) * (Sleeping ? 0.05f : 0.025f);
            Vector3 shake = Shake > 0 ? new Vector3(Mathf.Sin(t * 61f) * Shake, 0, Mathf.Cos(t * 53f) * Shake * 0.6f) : Vector3.zero;
            Bob.localPosition = new Vector3(shake.x, Hop, shake.z + Lean * 0.1f);
            Bob.localRotation = Quaternion.Euler(TiltX + Lean * 12f, 0, TiltZ);
            float sq = Squash;
            Bob.localScale = Scale * new Vector3(1 + sq * 0.5f + breathe * 0.4f, Mathf.Max(0.05f, 1 - sq + breathe), 1 + sq * 0.5f + breathe * 0.4f);

            // Schatten bleibt am Boden
            if (Shadow)
            {
                float h = Mathf.Clamp01(1f - Hop * 0.5f);
                Shadow.localPosition = new Vector3(0, 0.012f - transform.position.y, 0);
                Shadow.localScale = shadowScale * Scale * Mathf.Lerp(0.45f, 1f, h);
            }

            // Augen
            blinkTimer -= dt;
            if (blinkTimer <= 0) { blinkT = 0; blinkTimer = Random.Range(1.8f, 5f); }
            float blink = 0;
            if (blinkT >= 0)
            {
                blinkT += dt;
                blink = Mathf.Sin(Mathf.Clamp01(blinkT / 0.16f) * Mathf.PI);
                if (blinkT > 0.16f) blinkT = -1;
            }
            float close = Mathf.Max(blink, Mathf.Max(EyeClose, Sleeping ? 1f : 0f));
            if (HappyEyes) close = Mathf.Max(close, 0.82f);
            bool showEyes = !XEyes;
            if (EyeL)
            {
                SetActive(EyeL.gameObject, showEyes);
                SetActive(EyeR.gameObject, showEyes);
                var sl = eyeScaleL; sl.y *= Mathf.Lerp(1f, 0.12f, close);
                var sr = eyeScaleR; sr.y *= Mathf.Lerp(1f, 0.12f, close);
                if (Sad) { sl.y *= 0.8f; sr.y *= 0.8f; }
                EyeL.localScale = sl; EyeR.localScale = sr;
                // Geschlossene Augen sind dunkle Linien, fröhliche leicht schräg (^ ^)
                bool closed = close > 0.6f;
                if (closed != eyesClosed)
                {
                    eyesClosed = closed;
                    eyeRendL.sharedMaterial = eyeRendR.sharedMaterial = closed ? LidMat : eyeOpenMat;
                }
                float tilt = HappyEyes && closed ? 16f : 0f;
                EyeL.localRotation = eyeRotL * Quaternion.Euler(0, 0, tilt);
                EyeR.localRotation = eyeRotR * Quaternion.Euler(0, 0, -tilt);
            }
            SetActive(XL, XEyes); SetActive(XR, XEyes);
            SetActive(BrowL, Angry || Sad); SetActive(BrowR, Angry || Sad);
            if (BrowL && (Angry || Sad))
            {
                float a = Angry ? 22f : -18f;
                BrowL.transform.localRotation = Quaternion.Euler(0, 0, -a);
                BrowR.transform.localRotation = Quaternion.Euler(0, 0, a);
            }
            SetActive(Tear, Sad && !Sleeping);
            if (PupilL)
            {
                bool showP = close < 0.6f;
                SetActive(PupilL.gameObject, showP);
                SetActive(PupilR.gameObject, showP);
                Vector2 look = Vector2.zero;
                if (LookPoint.HasValue && Head)
                {
                    var local = Head.InverseTransformPoint(LookPoint.Value);
                    look = new Vector2(Mathf.Clamp(local.x * 0.35f, -0.35f, 0.35f), Mathf.Clamp(local.y * 0.35f, -0.3f, 0.3f));
                }
                else
                {
                    look = new Vector2(Mathf.Sin(t * 0.5f + phase) * 0.15f, Mathf.Sin(t * 0.37f + phase) * 0.08f);
                }
                if (Dizzy) look = new Vector2(Mathf.Sin(t * 9) * 0.3f, Mathf.Cos(t * 9) * 0.25f);
                PupilL.localPosition = pupilPosL + new Vector3(look.x, look.y, 0) * 0.5f;
                PupilR.localPosition = pupilPosR + new Vector3(look.x, look.y, 0) * 0.5f;
            }

            // Mund
            if (Mouth)
            {
                float mo = Mathf.Max(MouthOpen, Sleeping ? 0.15f + 0.15f * Mathf.Sin(t * 1.4f + phase) : 0f);
                Mouth.localScale = new Vector3(mouthScale.x * (1 + mo * 0.5f), mouthScale.y * (1 + mo * 3.2f), mouthScale.z);
                Mouth.localPosition = mouthPos + Vector3.down * mo * mouthScale.y * 0.8f;
            }

            // Kopf
            if (Head)
            {
                float yawLook = 0;
                if (LookPoint.HasValue)
                {
                    var dir = transform.InverseTransformPoint(LookPoint.Value);
                    yawLook = Mathf.Clamp(Mathf.Atan2(dir.x, Mathf.Max(0.05f, dir.z)) * Mathf.Rad2Deg, -55f, 55f);
                }
                float idleTilt = Mathf.Sin(t * 0.8f + phase) * 4f;
                Head.localRotation = headBase * Quaternion.Euler(HeadNod + (Sleeping ? 18f : 0f) + (Sad ? 12f : 0f), yawLook, HeadTilt + idleTilt);
            }

            // Arme
            float wave = Wave > 0 ? Mathf.Sin(t * 16f) * Wave * 35f : 0f;
            float armIdle = Mathf.Sin(t * 2.4f + phase) * 4f;
            if (ArmL) ArmL.localRotation = armLBase * Quaternion.Euler(0, 0, -(ArmLUp * 125f + wave + armIdle));
            if (ArmR) ArmR.localRotation = armRBase * Quaternion.Euler(0, 0, ArmRUp * 125f + wave + armIdle);

            // Ohren und Schwanz
            earT -= dt;
            float twitch = 0;
            if (earT < 0) { if (earT < -0.25f) earT = Random.Range(2f, 6f); else twitch = Mathf.Sin(-earT / 0.25f * Mathf.PI * 2) * 12f; }
            float droop = Sad || Sleeping ? 25f : 0f;
            if (EarL) EarL.localRotation = earLBase * Quaternion.Euler(droop, 0, twitch);
            if (EarR) EarR.localRotation = earRBase * Quaternion.Euler(droop, 0, -twitch * 0.7f);
            if (Tail) Tail.localRotation = tailBase * Quaternion.Euler(0, Mathf.Sin(t * (HappyEyes ? 14f : 3f) + phase) * (HappyEyes ? 30f : 12f), 0);

            // Schwindel-Sterne
            for (int i = 0; i < 3; i++)
            {
                SetActive(stars[i].gameObject, Dizzy);
                if (!Dizzy) continue;
                float a = t * 4f + i * Mathf.PI * 2 / 3;
                var top = new Vector3(0, HeadTop * Scale + Hop + 0.06f, 0);
                stars[i].position = transform.position + top + new Vector3(Mathf.Cos(a) * 0.22f, Mathf.Sin(a * 2) * 0.03f, Mathf.Sin(a) * 0.22f) * Scale;
                if (cam) stars[i].rotation = cam.transform.rotation;
                stars[i].localScale = Vector3.one * 0.16f * Scale;
            }

            // Treffer-Blitz
            if (Mathf.Abs(Flash - lastFlash) > 0.001f)
            {
                lastFlash = Flash;
                mpb.SetFloat("_Flash", Flash);
                foreach (var r in rends)
                    if (r != null && r.sharedMaterial != null && r.sharedMaterial.shader == Mats.ToonShader) r.SetPropertyBlock(mpb);
            }
        }

        // =====================================================================
        // Grundbewegungen
        // =====================================================================

        public IEnumerator TurnTo(Vector3 world, float dur = 0.18f)
        {
            AutoFace = false;
            var d = world - transform.position;
            if (d.sqrMagnitude < 0.0001f) yield break;
            float target = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            TargetYaw = target;
            yield return Anim.Wait(dur);
        }

        public IEnumerator Squish(float amount = 0.3f, float dur = 0.25f)
        {
            yield return Anim.Tween(dur, k => Squash = amount * Mathf.Sin(k * Mathf.PI) * (1 - k * 0.3f));
            Squash = 0;
        }

        /// Ein Bogensprung von hier nach "to".
        public IEnumerator Jump(Vector3 to, float height, float dur, float flips = 0f, bool sound = true)
        {
            var from = transform.position;
            if (sound) Sfx.I?.Play("hop", 0.7f, 1.1f - height * 0.15f);
            yield return Anim.Tween(0.08f, k => Squash = 0.25f * k);
            yield return Anim.Tween(dur, k =>
            {
                transform.position = Vector3.Lerp(from, to, k);
                Hop = height * Anim.Arc(k);
                Squash = k < 0.5f ? -0.18f * Anim.Arc(k * 2) : 0f;
                TiltX = flips * 360f * Anim.EaseInOut(k);
            });
            transform.position = to; Hop = 0; TiltX = 0;
            if (sound) Sfx.I?.Play(height > 0.6f ? "boing" : "step", 0.6f);
            yield return Squish(0.3f, 0.2f);
        }

        /// Dauer eines Zuges: die Figur läuft gleichmäßig und geradlinig in 1,0 s.
        public const float MoveSeconds = 1.0f;

        /// Zieht auf ein Zielfeld: Position läuft linear in 1,0 s; Hüpfer, Wackeln und Saltos kommen obendrauf.
        public IEnumerator MoveTo(Vector3 to, bool fast = false)
        {
            Busy = true;
            MarkActive();
            yield return TurnTo(to, 0.1f);
            var from = transform.position;
            float dist = Vector3.Distance(from, to);
            float dur = fast ? 0.6f : MoveSeconds;
            int hops = Mathf.Max(1, Mathf.RoundToInt(dist / 0.55f));
            int steps = Mathf.Max(2, Mathf.RoundToInt(dist / (Type == C.King ? 0.3f : 0.4f)));
            bool flip = Type == C.Knight && Random.value < 0.6f;
            int lastBeat = 0;
            switch (Type)
            {
                case C.Knight: Say(Pick("Hopp!", "Huiii!", "Spring!"), 1f); Sfx.I?.Play("hop", 0.7f, 0.9f); break;
                case C.Bishop: Sfx.I?.Play("whoosh", 0.5f, 1.2f); break;
                case C.Queen: Sfx.I?.Play("sparkle", 0.4f); break;
            }
            yield return Anim.Tween(dur, k =>
            {
                transform.position = Vector3.Lerp(from, to, k);
                switch (Type)
                {
                    case C.Pawn:
                        {
                            float ph = k * hops;
                            int beat = Mathf.Min(hops, (int)ph);
                            float local = ph - (int)ph;
                            Hop = 0.28f * Mathf.Sin(local * Mathf.PI) * (k < 1f ? 1f : 0f);
                            Squash = local < 0.12f ? 0.25f * (1 - local / 0.12f) : -0.12f * Mathf.Sin(local * Mathf.PI);
                            if (beat > lastBeat) { lastBeat = beat; Sfx.I?.Play("step", 0.5f, 1.3f); }
                            break;
                        }
                    case C.Knight:
                        Hop = 1.4f * Anim.Arc(k);
                        TiltX = flip ? 360f * Anim.EaseInOut(k) : 0f;
                        Squash = -0.15f * Anim.Arc(k);
                        break;
                    case C.Bishop:
                        Hop = 0.35f * Mathf.Sin(k * Mathf.PI);
                        TiltZ = Mathf.Sin(k * Mathf.PI * 2) * 8f;
                        if (Random.value < 0.5f) Fx.I?.Trail(transform.position + Vector3.up * 0.4f, TeamGlow);
                        break;
                    case C.Queen:
                        Hop = 0.25f * Mathf.Sin(k * Mathf.PI);
                        Spin = 360f * Anim.EaseInOut(k);
                        if (Random.value < 0.35f) Fx.I?.Trail(transform.position + Vector3.up * 0.5f, new Color(1f, 0.85f, 0.4f), FxTex.Star, 0.14f);
                        break;
                    default: // Turm stapft, König watschelt
                        {
                            float ph = k * steps;
                            int beat = Mathf.Min(steps, (int)ph);
                            float local = ph - (int)ph;
                            int side = beat % 2 == 0 ? 1 : -1;
                            TiltZ = side * (Type == C.King ? 10f : 7f) * Mathf.Sin(local * Mathf.PI);
                            Hop = (Type == C.King ? 0.05f : 0.06f) * Mathf.Sin(local * Mathf.PI);
                            if (beat > lastBeat)
                            {
                                lastBeat = beat;
                                Sfx.I?.Play("step", 0.45f, Type == C.King ? 0.6f : 0.7f);
                                if (Type == C.Rook && beat % 2 == 0) Fx.I?.Smoke(transform.position, 2, 0.15f, new Color(0.9f, 0.85f, 0.75f, 0.6f), 0.2f);
                            }
                            break;
                        }
                }
            });
            transform.position = to;
            Hop = 0; TiltX = 0; TiltZ = 0; Spin = 0; Squash = 0;
            Sfx.I?.Play(Type == C.Knight ? "boing" : "step", 0.55f);
            if (Type == C.Knight || Type == C.Pawn) yield return Squish(0.25f, 0.15f);
            AutoFace = true;
            Busy = false;
        }

        public Color TeamGlow => Team == C.White ? new Color(1f, 0.75f, 0.3f) : new Color(0.45f, 0.95f, 1f);

        public static string Pick(params string[] s) => s[Random.Range(0, s.Length)];

        // =====================================================================
        // Gefühle
        // =====================================================================

        public IEnumerator Cheer(float seconds = 1.2f, bool talk = true)
        {
            Busy = true;
            MarkActive();
            HappyEyes = true;
            if (talk) Say(Pick("Juhu!", "Jippie!", "Yeah!", "Hurra!", "Super!"), 1.2f);
            float end = seconds;
            float tt = 0;
            while (tt < end)
            {
                yield return Anim.Tween(0.32f, k =>
                {
                    Hop = 0.32f * Anim.Arc(k);
                    ArmLUp = ArmRUp = Anim.Arc(k);
                    MouthOpen = 0.6f * Anim.Arc(k);
                });
                yield return Squish(0.2f, 0.12f);
                tt += 0.44f;
            }
            Hop = 0; ArmLUp = ArmRUp = 0; MouthOpen = 0;
            HappyEyes = false;
            Busy = false;
        }

        public IEnumerator Scared(float seconds = 1.2f, string text = null)
        {
            bool wasBusy = Busy;
            Busy = true;
            MarkActive();
            Say(text ?? Pick("Hilfe!", "Oh nein!", "Iiieks!", "Mama!"), seconds, new Color(1f, 0.85f, 0.85f));
            Sfx.I?.Play("squeak", 0.5f, Random.Range(0.9f, 1.2f));
            EyeClose = 0;
            yield return Anim.Tween(seconds, k =>
            {
                Shake = 0.035f * (1 - k * 0.5f);
                Squash = 0.12f;
                ArmLUp = ArmRUp = 0.7f;
                MouthOpen = 0.4f;
                if (Random.value < 0.06f) Fx.I?.Spawn(HeadWorld + new Vector3(Random.Range(-0.2f, 0.2f), 0.1f, 0), new Vector3(Random.Range(-0.6f, 0.6f), 0.8f, 0),
                    new Color(0.6f, 0.85f, 1f), FxTex.Drop, 0.12f, 0.6f, 4f);
            });
            Shake = 0; Squash = 0; ArmLUp = ArmRUp = 0; MouthOpen = 0;
            Busy = wasBusy;
        }

        public IEnumerator Faint()
        {
            Busy = true;
            XEyes = true;
            Say(Pick("Uff…", "Auweia…", "Ohhh…"), 1.4f, new Color(0.85f, 0.85f, 1f));
            yield return Anim.Tween(0.6f, k => { TiltZ = 85f * Anim.EaseIn(k); Hop = 0.1f * Anim.Arc(k); });
            Sfx.I?.Play("thud", 0.6f);
            Dizzy = true;
            yield return Squish(0.15f, 0.2f);
        }

        public IEnumerator StandUp()
        {
            yield return Anim.Tween(0.4f, k => TiltZ = Mathf.Lerp(TiltZ, 0, k));
            TiltZ = 0; XEyes = false; Dizzy = false;
        }

        // =====================================================================
        // Gags im Leerlauf
        // =====================================================================

        public IEnumerator Gag(Creature neighbour)
        {
            Busy = true;
            MarkActive();
            int typeGags = 3;
            int pick = Random.Range(0, 11 + typeGags);
            if (neighbour != null && Random.value < 0.18f) pick = 100;
            switch (pick)
            {
                case 0: // Hüpfen mit Noten
                    Fx.I?.Notes(HeadWorld + Vector3.up * 0.3f, 3);
                    Say(Pick("♪ La la la", "♪ Dü dü dü", "♪ Tralala"), 1.6f);
                    for (int i = 0; i < 3; i++) yield return Jump(transform.position, 0.2f, 0.24f, 0f, i == 0);
                    break;
                case 1: // Pirouette
                    Sfx.I?.Play("whoosh", 0.4f, 1.4f);
                    yield return Anim.Tween(0.7f, k => { Spin = 360f * Anim.EaseInOut(k); Hop = 0.15f * Anim.Arc(k); });
                    Spin = 0;
                    Say(Pick("Ta-daa!", "Hihi!"), 1f);
                    yield return Squish(0.2f, 0.2f);
                    break;
                case 2: // Winken
                    Say(Pick("Hallo!", "Hi!", "Huhu!", "Hey du!"), 1.5f);
                    ArmRUp = 0.9f; Wave = 1f; HappyEyes = true;
                    yield return Anim.Wait(1.3f);
                    ArmRUp = 0; Wave = 0; HappyEyes = false;
                    break;
                case 3: // Gähnen
                    Say("Gääähn…", 1.6f, null, false);
                    Sfx.I?.Play("snore", 0.25f, 1.6f);
                    yield return Anim.Tween(1.2f, k => { MouthOpen = Anim.Arc(k) * 0.9f; EyeClose = Anim.Arc(k); ArmLUp = ArmRUp = Anim.Arc(k) * 0.8f; Squash = -0.12f * Anim.Arc(k); });
                    MouthOpen = 0; EyeClose = 0; ArmLUp = ArmRUp = 0; Squash = 0;
                    break;
                case 4: // Niesen
                    yield return Anim.Tween(0.5f, k => { HeadNod = -14f * k; MouthOpen = 0.4f * k; EyeClose = k * 0.7f; });
                    Say("HATSCHI!", 1.2f, null, false);
                    Sfx.I?.Play("sneeze", 0.6f, VoicePitch);
                    Fx.I?.Smoke(HeadWorld + transform.forward * 0.25f, 6, 0.1f, new Color(1, 1, 1, 0.8f), 0.25f);
                    yield return Anim.Tween(0.25f, k => { HeadNod = Mathf.Lerp(-14f, 18f, k); Lean = -0.6f * Anim.Arc(k); });
                    yield return Anim.Tween(0.3f, k => { HeadNod = Mathf.Lerp(18f, 0, k); MouthOpen = 0.4f * (1 - k); EyeClose = 0.7f * (1 - k); });
                    HeadNod = 0; MouthOpen = 0; EyeClose = 0; Lean = 0;
                    break;
                case 5: // Strecken
                    yield return Anim.Tween(0.9f, k => { Squash = -0.22f * Anim.Arc(k); ArmLUp = ArmRUp = Anim.Arc(k); EyeClose = Anim.Arc(k) * 0.8f; });
                    Squash = 0; ArmLUp = ArmRUp = 0; EyeClose = 0;
                    break;
                case 6: // Umschauen
                    {
                        var cam = Camera.main;
                        Say("?", 1.2f, null, false);
                        var left = transform.position + transform.right * -2f + Vector3.up * 0.5f;
                        var right = transform.position + transform.right * 2f + Vector3.up * 0.5f;
                        LookPoint = left; yield return Anim.Wait(0.5f);
                        LookPoint = right; yield return Anim.Wait(0.5f);
                        LookPoint = cam != null ? cam.transform.position : (Vector3?)null; yield return Anim.Wait(0.4f);
                        LookPoint = null;
                        break;
                    }
                case 7: // Kichern
                    Say(Pick("Hihihi!", "Kicher!", "Hehe!"), 1.2f);
                    HappyEyes = true;
                    yield return Anim.Tween(1.0f, k => { Hop = Mathf.Abs(Mathf.Sin(k * Mathf.PI * 5)) * 0.06f; Squash = Mathf.Sin(k * Mathf.PI * 10) * 0.06f; });
                    Hop = 0; Squash = 0; HappyEyes = false;
                    break;
                case 8: // Tanz
                    Say("♪♪", 1.6f, null, false);
                    Fx.I?.Notes(HeadWorld + Vector3.up * 0.3f, 4);
                    yield return Anim.Tween(1.6f, k =>
                    {
                        TiltZ = Mathf.Sin(k * Mathf.PI * 6) * 14f;
                        Hop = Mathf.Abs(Mathf.Sin(k * Mathf.PI * 6)) * 0.08f;
                        ArmLUp = 0.5f + 0.5f * Mathf.Sin(k * Mathf.PI * 6);
                        ArmRUp = 0.5f - 0.5f * Mathf.Sin(k * Mathf.PI * 6);
                    });
                    TiltZ = 0; Hop = 0; ArmLUp = ArmRUp = 0;
                    break;
                case 9: // kurz einnicken
                    Sleeping = true;
                    Say("Zzz", 2.2f, new Color(0.85f, 0.9f, 1f), false);
                    Sfx.I?.Play("snore", 0.3f, 0.9f);
                    yield return Anim.Wait(2.2f);
                    Sleeping = false;
                    Say("!", 0.6f);
                    yield return Jump(transform.position, 0.25f, 0.2f);
                    break;
                case 10: // Kussmund zur Kamera
                    Fx.I?.Hearts(HeadWorld + transform.forward * 0.2f, 3);
                    Say(Pick("Mwah!", "<3"), 1.0f);
                    yield return Anim.Tween(0.6f, k => { MouthOpen = 0.2f * Anim.Arc(k); HeadTilt = 15f * Anim.Arc(k); });
                    HeadTilt = 0; MouthOpen = 0;
                    break;
                case 100: // Abklatschen mit dem Nachbarn
                    if (neighbour != null && neighbour.IsIdle)
                    {
                        neighbour.Busy = true;
                        neighbour.MarkActive();
                        var mid = (transform.position + neighbour.transform.position) * 0.5f;
                        yield return Anim.All(this, TurnTo(neighbour.transform.position), neighbour.TurnTo(transform.position));
                        Say("Gib mir fünf!", 1.2f);
                        yield return Anim.Wait(0.35f);
                        ArmRUp = 1f; neighbour.ArmRUp = 1f;
                        yield return Anim.All(this, Jump(transform.position, 0.3f, 0.3f), neighbour.Jump(neighbour.transform.position, 0.3f, 0.3f, 0f, false));
                        Sfx.I?.Play("pop", 0.8f);
                        Fx.I?.Burst(mid + Vector3.up * 0.9f, Color.yellow, 8, 1.6f, FxTex.Star, 0.16f, 0.5f);
                        ArmRUp = 0; neighbour.ArmRUp = 0;
                        neighbour.AutoFace = true;
                        neighbour.Busy = false;
                    }
                    break;
                default:
                    yield return TypeGag(pick - 11);
                    break;
            }
            AutoFace = true;
            Busy = false;
            MarkActive();
        }

        IEnumerator TypeGag(int i)
        {
            switch (Type)
            {
                case C.Pawn:
                    if (i == 0)
                    {
                        Say("Guck mal wie hoch!", 1.4f);
                        yield return Jump(transform.position, 0.9f, 0.5f);
                        Squash = 0.6f;
                        Say("Platt…", 1f, null, false);
                        yield return Anim.Tween(0.6f, k => Squash = 0.6f * (1 - Anim.EaseOut(k)));
                    }
                    else if (i == 1)
                    {
                        Say("Ich werde mal Dame!", 1.8f);
                        ArmLUp = ArmRUp = 0.9f; HappyEyes = true;
                        Fx.I?.Burst(HeadWorld + Vector3.up * 0.2f, new Color(1f, 0.9f, 0.4f), 6, 1f, FxTex.Sparkle, 0.14f, 0.6f, true);
                        yield return Anim.Wait(1.4f);
                        ArmLUp = ArmRUp = 0; HappyEyes = false;
                    }
                    else
                    {
                        for (int k = 0; k < 2; k++) yield return Jump(transform.position, 0.12f, 0.15f, 0f, false);
                        Say("Boing boing!", 1f);
                    }
                    break;
                case C.Knight:
                    if (i == 0)
                    {
                        Say("Salto!", 1f);
                        yield return Jump(transform.position, 1.1f, 0.6f, 1f);
                        Say("Hehe, gelandet!", 1.2f);
                    }
                    else if (i == 1)
                    {
                        Say("Wieher!", 1f);
                        Sfx.I?.Babble(VoicePitch * 1.4f, 5, 0.6f);
                        yield return Anim.Tween(0.8f, k => { TiltX = -25f * Anim.Arc(k); ArmLUp = ArmRUp = Anim.Arc(k); });
                        TiltX = 0; ArmLUp = ArmRUp = 0;
                    }
                    else
                    {
                        Say("Ohren-Propeller!", 1.4f);
                        yield return Anim.Tween(1.2f, k => { Spin = 720f * Anim.EaseInOut(k); Hop = 0.4f * Anim.Arc(k); });
                        Spin = 0;
                    }
                    break;
                case C.Bishop:
                    if (i == 0)
                    {
                        Say("Hokuspokus…", 1.2f);
                        ArmLUp = ArmRUp = 0.8f;
                        yield return Anim.Wait(0.6f);
                        Sfx.I?.Play("poof", 0.6f);
                        Fx.I?.Smoke(HeadWorld, 10, 0.25f, new Color(0.35f, 0.35f, 0.35f, 0.9f), 0.3f);
                        ArmLUp = ArmRUp = 0;
                        EyeClose = 0.3f;
                        Say("Hust! Hust!", 1.2f);
                        yield return Anim.Tween(0.6f, k => Shake = 0.02f * (1 - k));
                        Shake = 0; EyeClose = 0;
                    }
                    else if (i == 1)
                    {
                        Say("Kopf drehen!", 1.2f);
                        yield return Anim.Tween(1.0f, k => HeadTilt = Mathf.Sin(k * Mathf.PI * 2) * 35f);
                        HeadTilt = 0;
                    }
                    else
                    {
                        Say("Huhu-huu!", 1.2f);
                        Sfx.I?.Babble(VoicePitch * 0.8f, 3, 0.6f);
                        Fx.I?.Burst(HeadWorld + Vector3.up * 0.3f, TeamGlow, 10, 1.2f, FxTex.Sparkle, 0.15f, 0.8f, true);
                        yield return Anim.Tween(0.8f, k => Hop = 0.25f * Anim.Arc(k));
                        Hop = 0;
                    }
                    break;
                case C.Rook:
                    if (i == 0)
                    {
                        Say("STAMPF!", 1f);
                        yield return Anim.Tween(0.35f, k => { Hop = 0.25f * Anim.EaseOut(k); TiltZ = 10f * k; });
                        yield return Anim.Tween(0.1f, k => { Hop = 0.25f * (1 - k); });
                        Sfx.I?.Play("thud", 0.7f);
                        Fx.I?.Ring(transform.position + Vector3.up * 0.05f, new Color(0.9f, 0.8f, 0.6f, 0.7f), 16, 2.5f, FxTex.Puff, 0.2f, 0.5f, false);
                        CameraRig.I?.Shake(0.05f, 0.2f);
                        TiltZ = 0; Hop = 0;
                        yield return Squish(0.3f, 0.25f);
                    }
                    else if (i == 1)
                    {
                        Say("Panzer polieren…", 1.6f);
                        Wave = 1f; ArmRUp = 0.4f;
                        for (int k = 0; k < 3; k++) { Fx.I?.Trail(transform.position + Vector3.up * 0.6f, Color.white); yield return Anim.Wait(0.4f); }
                        Wave = 0; ArmRUp = 0;
                    }
                    else
                    {
                        Say("Ich bin ein Fels.", 1.4f);
                        yield return Anim.Tween(1.2f, k => { EyeClose = Anim.Arc(k); Squash = 0.1f * Anim.Arc(k); });
                        EyeClose = 0; Squash = 0;
                    }
                    break;
                case C.Queen:
                    if (i == 0)
                    {
                        Say("Bin ich nicht hübsch?", 1.6f);
                        Fx.I?.Burst(HeadWorld + Vector3.up * 0.2f, new Color(1f, 0.9f, 0.5f), 8, 1f, FxTex.Sparkle, 0.15f, 0.7f, true);
                        yield return Anim.Tween(1.2f, k => { HeadTilt = 20f * Anim.Arc(k); Spin = 30f * Mathf.Sin(k * Mathf.PI * 2); });
                        HeadTilt = 0; Spin = 0;
                    }
                    else if (i == 1)
                    {
                        Say("Küsschen!", 1.2f);
                        Fx.I?.Hearts(HeadWorld + transform.forward * 0.2f, 6);
                        Sfx.I?.Play("sparkle", 0.4f);
                        yield return Anim.Tween(0.8f, k => { ArmRUp = Anim.Arc(k); MouthOpen = 0.2f * Anim.Arc(k); });
                        ArmRUp = 0; MouthOpen = 0;
                    }
                    else
                    {
                        Say("Sternenregen!", 1.4f);
                        for (int k = 0; k < 8; k++)
                            Fx.I?.Spawn(transform.position + new Vector3(Random.Range(-0.4f, 0.4f), 1.6f, Random.Range(-0.4f, 0.4f)), Vector3.down * 1.2f,
                                new Color(1f, 0.9f, 0.4f), FxTex.Star, 0.14f, 1f, 0f, 0.05f, true, 200f);
                        yield return Anim.Tween(1f, k => Hop = 0.1f * Anim.Arc(k));
                        Hop = 0;
                    }
                    break;
                default: // König
                    if (i == 0)
                    {
                        Say("Wo bleibt mein Kuchen?", 1.8f);
                        yield return Anim.Tween(1.4f, k => { TiltZ = Mathf.Sin(k * Mathf.PI * 4) * 4f; ArmLUp = 0.3f; });
                        TiltZ = 0; ArmLUp = 0;
                    }
                    else if (i == 1)
                    {
                        Say("Ich bin der König!", 1.6f);
                        ArmLUp = ArmRUp = 1f;
                        Fx.I?.Burst(HeadWorld + Vector3.up * 0.4f, new Color(1f, 0.85f, 0.3f), 10, 1.3f, FxTex.Star, 0.15f, 0.7f, true);
                        yield return Anim.Tween(0.8f, k => Hop = 0.18f * Anim.Arc(k));
                        ArmLUp = ArmRUp = 0; Hop = 0;
                    }
                    else
                    {
                        Say("Bauch kraulen…", 1.4f);
                        HappyEyes = true;
                        yield return Anim.Tween(1.2f, k => { Wave = 1f; ArmLUp = 0.2f; Squash = 0.05f * Mathf.Sin(k * 20); });
                        Wave = 0; ArmLUp = 0; Squash = 0; HappyEyes = false;
                    }
                    break;
            }
        }
    }
}
