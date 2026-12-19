// SPDX-License-Identifier: AGPL-3.0-only
// Gespeicherte Einstellungen.
using UnityEngine;

namespace MonsterChess
{
    public static class Settings
    {
        /// Spieler: 0 Mensch vs. Computer, 1 Computer vs. Mensch, 2 Mensch vs. Mensch, 3 Computer vs. Computer
        public static int Mode = 0;
        /// Computerstärke 1..12.
        /// Standard 10: denkt 10 Halbzüge voraus, höchstens 6,5 s.
        public static int Level = 10;
        public static int BoardStyle = 0;
        public static int Skin = 0;
        public static int Gags = 1;          // 0 wenige, 1 normal, 2 viele
        public static bool LongFights = true;
        public static bool ShowMoves = true;
        public static bool Sound = true;
        public static bool SpeakComputer = true;
        public static bool SpeakHuman = false;
        public static bool ShowLog = false;
        public static bool EdgeLabels = true;
        public static bool ShowAlbum = true;     // Monster-Album beim Start (Zusatz)
        public static bool CameraRide = true;    // Kamerafahrt bei jedem Zug 

        public static readonly string[] ModeNames = { "Ich gegen Computer", "Computer gegen mich", "Zu zweit", "Computer unter sich" };
        public static readonly string[] GagNames = { "Wenige", "Normal", "Viele" };

        public static void Load()
        {
            Mode = PlayerPrefs.GetInt("mode", Mode);
            Level = Mathf.Clamp(PlayerPrefs.GetInt("level", Level), 1, 12);
            BoardStyle = PlayerPrefs.GetInt("board", BoardStyle);
            Skin = PlayerPrefs.GetInt("skin", Skin);
            Gags = PlayerPrefs.GetInt("gags", Gags);
            LongFights = PlayerPrefs.GetInt("longFights", LongFights ? 1 : 0) == 1;
            ShowMoves = PlayerPrefs.GetInt("showMoves", ShowMoves ? 1 : 0) == 1;
            Sound = PlayerPrefs.GetInt("sound", Sound ? 1 : 0) == 1;
            SpeakComputer = PlayerPrefs.GetInt("speakComputer", SpeakComputer ? 1 : 0) == 1;
            SpeakHuman = PlayerPrefs.GetInt("speakHuman", SpeakHuman ? 1 : 0) == 1;
            ShowLog = PlayerPrefs.GetInt("showLog", ShowLog ? 1 : 0) == 1;
            EdgeLabels = PlayerPrefs.GetInt("edgeLabels", EdgeLabels ? 1 : 0) == 1;
            ShowAlbum = PlayerPrefs.GetInt("showAlbum", ShowAlbum ? 1 : 0) == 1;
            CameraRide = PlayerPrefs.GetInt("cameraRide", CameraRide ? 1 : 0) == 1;
        }

        /// Bei Bildschirmfoto/Selbsttest nichts speichern, damit die Einstellungen der Person unberührt bleiben.
        public static bool Persist = true;

        public static void Save()
        {
            if (!Persist) return;
            PlayerPrefs.SetInt("mode", Mode);
            PlayerPrefs.SetInt("level", Level);
            PlayerPrefs.SetInt("board", BoardStyle);
            PlayerPrefs.SetInt("skin", Skin);
            PlayerPrefs.SetInt("gags", Gags);
            PlayerPrefs.SetInt("longFights", LongFights ? 1 : 0);
            PlayerPrefs.SetInt("showMoves", ShowMoves ? 1 : 0);
            PlayerPrefs.SetInt("sound", Sound ? 1 : 0);
            PlayerPrefs.SetInt("speakComputer", SpeakComputer ? 1 : 0);
            PlayerPrefs.SetInt("speakHuman", SpeakHuman ? 1 : 0);
            PlayerPrefs.SetInt("showLog", ShowLog ? 1 : 0);
            PlayerPrefs.SetInt("edgeLabels", EdgeLabels ? 1 : 0);
            PlayerPrefs.SetInt("showAlbum", ShowAlbum ? 1 : 0);
            PlayerPrefs.SetInt("cameraRide", CameraRide ? 1 : 0);
            PlayerPrefs.Save();
        }
    }
}
