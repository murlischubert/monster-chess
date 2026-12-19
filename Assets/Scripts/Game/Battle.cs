// SPDX-License-Identifier: AGPL-3.0-only
// Inszenierung der Züge: Laufen, Kämpfe beim Schlagen (je Monster zwei Attacken), Rochade, Verwandlung, Schach und Matt.
using System.Collections;
using System.Collections.Generic;
using MonsterChess.Engine;
using UnityEngine;

namespace MonsterChess
{
    public struct MoveInfo
    {
        public int Move, From, To, Mover, Captured, CaptureSq, PromoType, RookFrom, RookTo;
        public bool IsCapture, IsCastle, IsEp, IsPromo;
    }

    public class Battle : MonoBehaviour
    {
        public static Battle I;
        public BoardView Board;
        public bool LongFights = true;
        public string LastAttackName = "";
        public int FightsPlayed;
        public static int ForceVariant = -1; // nur für die Doku-Fotos: feste Attacke

        static readonly string[] Words = { "BÄM!", "POW!", "ZACK!", "KAWUMM!", "PLONK!", "WUMMS!", "BONK!", "KRACH!" };

        void Awake() { I = this; }

        public static MoveInfo Describe(Position pos, int m)
        {
            var info = new MoveInfo { Move = m, From = Mv.From(m), To = Mv.To(m) };
            info.Mover = pos.Board[info.From];
            info.IsEp = Mv.Flags(m) == Mv.EpCapture;
            info.IsCapture = Mv.IsCapture(m);
            info.CaptureSq = info.IsEp ? info.To + (C.ColorOf(info.Mover) == C.White ? -8 : 8) : info.To;
            info.Captured = info.IsCapture ? pos.Board[info.CaptureSq] : 0;
            info.IsPromo = Mv.IsPromo(m);
            info.PromoType = info.IsPromo ? Mv.PromoType(m) : 0;
            info.IsCastle = Mv.IsCastle(m);
            if (info.IsCastle)
            {
                bool king = Mv.Flags(m) == Mv.KingCastle;
                int rank = C.Rank(info.From);
                info.RookFrom = C.Sq(king ? 7 : 0, rank);
                info.RookTo = C.Sq(king ? 5 : 3, rank);
            }
            return info;
        }

        float Pace => LongFights ? 1f : 0.55f;

        public IEnumerator PlayMove(MoveInfo info)
        {
            var mover = Board.Grid[info.From];
            if (mover == null) yield break;
            Board.Grid[info.From] = null;
            mover.Busy = true;
            mover.MarkActive();
            Vector3 to = BoardView.SquarePos(info.To);

            if (info.IsCapture && Board.Grid[info.CaptureSq] != null)
            {
                var victim = Board.Grid[info.CaptureSq];
                Board.Grid[info.CaptureSq] = null;
                yield return Fight(mover, victim, BoardView.SquarePos(info.CaptureSq), to, info.IsEp);
            }
            else if (info.IsCastle)
            {
                var rook = Board.Grid[info.RookFrom];
                Board.Grid[info.RookFrom] = null;
                yield return Castle(mover, rook, to, BoardView.SquarePos(info.RookTo));
                if (rook != null) { Board.Grid[info.RookTo] = rook; rook.Square = info.RookTo; }
            }
            else
            {
                yield return mover.MoveTo(to);
            }

            Board.Grid[info.To] = mover;
            mover.Square = info.To;
            mover.transform.position = to;

            if (info.IsPromo)
                yield return Promote(mover, info.PromoType, info.To);

            var m2 = Board.Grid[info.To];
            if (m2 != null) { m2.Busy = false; m2.AutoFace = true; m2.Angry = false; }
        }

        // ------------------------------------------------------------------
        // Kampf
        // ------------------------------------------------------------------

        IEnumerator Fight(Creature a, Creature d, Vector3 victimPos, Vector3 landing, bool enPassant)
        {
            FightsPlayed++;
            d.Busy = true;
            d.AutoFace = false;
            d.MarkActive();
            a.Angry = true;

            // 1. Bemerken
            yield return Anim.All(this, a.TurnTo(victimPos), d.TurnTo(a.transform.position));
            d.Say(enPassant ? "Im Vorbeigehen?!" : "!", 0.9f, new Color(1f, 0.8f, 0.8f));
            Sfx.I?.Play("squeak", 0.5f, 1.2f);
            StartCoroutine(Shiver(d, 0.5f * Pace));
            a.Say(BattleCry(a.Type), 1.1f);
            yield return Anim.Wait(0.45f * Pace);

            if (Settings.CameraRide) CameraRig.I?.FocusOn(a.transform);
            // 2. Anlauf bis kurz vor das Opfer
            Vector3 dir = victimPos - a.transform.position; dir.y = 0;
            float dist = dir.magnitude;
            dir = dist > 0.01f ? dir / dist : Vector3.forward;
            Vector3 stand = victimPos - dir * 0.62f;
            if (dist > 0.95f)
            {
                yield return a.MoveTo(stand, true);
                a.Busy = true; a.AutoFace = false; a.Angry = true;
                yield return a.TurnTo(victimPos, 0.08f);
            }
            else
            {
                stand = a.transform.position;
            }

            // 3. Attacke
            int variant = ForceVariant >= 0 ? ForceVariant : Random.Range(0, 2);
            bool love = false;
            yield return Attack(a, d, variant, stand, victimPos, r => love = r);

            // 4. Reaktion des Opfers
            yield return KnockOut(d, a, love);

            // 5. Sieger nimmt den Platz ein
            a.Angry = false;
            yield return a.Jump(landing, 0.35f, 0.28f);
            a.AutoFace = true;
            if (LongFights || Random.value < 0.5f)
                yield return a.Cheer(0.45f);
            // Eigene Teamkollegen auf der Bank jubeln mit
            foreach (var c in Board.Bench[a.Team])
                if (c != null && !c.Busy && Random.value < 0.6f) StartCoroutine(c.Cheer(0.45f, Random.value < 0.3f));
        }

        static string BattleCry(int type)
        {
            switch (type)
            {
                case C.Pawn: return Creature.Pick("Attacke!", "Für das Team!", "Hau ruck!");
                case C.Knight: return Creature.Pick("Hüa!", "Hoppla, ich komme!", "Achtung, Sprung!");
                case C.Bishop: return Creature.Pick("Simsalabim!", "Abrakadabra!", "Zauberstunde!");
                case C.Rook: return Creature.Pick("Aus dem Weg!", "Panzer marsch!", "Rumms!");
                case C.Queen: return Creature.Pick("Huldigt mir!", "Funkel funkel!", "Na warte!");
                default: return Creature.Pick("Im Namen der Krone!", "Jetzt reicht's!", "Königlich!");
            }
        }

        IEnumerator Shiver(Creature c, float t)
        {
            yield return Anim.Tween(t, k => c.Shake = 0.03f * (1 - k));
            c.Shake = 0;
        }

        void Impact(Creature a, Creature d, string word, float strength = 1f)
        {
            Sfx.I?.Play(strength > 1.1f ? "bam" : Random.value < 0.5f ? "pow" : "bam", 0.9f, Random.Range(0.9f, 1.15f));
            var p = d.HeadWorld;
            Fx.I?.Burst(p, a.TeamGlow, (int)(16 * strength), 3.2f * strength, FxTex.Star, 0.24f, 0.8f);
            Fx.I?.Burst(p, Color.white, (int)(10 * strength), 4f * strength, FxTex.Sparkle, 0.2f, 0.4f, true);
            Fx.I?.Ring(d.transform.position + Vector3.up * 0.1f, new Color(1f, 0.95f, 0.7f, 0.8f), 18, 3f * strength, FxTex.Circle, 0.18f, 0.4f);
            CameraRig.I?.Shake(0.07f * strength, 0.22f);
            HUD.I?.Popup(word ?? Words[Random.Range(0, Words.Length)], p + Vector3.up * 0.35f, a.TeamGlow, strength);
            StartCoroutine(FlashRoutine(d));
            Sfx.I?.Babble(d.VoicePitch * 1.3f, 2, 0.7f);
            d.XEyes = true;
        }

        IEnumerator FlashRoutine(Creature c)
        {
            yield return Anim.Tween(0.35f, k => c.Flash = 1 - k);
            c.Flash = 0;
        }

        IEnumerator Attack(Creature a, Creature d, int variant, Vector3 stand, Vector3 victim, System.Action<bool> setLove)
        {
            Vector3 fwd = (victim - stand); fwd.y = 0; fwd = fwd.sqrMagnitude > 0.0001f ? fwd.normalized : Vector3.forward;
            switch (a.Type)
            {
                case C.Pawn:
                    if (variant == 0)
                    {
                        LastAttackName = "Kopfnuss";
                        yield return Anim.Tween(0.3f * Pace, k => { a.Lean = -0.8f * k; a.Squash = 0.15f * k; });
                        yield return Anim.Tween(0.1f, k => { a.transform.position = stand + fwd * 0.3f * k; a.Lean = Mathf.Lerp(-0.8f, 1f, k); a.Squash = -0.1f; });
                        Impact(a, d, "KOPFNUSS!");
                        yield return Anim.Tween(0.25f, k => { a.transform.position = stand + fwd * 0.3f * (1 - k); a.Lean = 1f - k; a.Squash = 0; });
                        a.Lean = 0;
                    }
                    else
                    {
                        LastAttackName = "Kitzelattacke";
                        a.Say("Kille kille!", 1f);
                        a.ArmLUp = a.ArmRUp = 0.6f; a.Wave = 1.5f;
                        d.HappyEyes = true; d.XEyes = false;
                        d.Say("Hihihi! Hör auf!", 1.2f);
                        yield return Anim.Tween(0.9f * Pace, k => { d.Hop = Mathf.Abs(Mathf.Sin(k * 30)) * 0.08f; d.TiltZ = Mathf.Sin(k * 40) * 10f; });
                        d.Hop = 0; d.TiltZ = 0; d.HappyEyes = false;
                        a.ArmLUp = a.ArmRUp = 0; a.Wave = 0;
                        Impact(a, d, "KITZEL!", 0.8f);
                    }
                    break;

                case C.Knight:
                    if (variant == 0)
                    {
                        LastAttackName = "Hoppeltritt";
                        var top = victim + Vector3.up * (d.HeadTop * 0.9f);
                        var from = a.transform.position;
                        Sfx.I?.Play("hop", 0.8f, 0.8f);
                        yield return Anim.Tween(0.45f * Pace + 0.1f, k =>
                        {
                            a.transform.position = Vector3.Lerp(from, new Vector3(victim.x, 0, victim.z), k);
                            a.Hop = Mathf.Lerp(0, top.y, k) + 1.2f * Anim.Arc(k);
                            a.TiltX = 360f * k;
                        });
                        a.TiltX = 0;
                        Impact(a, d, "TRITT!", 1.2f);
                        d.Squash = 0.45f;
                        yield return Anim.Tween(0.4f, k =>
                        {
                            a.transform.position = Vector3.Lerp(new Vector3(victim.x, 0, victim.z), stand, k);
                            a.Hop = Mathf.Lerp(top.y, 0, k) + 0.7f * Anim.Arc(k);
                            d.Squash = 0.45f * (1 - k);
                        });
                        a.Hop = 0; d.Squash = 0;
                        yield return a.Squish(0.3f, 0.15f);
                    }
                    else
                    {
                        LastAttackName = "Doppelhopser";
                        var from = a.transform.position;
                        var onTop = new Vector3(victim.x, 0, victim.z);
                        float topY = d.HeadTop * 0.85f;
                        yield return Anim.Tween(0.35f, k => { a.transform.position = Vector3.Lerp(from, onTop, k); a.Hop = topY * k + 0.8f * Anim.Arc(k); });
                        for (int i = 0; i < 2; i++)
                        {
                            Sfx.I?.Play("boing", 0.8f, 1f + i * 0.2f);
                            HUD.I?.Popup("BOING!", d.HeadWorld + Vector3.up * 0.5f, Color.yellow, 0.7f);
                            yield return Anim.Tween(0.1f, k => d.Squash = 0.4f * k);
                            yield return Anim.Tween(0.3f * Pace + 0.05f, k => { a.Hop = topY + 0.7f * Anim.Arc(k); d.Squash = 0.4f * (1 - k); });
                        }
                        Impact(a, d, "HOPS!", 1f);
                        yield return Anim.Tween(0.35f, k => { a.transform.position = Vector3.Lerp(onTop, stand, k); a.Hop = Mathf.Lerp(topY, 0, k) + 0.6f * Anim.Arc(k); });
                        a.Hop = 0;
                    }
                    break;

                case C.Bishop:
                    if (variant == 0)
                    {
                        LastAttackName = "Zauberblitz";
                        a.ArmLUp = a.ArmRUp = 1f;
                        Sfx.I?.Play("magic", 0.6f);
                        var src = a.HeadWorld + Vector3.up * 0.25f;
                        yield return Anim.Tween(0.6f * Pace, k =>
                        {
                            if (Random.value < 0.7f) Fx.I?.Spawn(src + Random.insideUnitSphere * 0.3f, -Random.insideUnitSphere * 0.6f, a.TeamGlow, FxTex.Sparkle, 0.15f, 0.4f, 0, 0.02f, true);
                        });
                        Sfx.I?.Play("zap", 0.8f);
                        var dst = d.HeadWorld;
                        yield return Anim.Tween(0.3f, k =>
                        {
                            for (int i = 0; i < 4; i++)
                                Fx.I?.Spawn(Vector3.Lerp(src, dst, Random.Range(0f, k)), Random.insideUnitSphere * 0.2f, Color.Lerp(Color.white, a.TeamGlow, Random.value),
                                    FxTex.Sparkle, 0.22f, 0.35f, 0, 0.05f, true, 300f);
                        });
                        a.ArmLUp = a.ArmRUp = 0;
                        Impact(a, d, "ZAUBER!", 1.1f);
                    }
                    else
                    {
                        LastAttackName = "Hokuspokus";
                        a.Say("Hokuspokus Fidibus!", 1.2f);
                        a.ArmRUp = 1f; a.Wave = 1f;
                        yield return Anim.Wait(0.6f * Pace);
                        Sfx.I?.Play("poof", 0.9f);
                        Fx.I?.Smoke(d.transform.position + Vector3.up * 0.4f, 14, 0.35f, new Color(0.85f, 0.75f, 1f, 0.95f), 0.5f);
                        HUD.I?.Popup("PUFF!", d.HeadWorld + Vector3.up * 0.3f, new Color(0.8f, 0.6f, 1f), 1f);
                        yield return Anim.Tween(0.25f, k => d.Scale = Mathf.Lerp(1f, 0.45f, k));
                        a.ArmRUp = 0; a.Wave = 0;
                        d.Say("Piep?!", 1f);
                        Sfx.I?.Play("squeak", 0.7f, 1.6f);
                        yield return Anim.Wait(0.4f * Pace);
                        Impact(a, d, "MINI!", 0.7f);
                    }
                    break;

                case C.Rook:
                    if (variant == 0)
                    {
                        LastAttackName = "Panzerroller";
                        a.Say("Rollen!", 0.8f);
                        yield return Anim.Tween(0.5f * Pace, k => { a.Spin = 720f * k * k; a.Squash = 0.2f * k; });
                        var back = stand - fwd * 0.35f;
                        yield return Anim.Tween(0.15f, k => { a.transform.position = Vector3.Lerp(stand, back, k); a.Spin += 40f; });
                        Sfx.I?.Play("whoosh", 0.7f, 0.8f);
                        yield return Anim.Tween(0.14f, k => { a.transform.position = Vector3.Lerp(back, stand + fwd * 0.3f, k); a.Spin += 60f; });
                        Impact(a, d, "RUMMS!", 1.35f);
                        yield return Anim.Tween(0.3f, k => { a.transform.position = Vector3.Lerp(stand + fwd * 0.3f, stand, k); a.Spin = Mathf.Lerp(a.Spin % 360f, 360f, k); a.Squash = 0.2f * (1 - k); });
                        a.Spin = 0; a.Squash = 0;
                    }
                    else
                    {
                        LastAttackName = "Turmstampfer";
                        yield return Anim.Tween(0.4f * Pace, k => { a.Hop = 0.6f * Anim.EaseOut(k); a.Squash = -0.15f * k; });
                        yield return Anim.Tween(0.1f, k => { a.Hop = 0.6f * (1 - k); a.Squash = 0.3f * k; });
                        Fx.I?.Ring(a.transform.position + Vector3.up * 0.05f, new Color(0.95f, 0.85f, 0.6f, 0.8f), 28, 4f, FxTex.Puff, 0.3f, 0.6f, false);
                        Sfx.I?.Play("thud", 1f);
                        Impact(a, d, "STAMPF!", 1.3f);
                        yield return Anim.Tween(0.45f, k => { d.Hop = 0.8f * Anim.Arc(k); d.TiltZ = 180f * k; a.Squash = 0.3f * (1 - k); });
                        d.Hop = 0; a.Squash = 0;
                    }
                    break;

                case C.Queen:
                    if (variant == 0)
                    {
                        LastAttackName = "Sternenregen";
                        a.ArmLUp = a.ArmRUp = 1f; a.HappyEyes = true;
                        Sfx.I?.Play("sparkle", 0.7f);
                        yield return Anim.Tween(0.8f * Pace, k =>
                        {
                            if (Random.value < 0.6f)
                                Fx.I?.Spawn(victim + new Vector3(Random.Range(-0.4f, 0.4f), 2.2f, Random.Range(-0.4f, 0.4f)), Vector3.down * 4f,
                                    new Color(1f, 0.9f, 0.35f), FxTex.Star, 0.22f, 0.55f, 0, 0.1f, true, 400f);
                        });
                        a.ArmLUp = a.ArmRUp = 0; a.HappyEyes = false;
                        Impact(a, d, "STERNCHEN!", 1.1f);
                    }
                    else
                    {
                        LastAttackName = "Herzensbrecher";
                        a.Say("Mwah!", 0.9f);
                        a.ArmRUp = 1f;
                        Sfx.I?.Play("sparkle", 0.6f, 1.2f);
                        var src = a.HeadWorld;
                        var dst = d.HeadWorld;
                        yield return Anim.Tween(0.6f * Pace, k =>
                        {
                            if (Random.value < 0.4f)
                                Fx.I?.Spawn(Vector3.Lerp(src, dst, k), Vector3.up * 0.3f, new Color(1f, 0.35f, 0.55f), FxTex.Heart, 0.22f, 0.5f);
                        });
                        a.ArmRUp = 0;
                        d.XEyes = false; d.HappyEyes = true;
                        d.Say("Oh là là…", 1.2f, new Color(1f, 0.85f, 0.9f));
                        Fx.I?.Hearts(dst, 10);
                        HUD.I?.Popup("VERLIEBT!", dst + Vector3.up * 0.4f, new Color(1f, 0.45f, 0.65f), 0.9f);
                        Sfx.I?.Play("pop", 0.7f);
                        setLove(true);
                        yield return Anim.Wait(0.5f * Pace);
                    }
                    break;

                default:
                    if (variant == 0)
                    {
                        LastAttackName = "Bauchplatscher";
                        a.Say("Bauchplatscher!", 0.9f);
                        var from = a.transform.position;
                        var onTop = new Vector3(victim.x, 0, victim.z);
                        Sfx.I?.Play("hop", 0.8f, 0.6f);
                        yield return Anim.Tween(0.55f * Pace + 0.1f, k =>
                        {
                            a.transform.position = Vector3.Lerp(from, onTop, k);
                            a.Hop = 1.4f * Anim.Arc(k) + d.HeadTop * 0.4f * k;
                            a.TiltX = 70f * k;
                        });
                        Impact(a, d, "PLATSCH!", 1.4f);
                        yield return Anim.Tween(0.15f, k => { d.Squash = 0.6f * k; a.Hop = d.HeadTop * 0.4f * (1 - k); });
                        yield return Anim.Tween(0.45f, k =>
                        {
                            a.transform.position = Vector3.Lerp(onTop, stand, k);
                            a.Hop = 0.5f * Anim.Arc(k);
                            a.TiltX = 70f * (1 - k);
                            d.Squash = 0.6f * (1 - k);
                        });
                        a.Hop = 0; a.TiltX = 0; d.Squash = 0;
                    }
                    else
                    {
                        LastAttackName = "Königliche Ohrfeige";
                        yield return Anim.Tween(0.35f * Pace, k => { a.ArmRUp = k; a.Lean = -0.4f * k; });
                        Sfx.I?.Play("whoosh", 0.6f, 1.5f);
                        yield return Anim.Tween(0.12f, k => { a.ArmRUp = 1 - k * 1.3f; a.Lean = Mathf.Lerp(-0.4f, 0.5f, k); });
                        Impact(a, d, "KLATSCH!", 1.1f);
                        yield return Anim.Tween(0.6f, k => { d.Spin = 720f * Anim.EaseOut(k); a.ArmRUp = -0.3f * (1 - k); a.Lean = 0.5f * (1 - k); });
                        d.Spin = 0; a.ArmRUp = 0; a.Lean = 0;
                    }
                    break;
            }
        }

        IEnumerator KnockOut(Creature d, Creature a, bool love)
        {
            var slot = Board.NextBenchSlot(d.Team);
            Board.AddToBench(d);
            const float benchScale = 0.55f;
            int kind = love ? 3 : Random.Range(0, 3);
            if (!LongFights && kind == 1) kind = 0;
            switch (kind)
            {
                case 0: // Wegfliegen mit Drehung
                    {
                        d.XEyes = true; d.Dizzy = true;
                        d.Say(Creature.Pick("Waaah!", "Huiiii!", "Auaaa!"), 1.2f);
                        Sfx.I?.Play("whoosh", 0.6f, 0.9f);
                        var from = d.transform.position;
                        float s0 = d.Scale;
                        yield return Anim.Tween(0.9f * Pace + 0.2f, k =>
                        {
                            d.transform.position = Vector3.Lerp(from, slot, k);
                            d.Hop = 3.2f * Anim.Arc(k);
                            d.Spin = 900f * k;
                            d.TiltZ = 360f * k;
                            d.Scale = Mathf.Lerp(s0, benchScale, k);
                            if (Random.value < 0.3f) Fx.I?.Trail(d.transform.position + Vector3.up * (d.Hop + 0.3f), Color.white, FxTex.Star, 0.12f);
                        });
                        d.Hop = 0; d.Spin = 0; d.TiltZ = 0;
                        Sfx.I?.Play("thud", 0.5f, 1.4f);
                        Fx.I?.Smoke(slot, 5, 0.2f, new Color(1, 1, 1, 0.7f), 0.25f);
                        yield return d.Squish(0.35f, 0.25f);
                        break;
                    }
                case 1: // Umfallen und verpuffen
                    {
                        yield return d.Faint();
                        yield return Anim.Wait(0.3f * Pace);
                        Sfx.I?.Play("poof", 0.8f);
                        Fx.I?.Smoke(d.transform.position + Vector3.up * 0.3f, 12, 0.3f, null, 0.45f);
                        float s0 = d.Scale;
                        yield return Anim.Tween(0.2f, k => d.Scale = s0 * (1 - k));
                        d.transform.position = slot;
                        d.TiltZ = 0;
                        Sfx.I?.Play("pop", 0.6f);
                        Fx.I?.Smoke(slot + Vector3.up * 0.2f, 5, 0.15f, null, 0.25f);
                        yield return Anim.Tween(0.3f, k => d.Scale = benchScale * Anim.BackOut(k));
                        break;
                    }
                case 2: // Hüpft beleidigt zur Bank
                    {
                        d.XEyes = false; d.Sad = true;
                        d.Say(Creature.Pick("Menno!", "Gemein!", "Na toll…", "Pff!"), 1.4f, new Color(0.85f, 0.9f, 1f));
                        float s0 = d.Scale;
                        yield return Anim.Tween(0.2f, k => d.Scale = Mathf.Lerp(s0, benchScale, k));
                        var from = d.transform.position;
                        int hops = 4;
                        for (int i = 1; i <= hops; i++)
                        {
                            var a0 = Vector3.Lerp(from, slot, (float)(i - 1) / hops);
                            var b0 = Vector3.Lerp(from, slot, (float)i / hops);
                            d.AutoFace = false;
                            var dir = b0 - a0;
                            d.TargetYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
                            Sfx.I?.Play("hop", 0.4f, 1.5f);
                            yield return Anim.Tween(0.22f * Pace + 0.08f, k => { d.transform.position = Vector3.Lerp(a0, b0, k); d.Hop = 0.4f * Anim.Arc(k); });
                        }
                        d.Hop = 0;
                        break;
                    }
                default: // verliebt davonschweben
                    {
                        var from = d.transform.position;
                        float s0 = d.Scale;
                        yield return Anim.Tween(1.2f * Pace + 0.2f, k =>
                        {
                            d.transform.position = Vector3.Lerp(from, slot, Anim.EaseInOut(k));
                            d.Hop = 1.6f * Mathf.Sin(k * Mathf.PI);
                            d.TiltZ = Mathf.Sin(k * 12f) * 10f;
                            d.Scale = Mathf.Lerp(s0, benchScale, k);
                            if (Random.value < 0.25f) Fx.I?.Spawn(d.HeadWorld, Vector3.up * 0.5f, new Color(1f, 0.4f, 0.6f), FxTex.Heart, 0.12f, 0.6f);
                        });
                        d.Hop = 0; d.TiltZ = 0;
                        d.HappyEyes = false;
                        break;
                    }
            }
            d.Scale = benchScale;
            d.transform.position = slot;
            d.AutoFace = true;
            d.Busy = false;
            d.Flash = 0;
            d.Squash = 0;
            StartCoroutine(BenchMood(d));
        }

        IEnumerator BenchMood(Creature d)
        {
            d.XEyes = false;
            d.Dizzy = true;
            yield return Anim.Wait(2.5f);
            d.Dizzy = false;
            d.Sad = true;
            yield return Anim.Wait(4f);
            d.Sad = false;
        }

        // ------------------------------------------------------------------
        // Rochade, Verwandlung
        // ------------------------------------------------------------------

        IEnumerator Castle(Creature king, Creature rook, Vector3 kingTo, Vector3 rookTo)
        {
            king.Say("Rochade!", 1.2f);
            if (rook != null)
            {
                rook.Busy = true;
                yield return Anim.All(this, king.MoveTo(kingTo), rook.MoveTo(rookTo));
                king.Busy = true; rook.Busy = true;
                yield return Anim.All(this, king.TurnTo(rook.transform.position), rook.TurnTo(king.transform.position));
                king.ArmRUp = 1f; rook.ArmLUp = 1f; rook.ArmRUp = 1f;
                rook.Say("Abklatschen!", 1f);
                yield return Anim.All(this, king.Jump(king.transform.position, 0.25f, 0.25f), rook.Jump(rook.transform.position, 0.25f, 0.25f, 0f, false));
                Sfx.I?.Play("pop", 0.8f);
                Fx.I?.Burst((king.transform.position + rook.transform.position) * 0.5f + Vector3.up * 1f, Color.yellow, 10, 1.6f, FxTex.Star, 0.18f, 0.6f);
                king.ArmRUp = 0; rook.ArmLUp = 0; rook.ArmRUp = 0;
                rook.AutoFace = true; rook.Busy = false;
            }
            else yield return king.MoveTo(kingTo);
        }

        IEnumerator Promote(Creature pawn, int newType, int sq)
        {
            pawn.Busy = true;
            pawn.Say("Ich verwandle mich…!", 1.4f);
            Sfx.I?.Play("magic", 0.8f, 0.8f);
            yield return Anim.Tween(1.2f * Pace + 0.2f, k =>
            {
                pawn.Flash = 0.5f + 0.5f * Mathf.Sin(k * 30f);
                pawn.Spin = 1080f * k * k;
                pawn.Hop = 0.6f * Anim.EaseInOut(k);
                if (Random.value < 0.6f)
                {
                    float ang = Random.value * Mathf.PI * 2;
                    Fx.I?.Spawn(pawn.transform.position + new Vector3(Mathf.Cos(ang), 0.1f, Mathf.Sin(ang)) * 0.6f, Vector3.up * 1.5f,
                        Color.white, FxTex.Sparkle, 0.18f, 0.6f, 0, 0.02f, true);
                }
            });
            Sfx.I?.Play("sparkle", 0.9f);
            var pos = pawn.transform.position;
            Fx.I?.Burst(pos + Vector3.up * 0.8f, Color.white, 30, 3.5f, FxTex.Sparkle, 0.3f, 0.8f, true);
            Fx.I?.Ring(pos + Vector3.up * 0.1f, new Color(1f, 1f, 0.8f, 1f), 30, 4f);
            CameraRig.I?.Shake(0.05f, 0.25f);
            int team = pawn.Team;
            Destroy(pawn.gameObject);
            var nc = Board.Spawn(C.Piece(team, newType), sq);
            nc.Busy = true;
            nc.Flash = 1f;
            nc.Hop = 0.6f;
            yield return Anim.Tween(0.5f, k => { nc.Scale = 0.2f + 0.8f * Anim.BackOut(k); nc.Flash = 1 - k; nc.Hop = 0.6f * (1 - k); });
            nc.Scale = 1f; nc.Flash = 0; nc.Hop = 0;
            string[] names = { "", "", "ein Springer", "ein Läufer", "ein Turm", "eine Dame", "" };
            nc.Say("Tadaa! Ich bin jetzt " + names[newType] + "!", 1.8f);
            yield return nc.Cheer(0.6f, false);
            nc.Busy = false;
        }

        // ------------------------------------------------------------------
        // Schach, Matt, Remis
        // ------------------------------------------------------------------

        public IEnumerator CheckReaction(int kingSq)
        {
            var king = Board.Grid[kingSq];
            if (king == null) yield break;
            Sfx.I?.Play("check", 0.6f);
            HUD.I?.Popup("SCHACH!", king.HeadWorld + Vector3.up * 0.5f, new Color(1f, 0.35f, 0.3f), 1.2f);
            foreach (var c in Board.Grid)
                if (c != null && c.Team == king.Team && c != king && !c.Busy) c.LookPoint = king.HeadWorld;
            yield return king.Scared(1.1f, Creature.Pick("Hilfe, Schach!", "Oh oh!", "Rettet mich!", "Wachen!!"));
            foreach (var c in Board.Grid) if (c != null) c.LookPoint = null;
        }

        public IEnumerator MateCelebration(int winner, int loserKingSq)
        {
            var king = loserKingSq >= 0 ? Board.Grid[loserKingSq] : null;
            if (king != null)
            {
                king.Busy = true;
                HUD.I?.Popup("SCHACHMATT!", king.HeadWorld + Vector3.up * 0.6f, new Color(1f, 0.85f, 0.3f), 1.5f);
                yield return king.Faint();
            }
            Sfx.I?.Play("fanfare", 0.9f);
            Fx.I?.Confetti(Vector3.zero, 90, 4f);
            foreach (var c in Board.Grid)
            {
                if (c == null || c == king) continue;
                if (c.Team == winner) StartCoroutine(DelayedCheer(c, Random.Range(0f, 0.5f)));
                else { c.Sad = true; }
            }
            foreach (var c in Board.Bench[winner]) if (c != null) StartCoroutine(DelayedCheer(c, Random.Range(0f, 0.6f)));
            yield return Anim.Wait(1.2f);
            Sfx.I?.Play("sad", 0.4f);
        }

        IEnumerator DelayedCheer(Creature c, float delay)
        {
            yield return Anim.Wait(delay);
            yield return c.Cheer(2.2f, Random.value < 0.5f);
        }

        public IEnumerator DrawReaction()
        {
            Sfx.I?.Play("sad", 0.3f, 1.3f);
            foreach (var c in Board.Grid)
            {
                if (c == null) continue;
                c.Say("?", 1.6f, null, false);
                c.ArmLUp = c.ArmRUp = 0.35f;
            }
            yield return Anim.Wait(1.6f);
            foreach (var c in Board.Grid) if (c != null) { c.ArmLUp = c.ArmRUp = 0; }
        }
    }
}
