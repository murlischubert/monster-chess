// SPDX-License-Identifier: AGPL-3.0-only
// --icon <datei.png>: zeichnet das App-Symbol (1024×1024, abgerundetes macOS-Format) mit zwei Monstern und beendet sich.
using System.Collections;
using System.IO;
using MonsterChess.Engine;
using UnityEngine;

namespace MonsterChess
{
    public class IconRenderer : MonoBehaviour
    {
        IEnumerator Start()
        {
            var origin = new Vector3(900f, 0f, 0f);
            var root = new GameObject("Icon").transform;
            root.position = origin;

            // Hintergrund: Farbverlauf von Sonne (oben links) zu Mond (unten rechts)
            var bg = new GameObject("Verlauf");
            bg.transform.SetParent(root, false);
            bg.transform.localPosition = new Vector3(0f, 0.8f, 2f);
            var m = new Mesh();
            float s = 2.0f;
            m.vertices = new[] { new Vector3(-s, -s, 0), new Vector3(-s, s, 0), new Vector3(s, s, 0), new Vector3(s, -s, 0) };
            var sun = new Color(1f, 0.74f, 0.28f);
            var mid = new Color(0.98f, 0.55f, 0.62f);
            var moon = new Color(0.42f, 0.32f, 0.86f);
            m.colors = new[] { mid, sun, mid, moon };
            m.uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            bg.AddComponent<MeshFilter>().sharedMesh = m;
            var bgMat = new Material(Mats.UnlitShader);
            bgMat.SetTexture("_MainTex", FxTex.White);
            bgMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
            bgMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.Zero);
            bgMat.SetFloat("_ZWrite", 1);
            bgMat.renderQueue = 2000;
            bg.AddComponent<MeshRenderer>().sharedMaterial = bgMat;

            // Schachbrett-Streifen als Boden
            var floor = new GameObject("Brett");
            floor.transform.SetParent(root, false);
            floor.transform.localPosition = new Vector3(0f, -0.02f, 0.2f);
            floor.transform.localRotation = Quaternion.Euler(-20f, 0f, 0f);
            floor.transform.localScale = new Vector3(3.2f, 1f, 1.8f);
            floor.AddComponent<MeshFilter>().sharedMesh = MeshGen.Quad;
            var fr = floor.AddComponent<MeshRenderer>();
            fr.sharedMaterial = Mats.Toon(Color.white, Mats.Load("BoardWood"), 1f, 0.2f, 0f);

            var king = CreatureFactory.Build(C.King, C.White, root);
            king.transform.position = origin + new Vector3(-0.2f, 0f, 0f);
            king.Scale = 1.08f;
            king.AutoFace = false; king.Yaw = king.TargetYaw = 180f + 18f;
            king.HappyEyes = true; king.ArmRUp = 0.95f; king.ArmLUp = 0.3f;
            var pawn = CreatureFactory.Build(C.Pawn, C.Black, root);
            pawn.transform.position = origin + new Vector3(0.55f, 0f, -0.15f);
            pawn.Scale = 1.1f;
            pawn.AutoFace = false; pawn.Yaw = pawn.TargetYaw = 180f - 22f;
            pawn.ArmLUp = pawn.ArmRUp = 0.6f; pawn.MouthOpen = 0.5f;
            foreach (var c in new[] { king, pawn }) { c.Busy = true; if (c.Shadow != null) c.Shadow.gameObject.SetActive(false); c.Shadow = null; }

            var camGo = new GameObject("IconKamera");
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 1.2f;
            cam.transform.position = origin + new Vector3(0.11f, 0.68f, -10f);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0, 0, 0, 0);
            cam.enabled = false;
            Shader.SetGlobalFloat("_OutlineScale", 2.6f);
            Shader.SetGlobalFloat("_StickerMode", 0.35f);

            for (int i = 0; i < 10; i++) yield return null;

            const int N = 1024;
            var rt = new RenderTexture(N, N, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 };
            cam.targetTexture = rt;
            cam.aspect = 1f;
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, N, N), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;

            // macOS-Symbolform: abgerundetes Quadrat 824 px mit Rand 100 px, Eckradius 185 px, leichter Schatten
            var px = tex.GetPixels32();
            const float inset = 100f, size = 824f, rad = 185f;
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, inset + rad, inset + size - rad);
                    float cy = Mathf.Clamp(y + 0.5f, inset + rad, inset + size - rad);
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy)) - rad;
                    float a = Mathf.Clamp01(0.5f - d);
                    var c = px[y * N + x];
                    // Schatten unter dem Symbol
                    float sd = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f + 12f), new Vector2(cx, Mathf.Clamp(y + 12.5f, inset + rad, inset + size - rad))) - rad;
                    float shadow = Mathf.Clamp01(1f - sd / 22f) * 0.35f * (1f - a);
                    px[y * N + x] = a > 0.001f
                        ? new Color32(c.r, c.g, c.b, (byte)(255 * Mathf.Max(a, shadow)))
                        : new Color32(0, 0, 0, (byte)(255 * shadow));
                }
            tex.SetPixels32(px);
            tex.Apply();
            try
            {
                var dir = Path.GetDirectoryName(Path.GetFullPath(Boot.IconPath));
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllBytes(Boot.IconPath, tex.EncodeToPNG());
                Debug.Log("Symbol gespeichert: " + Boot.IconPath);
            }
            catch (System.Exception e) { Debug.LogException(e); }
            Application.Quit();
        }
    }
}
