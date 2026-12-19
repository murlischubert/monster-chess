// SPDX-License-Identifier: AGPL-3.0-only
// Hilfen für Animationen in Koroutinen (mit globalem Tempo zum Vorspulen).
using System;
using System.Collections;
using UnityEngine;

namespace MonsterChess
{
    public static class Anim
    {
        /// Globales Animationstempo (1 = normal; beim Vorspulen höher).
        public static float Speed = 1f;
        public static float Dt => Time.deltaTime * Speed;

        public static IEnumerator Wait(float seconds)
        {
            float t = 0;
            while (t < seconds) { t += Dt; yield return null; }
        }

        public static IEnumerator Tween(float dur, Action<float> f)
        {
            float t = 0;
            if (dur <= 0) { f(1); yield break; }
            while (t < dur)
            {
                f(Mathf.Clamp01(t / dur));
                t += Dt;
                yield return null;
            }
            f(1);
        }

        public static float EaseInOut(float t) => t * t * (3 - 2 * t);
        public static float EaseOut(float t) => 1 - (1 - t) * (1 - t);
        public static float EaseIn(float t) => t * t;
        public static float Arc(float t) => 4 * t * (1 - t);
        public static float BackOut(float t)
        {
            const float c1 = 1.70158f, c3 = c1 + 1;
            return 1 + c3 * Mathf.Pow(t - 1, 3) + c1 * Mathf.Pow(t - 1, 2);
        }
        public static float Elastic(float t)
        {
            if (t <= 0) return 0;
            if (t >= 1) return 1;
            return Mathf.Pow(2, -10 * t) * Mathf.Sin((t * 10 - 0.75f) * (2 * Mathf.PI / 3)) + 1;
        }

        /// Mehrere Koroutinen gleichzeitig laufen lassen und auf alle warten.
        public static IEnumerator All(MonoBehaviour host, params IEnumerator[] routines)
        {
            int running = routines.Length;
            foreach (var r in routines) host.StartCoroutine(Track(r, () => running--));
            while (running > 0) yield return null;
        }

        static IEnumerator Track(IEnumerator r, Action done)
        {
            yield return r;
            done();
        }
    }
}
