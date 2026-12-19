// SPDX-License-Identifier: AGPL-3.0-only
// Startet das Spiel: Licht, Kamera, Brett, Monster, Anzeigen; wertet --screenshot und --self-test aus.
using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace MonsterChess
{
    public class Boot : MonoBehaviour
    {
        public static string ScreenshotPath, SelfTestPath, DocShotsDir, IconPath;

        void Awake()
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "--screenshot") ScreenshotPath = args[i + 1];
                if (args[i] == "--self-test") SelfTestPath = args[i + 1];
                if (args[i] == "--doc-shots") DocShotsDir = args[i + 1];
                if (args[i] == "--icon") IconPath = args[i + 1];
            }
            bool automated = ScreenshotPath != null || SelfTestPath != null || DocShotsDir != null || IconPath != null;
            if (automated) UnityEngine.Random.InitState(20261127); // reproduzierbare Bilder und Tests

            Application.runInBackground = true;
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;
            QualitySettings.antiAliasing = 4;
            QualitySettings.shadows = ShadowQuality.All;
            QualitySettings.shadowResolution = ShadowResolution.VeryHigh;
            QualitySettings.shadowDistance = 30f;
            QualitySettings.shadowCascades = 2;
            QualitySettings.pixelLightCount = 2;

            if (automated)
            {
                Settings.Persist = false;
                Speech.Muted = true;
            }
            else Settings.Load();
            CreatureFactory.Skin = Settings.Skin;

            Shader.SetGlobalFloat("_OutlineScale", 1f);
            Shader.SetGlobalFloat("_StickerMode", 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.5f, 0.5f, 0.58f);
            RenderSettings.fog = false;

            var lightGo = new GameObject("Sonne");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.97f, 0.9f);
            light.intensity = 0.95f;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.75f;
            light.shadowBias = 0.03f;
            light.shadowNormalBias = 0.25f;
            lightGo.transform.rotation = Quaternion.Euler(55f, -35f, 0);

            new GameObject("Kamera").AddComponent<CameraRig>();
            new GameObject("Effekte").AddComponent<Fx>();
            var sfx = new GameObject("Geräusche").AddComponent<Sfx>();
            sfx.Enabled = Settings.Sound && !automated;
            new GameObject("Anzeige").AddComponent<HUD>();

            var boardGo = new GameObject("Brett");
            var board = boardGo.AddComponent<BoardView>();
            board.Build(Settings.BoardStyle);

            var battle = new GameObject("Kämpfe").AddComponent<Battle>();
            battle.Board = board;
            battle.LongFights = Settings.LongFights;

            var gc = new GameObject("Spiel").AddComponent<GameController>();
            gc.Board = board;
            gc.Battle = battle;
            gc.NewGame(Settings.Mode, Settings.Level, true);

            var album = new GameObject("MonsterAlbum").AddComponent<AlbumView>();
            album.Build();
            if (Settings.ShowAlbum && IconPath == null) album.Show();
            if (IconPath != null) { gameObject.AddComponent<IconRenderer>(); return; }

            if (ScreenshotPath != null) gameObject.AddComponent<ScreenshotRunner>();
            if (SelfTestPath != null) gameObject.AddComponent<SelfTest>();
            if (DocShotsDir != null) gameObject.AddComponent<DocShots>();
        }
    }

    /// Feste Fenstergröße 1280×800 für Fotos. Leave() stellt Größe und Platz des Fensters der Person wieder her,
    /// weil Unity beides beim Beenden speichert.
    public static class FixedWindow
    {
        const int W = 1280, H = 800;
        static int userW, userH;
        static FullScreenMode userMode;
        static Vector2Int userPos;
        static DisplayInfo userDisplay;

        static IEnumerator Resize(int w, int h, FullScreenMode mode)
        {
            if (Screen.width == w && Screen.height == h && Screen.fullScreenMode == mode) yield break;
            Screen.SetResolution(w, h, mode);
            for (int i = 0; i < 120 && (Screen.width != w || Screen.height != h); i++) yield return null;
        }

        public static IEnumerator Enter()
        {
            userW = Screen.width; userH = Screen.height; userMode = Screen.fullScreenMode;
            userPos = Screen.mainWindowPosition; userDisplay = Screen.mainWindowDisplayInfo;
            yield return Resize(W, H, FullScreenMode.Windowed);
        }

        public static IEnumerator Leave()
        {
            if (userW == W && userH == H && userMode == FullScreenMode.Windowed) yield break;
            yield return Resize(userW, userH, userMode);
            if (userMode == FullScreenMode.Windowed) yield return Screen.MoveMainWindowTo(userDisplay, userPos);
        }
    }

    /// --screenshot: etwa 120 Bilder zeichnen, Fenster als PNG speichern, beenden.
    public class ScreenshotRunner : MonoBehaviour
    {
        IEnumerator Start()
        {
            yield return FixedWindow.Enter();
            int frames = 0;
            while (frames < 120)
            {
                frames++;
                if (frames == 75)
                {
                    // ein paar Monster machen Faxen, damit das Bild zeigt, wie das Spiel ist
                    var gc = GameController.I;
                    var picks = new[] { 12, 6, 51, 60, 3 };
                    string[] lines = { "Los geht's!", "Hallo!", "Hihihi!", "Ich bin der König!", "Bin ich nicht hübsch?" };
                    for (int i = 0; i < picks.Length; i++)
                    {
                        var c = gc.Board.Grid[picks[i]];
                        if (c == null) continue;
                        c.Say(lines[i], 3f, null, false);
                        if (i == 1) { c.ArmRUp = 0.9f; c.Wave = 1f; }
                        if (i == 2) c.HappyEyes = true;
                    }
                }
                yield return null;
            }
            yield return new WaitForEndOfFrame();
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            try
            {
                var dir = Path.GetDirectoryName(Path.GetFullPath(Boot.ScreenshotPath));
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllBytes(Boot.ScreenshotPath, tex.EncodeToPNG());
                Debug.Log("Bildschirmfoto gespeichert: " + Boot.ScreenshotPath);
            }
            catch (Exception e) { Debug.LogException(e); }
            yield return FixedWindow.Leave();
            Application.Quit();
        }
    }
}
