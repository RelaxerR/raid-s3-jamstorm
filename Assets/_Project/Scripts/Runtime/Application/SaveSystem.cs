using System;
using System.IO;
using System.Runtime.CompilerServices;
using UnityEngine;

[assembly: InternalsVisibleTo("PlayModeTests")]
[assembly: InternalsVisibleTo("Tests")]

namespace SecondCatch.Solo
{
    [Serializable]
    public sealed class SessionSave
    {
        // 0 = легаси до цепочки из 10 стадий; 1 = цепочка с зубаткой на 5 и 8 (ГД 2026-12-09, #26).
        public int saveVersion;
        public long coins;
        public int wood, netFish, speedLevel, hullLevel, shipTier, uniqueFish, crimsonFins;
        public bool extraBarrel, lineUpgraded, harpoonOwned, secondBarrel;
        public int lineLevel, scales;
        public string b0id, b1id, bxid;
        public int b0, b1, bx;
        public int contractStage, contractProgress, contractState, contractsDelivered;
        public bool hasHelmsman, helmsmanAssigned, hasSailor, sailorAssigned;
    }
}

namespace SecondCatch.Application
{
    /// <summary>Персистентность сессии (Продолжить между запусками) и флаг обучения.</summary>
    public static class SaveSystem
    {
        // PlayMode tests supply their own profile so New Game and tutorial flags cannot touch a player's data.
        private static string _testProfileDirectory;

        internal static void BeginTestProfile()
        {
            string profile = Path.Combine(Path.GetTempPath(), "second-catch-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(profile);
            _testProfileDirectory = profile;
        }

        internal static void EndTestProfile()
        {
            string profile = _testProfileDirectory;
            _testProfileDirectory = null;
            if (profile != null) Directory.Delete(profile, recursive: true);
        }

        internal static string SavePath => Path.Combine(
            _testProfileDirectory ?? UnityEngine.Application.persistentDataPath, "session.json");
        private static string TestTutorialFlagPath => Path.Combine(_testProfileDirectory, "tutorial.done");
        public static bool HasSave => File.Exists(SavePath);

        public static bool TutorialDone
        {
            get => _testProfileDirectory != null
                ? File.Exists(TestTutorialFlagPath)
                : PlayerPrefs.GetInt("tutorial.done", 0) == 1;
            set
            {
                if (_testProfileDirectory != null)
                {
                    if (value) File.WriteAllText(TestTutorialFlagPath, "");
                    else File.Delete(TestTutorialFlagPath);
                    return;
                }

                PlayerPrefs.SetInt("tutorial.done", value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        public static void Save(Solo.SoloGameSession session)
        {
            if (session == null) return;
            try { File.WriteAllText(SavePath, JsonUtility.ToJson(session.ToSave())); }
            catch (Exception e) { Debug.LogException(e); }
        }

        public static Solo.SessionSave Load()
        {
            try { return HasSave ? Deserialize(File.ReadAllText(SavePath)) : null; }
            catch (Exception e) { Debug.LogException(e); return null; }
        }

        internal static Solo.SessionSave Deserialize(string json)
        {
            var save = JsonUtility.FromJson<Solo.SessionSave>(json);
            if (save != null && save.lineUpgraded && !save.harpoonOwned)
            {
                // Old saves recorded the purchased line only. An explicit ownership flag takes precedence.
                save.harpoonOwned = true;
                JsonUtility.FromJsonOverwrite(json, save);
            }
            return save;
        }

        public static void Delete()
        {
            try { if (HasSave) File.Delete(SavePath); }
            catch (Exception e) { Debug.LogException(e); }
        }
    }
}
