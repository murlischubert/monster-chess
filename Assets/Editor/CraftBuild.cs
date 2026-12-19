// SPDX-License-Identifier: AGPL-3.0-only
// Baut die Szene aus Code und erzeugt das macOS-Programm Build/Game.app.
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class CraftBuild
{
    const string ScenePath = "Assets/Scenes/Main.unity";

    public static void Build()
    {
        try
        {
            PlayerSettings.productName = "Monster-Chess";
            PlayerSettings.companyName = "Monster-Chess";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, "io.github.murlischubert.monsterchess");
            PlayerSettings.bundleVersion = "1.0";
            SetIcon();
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 800;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.visibleInBackground = true;
            PlayerSettings.colorSpace = ColorSpace.Gamma;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            // Universal (Apple-Chip und Intel), damit das Paket auf jedem Mac läuft
            EditorUserBuildSettings.SetPlatformSettings("Standalone", "OSXUniversal", "Architecture", "x64ARM64");
            PlayerSettings.allowUnsafeCode = false;
            PlayerSettings.SplashScreen.show = false;

            // Altes Eingabesystem (Input-Klasse) verwenden
            var psAsset = Unsupported.GetSerializedAssetInterfaceSingleton("PlayerSettings");
            if (psAsset != null)
            {
                var so = new SerializedObject(psAsset);
                var prop = so.FindProperty("activeInputHandler");
                if (prop != null) { prop.intValue = 0; so.ApplyModifiedPropertiesWithoutUndo(); }
            }

            ConfigureTextures();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var boot = new GameObject("Boot");
            boot.AddComponent<MonsterChess.Boot>();
            Directory.CreateDirectory("Assets/Scenes");
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new Exception("Szene konnte nicht gespeichert werden");
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();

            var opts = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = "Build/Game.app",
                target = BuildTarget.StandaloneOSX,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(opts);
            if (report.summary.result != BuildResult.Succeeded)
            {
                Debug.LogError("Build fehlgeschlagen: " + report.summary.result + " Fehler: " + report.summary.totalErrors);
                EditorApplication.Exit(1);
                return;
            }
            Debug.Log("Build erfolgreich: " + report.summary.outputPath + " (" + report.summary.totalSize / (1024 * 1024) + " MB)");
            if (Environment.GetEnvironmentVariable("MC_NO_PACKAGE") == null) Package();
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            EditorApplication.Exit(1);
        }
    }

    const string IconPath = "Assets/Icon/AppIcon.png";

    /// App-Symbol (vom Spiel selbst mit --icon gezeichnet) als Standard-Symbol setzen.
    static void SetIcon()
    {
        if (!File.Exists(IconPath)) { Debug.LogWarning("Kein App-Symbol unter " + IconPath); return; }
        AssetDatabase.ImportAsset(IconPath);
        var imp = AssetImporter.GetAtPath(IconPath) as TextureImporter;
        if (imp != null)
        {
            imp.textureType = TextureImporterType.Default;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.npotScale = TextureImporterNPOTScale.None;
            imp.maxTextureSize = 1024;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.SaveAndReimport();
        }
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
        if (tex != null) PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { tex }, IconKind.Any);
    }

    /// Pakete: Build/Monster-Chess.dmg/.zip (Apple-Chip und Intel) und der Download in Build/Release nur für Apple-Chips.
    static void Package()
    {
        string build = Path.GetFullPath("Build"), release = Path.Combine(build, "Release");
        if (Directory.Exists(release)) Directory.Delete(release, true);
        Directory.CreateDirectory(release);
        string name = "Monster-Chess-" + PlayerSettings.bundleVersion + "-AppleSilicon";
        MakePackage(build, "", Path.Combine(build, "Monster-Chess"));
        MakePackage(build, "--arch arm64 ", Path.Combine(release, name));
        Run("/bin/sh", "-c \"cd '" + release + "' && shasum -a 256 " + name + ".dmg " + name + ".zip > SHA256SUMS.txt\"");
        Debug.Log("Paket erstellt: Build/Monster-Chess.dmg/.zip und Build/Release/" + name + ".dmg/.zip");
    }

    static void MakePackage(string build, string thin, string target)
    {
        string pkg = Path.Combine(build, "Package");
        if (Directory.Exists(pkg)) Directory.Delete(pkg, true);
        Directory.CreateDirectory(pkg);
        string app = Path.Combine(pkg, "Monster-Chess.app");
        Run("/usr/bin/ditto", thin + Q(Path.Combine(build, "Game.app")) + " " + Q(app));
        RemoveHomePath(app);
        Run("/usr/bin/xattr", "-cr " + Q(app));
        Run("/usr/bin/codesign", "--force --deep --sign - " + Q(app));
        Run("/usr/bin/codesign", "--verify --deep --strict " + Q(app));
        File.Copy("LICENSE", Path.Combine(pkg, "LICENSE.txt"));
        File.Copy("docs/LIESMICH.txt", Path.Combine(pkg, "LIESMICH.txt"));
        if (File.Exists(target + ".zip")) File.Delete(target + ".zip");
        Run("/usr/bin/ditto", "-c -k --norsrc " + Q(pkg) + " " + Q(target + ".zip"));
        Run("/bin/ln", "-s /Applications " + Q(Path.Combine(pkg, "Applications")));
        if (File.Exists(target + ".dmg")) File.Delete(target + ".dmg");
        MakeDiskImage(build, pkg, Path.Combine(app, "Contents/Resources/PlayerIcon.icns"), target + ".dmg");
        Directory.Delete(pkg, true);
    }

    /// DMG mit dem App-Symbol: für das geöffnete Laufwerk (bleibt beim Herunterladen erhalten) und für die Datei selbst (nur lokal).
    static void MakeDiskImage(string build, string folder, string icon, string dmg)
    {
        string raw = Path.Combine(build, "roh.dmg"), mount = Path.Combine(build, "roh-laufwerk");
        if (File.Exists(raw)) File.Delete(raw);
        File.Copy(icon, Path.Combine(folder, ".VolumeIcon.icns"), true);
        Run("/usr/bin/hdiutil", "create -volname Monster-Chess -srcfolder " + Q(folder) + " -ov -format UDRW " + Q(raw));
        Directory.CreateDirectory(mount);
        Run("/usr/bin/hdiutil", "attach -quiet -nobrowse -mountpoint " + Q(mount) + " " + Q(raw));
        try
        {
            // Finder-Kennzeichen "hat eigenes Symbol" (0x0400) am Laufwerk setzen
            Run("/usr/bin/xattr", "-wx com.apple.FinderInfo 0000000000000000040000000000000000000000000000000000000000000000 " + Q(mount));
        }
        finally { Run("/usr/bin/hdiutil", "detach -quiet " + Q(mount)); }
        Directory.Delete(mount);
        Run("/usr/bin/hdiutil", "convert -quiet " + Q(raw) + " -format UDZO -o " + Q(dmg));
        File.Delete(raw);
        Run("/usr/bin/osascript", "-l JavaScript -e " + Q("ObjC.import('AppKit'); $.NSWorkspace.sharedWorkspace.setIconForFileOptions($.NSImage.alloc.initWithContentsOfFile('" + icon + "'), '" + dmg + "', 0)"));
    }

    /// Der Compiler schreibt den Ordner des Projekts in die Programmdateien; im Paket wird der Benutzerordner unkenntlich gemacht.
    static void RemoveHomePath(string app)
    {
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string neutral = "/build".PadRight(home.Length, '_');
        foreach (var file in Directory.GetFiles(app, "*.dll", SearchOption.AllDirectories))
        {
            var data = File.ReadAllBytes(file);
            bool changed = false;
            foreach (var enc in new System.Text.Encoding[] { System.Text.Encoding.UTF8, System.Text.Encoding.Unicode })
            {
                byte[] find = enc.GetBytes(home), put = enc.GetBytes(neutral);
                if (find.Length != put.Length) continue;
                for (int i = 0; i <= data.Length - find.Length; i++)
                {
                    if (data[i] != find[0]) continue;
                    int k = 1;
                    while (k < find.Length && data[i + k] == find[k]) k++;
                    if (k < find.Length) continue;
                    Buffer.BlockCopy(put, 0, data, i, put.Length);
                    changed = true;
                }
            }
            if (changed) File.WriteAllBytes(file, data);
        }
    }

    static string Q(string s) => "\"" + s + "\"";

    static void Run(string exe, string args)
    {
        var psi = new System.Diagnostics.ProcessStartInfo(exe, args) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
        using (var p = System.Diagnostics.Process.Start(psi))
        {
            string err = p.StandardError.ReadToEnd();
            p.StandardOutput.ReadToEnd();
            p.WaitForExit(300000);
            if (p.ExitCode != 0) throw new Exception(exe + " " + args + " → " + p.ExitCode + " " + err);
        }
    }

    static void ConfigureTextures()
    {
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Resources/Textures" }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) continue;
            bool changed = false;
            bool isBoard = path.Contains("Board");
            int max = isBoard ? 2048 : 512;
            if (imp.maxTextureSize != max) { imp.maxTextureSize = max; changed = true; }
            if (imp.textureType != TextureImporterType.Default) { imp.textureType = TextureImporterType.Default; changed = true; }
            if (!imp.mipmapEnabled) { imp.mipmapEnabled = true; changed = true; }
            if (imp.anisoLevel != 8) { imp.anisoLevel = 8; changed = true; }
            var wrap = isBoard || path.Contains("Arrow") || path.Contains("Selection") ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            if (imp.wrapMode != wrap) { imp.wrapMode = wrap; changed = true; }
            if (path.Contains("Arrow") || path.Contains("Selection"))
            {
                if (!imp.alphaIsTransparency) { imp.alphaIsTransparency = true; changed = true; }
            }
            if (changed) imp.SaveAndReimport();
        }
    }
}
