// SPDX-License-Identifier: AGPL-3.0-only
// Kamera: kreist um das Brett (Ziehen), Zoom (Mausrad), Wackeln bei Treffern, Farbverlauf-Himmel.
using UnityEngine;

namespace MonsterChess
{
    public class CameraRig : MonoBehaviour
    {
        public static CameraRig I;
        public Camera Cam;

        /// Hubschrauber-Ansicht: 60° über dem Brett, 18,5 Felder Abstand, Bildwinkel 35°, Blick auf die Brettmitte.
        public const float DefaultElevation = 60f;
        public const float DefaultDistance = 18.5f;
        public const float FieldOfView = 35f;
        public const float MinElevation = 10f, MaxElevation = 80f;
        public float Spin, Elevation = DefaultElevation, Distance = DefaultDistance;
        float spinT, elevT, distT = DefaultDistance;
        float shakeAmt, shakeTime;
        Vector3 target = Vector3.zero;
        public float SpinBase; // 0 = Weiß vorne, 180 = Schwarz vorne

        void Awake()
        {
            I = this;
            Cam = gameObject.AddComponent<Camera>();
            Cam.tag = "MainCamera";
            gameObject.tag = "MainCamera";
            Cam.fieldOfView = FieldOfView;
            Cam.nearClipPlane = 0.05f;
            Cam.farClipPlane = 200f;
            Cam.clearFlags = CameraClearFlags.SolidColor;
            Cam.backgroundColor = new Color(0.6f, 0.75f, 0.97f);
            Cam.allowMSAA = true;
            gameObject.AddComponent<AudioListener>();
            spinT = Spin; elevT = Elevation;
            BuildBackdrop();
        }

        void BuildBackdrop()
        {
            // Farbverlauf als großes Viereck hinter allem, an der Kamera befestigt
            var go = new GameObject("backdrop");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0, 0, 190f);
            var m = new Mesh();
            float w = 260f, h = 160f;
            m.vertices = new[] { new Vector3(-w, -h, 0), new Vector3(-w, h, 0), new Vector3(w, h, 0), new Vector3(w, -h, 0) };
            var top = new Color(0.42f, 0.64f, 0.95f);
            var bottom = new Color(0.8f, 0.88f, 1f);
            m.colors = new[] { bottom, top, top, bottom };
            m.uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var r = go.AddComponent<MeshRenderer>();
            var mat = Mats.Unlit(FxTex.White, Color.white, false, false, -2000);
            mat.renderQueue = 1000;
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// Drehen am Brettrand:
        /// waagerecht: Drehung += 16·dt·dx (mod 360, rastet innerhalb 2° auf 90°-Schritte ein),
        /// senkrecht: Winkel −= 16·dt·dy, begrenzt auf 10°…80°. Es zählt die stärkere Richtung.
        public void Orbit(float dx, float dy, float dt)
        {
            if (Mathf.Abs(dx) > Mathf.Abs(dy))
            {
                float s = Mathf.Repeat(spinT + 16f * dt * dx + 360f, 360f);
                float r = Mathf.Repeat(s, 90f);
                if (r < 2f) s -= r;
                else if (r > 88f) s += 90f - r;
                spinT = s;
                Spin = s;
            }
            else if (Mathf.Abs(dy) > 0f)
            {
                elevT = Mathf.Clamp(elevT - 16f * dt * dy, MinElevation, MaxElevation);
                Elevation = elevT;
            }
        }

        public void ResetView()
        {
            spinT = SpinBase;
            elevT = DefaultElevation;
            distT = DefaultDistance;
            if (!focusing) rideBlend = 0f;
        }

        public void SetSide(int whiteFront0BlackFront1, bool instant)
        {
            SpinBase = whiteFront0BlackFront1 == 0 ? 0f : 180f;
            spinT = SpinBase;
            if (instant) Spin = spinT;
        }

        // ---------------- Kamerafahrt beim Zug ----------------
        public const float RideDistance = 8.5f, RideElevation = 38f;
        Transform focusT;
        Vector3 focusPoint, rideTarget;
        bool focusing;
        float rideBlend;

        /// Fährt zur Figur heran und folgt ihr, bis ReleaseFocus() die Kamera zur Hubschrauber-Ansicht zurückschickt.
        public void FocusOn(Transform t)
        {
            focusT = t;
            if (t != null) focusPoint = t.position;
            if (!focusing) rideTarget = focusPoint;
            focusing = true;
        }

        public void ReleaseFocus() { focusing = false; focusT = null; }
        public bool Riding => focusing || rideBlend > 0.02f;

        public void Shake(float amount, float time)
        {
            shakeAmt = Mathf.Max(shakeAmt, amount);
            shakeTime = Mathf.Max(shakeTime, time);
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            Spin = Mathf.LerpAngle(Spin, spinT, 1 - Mathf.Exp(-8 * dt));
            Elevation = Mathf.Lerp(Elevation, elevT, 1 - Mathf.Exp(-8 * dt));
            Distance = Mathf.Lerp(Distance, distT, 1 - Mathf.Exp(-8 * dt));
            // Kamerafahrt: weich heran, der Figur folgen, weich zurück
            if (focusing && focusT != null) focusPoint = focusT.position;
            rideBlend = Mathf.MoveTowards(rideBlend, focusing ? 1f : 0f, dt * (focusing ? 1.6f : 1.2f));
            rideTarget = Vector3.Lerp(rideTarget, new Vector3(focusPoint.x, 0.35f, focusPoint.z), 1 - Mathf.Exp(-6f * dt));
            float k = Mathf.SmoothStep(0f, 1f, rideBlend);
            float elev = Mathf.Lerp(Elevation, RideElevation, k);
            float dist = Mathf.Lerp(Distance, RideDistance, k);
            var rot = Quaternion.Euler(elev, Spin, 0);
            var tgt = Vector3.Lerp(Quaternion.Euler(0, Spin, 0) * target, rideTarget, k);
            var pos = tgt + rot * new Vector3(0, 0, -dist);
            if (shakeTime > 0)
            {
                shakeTime -= dt;
                pos += Random.insideUnitSphere * shakeAmt;
                if (shakeTime <= 0) shakeAmt = 0;
            }
            transform.position = pos;
            transform.rotation = rot;
        }
    }
}
